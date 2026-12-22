package es.frikiteca.app;

import android.app.*;
import android.content.*;
import android.graphics.*;
import android.text.*;
import android.view.*;
import android.widget.*;
import java.util.*;
import java.util.concurrent.*;
import java.util.regex.*;
import java.util.zip.GZIPInputStream;
import java.io.*;
import java.nio.charset.StandardCharsets;
import org.json.*;
import static es.frikiteca.app.Catalog.str;
import static es.frikiteca.app.Main.*;

final class Recommendations {
 static final String[] MODES={"Para ti","Sorpréndeme","Similar a…","Joyas ocultas","De mi biblioteca"};
 static final String[] CATEGORIES={"Todo","Películas","Series","Anime"};
 static final String[] LABELS={"IMDb mínimo (0–10)","Votos mínimos","Año desde","Año hasta","Minutos máx. por película o capítulo","Capítulos máx.","Géneros incluidos","Géneros excluidos"};
 static final String[] FEEDS={"movie/top","series/top","movie/top/genre=Animation","series/top/genre=Animation","movie/top/skip=100","series/top/skip=100","series/top/genre=Animation&skip=50","movie/top/genre=Animation&skip=50","series/top/genre=Comedy"};
 static final Map<String,String> GENRES=new ConcurrentHashMap<>();
 static String[] defaults(){return new String[]{"","","","","","","","","0","1"};}
 static int num(String s){try{return Integer.parseInt(s);}catch(Exception e){return 0;}}
 static double decimal(String s){try{return Double.parseDouble(s.replace(',','.'));}catch(Exception e){return 0;}}
 static int firstNum(String s){Matcher m=Pattern.compile("[0-9]+").matcher(s);return m.find()?num(m.group()):0;}
 static String plain(String s){return java.text.Normalizer.normalize(s.trim().toLowerCase(Locale.ROOT),java.text.Normalizer.Form.NFD).replaceAll("\\p{Mn}","");}
 static Set<String> tokens(String v){
  Set<String> result=new HashSet<>();
  for(String s:v.split(","))if(!s.trim().isEmpty())result.add(plain(s));
  return result;
 }
 static void strings(JSONObject o,String key,Set<String> out){
  JSONArray arr=o.optJSONArray(key);
  if(arr!=null)for(int i=0;i<arr.length();i++){String v=arr.optString(i,"");if(!v.isEmpty())out.add(v);}
 }
 static class Pick {
  String id,name,why="",studio="";
  int tab,year,minutes,count,votes,rate,opinion,score;
  boolean series,ended,owned,done,fav,started,full;
  double imdb;
  Set<String> genres=new LinkedHashSet<>(),people=new HashSet<>(),countries=new HashSet<>();
  Pick(String key,String title,int t){id=key;name=title;tab=t;}
  String studioKey(){return year+name.toLowerCase(Locale.ROOT).replaceAll("[^a-z0-9]","");}
  void read(JSONObject m,boolean detail){
   genres.clear();people.clear();strings(m,"genres",genres);strings(m,"cast",people);strings(m,"director",people);
   countries=tokens(str(m,"country"));series="series".equals(str(m,"type"));
   ended="Ended".equals(str(m,"status"));
   year=firstNum(str(m,"releaseInfo"));imdb=decimal(str(m,"imdbRating"));
   String runtime=str(m,"runtime");minutes=firstNum(runtime);
   if(runtime.matches(".*\\d+\\s*h.*"))minutes=minutes*60+firstNum(runtime.replaceFirst("^.*?h",""));
   JSONArray videos=m.optJSONArray("videos");
   if(detail&&series&&videos!=null){
    Set<String> nums=new HashSet<>();
    for(int i=0;i<videos.length();i++){
     JSONObject e=videos.optJSONObject(i);
     if(e!=null&&e.optInt("season")>0&&e.optInt("episode")>0)nums.add(e.optInt("season")+"/"+e.optInt("episode"));
    }
    count=nums.size();
   }
   full=detail;
  }
  boolean watched(){return owned&&(done||started);}
  void own(Main app,JSONObject f){
   owned=true;JSONArray v=f.optJSONArray("videos");count=v==null?0:v.length();series=count>0;full=true;done=app.done(f);started=done||series&&app.seen(v)>0;
   rate=num(app.pref(f,"rate"));fav="1".equals(app.pref(f,"fav"));name=str(f,"name");
   if(year==0)year=firstNum(str(f,"releaseInfo"));
   String manual=str(f,"manual"),state=str(f,"state");
   if(!manual.isEmpty())ended=manual.equals("Finalizada");
   else if(!state.isEmpty())ended=state.equals("Finalizada");
  }
  boolean accept(String[] p,int mode,int category,String seed){
   if(!series&&minutes<=40)return false;
   for(String g:genres)if("Short".equalsIgnoreCase(g)||"Documentary".equalsIgnoreCase(g)||"Documental".equalsIgnoreCase(g))return false;
   if(done||opinion<0||id.equals(seed)||category!=0&&(category&(1<<tab))==0)return false;
   if(mode==4?!owned||started:owned&&p[9].equals("1"))return false;
   if(mode==3&&(imdb<7||votes<1||votes>50000))return false;
   int time=num(p[4]);
   if(imdb<decimal(p[0])||votes<num(p[1])||year<num(p[2])||num(p[3])>0&&(year==0||year>num(p[3])))return false;
   if(time>0&&(minutes<=0||minutes>time))return false;
   if(p[8].equals("1")&&(!series||!ended))return false;
   if(series&&num(p[5])>0&&full&&(count==0||count>num(p[5])))return false;
   Set<String> tags=new HashSet<>();
   for(String g:genres){tags.add(plain(g));tags.add(plain(GENRES.getOrDefault(g,g)));}
   Set<String> include=tokens(p[6]);return (include.isEmpty()||!Collections.disjoint(tags,include))&&Collections.disjoint(tags,tokens(p[7]));
  }
  double common(Pick b){
   int n=0;for(String g:genres)if(b.genres.contains(g))n++;
   return n/(double)Math.max(1,Math.max(genres.size(),b.genres.size()));
  }
  boolean credits(Pick b){return !Collections.disjoint(people,b.people)||!studio.isEmpty()&&!b.studio.isEmpty()&&!Collections.disjoint(tokens(studio),tokens(b.studio));}
  double pattern(Pick b){
   return ((!Collections.disjoint(countries,b.countries)?1:0)+(year*b.year!=0&&Math.abs(year-b.year)<=6?1:0)+(minutes*b.minutes!=0&&Math.abs(minutes-b.minutes)<=15?1:0))/3.0;
  }
  double similar(Pick b){return .67*common(b)+.21*(credits(b)?1:0)+.12*pattern(b);}
  void rank(List<Pick> history,Pick seed){
   double personal=0,weight=0,genresFit=0,favorites=0,credits=0,patterns=0,best=0;
   String because="";
   for(Pick b:history){
    if(tab!=b.tab||id.equals(b.id))continue;
    double g=common(b),c=credits(b)?1:0,p=pattern(b),s=.67*g+.21*c+.12*p;
    double taste=b.rate>0?(b.rate-5.5)/4.5:b.opinion!=0?b.opinion:b.fav?1:b.done?.55:b.started?.25:0;
    if(b.rate>0||b.opinion!=0){personal+=s*s*taste;weight+=s*s;}
    if(b.fav)favorites=Math.max(favorites,s);
    if(taste>0){
     genresFit=Math.max(genresFit,g*taste);credits=Math.max(credits,c*taste);
     patterns=Math.max(patterns,p*(b.done?1:.6)*taste);
     if(s*taste>best&&s>.14){best=s*taste;because=b.name;}
    }
   }
   double pub=imdb>0?(imdb*Math.max(1,votes)+6.5*1000)/(Math.max(1,votes)+1000)/10:.55;
   double fit=.4*(.5+.5*personal/Math.max(.25,weight))+.2*genresFit+.15*pub+.1*favorites+.1*credits+.05*patterns;
   if(best==0&&weight==0)fit=.85*pub;
   if(seed!=null)fit=.35*fit+.65*similar(seed);
   if(watched()&&opinion>0)fit+=.08;
   score=Math.max(1,Math.min(99,(int)(fit*100+.5)));
   why=seed!=null?"Similar a "+seed.name:!because.isEmpty()?"Por tu interés en "+because:weight>0?"Según tus valoraciones":imdb>0?"Basada principalmente en IMDb":"Explora el catálogo";
  }
 }
 static final Object LOCK=new Object();
 final Main app;
 final File cache;
 Recommendations(Main a){app=a;cache=new File(a.getCacheDir(),"recomendaciones");categoryMask=1<<a.tab;}
 byte[] cached(String name,String url,int hours)throws Exception{
  File file=new File(cache,name);
  if(file.isFile()&&file.lastModified()>System.currentTimeMillis()-hours*3600000L)return Cloud.read(new FileInputStream(file));
  try{
   byte[] data=Cloud.request(url,null,null,false);
   if(data.length<10||data[0]!=(url.endsWith(".gz")?31:123))throw new IOException();
   File temp=new File(cache,name+".tmp");
   try(FileOutputStream s=new FileOutputStream(temp)){s.write(data);}
   if(!temp.renameTo(file))throw new IOException();
   return data;
  }catch(Exception e){if(file.isFile())return Cloud.read(new FileInputStream(file));throw e;}
 }
 boolean info(Pick x){
  try{
   if(!x.id.matches("tt[0-9]+"))return false;
   String type=x.series?"series":"movie";
   JSONObject m=new JSONObject(Cloud.text(cached(x.id+".meta",Catalog.base+"meta/"+type+"/"+x.id+".json",168))).getJSONObject("meta");
   if(!x.id.equals(str(m,"id"))||!type.equals(str(m,"type")))return false;
   x.read(m,true);return true;
  }catch(Exception e){return false;}
 }
 BufferedReader reader(InputStream in){return new BufferedReader(new InputStreamReader(in,StandardCharsets.UTF_8),65536);}
 void studios(Collection<Pick> picks)throws Exception{
  Map<String,Pick> index=new HashMap<>();
  for(Pick x:picks)if(x.tab==2)index.put(x.studioKey(),x);
  try(BufferedReader r=reader(new GZIPInputStream(app.getAssets().open("studios.gz")))){
   String l;while((l=r.readLine())!=null){int i=l.indexOf('|');if(i>0){Pick x=index.get(l.substring(0,i));if(x!=null)x.studio=l.substring(i+1);}}
  }
 }
 void ratings(Map<String,Pick> picks)throws Exception{
  byte[] data=cached("ratings.gz","https://datasets.imdbws.com/title.ratings.tsv.gz",168);
  try(BufferedReader r=reader(new GZIPInputStream(new ByteArrayInputStream(data),65536))){
   String l;while((l=r.readLine())!=null){
    int i=l.indexOf('\t');if(i<1)continue;Pick x=picks.get(l.substring(0,i));
    if(x!=null){String[] columns=l.split("\t");if(columns.length==3){x.imdb=decimal(columns[1]);x.votes=num(columns[2]);}}
   }
  }
 }
 List<Pick> pool(List<JSONObject> library,JSONArray log)throws Exception{
  synchronized(LOCK){
   cache.mkdirs();
   try(BufferedReader r=reader(app.getAssets().open("genres.txt"))){
    String l;while((l=r.readLine())!=null){String[] g=l.split("\\|");if(g.length==2)GENRES.put(g[0],g[1]);}
   }
   Map<String,Pick> map=new ConcurrentHashMap<>();
   ExecutorService workers=Executors.newFixedThreadPool(3);
   try{
    List<Callable<Void>> tasks=new ArrayList<>();
    for(String feed:FEEDS)tasks.add(()->{
     JSONArray list=new JSONObject(Cloud.text(cached(feed.replace('/','_')+".feed",Catalog.base+"catalog/"+feed+".json",24))).getJSONArray("metas");
     for(int i=0;i<list.length();i++){
      JSONObject m=list.getJSONObject(i);String id=str(m,"id"),title=str(m,"name");
      if(!id.matches("tt[0-9]+")||title.isEmpty())continue;
      int t=Catalog.category(m);if(t<0)continue;
      try{if(java.time.Instant.parse(str(m,"released")).isAfter(java.time.Instant.now()))continue;}catch(Exception ignored){}
      Pick x=new Pick(id,title,t);x.read(m,false);map.put(id,x);
     }
     return null;
    });
    workers.invokeAll(tasks);tasks.clear();
    for(JSONObject f:library){
     String id=str(f,"id");Pick x=map.get(id);
     if(x==null)map.put(id,x=new Pick(id,str(f,"name"),f.optInt("tab")));
     x.tab=f.optInt("tab");x.own(app,f);
    }
    for(int i=0;i<log.length();i++){
     JSONObject e=log.optJSONObject(i);String k=str(e,"titulo");
     if(!"recomendar".equals(str(e,"accion"))||!k.startsWith("-1/tt"))continue;
     String id=k.substring(3);String[] parts=str(e,"texto").split("\\|",4);
     if(parts.length!=4||!id.matches("tt[0-9]+"))continue;
     Pick x=map.get(id);
     if(x==null){x=new Pick(id,parts[3],num(parts[1]));x.series="1".equals(parts[2]);map.put(id,x);}
     x.opinion=num(parts[0]);
    }
    List<Pick> need=new ArrayList<>(map.values());
    need.sort(Comparator.comparing((Pick x)->!x.watched()).thenComparing(x->!x.watched()||!(x.rate>0||x.fav||x.opinion!=0)));
    int fresh=0;
    for(Pick x:need)if(x.genres.isEmpty()&&(new File(cache,x.id+".meta").isFile()||fresh++<24))tasks.add(()->{info(x);return null;});
    workers.invokeAll(tasks);
   }finally{workers.shutdownNow();}
   for(JSONObject f:library)map.get(str(f,"id")).own(app,f);
   try{ratings(map);}catch(Exception ignored){}
   studios(map.values());return new ArrayList<>(map.values());
  }
 }
 static List<Pick> suggestions(List<Pick> all,String[] p,int mode,int category,Pick seed){
  List<Pick> history=new ArrayList<>(),result=new ArrayList<>();
  for(Pick x:all)if(x.watched())history.add(x);
  for(Pick x:all)if(x.accept(p,mode,category,seed==null?"":seed.id)){x.rank(history,seed);result.add(x);}
  result.sort(Comparator.comparingInt((Pick x)->-x.score).thenComparing(x->x.id));
  if(mode==1){
   Map<Pick,Double> random=new HashMap<>();for(Pick x:result)random.put(x,x.score+Math.random()*28);
   result.sort(Comparator.comparingDouble(x->-random.get(x)));
  }
  return result;
 }
 final String[] p=defaults();
 JSONObject seedFilm;
 final Set<String> skipped=new HashSet<>();
 int categoryMask,mode;
 volatile int generation;
 List<Pick> all;
 Dialog dialog;
 LinearLayout content;
 Deck deck;
 TextView reference;
 boolean loading,added;
 TextView line(LinearLayout parent,String value,int size,int color){
  return app.add(parent,app.text(value,size,color,size>=16),-1,-2,0,8);
 }
 TextView button(LinearLayout parent,String label,Runnable action){
  boolean row=parent.getOrientation()==LinearLayout.HORIZONTAL;
  TextView v=app.add(parent,app.button(label,action),row?0:-1,-2,row?1:0,row&&parent.getChildCount()==0?0:6);
  v.setMinHeight(app.dp(48));v.setBackground(app.surface(ACTIVE,LINE));return v;
 }
 LinearLayout row(LinearLayout parent){return app.add(parent,app.box(true),-1,-2,0,7);}
 static int toggleCategory(int mask,int tab){
  int next=tab<0?0:mask^(1<<tab);
  return next==7?0:next;
 }
 String categoryLabel(){
  if(categoryMask==0)return CATEGORIES[0];
  List<String> labels=new ArrayList<>();
  for(int i=0;i<3;i++)if((categoryMask&(1<<i))!=0)labels.add(Catalog.tabs[i]);
  return TextUtils.join(" + ",labels);
 }
 void selectMode(){
  new AlertDialog.Builder(app).setTitle("Recomendación").setSingleChoiceItems(MODES,mode,(d,i)->{
   d.dismiss();
   if(i==2){selectSeed();return;}
   mode=i;redraw(true);
  }).show();
 }
 void selectSeed(){
  List<JSONObject> source=new ArrayList<>(app.db.values());
  if(source.isEmpty()){app.note("Añade un título a tu biblioteca para buscar otros similares.");return;}
  source.sort(Comparator.comparing(app::title,String.CASE_INSENSITIVE_ORDER));
  final Dialog picker=new Dialog(app,android.R.style.Theme_Material_Dialog_NoActionBar);
  LinearLayout box=app.box(false);box.setBackgroundColor(BLACK);app.pad(box,12,10);
  line(box,"Similar a…",20,WHITE);
  EditText query=app.add(box,new EditText(app),-1,48,0,10);
  query.setSingleLine();query.setHint("Buscar en mi biblioteca");query.setHintTextColor(MUTED);
  query.setTextColor(WHITE);query.setBackground(app.surface(CARD,LINE));app.pad(query,10,0);
  TextView empty=line(box,"Sin coincidencias",14,MUTED);empty.setVisibility(View.GONE);
  GridView grid=app.add(box,new GridView(app),-1,0,1,10);
  grid.setNumColumns(app.width()>=540?3:2);grid.setHorizontalSpacing(app.dp(9));grid.setVerticalSpacing(app.dp(9));
  grid.setStretchMode(GridView.STRETCH_COLUMN_WIDTH);
  List<JSONObject> visible=new ArrayList<>(source);
  BaseAdapter adapter=new BaseAdapter(){
   public int getCount(){return visible.size();}
   public JSONObject getItem(int i){return visible.get(i);}
   public long getItemId(int i){return i;}
   public View getView(int i,View old,ViewGroup parent){
    JSONObject film=getItem(i);
    if(old!=null&&old.getTag()==film)return old;
    LinearLayout cell=app.box(false);cell.setTag(film);
    cell.setBackground(app.surface(CARD,seedFilm!=null&&str(seedFilm,"id").equals(str(film,"id"))?MINT:LINE));
    app.pad(cell,6,6);
    int h=Math.max(138,Math.min(250,(int)(grid.getColumnWidth()/app.getResources().getDisplayMetrics().density*1.5)-18));
    app.poster(cell,film,-1,h);
    TextView title=app.add(cell,app.text(app.title(film),14,WHITE,true),-1,46,0,4);
    title.setMaxLines(2);title.setEllipsize(TextUtils.TruncateAt.END);
    TextView meta=app.add(cell,app.text(Catalog.tabs[film.optInt("tab")]+" · "+str(film,"releaseInfo"),12,MINT,false),-1,24,0,0);
    meta.setSingleLine();meta.setEllipsize(TextUtils.TruncateAt.END);
    return cell;
   }
  };
  grid.setAdapter(adapter);
  grid.setOnItemClickListener((parent,v,i,id)->{
   seedFilm=visible.get(i);mode=2;picker.dismiss();redraw(true);
  });
  query.addTextChangedListener(new TextWatcher(){
   public void beforeTextChanged(CharSequence s,int start,int count,int after){}
   public void onTextChanged(CharSequence s,int start,int before,int count){}
   public void afterTextChanged(Editable s){
    String q=plain(s.toString());visible.clear();
    for(JSONObject f:source)if(plain(app.title(f)+" "+str(f,"name")+" "+str(f,"releaseInfo")+" "+str(f,"id")).contains(q))visible.add(f);
    adapter.notifyDataSetChanged();grid.setSelection(0);empty.setVisibility(visible.isEmpty()?View.VISIBLE:View.GONE);
   }
  });
  button(box,"Cerrar",picker::dismiss);
  box.setFocusableInTouchMode(true);box.requestFocus();
  picker.setContentView(box);Window w=picker.getWindow();
  w.setBackgroundDrawable(new android.graphics.drawable.ColorDrawable(BLACK));
  w.setSoftInputMode(WindowManager.LayoutParams.SOFT_INPUT_ADJUST_RESIZE|WindowManager.LayoutParams.SOFT_INPUT_STATE_HIDDEN);
  picker.show();w.setLayout((int)(app.getResources().getDisplayMetrics().widthPixels*.94f),(int)(app.getResources().getDisplayMetrics().heightPixels*.82f));
 }
 void show(){

  for(int i=app.log.length()-1;i>=0;i--){
   JSONObject e=app.log.optJSONObject(i);
   if("-1/filters".equals(str(e,"titulo"))&&"recomendar".equals(str(e,"accion"))){
    try{JSONArray a=new JSONArray(str(e,"texto"));if(a.length()==10)for(int j=0;j<10;j++)p[j]=a.getString(j);}catch(Exception ignored){}
    break;
   }
  }
  dialog=new Dialog(app,android.R.style.Theme_Material_NoActionBar);
  if(android.os.Build.VERSION.SDK_INT>=30)dialog.getWindow().setDecorFitsSystemWindows(false);
  deck=new Deck(this);
  dialog.setContentView(deck.root);dialog.setOnDismissListener(d->{generation++;if(added&&!app.isDestroyed())app.render(true);});
  dialog.show();deck.root.requestApplyInsets();redraw(true);
 }
 boolean event(String id,String data){
  try{return app.record(new JSONObject().put("tab",-1).put("id",id),"recomendar",false,null,data);}
  catch(Exception e){app.note("No se pudo guardar la preferencia.");return false;}
 }
 void menu(){
  if(deck.moving||deck.saving)return;
  final AlertDialog d=new AlertDialog.Builder(app).create();
  LinearLayout box=app.box(false);app.pad(box,17,14);box.setBackgroundColor(CARD);
  line(box,"Recomiéndame",21,WHITE);
  line(box,"Categorías",14,MUTED);
  int before=categoryMask;
  TextView[] tabs=new TextView[4];
  Runnable paint=()->{
   for(int k=0;k<4;k++){
    boolean on=k==0?categoryMask==0:(categoryMask&(1<<(k-1)))!=0;
    tabs[k].setSelected(on);
    tabs[k].setBackground(app.surface(on?MINT:ACTIVE,on?MINT:LINE));
    tabs[k].setTextColor(on?BLACK:WHITE);
   }
  };
  for(int j=0;j<CATEGORIES.length;j+=2){
   LinearLayout choices=row(box);
   for(int k=j;k<j+2;k++){
    final int i=k-1;
    tabs[k]=button(choices,CATEGORIES[k],()->{categoryMask=toggleCategory(categoryMask,i);paint.run();});
   }
  }
  paint.run();
  d.setOnDismissListener(v->{if(categoryMask!=before&&active())redraw(true);});
  button(box,"Listo",d::dismiss);
  line(box,"Opciones",14,MUTED);
  button(box,MODES[mode]+"  ▾",()->{d.dismiss();selectMode();});
  button(box,"Filtros",()->{d.dismiss();filters();});
  button(box,"Historial de rechazados",()->{d.dismiss();history();});
  line(box,"Desliza a la izquierda para rechazar o a la derecha para añadir a tu biblioteca sin marcar como visto. El rombo amarillo salta sin votar. La flecha azul marca el título como visto y pasa al siguiente.",13,MUTED);
  button(box,"‹ Biblioteca",()->{d.dismiss();dialog.dismiss();});
  ScrollView sc=new ScrollView(app);sc.addView(box);d.setView(sc);d.show();
 }
 static Map<String,String[]> opinions(JSONArray events){
  Map<String,String[]> last=new LinkedHashMap<>();
  for(int i=events.length()-1;i>=0;i--){
   JSONObject e=events.optJSONObject(i);
   if(e==null||!"recomendar".equals(str(e,"accion")))continue;
   String k=str(e,"titulo");
   if(!k.startsWith("-1/tt")||last.containsKey(k.substring(3)))continue;
   String[] fields=str(e,"texto").split("\\|",4);
   if(fields.length==4&&k.substring(3).matches("tt[0-9]+")&&num(fields[1])>=0&&num(fields[1])<3)last.put(k.substring(3),fields);
  }
  return last;
 }
 void history(){
  ScrollView sc=new ScrollView(app);LinearLayout list=app.box(false);list.setBackgroundColor(BLACK);app.pad(list,12,12);sc.addView(list);
  AlertDialog d=new AlertDialog.Builder(app).setTitle("Historial de rechazados").setView(sc).setNegativeButton("Cerrar",null).create();
  for(Map.Entry<String,String[]> entry:opinions(app.log).entrySet()){
   String id=entry.getKey();String[] data=entry.getValue();
   if(!"-1".equals(data[0]))continue;
   LinearLayout item=row(list);app.pad(item,8,8);item.setBackground(app.surface(CARD,LINE));
   JSONObject f=new JSONObject();try{f.put("id",id);}catch(Exception ignored){}
   app.poster(item,f,58,87);
   LinearLayout info=app.add(item,app.box(false),0,-2,1,10);
   line(info,data[3],16,WHITE);line(info,Catalog.tabs[num(data[1])]+" · "+id,12,MUTED);
   button(info,"Restaurar",()->{
    if(!event(id,"0|"+data[1]+"|"+data[2]+"|"+data[3]))return;
    if(all!=null)for(Pick x:all)if(x.id.equals(id))x.opinion=0;
    skipped.remove(id);list.removeView(item);
    if(list.getChildCount()==0)line(list,"No hay títulos rechazados.",15,MUTED);
    app.note("Restaurado · "+data[3]);
   });
  }
  if(list.getChildCount()==0)line(list,"No hay títulos rechazados.",15,MUTED);
  d.setOnDismissListener(v->{if(deck.current==null&&!loading)redraw(false);});
  d.show();
 }

 void filters(){
  ScrollView scroll=new ScrollView(app);LinearLayout form=app.box(false);app.pad(form,18,8);scroll.addView(form);
  EditText[] fields=new EditText[8];
  for(int i=0;i<8;i++){
   line(form,LABELS[i],14,MINT);
   EditText f=app.add(form,new EditText(app),-1,-2,0,3);fields[i]=f;f.setTextColor(WHITE);
   f.setInputType(i==0?InputType.TYPE_CLASS_NUMBER|InputType.TYPE_NUMBER_FLAG_DECIMAL:i<6?InputType.TYPE_CLASS_NUMBER:InputType.TYPE_CLASS_TEXT);
   f.setText(p[i]);f.setSingleLine();
  }
  line(form,"Separa géneros con comas, por ejemplo Acción, Fantasía. Deja en blanco los límites que no quieras aplicar.",13,MUTED);
  CheckBox end=app.add(form,app.check("Solo series finalizadas",p[8].equals("1"),()->{}),-1,48,0,6);
  CheckBox omit=app.add(form,app.check("Excluir mi biblioteca",p[9].equals("1"),()->{}),-1,48,0,6);
  AlertDialog d=new AlertDialog.Builder(app).setTitle("Filtros").setView(scroll).setPositiveButton("Aplicar",null)
   .setNeutralButton("Limpiar",null).setNegativeButton("Cerrar",null).create();
  d.show();
  d.getButton(-3).setOnClickListener(v->{for(EditText f:fields)f.setText("");end.setChecked(false);omit.setChecked(false);});
  d.getButton(-1).setOnClickListener(v->{
   String[] values=defaults();
   for(int i=0;i<8;i++)values[i]=fields[i].getText().toString().trim();
   if(!values[0].matches("(\\d{1,2}([.,]\\d+)?)?")||decimal(values[0])>10||num(values[3])>0&&num(values[2])>num(values[3])){app.note("Revisa la nota y el intervalo de años.");return;}
   for(int i=1;i<=5;i++)if(!values[i].isEmpty()&&num(values[i])<=0){app.note("Revisa los límites.");return;}
   values[8]=end.isChecked()?"1":"0";values[9]=omit.isChecked()?"1":"0";
   if(event("filters",new JSONArray(Arrays.asList(values)).toString())){System.arraycopy(values,0,p,0,10);d.dismiss();redraw(true);}
  });
 }
 void message(String text){content.removeAllViews();line(content,text,16,WHITE);}
 boolean active(){return !app.isDestroyed()&&dialog.isShowing();}
 void redraw(boolean restart){
  if(!active())return;
  deck.reset();deck.subtitle.setText(categoryLabel()+"  ·  "+MODES[mode]);
  reference.setVisibility(mode==2&&seedFilm!=null?View.VISIBLE:View.GONE);
  if(seedFilm!=null)reference.setText("Similar a "+app.title(seedFilm)+" ▾");
  if(restart)skipped.clear();
  if(all==null)message("Preparando recomendaciones…");
  if(loading)return;
  if(all==null){
   loading=true;List<JSONObject> library=new ArrayList<>(app.db.values());JSONArray snapshot=app.log;
   app.net.execute(()->{
    try{
     List<Pick> loaded=pool(library,snapshot);
     app.runOnUiThread(()->{loading=false;all=loaded;redraw(true);});
    }catch(Exception e){app.runOnUiThread(()->{loading=false;if(active())empty("No se pudo leer el catálogo.");});}
   });return;
  }
  Map<String,String[]> latest=opinions(app.log);
  for(Pick pick:all)if(latest.containsKey(pick.id))pick.opinion=num(latest.get(pick.id)[0]);
  int gen=++generation;
  if(mode==2&&seedFilm==null){message("Añade un título a tu biblioteca para buscar otros similares.");return;}
  Pick found=null;
  for(Pick x:all){
   JSONObject local=app.db.get(x.tab+"/"+x.id);if(local!=null)x.own(app,local);
   if(mode==2&&x.id.equals(str(seedFilm,"id")))found=x;
  }
  if(mode==2&&found==null){message("No hay metadatos de esa referencia. Prueba otro título.");return;}
  if(found!=null&&found.genres.isEmpty())message("Consultando la referencia…");
  else if(num(p[5])>0)message("Comprobando el número de capítulos…");
  final Pick seed=found;final int selectedMode=mode,selectedCategory=categoryMask;
  final String[] filters=p.clone();Set<String> seen=new HashSet<>(skipped);
  final List<Pick> input=all;
  app.net.execute(()->{
   Pick chosen=null;
   synchronized(LOCK){
    if(seed!=null&&seed.genres.isEmpty()&&!info(seed)){
     app.runOnUiThread(()->{if(active()&&gen==generation)message("No se pudo consultar la referencia. Prueba otro título.");});
     return;
    }
    for(Pick x:suggestions(input,filters,selectedMode,selectedCategory,seed)){
     if(gen!=generation)return;
     if(seen.contains(x.id))continue;
     if(x.series&&!x.full&&num(filters[5])>0){
      Pick tmp=new Pick(x.id,x.name,x.tab);tmp.series=true;
      if(!info(tmp))continue;
      x.count=tmp.count;x.full=true;
      if(x.count==0||x.count>num(filters[5]))continue;
     }
     chosen=x;break;
    }
   }
   final Pick result=chosen;
   app.runOnUiThread(()->{
    if(!active()||gen!=generation)return;
    if(result==null)empty(skipped.isEmpty()?"Sin coincidencias. Revisa los filtros, la categoría o la conexión.":"Has recorrido las sugerencias.");
    else deck.show(result);
   });
  });
 }
 void empty(String reason){message(reason);button(content,"Volver a buscar",()->{all=null;redraw(true);});}
}
