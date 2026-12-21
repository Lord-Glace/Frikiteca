using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Net;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Diagnostics;
using System.Security.Cryptography;

partial class App {
 const string ApiRoot="https://api.github.com/";
 static string AuthPath {get{return Path.Combine(dir,"conexion.dpapi");}}
 string secret="",syncError="";
 static string Request(string path,string token,string body=null,bool raw=false){
  var req=(HttpWebRequest)WebRequest.Create(ApiRoot+path);
  req.AllowAutoRedirect=false;req.Timeout=req.ReadWriteTimeout=20000;
  req.UserAgent="Frikiteca-Windows/6";req.Headers["Authorization"]="Bearer "+token;
  req.Accept=raw?"application/vnd.github.raw+json":"application/vnd.github+json";
  if(body!=null){
   var bytes=Encoding.UTF8.GetBytes(body);
   req.Method="PUT";req.ContentType="application/json";req.ContentLength=bytes.Length;
   using(var output=req.GetRequestStream())output.Write(bytes,0,bytes.Length);
  }
  using(var response=(HttpWebResponse)req.GetResponse()){
   if((int)response.StatusCode>=300)throw new IOException("Redirección no permitida");
   using(var input=new StreamReader(response.GetResponseStream(),Encoding.UTF8))return input.ReadToEnd();
  }
 }
 static int StatusCode(WebException ex){
  using(var response=ex.Response as HttpWebResponse)return response==null?0:(int)response.StatusCode;
 }
 static string DataPath(Dictionary<string,object> user,Dictionary<string,object> meta){
  string name=user["login"]+"/Frikiteca-Data";
  var owner=(Dictionary<string,object>)meta["owner"];
  if(!(bool)meta["private"]||(bool)meta["fork"]||!String.Equals((string)meta["full_name"],name,StringComparison.OrdinalIgnoreCase)
    ||owner["id"].ToString()!=user["id"].ToString())throw new InvalidDataException("Se requiere tu propio repositorio privado Frikiteca-Data.");
  return "repositories/"+Convert.ToInt64(meta["id"])+"/";
 }
 static List<Cambio> PersonalExchange(string token,List<Cambio> local){
  var serializer=json();
  Func<string,Dictionary<string,object>> get=path=>serializer.Deserialize<Dictionary<string,object>>(Request(path,token));
  var user=get("user");
  for(int retry=0;;retry++){
   string api=DataPath(user,get("repos/"+user["login"]+"/Frikiteca-Data"));
   string file=api+"contents/historial.json";
   Dictionary<string,object> info=null;
   try{info=get(file);}catch(WebException e){if(StatusCode(e)!=404)throw;}
   var incoming=new List<Cambio>();
   var change=new Dictionary<string,object>();
   if(info!=null){
    string sha=(string)info["sha"];
    if(!System.Text.RegularExpressions.Regex.IsMatch(sha,"^[0-9a-f]{40,64}$"))throw new InvalidDataException();
    string content=(string)info["encoding"]=="base64"?Encoding.UTF8.GetString(Convert.FromBase64String((string)info["content"])):Request(api+"git/blobs/"+sha,token,null,true);
    incoming=serializer.Deserialize<List<Cambio>>(content);
    change["sha"]=sha;
   }
   var merged=Merge(incoming,local);Replay(merged);
   if(merged.Count==incoming.Count)return merged;
   change["message"]="Sincronizar Frikiteca desde Windows";
   change["content"]=Convert.ToBase64String(Encoding.UTF8.GetBytes(serializer.Serialize(merged)));
   try{Request(file,token,serializer.Serialize(change));return merged;}
   catch(WebException e){int code=StatusCode(e);if(retry>=2||(code!=409&&code!=422))throw;}
  }
 }
 void LoadConnection(){
  if(!File.Exists(AuthPath))return;
  try{secret=Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(AuthPath),null,DataProtectionScope.CurrentUser));}
  catch{syncError="Vuelve a conectar GitHub.";}
 }
 void Connections(){
  if(syncingCloud){MessageBox.Show("Hay una sincronización en curso. Espera a que termine.");return;}
  timer.Stop();
  using(var d=RecDialog("Biblioteca · GitHub",568,395)){
   var box=new FlowLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(17),BackColor=panel};
   d.Controls.Add(box);
   var title=Txt(secret==""?"Modo local":"Sincronización con GitHub",510,34,14);title.ForeColor=mint;box.Controls.Add(title);
   box.Controls.Add(Txt("Puedes usar Frikiteca en local. Para combinar esta biblioteca con la de tu cuenta, crea Frikiteca-Data privado. Usa un token específico solo para ese repositorio con Contents en Read and write.",510,90,10));
   box.Controls.Add(Btn("Crear repositorio privado ↗",252,()=>Process.Start("https://github.com/new?name=Frikiteca-Data&visibility=private")));
   box.Controls.Add(Btn("Crear token ↗",247,()=>Process.Start("https://github.com/settings/personal-access-tokens/new")));
   var field=new TextBox{Width=505,UseSystemPasswordChar=true,BackColor=band,ForeColor=ink,Font=Font};
   box.Controls.Add(field);
   var msg=Txt(syncError==""?"Desconectar conserva los títulos en este dispositivo.":syncError,510,60,10);
   msg.ForeColor=mint;box.Controls.Add(msg);
   box.Controls.Add(Btn("Conectar",150,()=>{
    string value=field.Text.Trim();
    if(!System.Text.RegularExpressions.Regex.IsMatch(value,"^github_pat_[A-Za-z0-9_]+$")){msg.Text="Introduce un token específico de GitHub.";return;}
    try{
     File.WriteAllBytes(AuthPath,ProtectedData.Protect(Encoding.UTF8.GetBytes(value),null,DataProtectionScope.CurrentUser));
     secret=value;syncError="";d.Close();
    }catch{msg.Text="No se pudo guardar la conexión.";}
   }));
   if(secret!=""){
    box.Controls.Add(Btn("Sincronizar",162,d.Close));
    box.Controls.Add(Btn("Desconectar",176,()=>{
     try{File.Delete(AuthPath);secret=syncError="";d.Close();}catch{msg.Text="No se pudo desconectar.";}
    }));
   }else box.Controls.Add(Btn("Seguir en local",220,d.Close));
   d.ShowDialog(this);
  }
  if(secret=="")cloud.Text="Local · GitHub";else Sync();
 }
}
