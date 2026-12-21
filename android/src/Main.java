package es.frikiteca.app;
import android.app.*;
import android.content.*;
import android.content.res.*;
import android.graphics.*;
import android.graphics.drawable.*;
import android.os.*;
import android.text.*;
import android.util.AtomicFile;
import android.view.*;
import android.view.inputmethod.*;
import android.widget.*;
import java.util.*;
import java.util.concurrent.*;
import java.util.regex.*;
import java.io.*;
import java.nio.charset.StandardCharsets;
import org.json.*;
import static es.frikiteca.app.Catalog.str;

public class Main extends Activity {
 static final int BLACK=0xff000000,CARD=0xff121212,ACTIVE=0xff202020,LINE=0xff383838,
  WHITE=0xfff5f5f5,MINT=0xff5fe7c9,MUTED=0xffafafb6,RED=0xffffacb0;
 JSONObject preview;
 boolean calendar;
 int sort,filter;
 String internal="";
 final String[] sorts={"Añadidos","Nombre","Año","Progreso","Último visionado","Valoración personal","Saga"};
 final String[] filters={"Todos","Favoritos","En curso","Completados","Con novedades","Con nota","Películas","Series"};
 final Map<String,String[]> guide=new HashMap<>();
 void readGuide(){
  try(InputStream in=getAssets().open("anime.txt")){
   for(String line:Cloud.text(Cloud.read(in)).split("[\\r\\n]+")){
    String[] a=line.split("[|]",-1);if(a.length==8)guide.put(a[0],a);
   }
  }catch(Exception ignored){}
 }
 String pref(JSONObject f,String k){JSONObject p=f.optJSONObject("prefs");return p==null?"":str(p,k);}
 void set(JSONObject f,String k,String v){record(f,"perfil",false,null,k+"="+v);}
 int num(String s){try{return Integer.parseInt(s);}catch(Exception e){return 0;}}
 String g(JSONObject f,int i){
  if(f.optInt("tab")!=2)return "";
  String v=pref(f,"g"+i);String[] a=guide.get(f.optString("id"));
  if(!v.isEmpty())return v;
  if(a!=null&&i>=1&&i<a.length)return a[i];
  return i==1?str(f,"jp"):i==2?str(f,"es"):i==3?str(f,"en"):"";
 }
 String title(JSONObject f){String s=g(f,num(pref(f,"lang")));return s.isEmpty()?str(f,"name"):s;}
 String saga(JSONObject f){return g(f,4).isEmpty()?str(f,"name"):g(f,4);}
 String score(JSONObject f){return ("1".equals(pref(f,"fav"))?"★  ":"")+(num(pref(f,"rate"))>0?"  ·  "+pref(f,"rate")+"/10":"");}
 boolean done(JSONObject f){JSONArray a=f.optJSONArray("videos");return a==null||a.length()==0?f.optBoolean("seen"):seen(a)==a.length();}
 long date(JSONObject e){
  String d=str(e,"released");try{return Long.parseLong(d.substring(6,d.length()-2));}catch(Exception ignored){return 0;}
 }
 JSONObject next(JSONObject f,boolean recent){
  JSONArray a=f.optJSONArray("videos");long now=System.currentTimeMillis();
  for(int i=0;a!=null&&i<a.length();i++){
   JSONObject e=a.optJSONObject(i);long t=date(e);
   if(!e.optBoolean("seen")&&t<=now&&(!recent||t>now-14L*86400000))return e;
  }return null;
 }
 String code(JSONObject ep){return "T"+ep.optInt("season")+" · E"+ep.optInt("episode");}
 String when(JSONObject e){
  java.time.LocalDate d=java.time.Instant.ofEpochMilli(date(e)).atZone(java.time.ZoneId.systemDefault()).toLocalDate();
  long days=d.toEpochDay()-java.time.LocalDate.now().toEpochDay();
  return d.format(java.time.format.DateTimeFormatter.ofPattern("dd/MM/yyyy"))+" · "+(days==0?"hoy":days==1?"mañana":"en "+days+" días");
 }
 String stamp(JSONObject f,boolean last){
  String k=f.optInt("tab")+"/"+f.optString("id");
  for(int i=log.length()-1;i>=0;i--){
   JSONObject x=log.optJSONObject(i);String a=x.optString("accion");
   if(k.equals(x.optString("titulo"))&&(last?x.optBoolean("visto")&&(a.equals("pelicula")||a.equals("capitulos")):a.equals("añadir")||a.equals("importar")))return x.optString("utc");
  }return "";
 }
 int ratio(JSONObject f){JSONArray a=f.optJSONArray("videos");return done(f)?10000:seen(a)*10000/Math.max(1,a.length());}
 boolean matches(JSONObject f){
  if(!(str(f,"name")+" "+g(f,1)+" "+g(f,2)+" "+g(f,3)+" "+saga(f)).toLowerCase(Locale.ROOT).contains(internal.toLowerCase(Locale.ROOT)))return false;
  switch(filter){
   case 1:return pref(f,"fav").equals("1");
   case 2:return ratio(f)>0&&!done(f);
   case 3:return done(f);
   case 4:return next(f,true)!=null;
   case 5:return num(pref(f,"rate"))>0;
   case 6:return f.optJSONArray("videos").length()==0;
   case 7:return f.optJSONArray("videos").length()>0;
  }return true;
 }
 int compare(JSONObject a,JSONObject b){
  switch(sort){
   case 1:return title(a).compareToIgnoreCase(title(b));
   case 2:return str(b,"releaseInfo").compareTo(str(a,"releaseInfo"));
   case 3:return ratio(a)-ratio(b);
   case 4:return stamp(b,true).compareTo(stamp(a,true));
   case 5:return num(pref(b,"rate"))-num(pref(a,"rate"));
   case 6:int c=saga(a).compareToIgnoreCase(saga(b));return c!=0?c:Integer.compare(num(g(a,5)),num(g(b,5)));
   default:return stamp(b,false).compareTo(stamp(a,false));
  }
 }
 void choose(String caption,String[] values,int current,java.util.function.IntConsumer fn){
  new AlertDialog.Builder(this).setTitle(caption).setSingleChoiceItems(values,current,(d,i)->{d.dismiss();fn.accept(i);render(false);}).show();
 }
 void filterPanel(){
  LinearLayout fields=box(false);pad(fields,18,8);
  EditText q=add(fields,new EditText(this),-1,-2,0,0);q.setHint("Buscar en mi biblioteca");q.setText(internal);q.setSingleLine();
  Spinner sp=add(fields,new Spinner(this),-1,54,0,6);sp.setAdapter(new ArrayAdapter<String>(this,android.R.layout.simple_spinner_dropdown_item,filters));sp.setSelection(filter);
  new AlertDialog.Builder(this).setTitle("Filtrar biblioteca").setView(fields).setPositiveButton("Aplicar",(d,i)->{
   filter=sp.getSelectedItemPosition();internal=q.getText().toString().trim();render(false);
  }).setNeutralButton("Limpiar",(d,i)->{filter=0;internal="";render(false);}).setNegativeButton("Cerrar",null).show();
 }
 String jump="";
 void resumeTitle(JSONObject f){
  JSONObject ep=next(f,false);if(ep==null)return;
  preview=null;queryId++;hits=null;selected=f.optInt("tab")+"/"+f.optString("id");expanded.add(ep.optInt("season"));jump=code(ep);render(false);
 }
 void tools(){
  LinearLayout r=add(body,box(true),-1,46,0,0);
  add(r,button(filter==0&&internal.isEmpty()?"Filtrar":"Filtrar •",this::filterPanel),0,-1,1,0);
  add(r,button("Ordenar",()->choose("Ordenar por",sorts,sort,i->sort=i)),0,-1,1,5);
  add(r,button("Calendario",()->{calendar=true;render(false);}),0,-1,1.22f,5);
  String desc=sorts[sort]+(filter==0?"":" · "+filters[filter])+(internal.isEmpty()?"":" · "+internal);
  add(body,text(desc,12,MUTED,false),-1,-2,0,8);
 }
 void dates(){
  status.setText("Calendario de estrenos · Todas las categorías");
  add(body,button("‹ Biblioteca",()->home(tab)),-2,44,0,0);
  List<JSONObject[]> dates=new ArrayList<>();
  for(JSONObject f:db.values()){
   JSONArray a=f.optJSONArray("videos");
   for(int i=0;i<a.length();i++)if(date(a.optJSONObject(i))>System.currentTimeMillis())dates.add(new JSONObject[]{f,a.optJSONObject(i)});
  }
  dates.sort(Comparator.comparingLong(x->date(x[1])));
  if(dates.isEmpty())add(body,text("Sin próximos estrenos con fecha confirmada.",15,MUTED,false),-1,-2,0,20);
  for(JSONObject[] pair:dates){
   JSONObject f=pair[0],e=pair[1];TextView b=add(body,button(when(e)+(e.optInt("episode")==1?" · Nueva temporada":"")+"\n"+title(f)+" · "+code(e),()->{
    tab=f.optInt("tab");open(tab+"/"+f.optString("id"));
   }),-1,-2,0,8);pad(b,12,12);b.setGravity(Gravity.CENTER_VERTICAL);
  }
 }
 void backFromPreview(){preview=null;expanded.clear();queryId++;render(false);}
 void accept(){
  JSONObject f=preview;if(f==null)return;String k=tab+"/"+f.optString("id");
  if(db.containsKey(k)||record(f,"añadir",false,null,null))open(k);
 }
 String label(JSONObject f,JSONObject e,int position){
  String title=str(e,"name");if(title.isEmpty())title="Capítulo "+e.optInt("episode");
  boolean filler=false;for(String r:g(f,6).split(",")){
   String[] p=r.split("-",-1);if(position>=num(p[0])&&position<=num(p[p.length-1]))filler=true;
  }
  return "  "+String.format(Locale.ROOT,"%02d",e.optInt("episode"))+"   "+(filler?"[Relleno] ":"")+(date(e)>System.currentTimeMillis()?when(e)+" · ":"")+title;
 }
 void editSaga(JSONObject f){
  LinearLayout form=box(false);pad(form,18,10);ScrollView sc=new ScrollView(this);sc.addView(form);
  String[] labels={"Japonés","Español","Inglés","Saga","Orden en saga","Relleno · 3,6-8","Guía de visionado"};EditText[] fields=new EditText[7];
  for(int i=0;i<7;i++){
   add(form,text(labels[i],13,MINT,false),-1,-2,0,8);
   fields[i]=add(form,new EditText(this),-1,-2,0,0);fields[i].setText(g(f,i+1));
  }
  new AlertDialog.Builder(this).setTitle("Guía de anime").setView(sc).setNegativeButton("Cerrar",null).setPositiveButton("Guardar",(d,w)->{
   for(int i=0;i<7;i++){String v=fields[i].getText().toString().trim();if(!v.equals(g(f,i+1)))set(f,"g"+(i+1),v);}render(true);
  }).show();
 }
 String kind(JSONObject f,JSONObject x){
  String name=str(x,"name").toLowerCase(Locale.ROOT);
  if(name.matches(".*(movie|film|phantom rouge|the last mission|sword of the wizard).*"))return "Películas";
  if(name.matches(".*(\\bova|\\boad|road to hero|eris the goblin).*")||("tt4508902".equals(str(f,"id"))&&x.optInt("episode")<=14&&x.optInt("episode")!=8))return "OVAs";
  return "Especiales";
 }
 void more(JSONObject f)throws Exception{
  if(preview==null){
   LinearLayout r=add(body,box(true),-1,48,0,12);
   boolean fav=pref(f,"fav").equals("1");
   add(r,button(fav?"★ Favorito":"☆ Favorito",()->{set(f,"fav",fav?"0":"1");render(true);}),0,-1,1.15f,0);
   String[] ratings={"Sin nota","1/10","2/10","3/10","4/10","5/10","6/10","7/10","8/10","9/10","10/10"};
   int rate=Math.min(10,Math.max(0,num(pref(f,"rate"))));
   add(r,button(ratings[rate]+" ▾",()->choose("Valoración personal",ratings,rate,i->set(f,"rate",""+i))),0,-1,1,4);
   String[] arts={"","imdb","scene"};
   add(r,button("Portada ▾",()->choose("Portada",new String[]{"Original","IMDb","Fondo de escena"},Arrays.asList(arts).indexOf(pref(f,"art")),i->set(f,"art",arts[i]))),0,-1,1.1f,4);
   if(next(f,false)!=null)add(body,button("▶  Continuar · "+code(next(f,false)),()->resumeTitle(f)),-1,44,0,8);
  }
  JSONArray eps=f.getJSONArray("videos");
  JSONObject soon=null,first=null;
  for(int i=0;i<eps.length();i++){
   JSONObject e=eps.getJSONObject(i);if(date(e)<=System.currentTimeMillis())continue;
   if(soon==null||date(e)<date(soon))soon=e;
   if(e.optInt("episode")==1&&(first==null||date(e)<date(first)))first=e;
  }
  if(soon!=null&&soon!=first)add(body,text(code(soon)+" · "+when(soon),14,MINT,false),-1,-2,0,10);
  if(first!=null)add(body,text("Estreno T"+first.optInt("season")+" · "+when(first),14,MINT,false),-1,-2,0,10);
  if(tab!=2)return;
  if(preview==null){
   LinearLayout row=add(body,box(true),-1,46,0,7);
   add(row,button("Idioma del título",()->choose("Idioma",new String[]{"Original","Japonés","Español","Inglés"},num(pref(f,"lang")),i->set(f,"lang",""+i))),0,-1,1,0);
   add(row,button("Editar saga",()->editSaga(f)),0,-1,1,6);
  }
  if(!g(f,7).isEmpty())add(body,text("Orden sugerido · "+g(f,7),14,MUTED,false),-1,-2,0,10);
  List<JSONObject> related=new ArrayList<>();
  for(JSONObject x:db.values())if(x!=f&&x.optInt("tab")==2&&saga(x).equals(saga(f)))related.add(x);
  related.sort(Comparator.comparingInt(x->num(g(x,5))));
  for(JSONObject x:related)add(body,button(g(x,5)+" · "+title(x),()->open("2/"+str(x,"id"))),-1,46,0,5);
  JSONArray extras=f.optJSONArray("extras");if(extras==null)return;
  int key=-1;
  for(String group:new String[]{"OVAs","Especiales","Películas"}){
   int id=key--;List<JSONObject> items=new ArrayList<>();
   for(int i=0;i<extras.length();i++)if(kind(f,extras.getJSONObject(i)).equals(group))items.add(extras.getJSONObject(i));
   if(items.isEmpty())continue;
   boolean show=expanded.contains(id);
   add(body,button((show?"▼ ":"▶ ")+group+" · "+items.size(),()->{if(!expanded.remove(id))expanded.add(id);render(true);}),-1,46,0,8);
   if(show)for(JSONObject x:items){
    String k="extra"+x.optInt("episode");boolean marked="1".equals(pref(f,k));
    if(preview==null)add(body,check(str(x,"name"),marked,()->{set(f,k,marked?"0":"1");render(true);}),-1,-2,0,2).setMinHeight(dp(46));
    else add(body,text(str(x,"name"),14,MUTED,false),-1,-2,0,5);
   }
  }
 }
 final Handler handler=new Handler(Looper.getMainLooper());
 final ExecutorService syncPool=Executors.newSingleThreadExecutor(),images=Executors.newFixedThreadPool(3),net=Executors.newFixedThreadPool(2);
 final Set<Integer> expanded=new HashSet<>();
 final android.util.LruCache<String,Bitmap> bitmaps=new android.util.LruCache<>(30);
 AtomicFile file;JSONArray log=new JSONArray();
 LinkedHashMap<String,JSONObject> db=new LinkedHashMap<>();
 List<JSONObject> hits;
 String selected="",token="",lastError="";
 int tab,revision,queryId,authId;volatile int viewId;
 boolean syncing,blocked;volatile boolean foreground;
 ScrollView scroll;LinearLayout body,nav;
 EditText query;TextView status,cloud,suggest;
 int dp(int n){return Math.round(getResources().getDisplayMetrics().density*n);}
 int width(){return getResources().getConfiguration().screenWidthDp;}
 LinearLayout box(boolean horizontal){
  LinearLayout b=new LinearLayout(this);b.setOrientation(horizontal?0:1);if(horizontal)b.setGravity(Gravity.CENTER_VERTICAL);return b;
 }
 <T extends View>T add(LinearLayout parent,T child,int w,int h,float weight,int gap){
  LinearLayout.LayoutParams p=new LinearLayout.LayoutParams(w<0?w:dp(w),h<0?h:dp(h),weight);
  if(parent.getOrientation()==0)p.leftMargin=dp(gap);else p.topMargin=dp(gap);
  parent.addView(child,p);return child;
 }
 void pad(View v,int x,int y){v.setPadding(dp(x),dp(y),dp(x),dp(y));}
 TextView text(String s,int size,int color,boolean bold){
  TextView v=new TextView(this);v.setText(s);v.setTextSize(size);v.setTextColor(color);v.setGravity(Gravity.CENTER_VERTICAL);
  if(bold)v.setTypeface(Typeface.DEFAULT_BOLD);return v;
 }
 Drawable surface(int color,int edge){
  GradientDrawable d=new GradientDrawable();d.setColor(color);d.setCornerRadius(dp(8));
  if(edge!=0)d.setStroke(dp(1),edge);
  return new RippleDrawable(ColorStateList.valueOf(0x335fe7c9),d,null);
 }
 TextView button(String s,Runnable run){
  TextView b=text(s,14,MINT,true);b.setGravity(Gravity.CENTER);b.setBackground(surface(CARD,0));pad(b,6,6);
  b.setOnClickListener(v->run.run());return b;
 }
 void note(String s){Toast.makeText(this,s,Toast.LENGTH_LONG).show();}
 void hideKeyboard(){((InputMethodManager)getSystemService(INPUT_METHOD_SERVICE)).hideSoftInputFromWindow(query.getWindowToken(),0);query.clearFocus();}
 @Override public void onCreate(Bundle state){
  super.onCreate(state);readGuide();file=new AtomicFile(new File(getFilesDir(),"historial-v3.json"));
  try{
   if(file.getBaseFile().exists()||new File(file.getBaseFile()+".bak").exists()){
    log=new JSONArray(Cloud.text(file.readFully()));db=Journal.replay(log);
   }
  }catch(Exception e){blocked=true;}
  try{token=Cloud.secret(this,null);}catch(Exception e){lastError="Vuelve a conectar GitHub.";}
  LinearLayout root=box(false);root.setBackgroundColor(BLACK);root.setFocusableInTouchMode(true);root.setPadding(dp(14),dp(6),dp(14),0);
  root.setOnApplyWindowInsetsListener((v,i)->{
   v.setPadding(dp(14)+i.getSystemWindowInsetLeft(),i.getSystemWindowInsetTop()+dp(6),dp(14)+i.getSystemWindowInsetRight(),i.getSystemWindowInsetBottom());return i.consumeSystemWindowInsets();
  });
  setContentView(root);
  LinearLayout header=add(root,box(true),-1,52,0,0);
  TextView brand=add(header,text("Frikiteca  ▾",20,WHITE,true),0,48,1,0);brand.setContentDescription("Frikiteca, versión y actualizaciones");brand.setOnClickListener(v->versionPanel());
  cloud=add(header,button("GitHub",this::settings),-2,44,0,4);cloud.setTextSize(12);pad(cloud,10,5);
  nav=add(root,box(true),-1,48,0,7);
  LinearLayout search=add(root,box(true),-1,48,0,12);
  query=add(search,new EditText(this),0,-1,1,0);query.setTextSize(15);query.setHint("Título o enlace de IMDb");query.setHintTextColor(MUTED);
  query.setSingleLine(true);query.setImeOptions(EditorInfo.IME_ACTION_SEARCH);query.setTextColor(WHITE);
  query.setBackground(surface(CARD,LINE));pad(query,11,0);query.setOnEditorActionListener((v,a,e)->{search();return true;});
  TextView go=add(search,button("Buscar",this::search),78,-1,0,7);go.setTextColor(BLACK);go.setBackground(surface(MINT,0));
  suggest=add(root,button("✦  Recomiéndame",()->{hideKeyboard();new Recommendations(this).show();}),-1,48,0,8);
  suggest.setBackground(surface(CARD,MINT));
  status=add(root,text("",13,MUTED,false),-1,-2,0,0);pad(status,1,10);
  scroll=add(root,new ScrollView(this),-1,0,1,0);scroll.setVerticalScrollBarEnabled(false);
  body=box(false);body.setPadding(0,0,0,dp(35));scroll.addView(body);root.requestFocus();
  render(false);updateCloud();
 }
 @Override public void onConfigurationChanged(Configuration c){super.onConfigurationChanged(c);render(true);}
 @Override protected void onResume(){super.onResume();foreground=true;schedule(300);
  if(returnFromSettings){returnFromSettings=false;if(getPackageManager().canRequestPackageInstalls())installUpdate();else note("Instalación pospuesta.");}
  else versions(false);
  handler.postDelayed(this::refreshLibrary,3500);}
 @Override protected void onPause(){foreground=false;handler.removeCallbacks(tick);super.onPause();}
 @Override protected void onDestroy(){handler.removeCallbacksAndMessages(null);images.shutdownNow();net.shutdownNow();syncPool.shutdownNow();super.onDestroy();}
 @Override public void onBackPressed(){if(preview!=null)backFromPreview();else if(!selected.isEmpty()||hits!=null||calendar)home(tab);else super.onBackPressed();}
 void home(int t){if(t!=tab){filter=0;internal="";}preview=null;calendar=false;queryId++;tab=t;hits=null;selected="";expanded.clear();hideKeyboard();render(false);}
 void open(String key){preview=null;calendar=false;queryId++;hits=null;selected=key;expanded.clear();query.setText("");render(false);}
 void render(boolean keep){
  suggest.setVisibility(!blocked&&preview==null&&!calendar&&hits==null&&selected.isEmpty()?View.VISIBLE:View.GONE);
  int y=keep?scroll.getScrollY():0;int generation=++viewId;
  nav.removeAllViews();body.removeAllViews();
  for(int i=0;i<3;i++){
   final int t=i;boolean on=tab==i;
   TextView b=add(nav,button(new String[]{"🎬 Películas","📺 Series","🎌 Anime"}[i],()->home(t)),0,-1,i==0?1.18f:1f,i==0?0:5);
   b.setTextSize(width()<375?12:14);pad(b,1,0);b.setTextColor(on?MINT:WHITE);b.setBackground(surface(on?ACTIVE:CARD,on?MINT:0));
  }
  try{
   if(blocked){status.setText("No se pudo leer el historial. Sincronización detenida para proteger tus datos.");return;}
   if(preview!=null)detail(preview);else if(calendar)dates();else if(db.containsKey(selected))detail(db.get(selected));else if(hits!=null)results();else library();
  }catch(Exception ex){status.setText("No se pudo mostrar esta ficha.");}
  scroll.post(()->{if(generation==viewId)scroll.scrollTo(0,y);});
 }
 void library()throws Exception{
  selected="";List<JSONObject> list=new ArrayList<>();
  for(JSONObject f:db.values())if(f.getInt("tab")==tab&&matches(f))list.add(f);
  Collections.reverse(list);list.sort(this::compare);tools();status.setText(Catalog.tabs[tab]+"   ·   "+list.size()+" en tu biblioteca");
  if(list.isEmpty()&&(filter!=0||!internal.isEmpty())){status.setText("Sin resultados · Cambia los filtros");return;}
  if(list.isEmpty()){
   LinearLayout empty=add(body,box(false),-1,-2,0,35);pad(empty,18,24);empty.setBackground(surface(CARD,0));
   add(empty,text(new String[]{"🎬","📺","🎌"}[tab],32,MINT,false),-1,-2,0,0);
   add(empty,text("Tu biblioteca de "+Catalog.tabs[tab].toLowerCase(Locale.ROOT)+" está vacía",21,WHITE,true),-1,-2,0,16);
   add(empty,text("Busca un título o pega su enlace de IMDb para empezar.",15,MUTED,false),-1,-2,0,10);
   if(token.isEmpty())add(empty,button("Conectar con GitHub",this::settings),-1,48,0,16).setBackground(surface(ACTIVE,MINT));
   return;
  }
  int cols=Math.max(2,width()/166),posterHeight=Math.max(155,((width()-28-(cols-1)*10)/cols)*3/2);
  LinearLayout row=null;
  int col=0;String lastSaga=null;
  for(int i=0;i<list.size();i++){
   JSONObject f=list.get(i);String k=Journal.key(f);
   if(tab==2&&sort==6&&!saga(f).equals(lastSaga)){
    if(col!=0)for(int j=col;j<cols;j++)add(row,new View(this),0,1,1,10);
    lastSaga=saga(f);col=0;add(body,text(lastSaga,17,MINT,true),-1,-2,0,15);
   }
   if(col==0){row=add(body,box(true),-1,-2,0,10);row.setGravity(Gravity.TOP);}
   LinearLayout card=add(row,box(false),0,-2,1,col==0?0:10);card.setBackground(surface(CARD,0));
   card.setOnClickListener(v->open(k));poster(card,f,-1,posterHeight);
   if(done(f))card.getChildAt(0).setAlpha(.38f);
   if(next(f,true)!=null){TextView badge=add(card,text("  NUEVO",12,BLACK,true),-1,24,0,-24);badge.setBackgroundColor(MINT);}
   LinearLayout info=add(card,box(false),-1,-2,0,0);pad(info,10,10);
   TextView title=add(info,text(title(f),16,WHITE,true),-1,-2,0,0);title.setMaxLines(2);title.setEllipsize(TextUtils.TruncateAt.END);
   add(info,text(progress(f)+score(f),13,MINT,true),-1,-2,0,5);
   if(f.getJSONArray("videos").length()>0)add(info,text(state(f),12,MUTED,false),-1,-2,0,4);
   col=(col+1)%cols;
  }
  if(col!=0)for(int i=col;i<cols;i++)add(row,new View(this),0,1,1,10);
 }
 String state(JSONObject f){String s=str(f,"manual");if(s.isEmpty())s=str(f,"state");return s.isEmpty()?"Sin confirmar":s;}
 int seen(JSONArray eps){int n=0;for(int i=0;i<eps.length();i++)if(eps.optJSONObject(i).optBoolean("seen"))n++;return n;}
 String progress(JSONObject f)throws Exception{
  JSONArray eps=f.getJSONArray("videos");if(eps.length()==0)return f.optBoolean("seen")?"Vista":"Pendiente";
  return seen(eps)+" / "+eps.length()+" vistos";
 }
 void poster(LinearLayout parent,JSONObject f,int w,int h){
  ImageView image=add(parent,new ImageView(this),w,h,0,0);image.setScaleType(ImageView.ScaleType.CENTER_CROP);image.setBackgroundColor(ACTIVE);
  String id=f.optString("id");if(!id.matches("tt[0-9]+"))return;int generation=viewId;
  String art=pref(f,"art");String cache=id+("scene".equals(art)||"imdb".equals(art)?art:"");Bitmap cached=bitmaps.get(cache);if(cached!=null){image.setImageBitmap(cached);return;}
  images.execute(()->{
   if(generation!=viewId)return;
   try{
    File path=new File(getCacheDir(),cache+".img");Bitmap b=path.exists()?BitmapFactory.decodeFile(path.toString()):null;
    if(b==null){
     byte[] bytes=Catalog.art(id,art);
     b=BitmapFactory.decodeByteArray(bytes,0,bytes.length);if(b==null)return;
     try(FileOutputStream out=new FileOutputStream(path)){out.write(bytes);}
    }
    Bitmap result=b;bitmaps.put(cache,b);runOnUiThread(()->{if(generation==viewId)image.setImageBitmap(result);});
   }catch(Exception ignored){}
  });
 }
 final Set<String> adding=new HashSet<>();
 void addResult(String id,TextView save){
  int t=tab;String key=t+"/"+id;
  if(db.containsKey(key)){render(true);return;}
  if(!adding.add(key))return;
  save.setEnabled(false);save.setText("Añadiendo…");
  net.execute(()->{
   try{
    JSONObject f=Catalog.film(id,t);
    runOnUiThread(()->{
     adding.remove(key);
     if(isDestroyed())return;
     boolean ok=db.containsKey(key)||record(f,"añadir",false,null,null);
     if(save.isAttachedToWindow()){
      save.setText(ok?"✓ En biblioteca":"Añadir a biblioteca");save.setEnabled(!ok);
     }else render(true);
    });
   }catch(Exception e){
    runOnUiThread(()->{
     adding.remove(key);if(isDestroyed())return;
     note(e instanceof IllegalArgumentException?e.getMessage():"No se pudo verificar el título. Revisa la conexión.");
     if(hits!=null&&tab==t)render(true);
    });
   }
  });
 }
 void results(){
  status.setText(hits.size()+" resultados en "+Catalog.tabs[tab]);
  add(body,button("‹  Biblioteca",()->home(tab)),-2,44,0,0);
  if(hits.isEmpty())add(body,text("Sin coincidencias verificadas. Prueba con el título original.",16,MUTED,false),-1,-2,0,20);
  for(JSONObject h:hits){
   LinearLayout card=add(body,box(false),-1,-2,0,8);card.setBackground(surface(CARD,0));pad(card,7,7);
   LinearLayout row=add(card,box(true),-1,-2,0,0);
   poster(row,h,60,90);LinearLayout info=add(row,box(false),0,-2,1,10);
   add(info,text(str(h,"name"),16,WHITE,true),-1,-2,0,0);
   add(info,text(("movie".equals(h.optString("type"))?"Película":"Serie")+"  "+str(h,"releaseInfo"),13,MUTED,false),-1,-2,0,5);
   String id=h.optString("id");Runnable choose=()->load(id,false);
   row.setOnClickListener(v->choose.run());
   LinearLayout actions=add(card,box(true),-1,-2,0,7);
   TextView view=add(actions,button("Ver ficha",choose),0,-2,1,0);
   view.setMinHeight(dp(48));view.setBackground(surface(CARD,LINE));
   String key=tab+"/"+id;boolean saved=db.containsKey(key),pendingAdd=adding.contains(key);
   TextView save=add(actions,button(saved?"✓ En biblioteca":pendingAdd?"Añadiendo…":"Añadir a biblioteca",()->{}),0,-2,1.9f,6);
   save.setMinHeight(dp(48));save.setBackground(surface(ACTIVE,0));
   save.setEnabled(!saved&&!pendingAdd);save.setOnClickListener(v->addResult(id,save));
  }
 }
 void search(){
  String q=query.getText().toString().trim();if(blocked||q.isEmpty())return;hideKeyboard();
  Matcher m=Pattern.compile("(?i)^(?:(?:https?://)?(?:[a-z0-9_-]+[.])*imdb[.]com/(?:[a-z-]+/)?title/)?(tt[0-9]{5,12})(?:[/?#].*)?$").matcher(q);
  if(m.matches()){hits=null;load(m.group(1).toLowerCase(Locale.ROOT),false);return;}
  if(q.contains("://")){note("Usa un enlace de IMDb.");return;}
  int t=tab,request=++queryId;status.setText("Buscando en "+Catalog.tabs[t]+"…");
  net.execute(()->{try{
   List<JSONObject> found=Catalog.search(q,t);
   runOnUiThread(()->{if(queryId==request&&!isDestroyed()){preview=null;calendar=false;selected="";hits=found;render(false);}});
  }catch(Exception e){fail(request,e);}});
 }
 void fail(int id,Exception e){runOnUiThread(()->{if(id==queryId)status.setText(e instanceof IllegalArgumentException?e.getMessage():"No se pudo verificar el título. Revisa la conexión.");});}
 void load(String id,boolean refresh){
  int t=tab,request=++queryId;String key=t+"/"+id;
  if(!refresh&&db.containsKey(key)){open(key);return;}
  status.setText("Comprobando título y categoría…");
  net.execute(()->{try{
   JSONObject f=Catalog.film(id,t);
   runOnUiThread(()->{
    if(queryId!=request||isDestroyed())return;
    if(refresh){
     if(!db.containsKey(key))return;
     Set<String> numbers=new HashSet<>();
     try{
      JSONArray before=db.get(key).getJSONArray("videos"),after=f.getJSONArray("videos");
      for(int i=0;i<after.length();i++)numbers.add(Journal.number(after.getJSONObject(i)));
      for(int i=0;i<before.length();i++)if(!numbers.contains(Journal.number(before.getJSONObject(i))))throw new IOException();
     }catch(Exception e){note("Ficha incompleta. Se conserva la anterior.");return;}
     if(record(f,"actualizar",false,null,null))render(true);
    }else if(db.containsKey(key))open(key);
    else{selected="";expanded.clear();preview=f;calendar=false;render(false);}
   });
  }catch(Exception e){fail(request,e);}});
 }
 CheckBox check(String label,boolean checked,Runnable action){
  CheckBox b=new CheckBox(this);b.setText(label);b.setTextSize(14);b.setChecked(checked);b.setTextColor(checked?MINT:WHITE);
  b.setButtonTintList(ColorStateList.valueOf(checked?MINT:MUTED));b.setOnClickListener(v->action.run());return b;
 }
 void detail(JSONObject f)throws Exception{
  status.setText(preview!=null?"Vista previa · "+Catalog.tabs[tab]:Catalog.tabs[tab]+"   /   "+title(f));
  LinearLayout bar=add(body,box(true),-1,44,0,0);
  if(preview!=null){
   add(bar,button(hits==null?"‹ Biblioteca":"‹ Resultados",this::backFromPreview),0,-1,1,0);
   TextView save=add(bar,button("Añadir a biblioteca",this::accept),0,-1,1.65f,6);
   save.setBackground(surface(MINT,0));save.setTextColor(BLACK);
  }else{
  add(bar,button("‹ Biblioteca",()->home(tab)),0,-1,1.2f,0);
  add(bar,button("Actualizar",()->load(f.optString("id"),true)),0,-1,1,6);
  add(bar,button("Quitar",()->new AlertDialog.Builder(this).setTitle("¿Quitar "+str(f,"name")+"?")
   .setMessage("Se retirará de la biblioteca de todos tus dispositivos al sincronizar.")
   .setNegativeButton("Cancelar",null).setPositiveButton("Quitar",(d,w)->{if(record(f,"quitar",false,null,null))home(tab);}).show()),0,-1,.8f,6).setTextColor(RED);}
  LinearLayout head=add(body,box(true),-1,-2,0,16);poster(head,f,100,150);
  LinearLayout info=add(head,box(false),0,-2,1,14);
  add(info,text(title(f),20,WHITE,true),-1,-2,0,0);
  add(info,text(str(f,"releaseInfo"),13,MUTED,false),-1,-2,0,4);
  JSONArray eps=f.getJSONArray("videos");TreeMap<Integer,JSONArray> groups=new TreeMap<>();
  for(int i=0;i<eps.length();i++){JSONObject e=eps.getJSONObject(i);groups.computeIfAbsent(e.getInt("season"),k->new JSONArray()).put(e);}
  if(groups.isEmpty()){
   more(f);if(preview!=null)return;
   boolean seen=f.optBoolean("seen");
   add(info,check("Película vista",seen,()->{record(f,"pelicula",!seen,null,null);render(true);}),-1,48,0,8);return;
  }
  add(info,text(groups.size()+(groups.size()==1?" temporada":" temporadas")+" · "+eps.length()+" capítulos",13,WHITE,false),-1,-2,0,5);
  if(preview==null)add(info,text(progress(f),16,MINT,true),-1,-2,0,6);
  if(preview!=null)add(info,text(state(f),14,MINT,false),-1,-2,0,6);else add(info,button(state(f)+"  ▾",()->chooseState(f)),-1,-2,0,7).setMinHeight(dp(44));
  more(f);int pos=0;
  for(Map.Entry<Integer,JSONArray> entry:groups.entrySet()){
   int season=entry.getKey();JSONArray items=entry.getValue();int count=seen(items);boolean shown=expanded.contains(season);
   LinearLayout row=add(body,box(true),-1,-2,0,12);row.setBackground(surface(CARD,0));
   TextView b=add(row,button((shown?"▼":"▶")+"  Temporada "+season+"   "+count+"/"+items.length(),()->{
    if(!expanded.remove(season))expanded.add(season);render(true);
   }),0,-2,1,0);b.setMinHeight(dp(54));b.setGravity(Gravity.CENTER_VERTICAL);b.setTextColor(shown?MINT:WHITE);pad(b,10,8);
   boolean all=count==items.length();
   if(preview==null){CheckBox seasonCheck=add(row,check("Vista",all,()->mark(f,items,!all)),87,54,0,0);seasonCheck.setContentDescription("Temporada "+season+" vista");}pos+=items.length();
   if(shown)for(int j=0;j<items.length();j++){
    JSONObject e=items.getJSONObject(j);boolean done=e.optBoolean("seen");
    String title=label(f,e,pos-items.length()+j+1);
    if(preview!=null){add(body,text(title,14,WHITE,false),-1,-2,0,3).setMinHeight(dp(44));continue;}
    CheckBox episode=add(body,check(title,done,()->mark(f,new JSONArray().put(e),!done)),-1,-2,0,2);
    episode.setMinHeight(dp(48));
    if(jump.equals(code(e))){jump="";episode.setBackground(surface(ACTIVE,MINT));final int gen=viewId;scroll.post(()->{if(gen==viewId)scroll.post(()->{if(gen==viewId)scroll.scrollTo(0,Math.max(0,episode.getTop()-dp(55)));});});}if(done)episode.setPaintFlags(episode.getPaintFlags()|Paint.STRIKE_THRU_TEXT_FLAG);
   }
  }
 }
 void chooseState(JSONObject f){
  String[] options={"Automático","En emisión","A la espera de nueva temporada","Renovación pendiente","Finalizada","Cancelada","En pausa"};
  new AlertDialog.Builder(this).setTitle("Estado de la serie").setItems(options,(dialog,i)->{
   record(f,"estado",false,null,i==0?null:options[i]);render(true);
  }).show();
 }
 void mark(JSONObject f,JSONArray eps,boolean value){
  try{JSONArray nums=new JSONArray();for(int i=0;i<eps.length();i++)nums.put(Journal.number(eps.getJSONObject(i)));
   record(f,"capitulos",value,nums,null);
  }catch(Exception e){note("No se pudo marcar.");}render(true);
 }
 void store(JSONArray events)throws Exception{
  LinkedHashMap<String,JSONObject> next=Journal.replay(events);
  FileOutputStream out=file.startWrite();
  try{out.write(events.toString().getBytes(StandardCharsets.UTF_8));file.finishWrite(out);}
  catch(Exception e){file.failWrite(out);throw e;}
  log=events;db=next;revision++;
 }
 boolean likeRecommendation(JSONObject film,String id,String opinion){
  if(blocked)return false;
  try{
   JSONArray batch=new JSONArray();
   if(!db.containsKey(Journal.key(film)))
    batch.put(Journal.event(film,"añadir",false,null,null,log));
   JSONObject target=new JSONObject().put("tab",-1).put("id",id);
   batch.put(Journal.event(target,"recomendar",false,null,opinion,batch.length()==0?log:batch));
   store(Journal.merge(log,batch));
   pending=true;updateCloud();schedule(1600);return true;
  }catch(Exception e){note("No se pudo guardar la recomendación.");return false;}
 }
 boolean markSeen(JSONObject film){
  if(blocked)return false;
  try{
   JSONObject f=db.get(Journal.key(film));
   JSONArray batch=new JSONArray();
   if(f==null){
    f=film;
    batch.put(Journal.event(f,"añadir",false,null,null,log));
   }else if(done(f))return true;
   JSONArray videos=f.getJSONArray("videos"),numbers=new JSONArray();
   for(int i=0;i<videos.length();i++){
    JSONObject e=videos.getJSONObject(i);
    if(!e.optBoolean("seen"))numbers.put(Journal.number(e));
   }
   boolean movie=videos.length()==0;
   // Keep the add and watch events in order and persist both in one atomic write.
   batch.put(Journal.event(f,movie?"pelicula":"capitulos",true,movie?null:numbers,null,batch.length()==0?log:batch));
   store(Journal.merge(log,batch));
   pending=true;updateCloud();schedule(1600);return true;
  }catch(Exception e){note("No se pudo guardar el visionado.");return false;}
 }
 boolean record(JSONObject f,String action,boolean seen,JSONArray nums,String text){
  if(blocked)return false;
  try{
   JSONObject x=Journal.event(f,action,seen,nums,text,log);
   store(Journal.merge(log,new JSONArray().put(x)));
   pending=true;updateCloud();schedule(1600);return true;
  }catch(Exception e){note("No se pudo guardar en el móvil.");return false;}
 }
 boolean pending=true;
 final Runnable tick=this::sync;
 long lastUpdateCheck;
 boolean refreshing,askingInstall,checking,returnFromSettings;
 TextView versionStatus;
 String versionMessage="Sin comprobar";
 String installed(){
  try{return getPackageManager().getPackageInfo(getPackageName(),0).versionName;}
  catch(Exception ignored){return "—";}
 }
 void showVersion(String message){
  versionMessage=message;
  if(versionStatus!=null)versionStatus.setText(message);
 }
 void versions(boolean manual){
  if(checking||askingInstall||returnFromSettings)return;

  if(!manual&&System.currentTimeMillis()-lastUpdateCheck<6*3600000L)return;
  final int session=authId;
  checking=true;
  showVersion("Buscando actualizaciones…");
  net.execute(()->{
   String result;boolean available=false,ok=false;
   try{
    available=Update.check(this);
    result=available?"Actualización disponible":"Estás al día · "+new java.text.SimpleDateFormat("dd/MM HH:mm",Locale.getDefault()).format(new Date());
    ok=true;
   }catch(Cloud.HttpError e){
    result="GitHub "+e.status+" · "+((e.status==401||e.status==403||e.status==404)?"No se pudo consultar la versión pública.":"Vuelve a intentarlo más tarde.");
   }catch(SecurityException e){result="El APK no cumple los requisitos de firma. Instalación bloqueada.";}
   catch(Exception e){result="No se pudo comprobar la versión. Revisa la conexión y vuelve a intentarlo.";}
   final String message=result;final boolean ready=available,success=ok;
   runOnUiThread(()->{
    checking=false;if(isDestroyed())return;
    if(session!=authId){versions(false);return;}
    showVersion(message);
    if(!foreground)return;
    if(success)lastUpdateCheck=System.currentTimeMillis();
    if(ready&&!askingInstall){
     askingInstall=true;
     new AlertDialog.Builder(this).setTitle("Actualización lista").setMessage("La nueva versión de Frikiteca está firmada con la misma clave. Si Play Protect la bloquea, cancela la instalación. ¿Continuar?")
      .setPositiveButton("Instalar",(d,w)->installUpdate()).setNegativeButton("Más tarde",null).setOnDismissListener(d->askingInstall=false).show();
    }else if(!success&&!manual)note("No se pudo comprobar la versión. Pulsa Frikiteca para reintentar.");
   });
  });
 }
 void versionPanel(){
  LinearLayout panel=box(false);pad(panel,20,12);
  add(panel,text("Versión instalada · "+installed(),16,WHITE,true),-1,-2,0,0);
  versionStatus=add(panel,text(versionMessage,14,MINT,false),-1,-2,0,12);
  add(panel,button("Buscar actualizaciones",()->versions(true)),-1,48,0,18);
  new AlertDialog.Builder(this).setTitle("Frikiteca para Android").setView(panel).setNegativeButton("Cerrar",null).setPositiveButton("GitHub",(d,w)->settings()).show();
 }
 void installUpdate(){
  try{
   if(!Update.valid(this,Update.target(this))){note("No hay una actualización válida. Vuelve a buscar.");return;}
   if(!getPackageManager().canRequestPackageInstalls()){
    returnFromSettings=true;
    startActivity(new Intent(android.provider.Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES,android.net.Uri.parse("package:"+getPackageName())));return;
   }
   startActivity(new Intent(Intent.ACTION_VIEW).setDataAndType(Update.URI,Update.APK).addFlags(Intent.FLAG_GRANT_READ_URI_PERMISSION));
  }catch(Exception e){returnFromSettings=false;note("No se pudo abrir el instalador.");}
 }
 void refreshLibrary(){
  if(refreshing||blocked||!foreground||isDestroyed())return;
  SharedPreferences prefs=getSharedPreferences("refresh",0);
  List<String> keys=new ArrayList<>();
  for(Map.Entry<String,JSONObject> entry:db.entrySet()){
   JSONObject f=entry.getValue();
   if(f.optJSONArray("videos").length()>0&&System.currentTimeMillis()-prefs.getLong(entry.getKey(),0)>43200000L)keys.add(entry.getKey());
  }
  if(keys.isEmpty())return;
  refreshing=true;
  net.execute(()->{
   for(String k:keys){
    if(isDestroyed()||!foreground)break;
    try{
     JSONObject fresh=Catalog.film(k.substring(2),Integer.parseInt(k.substring(0,1)));
     runOnUiThread(()->{
      JSONObject old=db.get(k);if(old==null||isDestroyed())return;
      try{
       JSONArray a=old.getJSONArray("videos"),b=fresh.getJSONArray("videos");
       Map<String,JSONObject> episodes=new HashMap<>();
       for(int i=0;i<b.length();i++)episodes.put(Journal.number(b.getJSONObject(i)),b.getJSONObject(i));
       boolean changed=a.length()!=b.length();
       for(int i=0;i<a.length();i++){
        JSONObject prev=a.getJSONObject(i),ep=episodes.get(Journal.number(prev));if(ep==null)return;
        if(!str(prev,"name").equals(str(ep,"name"))||date(prev)!=date(ep))changed=true;
       }
       if(str(fresh,"state").isEmpty())fresh.put("state",old.opt("state"));
       int count=old.optJSONArray("extras")==null?0:old.optJSONArray("extras").length();
       if(changed||(!str(fresh,"jp").isEmpty()&&!str(old,"jp").equals(str(fresh,"jp")))||(!str(fresh,"es").isEmpty()&&!str(old,"es").equals(str(fresh,"es")))||(!str(fresh,"en").isEmpty()&&!str(old,"en").equals(str(fresh,"en")))||!str(old,"state").equals(str(fresh,"state"))||fresh.getJSONArray("extras").length()>count||!str(old,"releaseInfo").equals(str(fresh,"releaseInfo"))){
        if(!record(fresh,"actualizar",false,null,null))return;
        if(preview==null&&hits==null&&(selected.isEmpty()||selected.equals(k)))render(true);
       }
       prefs.edit().putLong(k,System.currentTimeMillis()).apply();
      }catch(Exception ignored){}
     });
     Thread.sleep(1600);
    }catch(Exception ignored){}
   }
   runOnUiThread(()->refreshing=false);
  });
 }
 void schedule(long ms){handler.removeCallbacks(tick);if(foreground&&!blocked&&!token.isEmpty())handler.postDelayed(tick,ms);}
 void updateCloud(){
  cloud.setText(token.isEmpty()?"Local · GitHub":syncing?"Sincronizando…":!lastError.isEmpty()?"Reintentar ↻":pending?"Pendiente ↑":"✓ Sincronizado");
 }
 void sync(){
  if(syncing||blocked||token.isEmpty())return;
  syncing=true;updateCloud();int version=revision,session=authId;String secret=token;JSONArray snapshot=log;
  syncPool.execute(()->{
   try{
    JSONArray remote=Cloud.exchange(secret,snapshot);
    runOnUiThread(()->{
     syncing=false;
     if(isDestroyed())return;
     if(session!=authId){updateCloud();schedule(300);return;}
     boolean changed=version!=revision;
     try{
      JSONArray all=Journal.merge(remote,log);
      if(all.length()!=log.length()){store(all);render(true);}
      pending=changed;lastError="";versions(false);refreshLibrary();
     }catch(Exception e){lastError="Error guardando la copia local.";}
     updateCloud();schedule(changed?1000:60000);
    });
   }catch(Exception e){
    runOnUiThread(()->{
     syncing=false;
     if(isDestroyed())return;
     if(session==authId){
      int code=e instanceof Cloud.HttpError?((Cloud.HttpError)e).status:0;
      lastError=code==401||code==403||code==404?"Revisa la caducidad del token y sus permisos sobre tu repositorio privado Frikiteca-Data.":"No se pudo sincronizar. Comprueba la red y que el repositorio siga privado. Los cambios se conservan en este móvil.";
     }
     updateCloud();schedule(session==authId?60000:300);
    });
   }
  });
 }
 void settings(){
  LinearLayout form=box(false);pad(form,20,8);
  add(form,text("Tu cuenta  /  Frikiteca-Data  ·  Privado",15,MINT,true),-1,-2,0,0);
  add(form,button("Actualizaciones · v"+installed(),this::versionPanel),-1,46,0,10);
  if(!lastError.isEmpty())add(form,text(lastError,14,RED,false),-1,-2,0,10);
  if(!token.isEmpty())add(form,button("Sincronizar ahora",()->{sync();note("Sincronización solicitada");}),-1,48,0,12);
  add(form,text("Puedes seguir en local. Para sincronizar, crea Frikiteca-Data privado en tu cuenta. Usa un token específico solo para ese repositorio. Al conectar se combinará tu biblioteca con la de esa cuenta. En Repository permissions elige Contents → Read and write. Pégalo aquí una sola vez.",14,WHITE,false),-1,-2,0,14);
  add(form,button("Crear Frikiteca-Data en GitHub ↗",()->{
   try{startActivity(new Intent(Intent.ACTION_VIEW,android.net.Uri.parse("https://github.com/new?name=Frikiteca-Data&visibility=private")));}catch(Exception e){note("Abre GitHub en el navegador.");}
  }),-1,48,0,10);
  add(form,button("Abrir GitHub para crear el token ↗",()->{
   try{startActivity(new Intent(Intent.ACTION_VIEW,android.net.Uri.parse("https://github.com/settings/personal-access-tokens/new")));}catch(Exception e){note("Abre GitHub en el navegador.");}
  }),-1,48,0,10);
  EditText secret=add(form,new EditText(this),-1,-2,0,10);secret.setHint("github_pat_…");secret.setSingleLine(true);secret.setSaveEnabled(false);
  secret.setImportantForAutofill(View.IMPORTANT_FOR_AUTOFILL_NO);
  secret.setInputType(InputType.TYPE_CLASS_TEXT|InputType.TYPE_TEXT_VARIATION_PASSWORD|InputType.TYPE_TEXT_FLAG_NO_SUGGESTIONS);
  add(form,text("Los cambios se sincronizan al abrir y mientras usas la app. Desconectar conserva la biblioteca local.",12,MUTED,false),-1,-2,0,12);
  add(form,button("Datos de TVmaze · CC BY-SA ↗",()->{try{startActivity(new Intent(Intent.ACTION_VIEW,android.net.Uri.parse("https://www.tvmaze.com/api")));}catch(Exception ignored){}}),-1,44,0,8);
  ScrollView sc=new ScrollView(this);sc.addView(form);
  AlertDialog.Builder builder=new AlertDialog.Builder(this).setTitle("GitHub").setView(sc).setNegativeButton("Cerrar",null)
   .setPositiveButton("Conectar",(d,w)->{
    String value=secret.getText().toString().trim();secret.setText("");
    if(!value.matches("github_pat_[a-zA-Z0-9_]+")){note("Usa un token específico de GitHub.");return;}
    connect(value);
   });
  if(!token.isEmpty())builder.setNeutralButton("Desconectar",(d,w)->connect(""));
  AlertDialog dialog=builder.create();dialog.getWindow().addFlags(WindowManager.LayoutParams.FLAG_SECURE);dialog.show();
 }
 void connect(String value){
  try{token=Cloud.secret(this,value);authId++;lastUpdateCheck=0;lastError="";pending=true;versions(false);updateCloud();render(true);schedule(200);}
  catch(Exception e){note("No se pudo acceder al almacén de claves de Android.");}
 }
}
