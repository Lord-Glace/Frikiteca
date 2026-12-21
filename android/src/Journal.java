package es.frikiteca.app;
import org.json.*;
import java.util.*;
import java.time.*;
import java.time.format.*;
import java.io.*;

final class Journal {
 static String key(JSONObject f)throws Exception{return f.getInt("tab")+"/"+f.getString("id");}
 static String number(JSONObject e)throws Exception{return e.getInt("season")+"/"+e.getInt("episode");}
 static JSONArray merge(JSONArray a,JSONArray b)throws Exception{
  TreeMap<String,JSONObject> sorted=new TreeMap<>();
  Set<String> ids=new HashSet<>();
  for(JSONArray events:new JSONArray[]{a,b})for(int i=0;i<events.length();i++){
   JSONObject x=events.getJSONObject(i);
   String id=x.getString("uid");
   if(ids.add(id))sorted.put(x.getString("utc")+":"+id,x);
  }
  JSONArray result=new JSONArray();for(JSONObject x:sorted.values())result.put(x);return result;
 }
 static JSONObject event(JSONObject f,String action,boolean seen,JSONArray numbers,String text,JSONArray log)throws Exception{
  Instant now=Instant.now();
  if(log.length()>0){
   Instant last=Instant.parse(log.getJSONObject(log.length()-1).getString("utc"));
   if(!now.isAfter(last.plusNanos(100)))now=last.plusNanos(100);
  }
  JSONObject x=new JSONObject().put("uid",UUID.randomUUID().toString().replace("-",""))
   .put("utc",new DateTimeFormatterBuilder().appendInstant(7).toFormatter().format(now))
   .put("titulo",key(f)).put("accion",action).put("visto",seen).put("capitulos",numbers).put("texto",text);
  if(action.equals("añadir")||action.equals("actualizar"))x.put("ficha",new JSONObject(f.toString()));
  return x;
 }
 static LinkedHashMap<String,JSONObject> replay(JSONArray log)throws Exception{
  LinkedHashMap<String,JSONObject> db=new LinkedHashMap<>();
  for(int i=0;i<log.length();i++){
   JSONObject x=log.getJSONObject(i);
   String k=x.getString("titulo"),action=x.getString("accion");
   JSONObject old=db.get(k);
   if(x.optJSONObject("ficha")!=null){
    JSONObject n=new JSONObject(x.getJSONObject("ficha").toString());
    if(!k.equals(key(n)))throw new IOException("Ficha incompatible");
    if(old!=null){
     Map<String,Boolean> marks=new HashMap<>();
     JSONArray prev=old.getJSONArray("videos"),next=n.getJSONArray("videos");
     for(int j=0;j<prev.length();j++){JSONObject e=prev.getJSONObject(j);marks.put(number(e),e.optBoolean("seen"));}
     for(int j=0;j<next.length();j++){JSONObject e=next.getJSONObject(j);if(marks.containsKey(number(e)))e.put("seen",marks.get(number(e)));}
     n.put("prefs",old.opt("prefs"));for(String field:new String[]{"jp","es","en","state"})if(n.isNull(field))n.put(field,old.opt(field));
     if(n.optJSONArray("extras")==null||n.optJSONArray("extras").length()==0)n.put("extras",old.opt("extras"));
     n.put("manual",old.opt("manual")).put("seen",old.optBoolean("seen"));
    }else if(action.equals("actualizar"))continue;
    db.remove(k);db.put(k,n);continue;
   }
   if(old==null)continue;
   switch(action){
    case "perfil":
     String line=x.getString("texto");int split=line.indexOf('=');
     if(split>0){
      JSONObject prefs=old.optJSONObject("prefs");if(prefs==null){prefs=new JSONObject();old.put("prefs",prefs);}
      prefs.put(line.substring(0,split),line.substring(split+1));
     }break;
    case "quitar":db.remove(k);break;
    case "estado":old.put("manual",x.opt("texto"));break;
    case "pelicula":old.put("seen",x.getBoolean("visto"));break;
    case "capitulos":
     Set<String> keys=new HashSet<>();JSONArray batch=x.getJSONArray("capitulos");
     for(int j=0;j<batch.length();j++)keys.add(batch.getString(j));
     JSONArray eps=old.getJSONArray("videos");
     for(int j=0;j<eps.length();j++){JSONObject e=eps.getJSONObject(j);if(keys.contains(number(e)))e.put("seen",x.getBoolean("visto"));}
     break;
    default:throw new IOException("Actualiza Frikiteca para leer este historial");
   }
  }
  return db;
 }
}
