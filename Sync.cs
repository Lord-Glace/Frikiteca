using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows.Forms;

class Cambio {
 public string uid, utc, titulo, accion, texto;
 public Film ficha;
 public bool visto;
 public string[] capitulos;
 public Cambio(){}
}
partial class App {
 static string Journal {get{return Path.Combine(dir,"historial-v3.json");}}
 List<Cambio> log=new List<Cambio>();
 Button cloud;
 Timer timer=new Timer();
 bool syncingCloud,closing;
 Film current;

 bool results;
 static string Key(Film f){return f.tab+"/"+f.id;}
 static string Number(Ep e){return e.season+"/"+e.episode;}
 static List<Cambio> Merge(IEnumerable<Cambio> a,IEnumerable<Cambio> b){
  return a.Concat(b).GroupBy(x=>x.uid).Select(g=>g.First()).OrderBy(x=>x.utc,StringComparer.Ordinal).ThenBy(x=>x.uid,StringComparer.Ordinal).ToList();
 }
 static List<Film> Replay(List<Cambio> events){
  var items=new List<Film>();
  foreach(var x in events){
   var f=items.FirstOrDefault(z=>Key(z)==x.titulo);
   if(x.ficha!=null){
    var n=json().Deserialize<Film>(json().Serialize(x.ficha));
    if(f!=null){
     var marks=f.videos.ToDictionary(Number,e=>e.seen);
     foreach(var e in n.videos)if(marks.ContainsKey(Number(e)))e.seen=marks[Number(e)];
     Keep(n,f);n.seen=f.seen;n.manual=f.manual;items.Remove(f);
    }else if(x.accion=="actualizar")continue;
    items.Insert(0,n);continue;
   }
   if(f==null)continue;
   switch(x.accion){
    case "perfil":SetPref(f,x.texto);break;
    case "quitar":items.Remove(f);break;
    case "estado":f.manual=x.texto;break;
    case "pelicula":f.seen=x.visto;break;
    case "capitulos":
     var keys=new HashSet<string>(x.capitulos);
     foreach(var e in f.videos)if(keys.Contains(Number(e)))e.seen=x.visto;
     break;
   }
  }
  return items;
 }
 static void Persist(List<Cambio> events){
  File.WriteAllText(Journal+".tmp",json().Serialize(events),new UTF8Encoding(false));
  if(File.Exists(Journal))File.Replace(Journal+".tmp",Journal,Journal+".bak");else File.Move(Journal+".tmp",Journal);
 }
 void Record(Film f,string action,IEnumerable<Ep> episodes=null,bool watched=false,string value=null,bool rollbackOnError=false){
  var time=DateTime.UtcNow;
  if(log.Count>0){var prior=DateTime.Parse(log.Last().utc,null,System.Globalization.DateTimeStyles.RoundtripKind);if(prior>=time)time=prior.AddTicks(1);}
  var x=new Cambio{uid=Guid.NewGuid().ToString("N"),utc=time.ToString("o"),titulo=Key(f),accion=action,visto=watched,texto=value};
  if(action=="perfil")SetPref(f,value);
  if(action=="estado")x.texto=f.manual;
  if(episodes!=null)x.capitulos=episodes.Select(Number).ToArray();
  if(action=="añadir"||action=="actualizar"||action=="importar")x.ficha=json().Deserialize<Film>(json().Serialize(f));
  log.Add(x);
  try{Persist(log);}catch(Exception e){
   if(rollbackOnError||action=="añadir"){log.Remove(x);throw new IOException("No se pudo guardar en disco. "+e.Message,e);}
   MessageBox.Show("No se pudo guardar en disco. "+e.Message);
  }
  if(cloud!=null&&secret!=""){cloud.Text="Pendiente de subir";Schedule(1800);}
 }
 void LoadLibrary(){
  if(File.Exists(Journal)){log=json().Deserialize<List<Cambio>>(File.ReadAllText(Journal));db=Replay(log);}
  else if(File.Exists(file)){
   db=json().Deserialize<List<Film>>(File.ReadAllText(file));
   foreach(var f in db)Record(f,"importar");
  }
 }
 void Schedule(int delay){timer.Stop();if(secret=="")return;timer.Interval=delay;timer.Start();}
 void Setup(){
  LoadConnection();
  cloud=Btn(secret==""?"Local · GitHub":"Sincronizar",204,Connections);
  cloud.Font=new System.Drawing.Font("Segoe UI",9);cloud.Location=new System.Drawing.Point(785,21);
  cloud.Anchor=AnchorStyles.Top|AnchorStyles.Right;
  cloud.ForeColor=mint;Controls.Add(cloud);cloud.BringToFront();
  timer.Tick+=(o,e)=>Sync();Shown+=(o,e)=>{Sync();StartMaintenance();};
  FormClosing+=(o,e)=>{closing=true;timer.Stop();};
 }
 async void Sync(){
  if(closing||syncingCloud||secret=="")return;
  if(busy){Schedule(2500);return;}
  timer.Stop();syncingCloud=true;cloud.Text="Sincronizando…";
  var snapshot=log.ToList();
  try{
   var data=await Task.Run(()=>PersonalExchange(secret,snapshot));
   if(closing)return;
   if(busy||log.Count!=snapshot.Count){cloud.Text="Cambios pendientes";Schedule(1800);return;}
   if(data.Count!=log.Count){
    var next=Replay(data);Persist(data);log=data;db=next;
    var active=current==null?null:db.FirstOrDefault(f=>Key(f)==Key(current));
    if(!results){if(active==null)Home();else Detail(active);}
   }
   syncError="";cloud.Text="Sincronizado · "+DateTime.Now.ToString("HH:mm");
  }catch(Exception){if(!closing){cloud.Text="Revisar GitHub";syncError="Comprueba la red, el token y que Frikiteca-Data sea privado y de tu propiedad. Tus cambios siguen guardados en local.";}}
  finally{syncingCloud=false;if(!closing&&!timer.Enabled)Schedule(60000);}
 }
}
