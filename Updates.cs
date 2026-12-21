using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Threading.Tasks;
using System.Security.Cryptography;
using System.Windows.Forms;
using System.Collections.Generic;

partial class App {
 const int VersionCode=600;
 const string PublicKey="<RSAKeyValue><Modulus>yRB1U2hiklJBICRvLOzOYtgnf6EQRT9ikj/EJaRtRJWdy4zLbR2yGX2tcCDDAJY2GnSG6qu5CPAT44QO2K/hcPHdAn7EURPf2IihjD6KoUp8r6zS9lzMK7GhrYMCgCMuAVspRFo27I3WZ4WklH65uuIEQQlxQuNeshSSUirJ1Mc6KXmCHuZvNNSX2YzkkQ83nEmbn2UDhDmVVrEu3q0gSenADcGw06mr3T5KeQrJok29h42SMwnmV/OypkvYM7pyc4MNIJS0NY8Ga8+u2RnC6NK7MFi7qMKjF30r8Ol6nmrtc9wKJwCDAilEaoBaBUUYtvla+8RATF3d+R3Aa0jBmueOEwabNZD3lrJTcC3NtEXipMNBmtKgVqwMNBOckzcs+d0cHTc3tyCVpjeo5JEbFEcSoRJx9dT88txJX/nMqjoZn/Rghwy3Td0j8g9mbXM0zh3qJ+itRCQFBAfxCdamqiSVEgm9T2kQQqw7S7YhY+BUsMcJ7xO+6ScTABwUjh0h</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";
 bool updating;
 async void StartMaintenance(){
  if(closing||updating)return;
  updating=true;
  try{
   await Task.Delay(3500);
   if(closing)return;
   await Task.Run(()=>CheckVersion());
   foreach(var key in db.Where(f=>f.videos.Count>0).Select(Key).ToArray()){
    if(closing)return;
    var old=db.FirstOrDefault(x=>Key(x)==key);if(old==null)continue;
    var path=Path.Combine(dir,"refresh-"+old.id+".stamp");
    if(File.Exists(path)&&File.GetLastWriteTimeUtc(path)>DateTime.UtcNow.AddHours(-12))continue;
    try{
     var next=await Task.Run(()=>Download(old.id,old.tab,"series",false));
     if(closing||busy||!db.Contains(old))continue;
     var byNumber=next.videos.ToDictionary(Number);
     if(old.videos.Any(e=>!byNumber.ContainsKey(Number(e))))continue;
     File.WriteAllText(path,"");
     Keep(next,old);next.state=next.state??old.state;
     foreach(var e in old.videos)byNumber[Number(e)].seen=e.seen;
     next.manual=old.manual;next.seen=old.seen;
     if(json().Serialize(old.videos)==json().Serialize(next.videos)&&json().Serialize(old.extras)==json().Serialize(next.extras)&&old.state==next.state&&old.releaseInfo==next.releaseInfo&&old.jp==next.jp&&old.es==next.es&&old.en==next.en)continue;
     db[db.IndexOf(old)]=next;Record(next,"actualizar");
     if(current==old)Detail(next);else if(current==null&&!results&&!input.Focused)Home();
    }catch{}
    await Task.Delay(1600);
   }
  }finally{updating=false;}
 }
 static bool DecodeRelease(string content,out byte[] exe){
  exe=null;var lines=content.Trim().Replace("\r","").Split('\n');
  if(lines.Length!=3||Num(lines[0])<VersionCode)return false;
  using(var rsa=new RSACryptoServiceProvider()){
   rsa.PersistKeyInCsp=false;rsa.FromXmlString(PublicKey);
   if(!rsa.VerifyData(Encoding.ASCII.GetBytes(lines[0]+"\n"+lines[1]),"SHA256",Convert.FromBase64String(lines[2])))return false;
  }
  exe=Convert.FromBase64String(lines[1]);return true;
 }
 void CheckVersion(){
  try{
   var path=Application.ExecutablePath;
   string content;
   using(var c=new Client()){
    c.Encoding=Encoding.UTF8;
    content=c.DownloadString("https://raw.githubusercontent.com/Lord-Glace/Frikiteca/main/desktop.release");
   }
   if(Num(content.Split('\n')[0].Trim())<=VersionCode)return;
   byte[] exe;if(!DecodeRelease(content,out exe)||closing)return;
   string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
   File.WriteAllBytes(tmp,exe);
   string backup=path+"."+Guid.NewGuid().ToString("N")+".old";
   File.Move(path,backup);
   try{File.Move(tmp,path);}catch{File.Move(backup,path);throw;}
   BeginInvoke(new Action(()=>Text="Frikiteca · Actualizada, vuelve a abrir para aplicar"));
  }catch{}
 }
}
