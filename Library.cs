using System;
using System.IO;
using System.Net;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Text.RegularExpressions;

partial class App {
 bool preview;
 List<Hit> priorHits;
 int sorting,filter;
 string localQuery="";
 static readonly string[] sorts={"Añadidos","Nombre","Año","Progreso","Último visionado","Valoración personal","Saga"};
 static readonly string[] filters={"Todos","Favoritos","En curso","Completados","Con novedades","Con nota","Películas","Series"};
 static Dictionary<string,string[]> guide=ReadGuide();
 static Dictionary<string,string[]> ReadGuide(){
  using(var r=new StreamReader(typeof(App).Assembly.GetManifestResourceStream("anime.txt")))
   return r.ReadToEnd().Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(l=>l.Split('|')).ToDictionary(a=>a[0]);
 }
 static string Guide(Film f,int i){
  string[] row;
  string v=f.Pref("g"+i);
  if(f.tab!=2)return "";
  if(v!="")return v;
  if(guide.TryGetValue(f.id,out row))return row[i];
  return (i==1?f.jp:i==2?f.es:i==3?f.en:"")??"";
 }
 static string Display(Film f){
  int lang;return int.TryParse(f.Pref("lang"),out lang)&&lang>=1&&lang<=3&&Guide(f,lang)!=""?Guide(f,lang):f.name;
 }
 static int Num(string s){int n;return int.TryParse(s,out n)?n:0;}
 static void Keep(Film n,Film old){
  n.jp=n.jp??old.jp;n.es=n.es??old.es;n.en=n.en??old.en;
  n.prefs=old.prefs??new Dictionary<string,string>();
  if(n.extras==null||n.extras.Count==0)n.extras=old.extras??new List<Ep>();
 }
 static void SetPref(Film f,string text){
  if(text==null)return;int n=text.IndexOf('=');if(n<1)return;
  if(f.prefs==null)f.prefs=new Dictionary<string,string>();
  f.prefs[text.Substring(0,n)]=text.Substring(n+1);
 }
 void Pref(Film f,string k,string v){Record(f,"perfil",null,false,k+"="+v);}
 static bool Alt(Film f){return f.Pref("art")=="imdb"||f.Pref("art")=="scene";}
 class Img { public string imageUrl; public Img(){} }
 static byte[] ArtBytes(Film f){
  if(!Regex.IsMatch(f.id,@"^tt\d+$"))throw new InvalidDataException();
  using(var c=new Client()){
   if(f.Pref("art")=="scene")return c.DownloadData("https://images.metahub.space/background/medium/"+f.id+"/img");
   if(f.Pref("art")=="imdb"){
    var title=json().Deserialize<ImdbResult>(c.DownloadString("https://v3.sg.media-imdb.com/suggestion/t/"+f.id+".json")).d.First(x=>x.id==f.id);
    if(title.i==null||!title.i.imageUrl.StartsWith("https://m.media-amazon.com/"))throw new InvalidDataException();
    return c.DownloadData(title.i.imageUrl.Replace("._V1_.","._V1_UX480_."));
   }
   return PosterBytes(f.id);
  }
 }
 static bool Done(Film f){return f.videos.Count==0?f.seen:f.videos.All(e=>e.seen);}
 static bool NewEp(Ep e){return !e.seen&&e.released.HasValue&&e.released.Value<=DateTime.UtcNow&&e.released.Value>=DateTime.UtcNow.AddDays(-14);}
 static Ep Next(Film f){return f.videos.FirstOrDefault(e=>!e.seen&&(!e.released.HasValue||e.released.Value<=DateTime.UtcNow));}
 static string Score(Film f){return (f.Pref("fav")=="1"?" ★":"")+(Num(f.Pref("rate"))>0?" · "+f.Pref("rate")+"/10":"");}
 static string Saga(Film f){return Guide(f,4)==""?f.name:Guide(f,4);}
 string Stamp(Film f,bool watched){
  var e=log.LastOrDefault(x=>x.titulo==Key(f)&&(watched?x.visto&&(x.accion=="pelicula"||x.accion=="capitulos"):x.accion=="añadir"||x.accion=="importar"));return e==null?"":e.utc;
 }
 List<Film> Filtered(){
  var list=db.Where(f=>f.tab==tab&&(f.name+" "+Display(f)+" "+Guide(f,1)+" "+Guide(f,2)+" "+Guide(f,3)+" "+Saga(f)).IndexOf(localQuery,StringComparison.OrdinalIgnoreCase)>=0);
  switch(filter){
   case 1:list=list.Where(f=>f.Pref("fav")=="1");break;
   case 2:list=list.Where(f=>f.videos.Any(e=>e.seen)&&!Done(f));break;
   case 3:list=list.Where(Done);break;
   case 4:list=list.Where(f=>f.videos.Any(NewEp));break;
   case 5:list=list.Where(f=>Num(f.Pref("rate"))>0);break;
   case 6:list=list.Where(f=>f.videos.Count==0);break;
   case 7:list=list.Where(f=>f.videos.Count>0);break;
  }
  switch(sorting){
   case 1:return list.OrderBy(Display).ToList();
   case 2:return list.OrderByDescending(f=>f.releaseInfo).ToList();
   case 3:return list.OrderBy(f=>Done(f)?1.0:f.videos.Count(e=>e.seen)/(double)Math.Max(1,f.videos.Count)).ToList();
   case 4:return list.OrderByDescending(f=>Stamp(f,true)).ToList();
   case 5:return list.OrderByDescending(f=>Num(f.Pref("rate"))).ThenBy(Display).ToList();
   case 6:return list.OrderBy(Saga).ThenBy(f=>Num(Guide(f,5))).ThenBy(f=>f.releaseInfo).ToList();
   default:return list.OrderByDescending(f=>Stamp(f,false)).ToList();
  }
 }
 static Bitmap FitPoster(Image im){
  if(im.Width<=im.Height)return new Bitmap(im);
  var b=new Bitmap(300,450);using(var g=Graphics.FromImage(b)){
   int w=im.Height*2/3;g.DrawImage(im,new Rectangle(0,0,300,450),new Rectangle((im.Width-w)/2,0,w,im.Height),GraphicsUnit.Pixel);
  }return b;
 }
 static void DarkCombo(ComboBox b){
  b.DrawMode=DrawMode.OwnerDrawFixed;b.ItemHeight=25;
  b.DrawItem+=(o,e)=>{
   if(e.Index<0)return;
   using(var back=new SolidBrush((e.State&DrawItemState.Selected)!=0?band:panel))e.Graphics.FillRectangle(back,e.Bounds);
   TextRenderer.DrawText(e.Graphics,b.Items[e.Index].ToString(),b.Font,e.Bounds,ink,TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine);
  };
 }
 ComboBox SelectBox(string[] opts,int index,int w,Action<int> change){
  var b=new ComboBox{Width=w,BackColor=panel,ForeColor=ink,FlatStyle=FlatStyle.Flat,DropDownStyle=ComboBoxStyle.DropDownList,Margin=new Padding(3,8,3,3)};
  DarkCombo(b);b.Items.AddRange(opts);b.SelectedIndex=Math.Max(0,Math.Min(index,opts.Length-1));b.SelectionChangeCommitted+=(s,e)=>change(b.SelectedIndex);return b;
 }
 FlowLayoutPanel Row(int h=48){
  var r=new FlowLayoutPanel{Width=708,Height=h,WrapContents=false};body.Controls.Add(r);body.SetFlowBreak(r,true);return r;
 }
 FlowLayoutPanel Tools(){
  var r=Row();
  var q=new TextBox{AccessibleName="Buscar en la biblioteca",Width=105,Text=localQuery,BackColor=panel,ForeColor=ink,Margin=new Padding(3,10,3,3)};
  r.Controls.Add(q);
  Action search=()=>{localQuery=q.Text.Trim();Home();};
  q.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;search();}};
  r.Controls.Add(Btn("Filtrar",66,search));r.Controls.Add(SelectBox(filters,filter,126,i=>{filter=i;localQuery=q.Text.Trim();Home();}));
  r.Controls.Add(SelectBox(sorts,sorting,145,i=>{sorting=i;localQuery=q.Text.Trim();Home();}));
  r.Controls.Add(Btn("Calendario",101,Calendar));var suggest=Btn("Recomiéndame",128,Recommend);suggest.ForeColor=mint;suggest.BackColor=selected;r.Controls.Add(suggest);
  if(localQuery!=""){var reset=Btn("× "+localQuery,210,()=>{localQuery="";Home();});body.Controls.Add(reset);body.SetFlowBreak(reset,true);}
  return r;
 }
 static string Code(Ep e){return "T"+e.season+" · E"+e.episode;}
 void Continue(Film f){
  var ep=Next(f);Detail(f);if(ep==null)return;
  int i=f.videos.Select(e=>e.season).Distinct().ToList().IndexOf(ep.season);
  if(i<0||seasonRows.Count<=i)return;
  var row=seasonRows[i];if(!expanded.Contains(ep.season))((Button)row.Controls[0]).PerformClick();
  var list=body.Controls[body.Controls.IndexOf(row)+1];
  int index=f.videos.Where(e=>e.season==ep.season).ToList().IndexOf(ep);
  if(index>=0&&list.Controls.Count>index){var target=list.Controls[index];target.BackColor=selected;body.AutoScrollPosition=new Point(0,Math.Max(0,list.Top+target.Top-86));}
 }
 readonly List<Control> seasonRows=new List<Control>();
 Film SaveNew(Film f){
  var existing=db.FirstOrDefault(z=>Key(z)==Key(f));
  if(existing!=null)return existing;
  Record(f,"añadir");db.Insert(0,f);return f;
 }
 void Accept(Film f){
  if(!preview||busy)return;
  try{f=SaveNew(f);}catch(Exception e){status.Text=e.Message;return;}
  priorHits=null;input.Clear();Detail(f);
 }
 bool MarkCardSeen(Film f){
  if(busy||!db.Contains(f)||Done(f))return false;
  var pending=f.videos.Where(ep=>!ep.seen).ToList();
  bool movie=f.videos.Count==0;
  try{Record(f,movie?"pelicula":"capitulos",movie?null:pending,true,rollbackOnError:true);}
  catch(IOException ex){status.Text=ex.Message;return false;}
  if(movie)f.seen=true;else foreach(var ep in pending)ep.seen=true;
  status.Text="✓ Visto · "+Display(f);
  return true;
 }
 void Decorate(Film f,PictureBox p){
  p.Paint+=(o,e)=>{
   if(Done(f))using(var shade=new SolidBrush(Color.FromArgb(156,0,0,0)))e.Graphics.FillRectangle(shade,p.ClientRectangle);
   string tag=Done(f)?"✓ Visto":f.videos.Any(NewEp)?"Nuevo":"";
   if(tag!=""){using(var br=new SolidBrush(mint))e.Graphics.FillRectangle(br,7,7,76,27);e.Graphics.DrawString(tag,Font,Brushes.Black,12,10);}
  };
 }
 static string When(Ep e){
  var date=e.released.Value.ToLocalTime();
  int days=(date.Date-DateTime.Today).Days;
  return date.ToString("dd/MM/yyyy")+" · "+(days==0?"hoy":days==1?"mañana":"en "+days+" días");
 }
 void Calendar(){
  Clear();body.FlowDirection=FlowDirection.TopDown;body.WrapContents=false;current=null;results=true;
  status.Text="Calendario de estrenos · Todas las categorías";
  body.Controls.Add(Btn("‹ Biblioteca",160,Home));
  var dates=db.SelectMany(f=>f.videos.Where(e=>e.released.HasValue&&e.released.Value>DateTime.UtcNow).Select(e=>new{f,e})).OrderBy(x=>x.e.released).ToList();
  if(dates.Count==0)body.Controls.Add(Txt("No hay próximos estrenos con fecha confirmada.",660,52));
  foreach(var x in dates)body.Controls.Add(Btn(When(x.e)+"    "+Display(x.f)+"    "+Code(x.e)+(x.e.episode==1?" · Estreno de temporada":""),700,()=>{tab=x.f.tab;Home();Detail(x.f);}));
 }
 static string EpisodeLabel(Film f,Ep e){
  int i=f.videos.IndexOf(e)+1;
  bool filler=Guide(f,6).Split(',').Any(range=>{var a=range.Split('-');return i>=Num(a[0])&&i<=Num(a.Last());});
  return "  "+e.episode.ToString("00")+"   "+(filler?"[Relleno] ":"")+(e.released>DateTime.UtcNow?"["+e.released.Value.ToLocalTime().ToString("dd/MM")+"] ":"")+(String.IsNullOrEmpty(e.name)?"Capítulo "+e.episode:e.name);
 }
 void More(Film f){
  if(!preview){
   var r=Row();
   r.Controls.Add(Btn(f.Pref("fav")=="1"?"★ Favorito":"☆ Favorito",119,()=>{Pref(f,"fav",f.Pref("fav")=="1"?"0":"1");Detail(f);}));
   r.Controls.Add(SelectBox(Enumerable.Range(0,11).Select(n=>n==0?"Sin nota":n+"/10").ToArray(),Num(f.Pref("rate")),103,i=>Pref(f,"rate",i.ToString())));
   r.Controls.Add(SelectBox(new[]{"Portada original","Portada IMDb","Fondo de escena"},f.Pref("art")=="imdb"?1:f.Pref("art")=="scene"?2:0,169,i=>{Pref(f,"art",new[]{"","imdb","scene"}[i]);Detail(f);}));
   if(Next(f)!=null)r.Controls.Add(Btn("▶ "+Code(Next(f)),150,()=>Continue(f)));
   if(f.tab==2)r.Controls.Add(Btn("Saga",99,()=>EditSaga(f)));
  }
  var next=f.videos.Where(e=>e.released>DateTime.UtcNow).OrderBy(e=>e.released).FirstOrDefault();
  var premiere=f.videos.Where(e=>e.released>DateTime.UtcNow&&e.episode==1).OrderBy(e=>e.released).FirstOrDefault();
  foreach(var e in new[]{next,premiere}.Where(e=>e!=null).Distinct()){
   var l=Txt((e.episode==1?"Estreno de temporada":"Próximo capítulo")+"   ·   "+Code(e)+"   ·   "+When(e),690,34);l.ForeColor=mint;body.Controls.Add(l);
  }
  if(f.tab!=2)return;
  if(!preview){
   var r=Row();r.Controls.Add(SelectBox(new[]{"Título original","Japonés","Español","Inglés"},Num(f.Pref("lang")),167,i=>{Pref(f,"lang",i.ToString());Detail(f);}));
   r.Controls.Add(Txt("Saga · "+Saga(f)+"   "+Guide(f,5),510,42));
  }
  if(Guide(f,7)!="")body.Controls.Add(Txt("Orden sugerido · "+Guide(f,7),696,48,10));
  if(!preview)foreach(var other in db.Where(x=>x!=f&&x.tab==2&&Saga(x)==Saga(f)).OrderBy(x=>Num(Guide(x,5))))
   body.Controls.Add(Btn(Guide(other,5)+"  ·  "+Display(other),685,()=>Detail(other)));
  foreach(var group in (f.extras??new List<Ep>()).GroupBy(e=>Kind(f,e))){
   var extra=group.ToList();var list=new FlowLayoutPanel{Visible=false,Width=695,Height=extra.Count*42,FlowDirection=FlowDirection.TopDown,WrapContents=false};
   var toggle=Btn("▸ "+group.Key+"  ("+extra.Count+")",695,()=>list.Visible=!list.Visible);
   body.Controls.Add(toggle);body.Controls.Add(list);
   foreach(var x in extra){
    var key="extra"+x.episode;
    var check=new DarkCheck{Text=x.name??"Especial "+x.episode,Width=680,Height=36,Checked=f.Pref(key)=="1",Enabled=!preview};
    check.CheckedChanged+=(o,e)=>Pref(f,key,check.Checked?"1":"0");list.Controls.Add(check);
   }
  }
 }
 static string Kind(Film f,Ep e){
  string s=e.name??"";
  if(Regex.IsMatch(s,"movie|film|phantom rouge|the last mission|sword of the wizard",RegexOptions.IgnoreCase))return "Películas";
  if(Regex.IsMatch(s,@"\bOVA|\bOAD|Road to Hero|Eris the Goblin",RegexOptions.IgnoreCase)||f.id=="tt4508902"&&e.episode<=14&&e.episode!=8)return "OVAs";
  return "Especiales";
 }
 void EditSaga(Film f){
  using(var form=new Form{Text="Anime · Ficha local",BackColor=bg,ForeColor=ink,Font=Font,ClientSize=new Size(575,428),StartPosition=FormStartPosition.CenterParent}){
   var boxes=new List<TextBox>();int i=0;
   foreach(string field in new[]{"Japonés","Español","Inglés","Saga","Orden en saga","Relleno · 3,6-8","Guía de visionado"}){
    var l=Txt(field,155,38,10);l.Location=new Point(12,8+i*50);form.Controls.Add(l);
    var b=new TextBox{Text=Guide(f,i+1),BackColor=panel,ForeColor=ink,Width=385,Location=new Point(170,15+i*50)};boxes.Add(b);form.Controls.Add(b);i++;
   }
   var save=Btn("Guardar",145,()=>form.DialogResult=DialogResult.OK);save.Location=new Point(410,369);form.Controls.Add(save);
   if(form.ShowDialog(this)==DialogResult.OK){for(i=0;i<7;i++)if(boxes[i].Text.Trim()!=Guide(f,i+1))Pref(f,"g"+(i+1),boxes[i].Text.Trim());Detail(f);}
  }
 }
}
