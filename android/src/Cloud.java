package es.frikiteca.app;
import org.json.*;
import java.util.*;
import java.net.*;
import java.io.*;
import java.nio.charset.StandardCharsets;
import javax.net.ssl.HttpsURLConnection;
import java.security.KeyStore;
import javax.crypto.*;
import javax.crypto.spec.GCMParameterSpec;
import android.security.keystore.*;
import android.content.*;

final class Cloud {
 static final String API="https://api.github.com/repos/Lord-Glace/Frikiteca";
 static final String ROOT="https://api.github.com/";
 static final String ALIAS="frikiteca.github";
 static class HttpError extends IOException {
  final int status;
  HttpError(int n){super("HTTP "+n);status=n;}
 }
 static byte[] read(InputStream input)throws Exception{
  try(InputStream in=input;ByteArrayOutputStream out=new ByteArrayOutputStream()){
   byte[] buf=new byte[16384];int n;
   while((n=in.read(buf))!=-1){if(out.size()+n>32000000)throw new IOException("Archivo demasiado grande");out.write(buf,0,n);}
   return out.toByteArray();
  }
 }
 static byte[] request(String url,String token,String put,boolean raw)throws Exception{
  HttpsURLConnection c=(HttpsURLConnection)new URL(url).openConnection();
  try{
   c.setConnectTimeout(12000);c.setReadTimeout(18000);c.setUseCaches(false);
   c.setInstanceFollowRedirects(false);
   c.setRequestProperty("Accept",raw?"application/vnd.github.raw+json":"application/vnd.github+json");
   c.setRequestProperty("User-Agent","Frikiteca-Android/1.0");
   if(token!=null){
    if(!url.startsWith(ROOT))throw new IOException();
    c.setRequestProperty("Authorization","Bearer "+token);
    c.setRequestProperty("Accept",raw?"application/vnd.github.raw+json":"application/vnd.github+json");
   }
   if(put!=null){
    byte[] data=put.getBytes(StandardCharsets.UTF_8);
    c.setRequestMethod("PUT");c.setDoOutput(true);c.setFixedLengthStreamingMode(data.length);
    c.setRequestProperty("Content-Type","application/json");
    try(OutputStream out=c.getOutputStream()){out.write(data);}
   }
   int status=c.getResponseCode();if(status<200||status>=300)throw new HttpError(status);
   return read(c.getInputStream());
  }finally{c.disconnect();}
 }
 static String text(byte[] bytes){return new String(bytes,StandardCharsets.UTF_8);}
 static JSONObject get(String url)throws Exception{return new JSONObject(text(request(url,null,null,false)));}
 static JSONObject github(String url,String token)throws Exception{return new JSONObject(text(request(url,token,null,false)));}
 static JSONArray exchange(String token,JSONArray local)throws Exception{
  JSONObject user=github(ROOT+"user",token);
  String login=user.getString("login");
  if(!login.matches("[a-zA-Z0-9-]+"))throw new IOException();
  String repo=ROOT+"repos/"+login+"/Frikiteca-Data";
  for(int attempt=0;attempt<3;attempt++){
   JSONObject meta=github(repo,token);
   if(!meta.getBoolean("private")||meta.getBoolean("fork")||
      !meta.getString("full_name").equalsIgnoreCase(login+"/Frikiteca-Data")||
      meta.getJSONObject("owner").getLong("id")!=user.getLong("id"))throw new IOException("Repositorio no válido");
   String api=ROOT+"repositories/"+meta.getLong("id");
   String file=api+"/contents/historial.json";
   String sha=null;
   JSONArray other=new JSONArray();
   JSONObject info=null;
   try{info=github(file,token);}
   catch(HttpError ex){if(ex.status!=404)throw ex;}
   if(info!=null){
    sha=info.getString("sha");
    if(!sha.matches("[0-9a-f]{40,64}"))throw new IOException();
    byte[] bytes="base64".equals(info.optString("encoding"))?Base64.getMimeDecoder().decode(info.getString("content")):
      request(api+"/git/blobs/"+sha,token,null,true);
    other=new JSONArray(text(bytes));
   }
   JSONArray merged=Journal.merge(other,local);
   Journal.replay(merged);
   if(merged.length()==other.length())return merged;
   JSONObject change=new JSONObject().put("message","Sincronizar Frikiteca desde Android")
    .put("sha",sha).put("content",Base64.getEncoder().encodeToString(merged.toString().getBytes(StandardCharsets.UTF_8)));
   try{request(file,token,change.toString(),false);return merged;}
   catch(HttpError ex){if(ex.status!=409&&ex.status!=422)throw ex;}
  }
  throw new IOException("Cambios simultáneos");
 }
 static String secret(Context context,String save)throws Exception{
  SharedPreferences prefs=context.getSharedPreferences("frikiteca",0);
  KeyStore store=KeyStore.getInstance("AndroidKeyStore");store.load(null);
  if("".equals(save)){prefs.edit().clear().commit();store.deleteEntry(ALIAS);return "";}
  if(save==null&&!prefs.contains("data"))return "";
  if(!store.containsAlias(ALIAS)){
   KeyGenerator generator=KeyGenerator.getInstance("AES","AndroidKeyStore");
   generator.init(new KeyGenParameterSpec.Builder(ALIAS,KeyProperties.PURPOSE_ENCRYPT|KeyProperties.PURPOSE_DECRYPT)
    .setBlockModes("GCM").setEncryptionPaddings("NoPadding").build());
   generator.generateKey();
  }
  Cipher cipher=Cipher.getInstance("AES/GCM/NoPadding");
  if(save!=null){
   cipher.init(Cipher.ENCRYPT_MODE,store.getKey(ALIAS,null));
   String data=Base64.getEncoder().encodeToString(cipher.doFinal(save.getBytes(StandardCharsets.UTF_8)));
   if(!prefs.edit().putString("iv",Base64.getEncoder().encodeToString(cipher.getIV())).putString("data",data).commit())throw new IOException();
   return save;
  }
  cipher.init(Cipher.DECRYPT_MODE,store.getKey(ALIAS,null),new GCMParameterSpec(128,Base64.getDecoder().decode(prefs.getString("iv",""))));
  return text(cipher.doFinal(Base64.getDecoder().decode(prefs.getString("data",""))));
 }
}
