using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Diagnostics;
partial class App {
 static string Git(string path,string args,string stdin=null){
  var start=new ProcessStartInfo("git.exe","-c credential.interactive=false -c user.name=Frikiteca -c user.email=frikiteca@localhost "+args){
   WorkingDirectory=path,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,StandardOutputEncoding=Encoding.UTF8};
  start.EnvironmentVariables["GIT_TERMINAL_PROMPT"]="0";
  using(var p=Process.Start(start)){
   var output=p.StandardOutput.ReadToEndAsync();var err=p.StandardError.ReadToEndAsync();
   if(stdin!=null){var bytes=Encoding.UTF8.GetBytes(stdin);p.StandardInput.BaseStream.Write(bytes,0,bytes.Length);}
   p.StandardInput.Close();
   if(!p.WaitForExit(35000)){p.Kill();throw new TimeoutException();}
   if(p.ExitCode!=0)throw new IOException(err.Result);
   return output.Result.Trim();
  }
 }
 static List<Cambio> Exchange(string root,string url,List<Cambio> local){
  var folder=Path.Combine(root,"Frikiteca-git");
  Directory.CreateDirectory(folder);
  if(!File.Exists(Path.Combine(folder,"HEAD")))Git(folder,"init --bare .");
  for(int attempt=0;;attempt++){
   Git(folder,"fetch --no-tags "+url+" refs/heads/datos");
   var parent=Git(folder,"rev-parse FETCH_HEAD");
   var incoming=json().Deserialize<List<Cambio>>(Git(folder,"show "+parent+":historial.json"));
   var merged=Merge(incoming,local);
   if(merged.Count==incoming.Count)return merged;
   var blob=Git(folder,"hash-object -w --stdin",json().Serialize(merged));
   var tree=Git(folder,"mktree","100644 blob "+blob+"\thistorial.json\n");
   var commit=Git(folder,"commit-tree "+tree+" -p "+parent+" -m Sincronizar");
   try{Git(folder,"push "+url+" "+commit+":refs/heads/datos");return merged;}
   catch(IOException){if(attempt>=1)throw;}
  }
 }

 [System.Runtime.InteropServices.DllImport("user32.dll")]
 static extern bool IsProcessDPIAware();
 static void RightClick(System.Windows.Forms.Control target){
  typeof(System.Windows.Forms.Control).GetMethod("OnMouseUp",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)
   .Invoke(target,new object[]{new System.Windows.Forms.MouseEventArgs(System.Windows.Forms.MouseButtons.Right,1,5,5,0)});
 }
 static void CheckCardRefresh(App a){
  a.tab=0;a.filter=0;a.sorting=3;
  var one=a.SaveNew(new Film{tab=0,id="tt1000200",name="A"});
  var two=a.SaveNew(new Film{tab=0,id="tt1000201",name="B"});
  a.db=new List<Film>{one,two};
  using(var b=new System.Drawing.Bitmap(40,60))foreach(var f in a.db)b.Save(Pic(f),System.Drawing.Imaging.ImageFormat.Png);
  a.Home();
  var grid=a.body.Controls[a.body.Controls.Count-1];
  var first=grid.Controls[0];var other=grid.Controls[1];
  var poster=first.Controls.OfType<System.Windows.Forms.PictureBox>().Single();
  var original=poster.Image;
  RightClick(poster);
  if(grid.IsDisposed||other.IsDisposed||poster.Image!=original||first.Left<=other.Left||!Done(one))throw new Exception("Reordenación sin recargar");
  a.sorting=0;a.Home();grid=a.body.Controls[a.body.Controls.Count-1];
  first=grid.Controls[a.Filtered().IndexOf(one)];other=grid.Controls[a.Filtered().IndexOf(two)];var pos=first.Location;
  RightClick(other);
  if(!Done(two)||first.IsDisposed||other.IsDisposed||pos!=first.Location)throw new Exception("Actualización local");
  var series=a.SaveNew(new Film{tab=1,id="tt1000202",name="C",videos=new List<Ep>{new Ep{season=1,episode=1,seen=true},new Ep{season=1,episode=2}}});
  using(var b=new System.Drawing.Bitmap(40,60))b.Save(Pic(series),System.Drawing.Imaging.ImageFormat.Png);
  a.tab=1;a.filter=2;a.Home();grid=a.body.Controls[a.body.Controls.Count-1];
  RightClick(grid.Controls[0]);
  if(grid.IsDisposed||grid.Controls.Count!=0||!Done(series))throw new Exception("Filtro en curso");
 }
 static void CheckRecommendations(){
  string[] p={"","","","","","","","","0","1"};
  var seed=new Pick("tt1111111","Referencia",2){genres=new[]{"Action","Fantasy"},rate=10,owned=true,done=true,studio="madhouse",year=2020};
  var match=new Pick("tt2222222","Cercana",2){genres=new[]{"Action","Fantasy"},studio="madhouse",imdb=8,votes=25000,year=2022,minutes=24,series=true,count=12,full=true,ended=true};
  var other=new Pick("tt3333333","Otra",2){genres=new[]{"Drama"},imdb=8,votes=180000,minutes=95};
  var local=new Pick("tt4444444","Guardada",2){owned=true,minutes=92};
  var all=new List<Pick>{seed,match,other,local};
  if(Suggestions(all,p,0,4,null).First()!=match||Suggestions(all,p,1,4,null).Count!=2||Suggestions(all,p,2,4,seed).First()!=match||
     Suggestions(all,p,3,4,null).Single()!=match||Suggestions(all,p,4,4,null).Single()!=local)throw new Exception("Modos");
  var pending=new Pick("tt1111112","Pendiente",2){genres=seed.genres,series=true,owned=true,opinion=1,rate=10,fav=true};
  var pool=new List<Pick>{match,pending};
  Suggestions(new List<Pick>{match},p,0,4,null);
  int baseline=match.score;string reason=match.why;
  Suggestions(pool,p,0,4,null);
  if(match.score!=baseline||match.why!=reason)throw new Exception("Influencia de pendientes");
  pending.started=true;Suggestions(pool,p,0,4,null);
  if(match.score<=baseline||!match.why.Contains(pending.name))throw new Exception("Primer capítulo");
  pending.rate=1;Suggestions(pool,p,0,4,null);
  if(match.score>=baseline)throw new Exception("Prioridad de la nota");
  int low=match.score;
  pending.fav=false;pending.opinion=-1;Suggestions(pool,p,0,4,null);
  if(match.score!=low)throw new Exception("Favorito negativo");
  foreach(int rating in new[]{0,5}){
   pending.fav=true;pending.rate=rating;pending.opinion=1;
   Suggestions(pool,p,0,4,null);
   if(match.score!=baseline||match.why!=reason)throw new Exception("Neutralidad");
  }
  pending.fav=false;
  int last=0;
  foreach(int rating in new[]{1,3,5,6,7,9}){
   pending.rate=rating;Suggestions(pool,p,0,4,null);
   if(match.score<=last)throw new Exception("Escala de notas");
   last=match.score;
  }
  pending.done=true;pending.opinion=0;Suggestions(pool,p,0,4,null);
  if(match.score!=last||match.why!="Por tu interés en Pendiente")throw new Exception("Progreso o explicación");
  pending.fav=true;Suggestions(pool,p,0,4,null);
  if(match.score<=last)throw new Exception("Favorito positivo");
  Suggestions(all,p,0,4,null);
  var shortFilm=new Pick("tt5555555","Corto",0){minutes=51,genres=new[]{"Short"},imdb=8,votes=1234};
  var animated=new Pick("tt6666666","Anime breve",2){minutes=40,genres=new[]{"Animation"},imdb=8,votes=1234};
  for(int mode=0;mode<5;mode++){
   var doc=new Pick("tt0000111","Documental",0){genres=new[]{"Biography","Documentary"},minutes=85,owned=mode==4,imdb=8.6,votes=1234};
   if(doc.Accept(p,mode,1,""))throw new Exception("Documental recomendado");
   doc.series=true;doc.tab=1;doc.minutes=24;
   if(doc.Accept(p,mode,2,""))throw new Exception("Docuserie recomendada");
   shortFilm.owned=animated.owned=mode==4;
   if(shortFilm.Accept(p,mode,1,"")||animated.Accept(p,mode,4,""))throw new Exception("Corto recomendado");
  }
  var feature=new Pick("tt7777777","Película",0){minutes=89};
  int mixed=ToggleCategory(1,1);
  if(mixed!=3||ToggleCategory(mixed,2)!=0||ToggleCategory(mixed,0)!=2||ToggleCategory(4,-1)!=0||!feature.Accept(p,0,mixed,"")||match.Accept(p,0,mixed,"")||!match.Accept(p,0,0,""))throw new Exception("Categorías combinadas");
  if(!feature.Accept(p,0,1,"")||!match.Accept(p,0,4,""))throw new Exception("Duración por formato");
  p[4]="30";if(feature.Accept(p,0,1,""))throw new Exception("Minutos configurados");p[4]="";
  int positive=match.score;seed.rate=1;Suggestions(all,p,0,4,null);
  if(match.score>=positive||match.score>=other.score)throw new Exception("Notas bajas");
  match.opinion=-1;if(Suggestions(all,p,0,4,null).Contains(match))throw new Exception("Rechazado");
  match.opinion=0;
  string[] strict={"7,5","15000","2021","2023","25","12","Acción","Drama","1","1"};
  if(!match.Accept(strict,0,4,"")||match.Accept(strict,0,1,""))throw new Exception("Filtros");
  string[] failures={"8.5","26000","2023","2021","23","11","Terror","Fantasía"};
  for(int i=0;i<8;i++){var fail=(string[])strict.Clone();fail[i]=failures[i];if(match.Accept(fail,0,4,""))throw new Exception("Filtro "+i);}
  match.ended=false;if(match.Accept(strict,0,4,""))throw new Exception("En emisión");
  match.tab=1;match.Rank(all,null);int separate=match.score;seed.rate=10;match.Rank(all,null);
  if(separate!=match.score)throw new Exception("Mezcla de perfiles");
 }
 static void CheckPoster(App app,Film film){
  var bounds=app.Bounds;
  var dpi=IsProcessDPIAware();
  System.Threading.Tasks.Task.Run(()=>{
   using(var ms=new MemoryStream()){
    using(var b=new System.Drawing.Bitmap(300,450))b.Save(ms,System.Drawing.Imaging.ImageFormat.Png);
    ms.Position=0;
    var decoder=System.Windows.Media.Imaging.BitmapDecoder.Create(ms,System.Windows.Media.Imaging.BitmapCreateOptions.None,System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
    var encoder=new System.Windows.Media.Imaging.PngBitmapEncoder();
    encoder.Frames.Add(decoder.Frames[0]);
    using(var output=File.Create(Pic(film)))encoder.Save(output);
   }
  }).Wait();
  app.Detail(film);
  if(dpi!=IsProcessDPIAware()||bounds!=app.Bounds)throw new Exception("La portada alteró la escala o el tamaño");
 }
 static void CheckCategories(){
  var examples=new[]{
   new Details{type="movie",genres=new[]{"Drama"}},
   new Details{type="series",genres=new[]{"Animation"},country="United States"},
   new Details{type="movie",genres=new[]{"Animation"},country="Japan, United States"},
   new Details{type="series",genres=new[]{"Animation"},country="Japan"},
   new Details{type="series",genres=new[]{"Animation"}},
   new Details{type="movie"}};
  int[] expected={0,1,2,2,-1,-1};
  for(int i=0;i<examples.Length;i++)for(int t=0;t<3;t++){
   bool allowed=true;
   try{Validate(examples[i],t);}catch(InvalidDataException){allowed=false;}
   if(allowed!=(expected[i]==t))throw new Exception("Error de categoría");
  }
  if(FormatOf("tvMiniSeries")!="series"||FormatOf("movie")!="movie")throw new Exception("Error de formato");
 }
 static void CheckLibrary(App a){
  var original=a.db;
  var finished=new Film{tab=1,id="tt1000001",name="Final",videos=new List<Ep>{new Ep{seen=true}}};
  var start=new Film{tab=1,id="tt1000002",name="Inicio",videos=new List<Ep>{new Ep()}};
  var half=new Film{tab=1,id="tt1000003",name="Mitad",videos=new List<Ep>{new Ep{seen=true},new Ep()}};
  int oldTab=a.tab,oldSort=a.sorting;
  a.db=new List<Film>{finished,start,half};a.tab=1;a.sorting=3;
  if(!a.Filtered().SequenceEqual(new[]{start,half,finished}))throw new Exception("Orden por progreso");
  a.db=original;a.tab=oldTab;a.sorting=oldSort;
  var f=new Film{id="tt2098220",tab=2,name="Hunter X Hunter",extras=new List<Ep>{new Ep{episode=1,name="Phantom Rouge"}}};
  for(int n=1;n<=16;n++)f.videos.Add(new Ep{season=1,episode=n,name="Test",seen=n==1});
  f.videos.Add(new Ep{season=2,episode=1,released=DateTime.UtcNow.AddDays(10)});
  int before=a.log.Count;
  using(var image=new System.Drawing.Bitmap(40,60))image.Save(Pic(f),System.Drawing.Imaging.ImageFormat.Png);
  a.Detail(f);
  if(!a.preview||a.log.Count!=before||a.db.Contains(f))throw new Exception("Alta sin confirmar");
  if(Next(f).episode!=2||!EpisodeLabel(f,f.videos[12]).Contains("Relleno"))throw new Exception("Guía");
  var changes=new List<Cambio>{
   new Cambio{titulo=Key(f),accion="añadir",ficha=f},
   new Cambio{titulo=Key(f),accion="perfil",texto="rate=9"},
   new Cambio{titulo=Key(f),accion="perfil",texto="fav=1"},
   new Cambio{titulo=Key(f),accion="perfil",texto="extra1=1"},
   new Cambio{titulo=Key(f),accion="actualizar",ficha=f}};
  var copy=Replay(changes).Single();
  if(copy.Pref("rate")!="9"||copy.Pref("fav")!="1"||copy.Pref("extra1")!="1"||!copy.videos[0].seen)throw new Exception("Preferencias");
  a.Home();
  foreach(int width in new[]{780,980,1400}){
   a.body.Width=width;a.placeGrid();a.body.PerformLayout();
   var bar=a.body.Controls[0];bar.PerformLayout();
   if(bar.Right!=width-25||bar.Controls[5].Right>bar.Width)throw new Exception("Barra de biblioteca "+width+" "+bar.Right);
  }
 }
 static void CheckPrivateSync(){
  var user=new Dictionary<string,object>{{"login","test-user"},{"id",12}};
  var meta=new Dictionary<string,object>{{"owner",user},{"id",456},{"private",true},{"fork",false},{"full_name","test-user/Frikiteca-Data"}};
  if(DataPath(user,meta)!="repositories/456/")throw new Exception("Ruta privada");
  Action reject=()=>{
   try{DataPath(user,meta);}catch(InvalidDataException){return;}
   throw new Exception("Destino de datos no autorizado");
  };
  meta["private"]=false;reject();meta["private"]=true;
  meta["fork"]=true;reject();meta["fork"]=false;
  meta["full_name"]="test-user/Frikiteca";reject();meta["full_name"]="test-user/Frikiteca-Data";
  meta["owner"]=new Dictionary<string,object>{{"id",13}};reject();
 }
 [STAThread] public static void Check(){
  CheckCategories();CheckRecommendations();CheckPrivateSync();
  var path=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(path);
  Git(path,"init -b datos .");
  File.WriteAllText(Path.Combine(path,"historial.json"),"[]");
  Git(path,"add historial.json");Git(path,"commit -m inicio");Git(path,"switch --orphan main");
  var url=new Uri(path).AbsoluteUri;
  dir=Path.Combine(path,"a");file=Path.Combine(dir,"biblioteca.json");
  var f=new Film{id="tt1000000",tab=1,name="Prueba de sincronización",videos=new List<Ep>{new Ep{season=1,episode=1},new Ep{season=1,episode=2}}};
  Directory.CreateDirectory(dir);File.WriteAllText(file,json().Serialize(new[]{f}));
  using(var a=new App()){
   CheckLibrary(a);CheckPoster(a,f);
   var local=Exchange(dir,url,a.log);
   var other=Path.Combine(path,"b");
   var b=Exchange(other,url,new List<Cambio>());
   a.Record(f,"capitulos",f.videos.Take(1),true);
   b.Add(new Cambio{uid="2",utc=DateTime.UtcNow.ToString("o"),titulo=Key(f),accion="capitulos",capitulos=new[]{"1/2"},visto=true});
   Exchange(other,url,b);
   var done=Exchange(dir,url,a.log);
   var check=Replay(Exchange(other,url,b)).Single();
   Console.WriteLine(check.name+" "+check.Progress());
   if(check.videos.Any(e=>!e.seen)||done.Count!=3)throw new Exception();
   Persist(done);
  }
  using(var a=new App()){
   var n=a.db.Single();a.Record(n,"capitulos",n.videos,false);
   var after=Replay(Exchange(dir,url,a.log)).Single();
   Console.WriteLine(after.Progress());if(after.videos.Any(e=>e.seen))throw new Exception();
   a.Record(n,"quitar");if(Replay(Exchange(dir,url,a.log)).Count!=0)throw new Exception();
  }
  using(var a=new App()){
   int count=a.log.Count;
   var first=new Film{tab=0,id="tt1000101",name="Iguales"};
   var second=new Film{tab=0,id="tt1000102",name="Iguales"};
   a.input.Text="Iguales";a.Results(new List<Hit>());
   a.SaveNew(first);a.SaveNew(second);a.SaveNew(first);
   if(a.log.Count!=count+2||!a.results||a.current!=null||a.input.Text!="Iguales"||
      Replay(a.log).Count(x=>x.name=="Iguales")!=2)throw new Exception("Alta desde resultados");
  }
  using(var a=new App()){
   var movie=a.db.First();
   var series=a.SaveNew(new Film{tab=2,id="tt1000103",name="Serie",videos=new List<Ep>{
    new Ep{season=1,episode=1,seen=true},new Ep{season=1,episode=2},new Ep{season=2,episode=1}}});
   int count=a.log.Count;
   a.MarkCardSeen(movie);a.MarkCardSeen(series);a.MarkCardSeen(series);a.MarkCardSeen(movie);
   var saved=Replay(a.log);
   if(a.log.Count!=count+2||!Done(movie)||!Done(series)||a.current!=null||
      !Done(saved.Single(x=>Key(x)==Key(movie)))||!Done(saved.Single(x=>Key(x)==Key(series))))throw new Exception("Clic derecho");
  }
  using(var a=new App())CheckCardRefresh(a);
  using(var a=new App()){
   int before=a.db.Count;
   var prefs=a.RecFilters();prefs[0]="8,2";
   if(!a.RecEvent("filters",json().Serialize(prefs))||!a.RecEvent("tt0000009","-1|1|1|Descartada"))throw new Exception("Opinión");
   var remoteLog=Exchange(dir,url,a.log);
   if(Replay(remoteLog).Count!=before||a.RecFilters()[0]!="8,2"||!remoteLog.Any(e=>e.titulo=="-1/tt0000009"&&e.texto=="-1|1|1|Descartada"))throw new Exception("Preferencias");
  }
  Console.WriteLine("OK");
 }
}
class Verify{[STAThread]static void Main(){try{App.Check();}catch(Exception e){Console.WriteLine(e);Environment.ExitCode=1;}}}
