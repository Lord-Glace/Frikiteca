using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

partial class App {
 static readonly string[] modes={"Para ti","Sorpréndeme","Similar a…","Joyas ocultas","De mi biblioteca"};
 static readonly string[] limits={"IMDb mínimo (0–10)","Votos mínimos","Año desde","Año hasta","Minutos máx. por película o capítulo","Capítulos máx.","Géneros incluidos","Géneros excluidos"};
 static readonly Dictionary<string,string> genreNames=GenreNames();
 static Dictionary<string,string> GenreNames(){
  using(var r=new StreamReader(typeof(App).Assembly.GetManifestResourceStream("genres.txt")))
   return r.ReadToEnd().Split(new[]{'\n','\r'},StringSplitOptions.RemoveEmptyEntries).Select(l=>l.Split('|')).ToDictionary(p=>p[0],p=>p[1]);
 }
 static string Genre(string g){return genreNames.ContainsKey(g)?genreNames[g]:g;}
 static string Plain(string s){return Regex.Replace(s.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD),@"\p{Mn}","");}
 static string[] Tokens(string v){return (v??"").Split(new[]{','},StringSplitOptions.RemoveEmptyEntries).Select(Plain).Where(s=>s!="").ToArray();}
 static double DecimalValue(string s){double n;return double.TryParse((s??"").Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out n)?n:0;}
 static int FirstNum(string s){return Num(Regex.Match(s??"",@"\d+").Value);}
 class RecMeta {
  public string id,type,name,releaseInfo,runtime,status,country,imdbRating,released;
  public string[] genres,cast,director;
  public List<RecEp> videos;
  public RecMeta(){}
 }
 class RecEp {public int season,episode;public RecEp(){}}
 class RecList {public List<RecMeta> metas;public RecList(){}}
 class RecDetail {public RecMeta meta;public RecDetail(){}}
 class Pick {
  public string id,name,why="",studio="";
  public int tab,year,minutes,count,votes,rate,opinion,score;
  public bool series,ended,owned,done,fav,started,full;
  public double imdb;
  public string[] genres={},people={},countries={};
  public Pick(string key,string title,int t){id=key;name=title;tab=t;}
  public string StudioKey(){return year+Regex.Replace(name.ToLowerInvariant(),"[^a-z0-9]","");}
  public void Read(RecMeta m,bool detail){
   genres=m.genres??new string[0];countries=Tokens(m.country);
   people=(m.cast??new string[0]).Concat(m.director??new string[0]).Where(s=>!String.IsNullOrEmpty(s)).ToArray();
   series=m.type=="series";ended=m.status=="Ended";
   year=FirstNum(m.releaseInfo);imdb=DecimalValue(m.imdbRating);
   minutes=FirstNum(m.runtime);
   if(Regex.IsMatch(m.runtime??"",@"\d+\s*h"))minutes=minutes*60+FirstNum(Regex.Replace(m.runtime,@"^.*?h",""));
   if(detail&&series&&m.videos!=null)count=m.videos.Where(v=>v.season>0&&v.episode>0).Select(v=>v.season+"/"+v.episode).Distinct().Count();
   full=detail;
  }
  public bool Rated {get{return owned&&(done||started)&&rate>=1&&rate<=10&&rate!=5;}}
  public void Own(Film f){
   owned=true;series=f.videos.Count>0;count=f.videos.Count;full=true;done=Done(f);started=done||f.videos.Any(e=>e.seen);
   rate=Num(f.Pref("rate"));fav=f.Pref("fav")=="1";name=f.name;
   if(year==0)year=FirstNum(f.releaseInfo);
   if(!String.IsNullOrEmpty(f.manual))ended=f.manual=="Finalizada";
   else if(!String.IsNullOrEmpty(f.state))ended=f.state=="Finalizada";
  }
  public bool Accept(string[] p,int mode,int category,string seed){
   if(genres.Contains("Documentary",StringComparer.OrdinalIgnoreCase)||genres.Contains("Documental",StringComparer.OrdinalIgnoreCase))return false;
   if(genres.Contains("Short",StringComparer.OrdinalIgnoreCase)||(!series&&minutes<=40))return false;
   if(done||opinion<0||id==seed||category!=0&&(category&(1<<tab))==0)return false;
   if(mode==4?!owned||started:owned&&p[9]=="1")return false;
   if(mode==3&&(imdb<7||votes<1||votes>50000))return false;
   int time=Num(p[4]);
   if(imdb<DecimalValue(p[0])||votes<Num(p[1])||year<Num(p[2])||Num(p[3])>0&&(year==0||year>Num(p[3])))return false;
   if(time>0&&(minutes<=0||minutes>time))return false;
   if(p[8]=="1"&&(!series||!ended))return false;
   if(series&&Num(p[5])>0&&full&&(count==0||count>Num(p[5])))return false;
   var tags=genres.Concat(genres.Select(Genre)).Select(Plain).ToArray();
   var include=Tokens(p[6]);return (include.Length==0||include.Intersect(tags).Any())&&!Tokens(p[7]).Intersect(tags).Any();
  }
  public double Common(Pick b){
   return genres.Intersect(b.genres).Count()/(double)Math.Max(1,Math.Max(genres.Length,b.genres.Length));
  }
  public bool Credits(Pick b){return people.Intersect(b.people).Any()||Tokens(studio).Intersect(Tokens(b.studio)).Any();}
  public double Pattern(Pick b){
   return ((countries.Intersect(b.countries).Any()?1:0)+(year*b.year!=0&&Math.Abs(year-b.year)<=6?1:0)+(minutes*b.minutes!=0&&Math.Abs(minutes-b.minutes)<=15?1:0))/3.0;
  }
  public double Similar(Pick b){return .67*Common(b)+.21*(Credits(b)?1:0)+.12*Pattern(b);}
  public void Rank(IEnumerable<Pick> history,Pick seed){
   double personal=0,weight=0,genresFit=0,favorites=0,credits=0,patterns=0,best=0;
   string because="";
   foreach(var b in history){
    if(!b.Rated||tab!=b.tab||id==b.id)continue;
    double g=Common(b),c=Credits(b)?1:0,p=Pattern(b),s=.67*g+.21*c+.12*p;
    double taste=b.rate<=2?-1:b.rate<=4?-.5:b.rate==6?.25:b.rate<=8?.7:1;
    personal+=s*s*taste;weight+=s*s;
    if(b.fav&&taste>0)favorites=Math.Max(favorites,s*taste);
    if(taste>0){
     genresFit=Math.Max(genresFit,g*taste);credits=Math.Max(credits,c*taste);
     patterns=Math.Max(patterns,p*taste);
     if(s*taste>best&&s>.14){best=s*taste;because=b.name;}
    }
   }
   double publicScore=imdb>0?(imdb*Math.Max(1,votes)+6.5*1000)/(Math.Max(1,votes)+1000)/10:.55;
   double fit=.425+.2*personal/Math.Max(.25,weight)+.1*genresFit+.15*publicScore+.05*favorites+.05*credits+.025*patterns;
   if(seed!=null)fit=.35*fit+.65*Similar(seed);
   score=Math.Max(1,Math.Min(99,(int)(fit*100+.5)));
   why=seed!=null?"Similar a "+seed.name:because!=""?"Por tu interés en "+because:weight>0?"Según tus valoraciones":imdb>0?"Basada principalmente en IMDb":"Explora el catálogo";
  }
 }
 static string RecPath(string file){return Path.Combine(dir,"recomendaciones",file);}
 static readonly object recLock=new object();
 static byte[] RecBytes(string path,string url,int hours){
  if(File.Exists(path)&&File.GetLastWriteTimeUtc(path)>DateTime.UtcNow.AddHours(-hours))return File.ReadAllBytes(path);
  try{
   byte[] data;using(var c=new Client())data=c.DownloadData(url);
   if(data.Length<10||data.Length>32000000|| (url.EndsWith(".gz")?data[0]!=31:data[0]!=123))throw new IOException();
   File.WriteAllBytes(path+".tmp",data);
   if(File.Exists(path))File.Replace(path+".tmp",path,null);else File.Move(path+".tmp",path);
   return data;
  }catch{if(File.Exists(path))return File.ReadAllBytes(path);throw;}
 }
 static bool RecInfo(Pick x){
  try{
   if(!Regex.IsMatch(x.id,"^tt[0-9]+$"))return false;
   string type=x.series?"series":"movie";
   var bytes=RecBytes(RecPath(x.id+".meta"),"https://v3-cinemeta.strem.io/meta/"+type+"/"+x.id+".json",168);
   var m=json().Deserialize<RecDetail>(Encoding.UTF8.GetString(bytes)).meta;
   if(m==null||m.id!=x.id||m.type!=type)return false;
   x.Read(m,true);return true;
  }catch{return false;}
 }
 static void Studios(IEnumerable<Pick> picks){
  var index=picks.Where(x=>x.tab==2).ToLookup(x=>x.StudioKey());
  if(index.Count==0)return;
  using(var reader=new StreamReader(new GZipStream(typeof(App).Assembly.GetManifestResourceStream("studios.gz"),CompressionMode.Decompress))){
   string l;while((l=reader.ReadLine())!=null){int i=l.IndexOf('|');if(i>0)foreach(var x in index[l.Substring(0,i)])x.studio=l.Substring(i+1);}
  }
 }
 static void Ratings(Dictionary<string,Pick> picks){
  var data=RecBytes(RecPath("ratings.gz"),"https://datasets.imdbws.com/title.ratings.tsv.gz",168);
  using(var r=new StreamReader(new GZipStream(new MemoryStream(data),CompressionMode.Decompress))){
   string l;while((l=r.ReadLine())!=null){
    int i=l.IndexOf('\t');Pick x;
    if(i>0&&picks.TryGetValue(l.Substring(0,i),out x)){
     var cols=l.Split('\t');if(cols.Length==3){x.imdb=DecimalValue(cols[1]);x.votes=Num(cols[2]);}
    }
   }
  }
 }

 static readonly string[] feeds={"movie/top","series/top","movie/top/genre=Animation","series/top/genre=Animation","movie/top/skip=100","series/top/skip=100","series/top/genre=Animation&skip=50","movie/top/genre=Animation&skip=50","series/top/genre=Comedy"};
 static List<Pick> Pool(List<Film> library,List<Cambio> events){
  lock(recLock){
   Directory.CreateDirectory(RecPath(""));
   var pool=new Dictionary<string,Pick>();
   var opts=new ParallelOptions{MaxDegreeOfParallelism=4};
   Parallel.ForEach(feeds,opts,feed=>{
    try{
     var bytes=RecBytes(RecPath(feed.Replace('/','_')+".feed"),"https://v3-cinemeta.strem.io/catalog/"+feed+".json",24);
     foreach(var m in json().Deserialize<RecList>(Encoding.UTF8.GetString(bytes)).metas){
      if(!Regex.IsMatch(m.id??"","^tt[0-9]+$")||String.IsNullOrEmpty(m.name))continue;
      int t=Category(new Details{type=m.type,country=m.country,genres=m.genres});if(t<0)continue;
      DateTime date;if(DateTime.TryParse(m.released,out date)&&date>DateTime.UtcNow)continue;
      var x=new Pick(m.id,m.name,t);x.Read(m,false);
      lock(pool)pool[x.id]=x;
     }
    }catch(Exception){}
   });
   foreach(var f in library){
    Pick x;if(!pool.TryGetValue(f.id,out x))pool[f.id]=x=new Pick(f.id,f.name,f.tab);
    x.tab=f.tab;x.Own(f);
   }
   foreach(var e in events.Where(e=>e.accion=="recomendar"&&e.titulo.StartsWith("-1/tt"))){
    string id=e.titulo.Substring(3);Pick x;
    var parts=(e.texto??"").Split('|');if(parts.Length!=4||!Regex.IsMatch(id,"^tt[0-9]+$"))continue;
    if(!pool.TryGetValue(id,out x))pool[id]=x=new Pick(id,parts[3],Num(parts[1])){series=parts[2]=="1"};
    x.opinion=Num(parts[0]);
   }
   int fresh=0;
   var need=pool.Values.Where(x=>x.genres.Length==0).OrderByDescending(x=>x.Rated)
    .Where(x=>Regex.IsMatch(x.id,"^tt[0-9]+$")&&(File.Exists(RecPath(x.id+".meta"))||fresh++<24)).ToList();
   Parallel.ForEach(need,opts,x=>RecInfo(x));
   foreach(var f in library)pool[f.id].Own(f);
   try{Ratings(pool);}catch(Exception){}
   Studios(pool.Values);
   return pool.Values.ToList();
  }
 }
 static List<Pick> Suggestions(List<Pick> all,string[] p,int mode,int category,Pick seed){
  var history=all.Where(x=>x.Rated).ToList();
  var result=all.Where(x=>x.Accept(p,mode,category,seed==null?"":seed.id)).ToList();
  foreach(var x in result)x.Rank(history,seed);
  result=result.OrderByDescending(x=>x.score).ThenBy(x=>x.id,StringComparer.Ordinal).ToList();
  if(mode==1){
   var rng=new Random();result=result.OrderByDescending(x=>x.score+rng.NextDouble()*28).ToList();
  }
  return result;
 }
 bool RecEvent(string id,string data){
  try{Record(new Film{id=id,tab=-1},"recomendar",value:data,rollbackOnError:true);return true;}
  catch(Exception e){MessageBox.Show(e.Message);return false;}
 }
 string[] RecFilters(){
  var ev=log.LastOrDefault(x=>x.titulo=="-1/filters"&&x.accion=="recomendar");
  if(ev!=null)try{var p=json().Deserialize<string[]>(ev.texto);if(p.Length==10&&p.All(v=>v!=null))return p;}catch{}
  return new[]{"","","","","","","","","0","1"};
 }
 Form RecDialog(string title,int w,int h){
  return new Form{Text=title,BackColor=bg,ForeColor=ink,Font=Font,ClientSize=new Size(w,h),AutoScroll=true,StartPosition=FormStartPosition.CenterParent,MinimizeBox=false,MaximizeBox=false,FormBorderStyle=FormBorderStyle.FixedDialog,Icon=Icon};
 }
 bool FilterDialog(Form owner,string[] p){
  using(var d=RecDialog("Filtros de recomendaciones",578,535)){
   var fields=new List<TextBox>();
   for(int i=0;i<8;i++){
    var title=Txt(limits[i],290,34,11);title.Location=new Point(16,12+i*39);d.Controls.Add(title);
    var tb=new TextBox{Text=p[i],BackColor=panel,ForeColor=ink,Width=241,Location=new Point(316,17+i*39)};
    d.Controls.Add(tb);fields.Add(tb);
   }
   var hint=Txt("Separa géneros con comas, por ejemplo Acción, Fantasía. Deja en blanco los límites que no quieras aplicar.",540,50,10);hint.Location=new Point(16,324);d.Controls.Add(hint);
   var end=new DarkCheck{Text="Solo series finalizadas",Checked=p[8]=="1",Width=244,Height=42,Location=new Point(16,381)};
   var omit=new DarkCheck{Text="Excluir mi biblioteca",Checked=p[9]=="1",Width=260,Height=42,Location=new Point(279,381)};
   d.Controls.AddRange(new Control[]{end,omit});
   var clear=Btn("Limpiar",125,()=>{foreach(var t in fields)t.Clear();end.Checked=omit.Checked=false;});
   var apply=Btn("Aplicar",170,()=>{
    var v=fields.Select(t=>t.Text.Trim()).Concat(new[]{end.Checked?"1":"0",omit.Checked?"1":"0"}).ToArray();
    if(!Regex.IsMatch(v[0],@"^(\d{1,2}([.,]\d+)?)?$")||DecimalValue(v[0])>10||v.Skip(1).Take(5).Any(s=>s!=""&&(Num(s)<=0||!Regex.IsMatch(s,@"^\d+$")))||Num(v[3])>0&&Num(v[2])>Num(v[3])){MessageBox.Show("Revisa los límites y el intervalo de años.");return;}
    if(RecEvent("filters",json().Serialize(v))){Array.Copy(v,p,10);d.DialogResult=DialogResult.OK;}
   });apply.ForeColor=mint;apply.BackColor=selected;
   clear.Location=new Point(16,454);apply.Location=new Point(386,454);d.Controls.AddRange(new Control[]{clear,apply});
   return d.ShowDialog(owner)==DialogResult.OK;
  }
 }
 async Task<bool> CheckLimit(Pick pick,string[] p){
  if(!pick.series||pick.full||Num(p[5])==0)return true;
  return await Task.Run(()=>{lock(recLock){
   var tmp=new Pick(pick.id,pick.name,pick.tab){series=true};
   if(!RecInfo(tmp))return false;
   pick.count=tmp.count;pick.full=true;return pick.count>0&&pick.count<=Num(p[5]);
  }});
 }
 static int ToggleCategory(int mask,int tabIndex){
  int next=tabIndex<0?0:mask^(1<<tabIndex);
  return next==7?0:next;
 }
 string CategoryLabel(int mask){
  return mask==0?"Todo":String.Join(" + ",names.Where((name,index)=>(mask&(1<<index))!=0));
 }
 int CategoryPicker(Form owner,int mask){
  using(var picker=RecDialog("Categorías",414,210)){
   Button[] choices=new Button[4];
   Action paint=()=>{
    for(int i=0;i<4;i++){
     bool on=i==0?mask==0:(mask&(1<<(i-1)))!=0;
     choices[i].BackColor=on?mint:panel;choices[i].ForeColor=on?bg:ink;
     choices[i].FlatAppearance.MouseOverBackColor=on?mint:band;
    }
   };
   for(int i=0;i<4;i++){
    int t=i-1;
    var b=Btn(i==0?"Todo":names[t],186,()=>{mask=ToggleCategory(mask,t);paint();});
    b.Location=new Point(16+(i%2)*196,16+(i/2)*50);choices[i]=b;picker.Controls.Add(b);
   }
   paint();
   var hint=Txt("Puedes combinar dos categorías.",380,32,10);hint.Location=new Point(16,108);picker.Controls.Add(hint);
   var apply=Btn("Listo",382,picker.Close);apply.Location=new Point(16,150);apply.ForeColor=mint;picker.Controls.Add(apply);
   picker.AcceptButton=apply;picker.ShowDialog(owner);return mask;
  }
 }
 Film SeedPicker(Form owner){
  using(var picker=RecDialog("Similar a…",694,565)){
   var source=db.OrderBy(Display).ToList();
   var query=new TextBox{Width=442,BackColor=panel,ForeColor=ink,Location=new Point(220,16),AccessibleName="Buscar en mi biblioteca"};
   var label=Txt("Buscar en mi biblioteca",195,35,11);label.Location=new Point(16,10);
   var grid=new FlowLayoutPanel{Location=new Point(14,55),Size=new Size(668,446)};
   var counter=Txt("",255,40,10);counter.Location=new Point(214,514);counter.TextAlign=ContentAlignment.MiddleCenter;
   int page=0;Film picked=null;Action render=null;
   var prev=Btn("‹ Anterior",150,()=>{page--;render();});prev.Location=new Point(18,514);
   var next=Btn("Siguiente ›",150,()=>{page++;render();});next.Location=new Point(524,514);
   picker.Controls.AddRange(new Control[]{query,label,grid,counter,prev,next});
   render=()=>{
    var q=Plain(query.Text);
    var matches=source.Where(f=>Plain(Display(f)+" "+f.name+" "+f.releaseInfo+" "+f.id).Contains(q)).ToList();
    prev.Enabled=page>0;next.Enabled=matches.Count>(page+1)*8;
    counter.Text=matches.Count==0?"Sin coincidencias":matches.Count+" títulos   ·   "+(page+1)+" / "+((matches.Count+7)/8);
    grid.SuspendLayout();
    while(grid.Controls.Count>0)grid.Controls[0].Dispose();
    foreach(var f in matches.Skip(8*page).Take(8)){
     var tile=new Panel{Size=new Size(156,214),BackColor=panel,Margin=new Padding(5,4,5,4),Cursor=Cursors.Hand};
     var picture=Cover(f,100,150);picture.Location=new Point(28,4);
     var name=Txt(Display(f),148,35,10);name.Location=new Point(4,155);name.TextAlign=ContentAlignment.MiddleCenter;
     var info=Txt(names[f.tab]+" · "+f.releaseInfo,148,21,9);info.ForeColor=mint;info.Location=new Point(4,191);info.TextAlign=ContentAlignment.MiddleCenter;
     tile.Controls.AddRange(new Control[]{picture,name,info});
     EventHandler choose=(s,e)=>{picked=f;picker.Close();};
     tile.Click+=choose;foreach(Control c in tile.Controls)c.Click+=choose;
     grid.Controls.Add(tile);
    }
    grid.ResumeLayout(true);
   };
   query.TextChanged+=(s,e)=>{page=0;render();};render();picker.ShowDialog(owner);
   return picked;
  }
 }
 static bool PendingRating(Film f){
  return f!=null&&Num(f.Pref("rate"))==0&&(Done(f)||f.videos.Any(e=>e.seen));
 }
 bool RatePending(Form owner){
  var keys=db.Where(PendingRating).Select(Key).ToList();
  if(keys.Count==0){MessageBox.Show(owner,"No tienes títulos vistos sin valorar.");return false;}
  bool changed=false;
  for(int i=0;i<keys.Count;i++){
   var f=db.FirstOrDefault(z=>Key(z)==keys[i]);
   if(!PendingRating(f))continue;
   var result=RateSeen(owner,f,(i+1)+" de "+keys.Count);
   if(result==DialogResult.Cancel)break;
   if(result==DialogResult.OK)changed=true;
  }
  return changed;
 }
 DialogResult RateSeen(Form owner,Film film,string progress=null){
  using(var dialog=RecDialog(progress==null?"Valoración personal":"Valorar pendientes · "+progress,520,276)){
   var title=Txt(Display(film),480,56,15);
   title.Location=new Point(20,10);title.TextAlign=ContentAlignment.MiddleCenter;
   var current=Num(film.Pref("rate"));
   var question=Txt("¿Qué nota le das?",480,26,11);
   question.Location=new Point(20,66);question.TextAlign=ContentAlignment.MiddleCenter;
   var score=Txt("",480,60,27);
   score.Location=new Point(20,92);score.TextAlign=ContentAlignment.MiddleCenter;score.ForeColor=mint;
   var row=new Panel{Location=new Point(30,155),Size=new Size(460,54),BackColor=bg};
   dialog.Controls.AddRange(new Control[]{title,question,score,row});
   var muted=Color.FromArgb(172,179,182);
   question.ForeColor=muted;
   int preview=-1;
   Action<int> show=value=>{
    if(preview==value)return;
    preview=value;score.Text=(value==0?"—":value.ToString())+" / 10";
    foreach(Button star in row.Controls)star.ForeColor=(int)star.Tag<=value?mint:Color.FromArgb(101,110,112);
   };
   using(var font=new Font("Segoe UI Symbol",26)){
    for(int i=1;i<=10;i++){
     int value=i;
     var star=Btn("★",46,()=>{
      var target=db.FirstOrDefault(z=>Key(z)==Key(film));
      if(target!=null&&Num(target.Pref("rate"))!=value)Pref(target,"rate",value.ToString());
      dialog.DialogResult=DialogResult.OK;
     });
     star.Tag=value;star.Font=font;star.Height=54;star.Location=new Point(46*(i-1),0);
     star.AccessibleName=value+" de 10";star.BackColor=bg;
     star.FlatAppearance.MouseOverBackColor=star.FlatAppearance.MouseDownBackColor=bg;
     star.MouseEnter+=(s,e)=>show(value);star.Enter+=(s,e)=>show(value);
     star.MouseLeave+=(s,e)=>{if(!row.ClientRectangle.Contains(row.PointToClient(Cursor.Position)))show(current);};
     row.Controls.Add(star);
    }
    show(current);
    var skip=Btn(progress!=null?"Saltar":current>0?"Conservar mi nota":"Valorar más tarde",240,()=>dialog.DialogResult=DialogResult.Ignore);
    skip.Location=new Point(140,219);skip.ForeColor=muted;skip.BackColor=bg;
    skip.FlatAppearance.MouseOverBackColor=panel;skip.Enter+=(s,e)=>show(current);
    dialog.Controls.Add(skip);dialog.CancelButton=skip;dialog.ActiveControl=skip;
    if(progress!=null){
     var exit=Btn("Salir",180,()=>dialog.DialogResult=DialogResult.Cancel);
     exit.Location=new Point(46,219);skip.Location=new Point(235,219);
     dialog.Controls.Add(exit);dialog.CancelButton=exit;
    }
    return dialog.ShowDialog(owner);
   }
  }
 }
 bool Rejected(Form owner){
  bool changed=false;
  using(var d=RecDialog("Historial de rechazados",596,455)){
   var list=new FlowLayoutPanel{Dock=DockStyle.Fill,AutoScroll=true,Padding=new Padding(12),FlowDirection=FlowDirection.TopDown,WrapContents=false};
   d.Controls.Add(list);
   foreach(var ev in log.AsEnumerable().Reverse().Where(e=>e.accion=="recomendar"&&e.titulo.StartsWith("-1/tt")).GroupBy(e=>e.titulo).Select(g=>g.First())){
    var parts=(ev.texto??"").Split('|');
    if(parts.Length!=4||parts[0]!="-1")continue;
    int cat=Num(parts[1]);if(cat<0||cat>2)continue;
    var row=new Panel{Size=new Size(538,72),BackColor=panel};
    var label=Txt(parts[3]+"\n"+names[cat],376,66,11);label.Location=new Point(8,2);label.AutoEllipsis=true;
    var restore=Btn("Restaurar",136,()=>{
     if(!RecEvent(ev.titulo.Substring(3),"0"+ev.texto.Substring(2)))return;
     changed=true;row.Dispose();if(list.Controls.Count==0)d.Close();
    });
    restore.Location=new Point(391,16);restore.ForeColor=mint;row.Controls.AddRange(new Control[]{label,restore});list.Controls.Add(row);
   }
   if(list.Controls.Count==0)list.Controls.Add(Txt("No hay recomendaciones rechazadas.",520,80,13));
   d.ShowDialog(owner);
  }
  return changed;
 }
 void Recommend(){
  if(busy)return;
  var p=RecFilters();int mode=0,category=1<<tab,version=0;
  Pick open=null;List<Pick> recPool=null;bool added=false;
  var library=db.ToList();var events=log.ToList();
  Film seedFilm=null;
  using(var d=RecDialog("Frikiteca · Recomiéndame",714,567)){
   var top=new FlowLayoutPanel{Location=new Point(12,10),Size=new Size(695,52)};
   var area=new Panel{Location=new Point(16,115),Size=new Size(680,387),BackColor=panel};
   var sub=new Panel{Location=new Point(14,62),Size=new Size(685,51)};
   var footer=Txt("Afinidad estimada en este dispositivo",680,43,10);footer.Location=new Point(16,510);footer.ForeColor=mint;
   d.Controls.AddRange(new Control[]{top,sub,area,footer});
   var queue=new Queue<Pick>();var skipped=new HashSet<string>();
   Action resetArea=()=>{while(area.Controls.Count>0)area.Controls[0].Dispose();};
   Action<string> message=s=>{resetArea();var l=Txt(s,630,170,13);l.Location=new Point(24,60);area.Controls.Add(l);};
   Action<bool> draw=null;
   draw=async restart=>{
    int gen=++version;
    if(restart){skipped.Clear();queue.Clear();}
    resetArea();
    if(recPool==null)message("Preparando recomendaciones…");
    try{
     if(recPool==null){
      var loaded=await Task.Run(()=>Pool(library,events));
      if(gen!=version||d.IsDisposed)return;recPool=loaded;
     }
     foreach(var item in recPool){var local=db.FirstOrDefault(z=>z.id==item.id);if(local!=null)item.Own(local);}
     Pick seed=null;
     if(mode==2){
      if(seedFilm==null){message("Añade un título a tu biblioteca para buscar otros similares.");return;}
      seed=recPool.FirstOrDefault(z=>z.id==seedFilm.id);
      if(seed!=null&&seed.genres.Length==0){
       message("Consultando la referencia…");
       var reference=seed;
       await Task.Run(()=>{lock(recLock)RecInfo(reference);});
       if(gen!=version||d.IsDisposed)return;
      }
      if(seed==null||seed.genres.Length==0){message("No hay metadatos de esa referencia. Prueba otro título.");return;}
     }
     if(queue.Count==0)queue=new Queue<Pick>(Suggestions(recPool,p,mode,category,seed).Where(z=>!skipped.Contains(z.id)));
     Pick pick=null;
     while(queue.Count>0){
      var candidate=queue.Dequeue();
      if(candidate.series&&!candidate.full&&Num(p[5])>0)message("Comprobando el número de capítulos…");
      bool allowed=await CheckLimit(candidate,p);
      if(gen!=version||d.IsDisposed)return;
      if(allowed){pick=candidate;break;}
     }
     if(pick==null){
      message(skipped.Count>0?"Has recorrido las sugerencias.":"Sin coincidencias. Revisa los filtros, la categoría o la conexión.");
      var again=Btn("Volver a buscar",200,()=>{recPool=null;draw(true);});again.Location=new Point(24,245);area.Controls.Add(again);return;
     }
     var x=pick;resetArea();
     var cover=new PictureBox{Location=new Point(14,15),Size=new Size(176,264),SizeMode=PictureBoxSizeMode.Zoom,BackColor=bg};
     cover.Disposed+=(s,e)=>{if(cover.Image!=null)cover.Image.Dispose();};area.Controls.Add(cover);LoadThumbnail(new Hit{id=x.id},cover);
     Action<string,int,int,int,Color> line=(s,y,h,size,color)=>{var l=Txt(s,455,h,size);l.ForeColor=color;l.Location=new Point(205,y);area.Controls.Add(l);};
     line(x.name,8,66,16,ink);
     line(x.score+" % de afinidad   ·   "+names[x.tab]+"   "+(x.year>0?x.year.ToString():""),76,32,12,mint);
     line("IMDb "+(x.imdb>0?x.imdb.ToString("0.0"):"—")+"   ·   "+(x.votes>0?x.votes.ToString("N0")+" votos":"Sin recuento")+(x.minutes>0?"   ·   "+x.minutes+" min"+(x.series?"/cap.":""):""),110,32,10,ink);
     line(String.Join(" · ",x.genres.Select(Genre))+(x.studio!=""?"   ·   "+x.studio:""),143,52,10,ink);
     line(x.why,197,54,11,mint);
     Action<string,int,int,int,Action> action=(s,left,y,w,fn)=>{var b=Btn(s,w,fn);b.Location=new Point(left,y);b.BackColor=selected;area.Controls.Add(b);};
     action("Ver ficha",14,336,176,()=>{open=x;d.Close();});
     Action<int> vote=v=>{
      if(!RecEvent(x.id,v+"|"+x.tab+"|"+(x.series?"1":"0")+"|"+x.name.Replace('|',' ')))return;
      x.opinion=v;skipped.Add(x.id);queue.Clear();draw(false);
     };

     var save=Btn(x.owned?"En biblioteca":"Añadir a biblioteca",453,delegate{});
     save.Location=new Point(205,336);save.Enabled=!x.owned;save.BackColor=selected;save.ForeColor=mint;
     Func<int,Task> addRecommendation=async intent=>{
      area.Enabled=top.Enabled=sub.Enabled=false;
      try{
       var f=db.FirstOrDefault(z=>z.id==x.id);
       if(f==null){
        save.Text="Añadiendo…";
        f=await Task.Run(()=>Download(x.id,x.tab,x.series?"series":"movie"));
        if(d.IsDisposed||save.IsDisposed)return;
        f=SaveNew(f);added=true;
       }
       x.Own(f);save.Enabled=false;save.Text="En biblioteca";
       if(intent==1)vote(1);
       if(intent==2){
        if(!Done(f)&&!MarkCardSeen(f)){footer.Text="No se pudo marcar como visto. Vuelve a intentarlo.";return;}
        RateSeen(d,f);
        x.Own(db.FirstOrDefault(z=>Key(z)==Key(f))??f);added=true;skipped.Add(x.id);queue.Clear();draw(false);
       }
      }catch(Exception ex){if(!save.IsDisposed){save.Enabled=!x.owned;save.Text=x.owned?"En biblioteca":"Reintentar";footer.Text=ex.Message;}}
      finally{if(!d.IsDisposed)area.Enabled=top.Enabled=sub.Enabled=true;}
     };
     Action<string,int,int,Color,Action> choice=(text,left,width,color,click)=>{
      var button=Btn(text,width,click);button.Location=new Point(left,288);
      button.ForeColor=color;button.BackColor=selected;area.Controls.Add(button);
     };
     choice("Rechazar",14,110,Color.FromArgb(255,111,126),()=>vote(-1));
     choice("Saltar",132,87,Color.FromArgb(255,210,65),()=>{skipped.Add(x.id);draw(false);});
     choice("Añadir como visto",227,190,Color.FromArgb(97,194,255),async()=>await addRecommendation(2));
     choice("Añadir como pendiente",425,233,Color.FromArgb(76,225,147),async()=>await addRecommendation(1));
     save.Click+=async(s,e)=>await addRecommendation(0);
     area.Controls.Add(save);
     footer.Text=mode==3?"IMDb ≥ 7 · Hasta 50.000 votos":mode==4?"Títulos de tu biblioteca sin empezar":"Afinidad estimada · Tus notas y favoritos se procesan en este equipo";
    }catch(Exception){if(!d.IsDisposed&&gen==version)message("No se pudo leer el catálogo. Vuelve a intentarlo.");}
   };
   Button categoryBox=null;
   categoryBox=Btn(CategoryLabel(category)+" ▾",215,()=>{
    int next=CategoryPicker(d,category);
    if(next==category)return;
    category=next;categoryBox.Text=CategoryLabel(category)+" ▾";draw(true);
   });
   categoryBox.ForeColor=mint;top.Controls.Add(categoryBox);
   Action options=null;
   options=()=>{
    while(sub.Controls.Count>0)sub.Controls[0].Dispose();
    if(mode==2&&seedFilm!=null){
     var pick=Btn("Similar a "+Display(seedFilm)+"   ▾",242,()=>{
      var chosen=SeedPicker(d);if(chosen==null)return;
      seedFilm=chosen;options();draw(true);
     });
     pick.AutoEllipsis=true;pick.ForeColor=mint;sub.Controls.Add(pick);
    }else sub.Controls.Add(Txt("Recomiéndame",242,44,15));
    var pending=Btn("Valorar pendientes",184,()=>{
     if(!RatePending(d))return;
     added=true;library=db.ToList();events=log.ToList();draw(true);
    });
    pending.ForeColor=mint;pending.Location=new Point(254,0);sub.Controls.Add(pending);
    var rejected=Btn("Historial de rechazados",222,()=>{
     if(!Rejected(d))return;
     events=log.ToList();library=db.ToList();recPool=null;draw(true);
    });
    rejected.ForeColor=mint;rejected.Location=new Point(448,0);sub.Controls.Add(rejected);
   };
   ComboBox modeBox=null;
   modeBox=SelectBox(modes,mode,188,i=>{
    if(i==2){
     if(db.Count==0){MessageBox.Show(d,"Añade un título a tu biblioteca para buscar otros similares.");modeBox.SelectedIndex=mode;return;}
     var chosen=SeedPicker(d);
     if(chosen==null){modeBox.SelectedIndex=mode;return;}
     seedFilm=chosen;
    }
    mode=i;options();draw(true);
   });
   top.Controls.Add(modeBox);
   top.Controls.Add(Btn("Filtros",125,()=>{if(FilterDialog(d,p))draw(true);}));
   top.Controls.Add(Btn("Cerrar",124,d.Close));
   options();d.Shown+=(s,e)=>draw(true);d.FormClosed+=(s,e)=>version++;
   d.ShowDialog(this);
  }
  if(open!=null){tab=open.tab;filter=0;localQuery="";Import(null,open.id,open.series?"series":"movie");}
  else if(added)Home();
 }
}
