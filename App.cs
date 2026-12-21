using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
// Keep the initial WinForms scaling when WPF first decodes a poster.
[assembly: System.Windows.Media.DisableDpiAwareness]
class Catalog {public List<Hit> metas;public Catalog(){}}
class Hit {public string id,name,releaseInfo,type;public Hit(){}}
class Country {public string code;public Country(){}}
class Alias {public string name;public Country country;public Alias(){}}
class Maze {public string status; public int id; public Maze(){}}
class Client:WebClient{
public Client(){Encoding=Encoding.UTF8;}
protected override WebRequest GetWebRequest(Uri u){var req=base.GetWebRequest(u);req.Timeout=9500;return req;}
}
class Ep {public DateTime? released;public int season,episode; public string name; public bool seen; public Ep(){}}
class Film {
 public Dictionary<string,string> prefs=new Dictionary<string,string>();
 public List<Ep> extras=new List<Ep>();
 public string background,jp,es,en;
 public string Pref(string k){string v;return prefs!=null&&prefs.TryGetValue(k,out v)?v:"";}
public string id,name,poster,year,state,manual,releaseInfo; public int tab; public bool seen; public List<Ep> videos=new List<Ep>(); public Film(){}
public string Progress(){if(videos.Count==0)return seen?"Vista":"Pendiente";return videos.Count(e=>e.seen)+" / "+videos.Count+" vistos";}
}

partial class App:Form{
static string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MiVideotecaIMDb"),file=Path.Combine(dir,"biblioteca.json");
static JavaScriptSerializer json(){return new JavaScriptSerializer{MaxJsonLength=50000000};}
List<Film> db=new List<Film>();
string[] names={"Películas","Series","Anime"};
static readonly Color bg=Color.Black,panel=Color.FromArgb(18,18,18),
 ink=Color.FromArgb(245,245,245),band=Color.FromArgb(40,40,40),border=Color.FromArgb(86,86,86),
 mint=Color.FromArgb(95,231,201),accent=Color.FromArgb(95,231,201),selected=Color.FromArgb(32,32,32);
[System.Runtime.InteropServices.DllImport("dwmapi.dll")]
static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int size);
protected override void OnHandleCreated(EventArgs e){
 base.OnHandleCreated(e);
 try{int on=1;if(DwmSetWindowAttribute(Handle,20,ref on,4)!=0)DwmSetWindowAttribute(Handle,19,ref on,4);int black=0;DwmSetWindowAttribute(Handle,35,ref black,4);}catch(DllNotFoundException){}
}
class DarkCheck:CheckBox{
 public DarkCheck(){FlatStyle=FlatStyle.Flat;Cursor=Cursors.Hand;SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.ResizeRedraw,true);}
 protected override void OnPaint(PaintEventArgs e){
  using(var fill=new SolidBrush(BackColor))e.Graphics.FillRectangle(fill,ClientRectangle);
  int y=(Height-18)/2;
  using(var brush=new SolidBrush(Checked?mint:panel))e.Graphics.FillRectangle(brush,2,y,18,18);
  using(var pen=new Pen(Focused||Checked?mint:border,2))e.Graphics.DrawRectangle(pen,2,y,18,18);
  if(Checked)using(var pen=new Pen(bg,2))e.Graphics.DrawLines(pen,new[]{new Point(5,y+9),new Point(10,y+14),new Point(17,y+4)});
  TextRenderer.DrawText(e.Graphics,Text,Font,new Rectangle(29,0,Width-30,Height),ForeColor,TextFormatFlags.PreserveGraphicsClipping|TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.EndEllipsis);
 }
}
FlowLayoutPanel tabs=new FlowLayoutPanel(),body=new FlowLayoutPanel();
TextBox input=new TextBox();Button add; Label status;
int tab;bool busy;
Button Btn(string s,int w,Action action){var b=new Button{Text=s,Width=w,Height=40,FlatStyle=FlatStyle.Flat,BackColor=panel,ForeColor=ink,Cursor=Cursors.Hand};b.FlatAppearance.BorderSize=0;b.FlatAppearance.MouseOverBackColor=band;b.FlatAppearance.MouseDownBackColor=selected;b.Click+=(o,e)=>action();return b;}
Label Txt(string s,int w,int h,float size=11){return new Label{Text=s,Width=w,Height=h,AutoEllipsis=true,TextAlign=ContentAlignment.MiddleLeft,Font=new Font("Segoe UI",size,size>12?FontStyle.Bold:FontStyle.Regular),UseMnemonic=false};}
Action placeGrid;void Clear(){placeGrid=null;while(body.Controls.Count>0)body.Controls[0].Dispose();body.AutoScrollPosition=Point.Empty;}
public App(){
Text="Frikiteca";Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);Font=new Font("Segoe UI",11);BackColor=bg;ForeColor=ink;StartPosition=FormStartPosition.CenterScreen;ClientSize=new Size(1020,760);MinimumSize=new Size(835,600);
Directory.CreateDirectory(dir);LoadLibrary();
tabs.WrapContents=false;tabs.SetBounds(24,18,550,50);Controls.Add(tabs);
for(int i=0;i<3;i++){int t=i;tabs.Controls.Add(Btn(new[]{"🎬  ","📺  ","🎌  "}[i]+names[i],170,()=>{tab=t;localQuery="";filter=0;Home();}));tabs.Controls[i].Font=new Font("Segoe UI Emoji",12);}
var search=new Panel{BackColor=panel,Anchor=AnchorStyles.Top|AnchorStyles.Left|AnchorStyles.Right};
search.SetBounds(27,84,777,40);Controls.Add(search);
input.BorderStyle=BorderStyle.None;input.ForeColor=ink;input.BackColor=panel;input.Font=new Font("Segoe UI",14);
input.SetBounds(12,7,753,28);input.Anchor=AnchorStyles.Left|AnchorStyles.Right|AnchorStyles.Top;search.Controls.Add(input);
search.Paint+=(o,e)=>{using(var pen=new Pen(input.Focused?mint:border))e.Graphics.DrawRectangle(pen,0,0,search.Width-1,search.Height-1);};
input.GotFocus+=(o,e)=>search.Invalidate();input.LostFocus+=(o,e)=>search.Invalidate();search.Click+=(o,e)=>input.Focus();
add=Btn("Buscar",166,()=>Import(null));add.BackColor=selected;add.ForeColor=mint;add.FlatAppearance.MouseOverBackColor=band;add.Location=new Point(821,84);add.Anchor=AnchorStyles.Top|AnchorStyles.Right;Controls.Add(add);AcceptButton=add;
status=Txt("",950,34,10);status.Location=new Point(25,126);status.ForeColor=mint;Controls.Add(status);
body.SetBounds(20,168,980,575);body.Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right;body.AutoScroll=true;Controls.Add(body);Resize+=(o,e)=>{if(placeGrid!=null)placeGrid();};Home();Setup();
}


static string Pic(Film f){return Path.Combine(dir,f.id+(Alt(f)?"."+f.Pref("art"):"")+".png");}
class ImdbResult {public List<ImdbTitle> d;public ImdbResult(){}}
class ImdbTitle {public Img i;public string id,qid;public ImdbTitle(){}}
class Metadata {public Details meta;public Metadata(){}}
class Details:Film {public string type,country;public string[] genres;public Details(){}}
static string FormatOf(string code){
 switch(code){
  case "tvSeries":case "tvMiniSeries":return "series";
  case "movie":case "tvMovie":case "short":case "tvShort":case "video":return "movie";
  default:throw new InvalidDataException("IMDb no confirma que sea una película o serie. Usa el enlace de la ficha principal.");
 }
}
static string ImdbFormat(string id){
 using(var c=new Client()){
  var result=json().Deserialize<ImdbResult>(c.DownloadString("https://v3.sg.media-imdb.com/suggestion/t/"+id+".json"));
  var item=(result.d??new List<ImdbTitle>()).FirstOrDefault(x=>x.id==id);
  return FormatOf(item==null?null:item.qid);
 }
}
static int Category(Details d){
 if(d==null||d.genres==null||d.genres.Length==0||(d.type!="movie"&&d.type!="series"))return -1;
 if(d.genres.Contains("Anime",StringComparer.OrdinalIgnoreCase))return 2;
 if(d.genres.Contains("Animation",StringComparer.OrdinalIgnoreCase)){
  if(String.IsNullOrWhiteSpace(d.country))return -1;
  if(d.country.Split(',').Any(c=>c.Trim().Equals("Japan",StringComparison.OrdinalIgnoreCase)))return 2;
 }
 return d.type=="series"?1:0;
}
static Details Lookup(string id,string type){
 using(var c=new Client()){
  var d=json().Deserialize<Metadata>(c.DownloadString("https://v3-cinemeta.strem.io/meta/"+type+"/"+id+".json")).meta;
  if(d==null||d.id!=id||d.type!=type||String.IsNullOrWhiteSpace(d.name))throw new InvalidDataException("No se pudo verificar la ficha de este título.");
  return d;
 }
}
static void Validate(Details d,int tab){
 int actual=Category(d);
 if(actual<0)throw new InvalidDataException("Faltan datos para confirmar la categoría. No se ha añadido el título.");
 if(tab!=actual)throw new InvalidDataException("Este título pertenece a "+new[]{"Películas","Series","Anime"}[actual]+". Añádelo desde esa pestaña.");
}
static List<Hit> Search(string q,int t){
var hits=new List<Hit>();bool ok=false;
foreach(var type in t==2?new[]{"series","movie"}:new[]{t==0?"movie":"series"}){
try{using(var c=new Client()){
var data=json().Deserialize<Catalog>(c.DownloadString("https://v3-cinemeta.strem.io/catalog/"+type+"/top/search="+Uri.EscapeDataString(q)+".json"));
foreach(var h in data.metas??new List<Hit>())if(h.id!=null&&Regex.IsMatch(h.id,@"^tt\d+$")&&h.type==type){hits.Add(h);}ok=true;
}}catch(WebException){}}
if(!ok)throw new Exception("No se pudo consultar Cinemeta. Comprueba la conexión.");
var candidates=hits.GroupBy(h=>h.id).Select(g=>g.First()).OrderByDescending(h=>String.Equals(q,h.name,StringComparison.OrdinalIgnoreCase)).ToList();
var matches=new bool[candidates.Count];
int verified=0;
Parallel.For(0,candidates.Count,new ParallelOptions{MaxDegreeOfParallelism=4},i=>{
 try{
  var h=candidates[i];
  int actual=Category(Lookup(h.id,h.type));
  if(actual>=0)System.Threading.Interlocked.Increment(ref verified);
  matches[i]=actual==t;
 }catch(WebException){}catch(InvalidDataException){}catch(ArgumentException){}
});
if(candidates.Count>0&&verified==0)throw new InvalidDataException("No se han podido verificar las categorías. Prueba con un enlace de IMDb.");
return candidates.Where((h,i)=>matches[i]).ToList();}
void Results(List<Hit> hits){priorHits=hits;preview=false;results=true;current=null;
Clear();body.FlowDirection=FlowDirection.TopDown;body.WrapContents=false;
status.Text=hits.Count==0?"Sin coincidencias verificadas en "+names[tab]+". Prueba otra pestaña o el título original.":hits.Count+" resultados   ·   Consulta la ficha o añade títulos a tu biblioteca";
body.Controls.Add(Btn("‹  Biblioteca",160,Home));
body.SuspendLayout();
foreach(var h in hits){
var row=new FlowLayoutPanel{Width=695,Height=104,WrapContents=false,BackColor=panel};
var thumb=new PictureBox{Width=60,Height=90,Margin=new Padding(8,7,10,7),BackColor=bg,SizeMode=PictureBoxSizeMode.Zoom,Cursor=Cursors.Hand};
thumb.Paint+=(o,e)=>{if(thumb.Image==null)TextRenderer.DrawText(e.Graphics,"—",Font,thumb.ClientRectangle,ink,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);};
thumb.Disposed+=(o,e)=>{if(thumb.Image!=null)thumb.Image.Dispose();};
row.Controls.Add(thumb);LoadThumbnail(h,thumb);
var label=Txt(h.name+"   ("+(h.releaseInfo??"sin fecha")+")\n"+(h.type=="movie"?"Película":"Serie")+"   ·   "+h.id,395,98);
var actions=new FlowLayoutPanel{Width=202,Height=96,Margin=new Padding(5,6,0,0),FlowDirection=FlowDirection.TopDown,WrapContents=false};
var b=Btn("Ver ficha",194,()=>Import(null,h.id,h.type));
Button save=null;save=Btn("Añadir a biblioteca",194,()=>AddResult(h,save));
save.ForeColor=mint;save.BackColor=selected;
if(db.Any(f=>f.tab==tab&&f.id==h.id)){save.Text="✓ En biblioteca";save.Enabled=false;}

actions.Controls.AddRange(new Control[]{b,save});
thumb.Click+=(o,e)=>b.PerformClick();label.Cursor=Cursors.Hand;label.Click+=(o,e)=>b.PerformClick();row.Controls.Add(label);row.Controls.Add(actions);body.Controls.Add(row);}
body.ResumeLayout();}
async void AddResult(Hit hit,Button save){
 int t=tab;
 save.Enabled=false;save.Text="Añadiendo…";
 try{
  if(!db.Any(x=>x.tab==t&&x.id==hit.id)){
   var film=await Task.Run(()=>Download(hit.id,t,hit.type));
   if(save.IsDisposed||IsDisposed)return;
   SaveNew(film);
  }
  save.Text="✓ En biblioteca";
 }catch(Exception ex){
  if(save.IsDisposed)return;
  save.Enabled=true;save.Text="Añadir a biblioteca";
  status.Text=ex is WebException?"No se pudo obtener la ficha. Revisa la conexión.":ex.Message;
 }
}
static string State(string value,List<Ep> episodes){
switch(value){
case "Ended":return "Finalizada";
case "Canceled":case "Cancelled":return "Cancelada";
case "In Development":case "In Planning":return "En desarrollo";
case "To Be Determined":return "Renovación pendiente";
case "Running":
var now=DateTime.UtcNow;
var aired=episodes.Where(e=>e.released.HasValue&&e.released.Value.ToUniversalTime()<=now).ToList();
var next=episodes.FirstOrDefault(e=>e.released.HasValue&&e.released.Value.ToUniversalTime()>now);
if(next!=null&&aired.Count==0)return "Próximo estreno";
if(next!=null&&next.season>aired.Last().season)return "A la espera de nueva temporada";
if((next!=null&&next.released.Value.ToUniversalTime()<now.AddDays(15))||aired.Any(e=>e.released.Value.ToUniversalTime()>now.AddDays(-14)))return "En emisión";
return next==null?"Activa sin fecha anunciada":"En pausa";
default:return "Sin confirmar";}}
void StateBox(Film f,Panel head){
var combo=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList,Width=360,Location=new Point(330,132),BackColor=panel,ForeColor=ink,FlatStyle=FlatStyle.Flat};
DarkCombo(combo);combo.Items.AddRange(new object[]{"Auto · "+(f.state??"Pulsa Actualizar"),"En emisión","A la espera de nueva temporada","Renovación pendiente","Finalizada","Cancelada","En pausa"});
combo.SelectedIndex=Math.Max(0,combo.Items.IndexOf(f.manual??""));
combo.SelectedIndexChanged+=(o,e)=>{f.manual=combo.SelectedIndex==0?null:combo.Text;Record(f,"estado");};head.Controls.Add(combo);}
static Film Download(string id,int t,string kind=null,bool poster=true){
using(var c=new Client()){c.Encoding=Encoding.UTF8;
string format=ImdbFormat(id);
if(kind!=null&&kind!=format)throw new InvalidDataException("La ficha no coincide con IMDb. Prueba con el enlace del título.");
var details=Lookup(id,format);
Validate(details,t);
Film f=new Film{id=id,name=details.name,year=details.year,releaseInfo=details.releaseInfo,poster=details.poster,videos=details.videos,tab=t};
f.background=details.background;
if(t==2&&format=="series")f.extras=(f.videos??new List<Ep>()).Where(x=>x.season==0&&x.episode>0).GroupBy(x=>x.episode).Select(x=>x.First()).OrderBy(x=>x.episode).ToList();
f.videos=(f.videos??new List<Ep>()).Where(x=>x.season>0&&x.episode>0).GroupBy(x=>new{x.season,x.episode}).Select(g=>g.First()).OrderBy(x=>x.season).ThenBy(x=>x.episode).ToList();
if(format=="movie")f.videos.Clear();
if(format=="series"&&f.videos.Count==0)throw new Exception("No hay capítulos disponibles para esta serie.");
try{
if(f.videos.Count>0)try{var m=json().Deserialize<Maze>(c.DownloadString("https://api.tvmaze.com/lookup/shows?imdb="+id));f.state=State(m.status,f.videos);
if(t==2&&!guide.ContainsKey(id))try{
 var aliases=json().Deserialize<List<Alias>>(c.DownloadString("https://api.tvmaze.com/shows/"+m.id+"/akas")).Where(x=>x.country!=null&&!String.IsNullOrEmpty(x.name)).ToList();
 f.jp=aliases.Where(x=>x.country.code=="JP").OrderByDescending(x=>x.name.Any(ch=>ch>12287)).Select(x=>x.name).FirstOrDefault();
 f.es=aliases.Where(x=>x.country.code=="ES"||x.country.code=="MX").Select(x=>x.name).FirstOrDefault();
 f.en=aliases.Where(x=>x.country.code=="US"||x.country.code=="GB").Select(x=>x.name).FirstOrDefault();
}catch{}}catch{f.state=null;}
if(poster)FetchPoster(f);}catch{}
return f;}}
static byte[] PosterBytes(string id){
if(!Regex.IsMatch(id,@"^tt[0-9]+$"))throw new InvalidDataException();
using(var c=new Client())return c.DownloadData("https://images.metahub.space/poster/small/"+id+"/img");
}
async void LoadThumbnail(Hit h,PictureBox box){
 await slots.WaitAsync();
 try{
  if(box.IsDisposed)return;
  var image=await Task.Run(()=>{
   var path=Pic(new Film{id=h.id});
   if(File.Exists(path))try{using(var cached=Image.FromFile(path))return new Bitmap(cached);}catch{}
   using(var ms=new MemoryStream(PosterBytes(h.id))){
    var decoder=BitmapDecoder.Create(ms,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
    var encoder=new PngBitmapEncoder();encoder.Frames.Add(decoder.Frames[0]);
    using(var buffer=new MemoryStream()){
     encoder.Save(buffer);buffer.Position=0;
     using(var original=Image.FromStream(buffer))return new Bitmap(original);
    }
   }
  });
  if(box.IsDisposed)image.Dispose();else box.Image=image;
 }catch{}finally{slots.Release();}
}
static void FetchPoster(Film f){
using(var ms=new MemoryStream(ArtBytes(f))){
var dec=BitmapDecoder.Create(ms,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
var enc=new PngBitmapEncoder();enc.Frames.Add(dec.Frames[0]);using(var stream=File.Create(Pic(f)))enc.Save(stream);}
}
static readonly System.Threading.SemaphoreSlim slots=new System.Threading.SemaphoreSlim(3);
async void RestorePoster(Film f,PictureBox p){
await slots.WaitAsync();
try{
if(p.IsDisposed)return;
await Task.Run(()=>FetchPoster(f));
if(!p.IsDisposed)using(var im=Image.FromFile(Pic(f)))p.Image=FitPoster(im);
}catch{}finally{slots.Release();}
}
async void Import(Film old,string chosen=null,string kind=null){
if(busy)return;
var match=Regex.Match(chosen??(old==null?input.Text.Trim():old.id),@"^(?:(?:https?://)?(?:[\w-]+\.)*imdb\.com/(?:[a-z-]+/)?title/)?(tt\d{5,12})(?:[/?#].*)?$",RegexOptions.IgnoreCase);
var q=input.Text.Trim();if(!match.Success&&(q.Length==0||q.Contains("://"))){status.Text="Escribe un título o pega un enlace de IMDb válido.";return;}
string id=match.Groups[1].Value.ToLowerInvariant();int t=tab;
var prev=db.FirstOrDefault(x=>x.id==id&&x.tab==t);
if(prev!=null&&old==null){input.Clear();Detail(prev);return;}
busy=true;add.Enabled=input.Enabled=tabs.Enabled=false;status.Text="Comprobando título y categoría…";
try{if(!match.Success){Results(await Task.Run(()=>Search(q,t)));return;}
Film f=await Task.Run(()=>Download(id,t,kind??(old==null?null:old.videos.Count>0?"series":"movie")));
if(old==null){if(chosen==null)priorHits=null;preview=true;Detail(f);return;}
if(old!=null){if(old.videos.Any(e=>!f.videos.Any(v=>v.season==e.season&&v.episode==e.episode)))throw new Exception("La ficha recibida está incompleta. Se conserva la anterior.");Keep(f,old);f.manual=old.manual;f.state=f.state??old.state;f.seen=old.seen;foreach(var e in f.videos)e.seen=old.videos.Any(x=>x.season==e.season&&x.episode==e.episode&&x.seen);if(!db.Remove(old))return;}
db.Insert(0,f);Record(f,"actualizar");Detail(f);
}catch(Exception ex){status.Text=ex is WebException?"No se pudo obtener la ficha. Revisa la conexión, el enlace y la pestaña.":ex.Message;}
finally{busy=false;add.Enabled=input.Enabled=tabs.Enabled=true;}}
PictureBox Cover(Film f,int w,int h){var p=new PictureBox{Width=w,Height=h,BackColor=panel,SizeMode=PictureBoxSizeMode.Zoom};
try{using(var im=Image.FromFile(Pic(f)))p.Image=FitPoster(im);}catch{RestorePoster(f,p);p.Paint+=(o,e)=>{if(p.Image==null)e.Graphics.DrawString(f.name,Font,Brushes.White,new RectangleF(10,25,w-20,h-30));};}
p.Disposed+=(o,e)=>{if(p.Image!=null)p.Image.Dispose();};return p;}
void Home(){preview=false;priorHits=null;results=false;current=null;Clear();body.FlowDirection=FlowDirection.LeftToRight;body.WrapContents=true;
for(int i=0;i<3;i++){tabs.Controls[i].BackColor=i==tab?selected:panel;tabs.Controls[i].ForeColor=i==tab?accent:ink;var style=((Button)tabs.Controls[i]).FlatAppearance;style.BorderColor=mint;style.BorderSize=i==tab?1:0;}
status.Text="Escribe un título o pega un enlace de IMDb   ·   "+names[tab]+"   ·   "+db.Count(x=>x.tab==tab)+" en la biblioteca";
body.SuspendLayout();body.FlowDirection=FlowDirection.TopDown;body.WrapContents=false;
var items=Filtered();var toolbar=Tools();
var cards=new Dictionary<Film,Panel>();
var empty=Txt("Sin títulos con esta selección",650,65,16);
empty.Visible=items.Count==0;body.Controls.Add(empty);
foreach(var f in items){
var card=new Panel{Size=new Size(172,f.videos.Count>0?382:336),Margin=new Padding(8),BackColor=panel};
var title=Txt(Display(f)+(String.IsNullOrEmpty(f.releaseInfo)?"":" ("+f.releaseInfo+")"),158,49);title.Location=new Point(7,255);
var prog=Txt(f.Progress()+Score(f),158,28,10);prog.Location=new Point(7,304);prog.ForeColor=mint;
if(f.videos.Count>0){var st=Txt(f.manual??f.state??"Pulsa Actualizar",158,46,9);st.Location=new Point(7,330);st.ForeColor=accent;card.Controls.Add(st);}var image=Cover(f,172,254);Decorate(f,image);card.Controls.AddRange(new Control[]{image,title,prog});MouseEventHandler activate=(sender,e)=>{
 var target=(Control)sender;
 if(!target.ClientRectangle.Contains(e.Location))return;
 if(e.Button==MouseButtons.Left)Detail(f);
 else if(e.Button==MouseButtons.Right&&MarkCardSeen(f)){
  prog.Text=f.Progress()+Score(f);
  image.Invalidate();
  // Only these filters and sort orders depend on the viewing history.
  if(filter!=2&&filter!=4&&sorting!=3&&sorting!=4)return;
  var next=Filtered().Where(cards.ContainsKey).ToList();
  if(items.SequenceEqual(next))return;
  int offset=-body.AutoScrollPosition.Y;
  body.SuspendLayout();
  try{
   foreach(var removed in items.Except(next)){
    cards[removed].Dispose();cards.Remove(removed);
   }
   items=next;
   empty.Visible=items.Count==0;
   placeGrid();
  }finally{body.ResumeLayout(true);}
  if(-body.AutoScrollPosition.Y!=offset)body.AutoScrollPosition=new Point(0,offset);
 }
};
foreach(Control c in card.Controls){c.Cursor=Cursors.Hand;c.MouseUp+=activate;}
card.MouseUp+=activate;cards.Add(f,card);}
var grid=new Panel{Margin=Padding.Empty};
body.Controls.Add(grid);
placeGrid=()=>{
 if(grid.IsDisposed)return;
 int w=Math.Max(700,body.Width-25),x=0,y=0,h=0;
 int extra=Math.Min(150,Math.Max(0,w-711));
 toolbar.Width=708+extra;
 toolbar.Controls[0].Width=105+extra/2;
 toolbar.Controls[2].Width=126+extra/6;
 toolbar.Controls[3].Width=145+extra/6;
 toolbar.Controls[5].Width=128+extra/6;
 toolbar.Margin=new Padding(Math.Max(3,w-toolbar.Width),3,0,3);
 grid.SuspendLayout();
 foreach(Control l in grid.Controls.OfType<Label>().ToArray())l.Dispose();
 for(int i=0;i<cards.Count;i++){
  if(sorting==6&&tab==2&&(i==0||Saga(items[i])!=Saga(items[i-1]))){
   y+=h;h=0;x=0;
   var caption=Txt(Saga(items[i]),w-20,38,13);caption.ForeColor=mint;caption.Location=new Point(8,y);grid.Controls.Add(caption);y+=42;
  }
  var card=cards[items[i]];if(x+188>w){y+=h;h=0;x=0;}
  if(card.Parent!=grid)grid.Controls.Add(card);
  card.Location=new Point(x+8,y+8);x+=188;h=Math.Max(h,card.Height+16);
 }
 grid.Size=new Size(w,Math.Max(1,y+h));grid.ResumeLayout();
};
placeGrid();body.ResumeLayout(true);}
readonly HashSet<int> expanded=new HashSet<int>();
void Detail(Film f){
bool same=current!=null&&Key(current)==Key(f);
int offset=same?-body.AutoScrollPosition.Y:0;
if(!same)expanded.Clear();
preview=!db.Contains(f);results=preview;current=f;
Clear();body.FlowDirection=FlowDirection.TopDown;body.WrapContents=false;status.Text=names[tab]+"   /   "+f.name+"     ·     Cinemeta · TVmaze";
var bar=new FlowLayoutPanel{Width=700,Height=50};bar.Controls.Add(Btn(preview&&priorHits!=null?"‹ Resultados":"‹ Biblioteca",145,()=>{if(preview&&priorHits!=null)Results(priorHits);else Home();}));
if(preview){var save=Btn("＋ Añadir a biblioteca",240,()=>Accept(f));save.ForeColor=mint;save.BackColor=selected;bar.Controls.Add(save);}else{
bar.Controls.Add(Btn("Actualizar",125,()=>Import(f)));
bar.Controls.Add(Btn("Quitar",100,()=>{if(!busy&&MessageBox.Show("¿Quitar "+f.name+" y su progreso?","Frikiteca",MessageBoxButtons.YesNo)==DialogResult.Yes){db.Remove(f);Record(f,"quitar");Home();}}));}body.Controls.Add(bar);
var head=new Panel{Width=700,Height=194};head.Controls.Add(Cover(f,120,180));var title=Txt(Display(f)+(String.IsNullOrEmpty(f.releaseInfo)?"":" ("+f.releaseInfo+")"),545,82,18);title.Location=new Point(145,4);head.Controls.Add(title);
seasonRows.Clear();var groups=f.videos.GroupBy(e=>e.season).ToList();
var info=Txt(groups.Count==0?"Película":groups.Count+(groups.Count==1?" temporada":" temporadas")+"   ·   "+f.videos.Count+(f.videos.Count==1?" capítulo":" capítulos"),535,36);info.Location=new Point(145,89);head.Controls.Add(info);
var progress=Txt(f.Progress(),520,38,13);progress.ForeColor=mint;progress.Location=new Point(145,127);progress.Width=180;head.Controls.Add(progress);if(groups.Count>0&&!preview)StateBox(f,head);if(preview){progress.Width=530;progress.Text=f.state??"Vista previa";}body.Controls.Add(head);
More(f);
if(preview&&groups.Count==0)return;
if(groups.Count==0){var seen=new DarkCheck{Text="Película vista",Checked=f.seen,Width=300,Height=44};seen.CheckedChanged+=(o,e)=>{f.seen=seen.Checked;progress.Text=f.Progress();Record(f,"pelicula",null,f.seen);};body.Controls.Add(seen);return;}
body.SuspendLayout();
foreach(var g in groups){
 var row=new FlowLayoutPanel{Width=697,Height=47,BackColor=panel,WrapContents=false};
 var list=new FlowLayoutPanel{Width=697,Height=0,Margin=Padding.Empty,Visible=false,
  FlowDirection=FlowDirection.TopDown,WrapContents=false};
 var checks=new Dictionary<Ep,CheckBox>();
 bool syncing=false;
 Action toggle=null;
 var open=Btn("",420,()=>toggle());
 open.TextAlign=ContentAlignment.MiddleLeft;
 open.Padding=new Padding(14,0,0,0);
 var all=new DarkCheck{Text="Temporada vista",Width=230,Height=40};
 seasonRows.Add(row);row.Controls.Add(open);if(!preview)row.Controls.Add(all);
 body.Controls.Add(row);body.Controls.Add(list);
 Action sync=()=>{
  syncing=true;
  int count=g.Count(x=>x.seen);
  bool shown=expanded.Contains(g.Key);
  open.Text=(shown?"▼   ":"▶   ")+"Temporada "+g.Key+"       "+count+" / "+g.Count();
  open.ForeColor=shown?mint:ink;
  all.Checked=count==g.Count();
  progress.Text=f.Progress();
  foreach(var pair in checks){
   pair.Value.Checked=pair.Key.seen;
   pair.Value.ForeColor=pair.Key.seen?mint:ink;
   pair.Value.Font=pair.Key.seen?strike:Font;
  }
  syncing=false;
 };
 all.CheckedChanged+=(o,e)=>{
  if(syncing)return;
  foreach(var x in g)x.seen=all.Checked;
  sync();Record(f,"capitulos",g,all.Checked);
 };
 Action display=()=>{
  bool shown=expanded.Contains(g.Key);
  if(shown&&list.Controls.Count==0){
   list.SuspendLayout();
   foreach(var x in g){
    if(preview){var line=Txt(EpisodeLabel(f,x),650,38,10);line.Margin=new Padding(35,0,0,0);list.Controls.Add(line);continue;}
    var ch=new DarkCheck{Text=EpisodeLabel(f,x),
     Width=650,Height=38,Margin=new Padding(35,0,0,0),UseMnemonic=false,AutoEllipsis=true};
    checks.Add(x,ch);
    ch.CheckedChanged+=(o,e)=>{
     if(syncing)return;
     x.seen=ch.Checked;sync();Record(f,"capitulos",new[]{x},x.seen);
    };
    list.Controls.Add(ch);
   }
   list.Height=38*list.Controls.Count;
   list.ResumeLayout();
  }
  list.Visible=shown;
  sync();
 };
 toggle=()=>{
  int scroll=-body.AutoScrollPosition.Y;
  if(!expanded.Remove(g.Key))expanded.Add(g.Key);
  body.SuspendLayout();display();body.ResumeLayout(true);
  body.AutoScrollPosition=new Point(0,scroll);
 };
 display();
}
body.ResumeLayout(true);
body.AutoScrollPosition=new Point(0,offset);
}
Font strike=new Font("Segoe UI",11,FontStyle.Strikeout);
[STAThread]static void Main(string[] args){ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;Application.EnableVisualStyles();
try{
using(var mutex=new System.Threading.Mutex(true,"MiVideotecaIMDbLocal",out created)){if(created)Application.Run(new App());else MessageBox.Show("Frikiteca ya está abierta.");}
}catch(Exception e){if(args.Length>0)Console.WriteLine(e);else MessageBox.Show(e.Message);}}
static bool created;
}
