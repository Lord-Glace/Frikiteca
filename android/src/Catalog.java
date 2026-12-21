package es.frikiteca.app;
import java.util.*;
import java.util.concurrent.*;
import java.io.*;
import java.net.*;
import java.time.*;
import org.json.*;

final class Catalog {
 static final String[] tabs={"Películas","Series","Anime"};
 static final String base="https://v3-cinemeta.strem.io/";
 static String str(JSONObject d,String k){return d.isNull(k)?"":d.optString(k);}
 static int category(JSONObject d){
  JSONArray genres=d.optJSONArray("genres");if(genres==null||genres.length()==0)return -1;
  boolean anim=false;
  for(int i=0;i<genres.length();i++){
   if("Anime".equalsIgnoreCase(genres.optString(i)))return 2;
   if("Animation".equalsIgnoreCase(genres.optString(i)))anim=true;
  }
  if(anim){
   String country=str(d,"country");if(country.trim().isEmpty())return -1;
   for(String c:country.split(","))if(c.trim().equalsIgnoreCase("Japan"))return 2;
  }
  return "movie".equals(d.optString("type"))?0:"series".equals(d.optString("type"))?1:-1;
 }
 static JSONObject lookup(String id,String type)throws Exception{
  if(!id.matches("tt[0-9]+"))throw new IOException();
  JSONObject d=Cloud.get(base+"meta/"+type+"/"+id+".json").getJSONObject("meta");
  if(!id.equals(d.getString("id"))||!type.equals(d.getString("type")))throw new IOException();
  return d;
 }
 static List<JSONObject> search(String q,int tab)throws Exception{
  LinkedHashMap<String,JSONObject> candidates=new LinkedHashMap<>();boolean ok=false;
  for(String format:new String[]{"series","movie"}){
   if(tab!=2&&!(tab==0?"movie":"series").equals(format))continue;
   try{
    JSONArray list=Cloud.get(base+"catalog/"+format+"/top/search="+URLEncoder.encode(q,"UTF-8").replace("+","%20")+".json").getJSONArray("metas");
    for(int i=0;i<list.length();i++){
     JSONObject h=list.getJSONObject(i);
     if(h.optString("id").matches("tt[0-9]+")&&format.equals(h.optString("type")))candidates.put(h.getString("id"),h);
    }ok=true;
   }catch(Exception ignored){}
  }
  if(!ok)throw new IOException();
  List<JSONObject> result=new ArrayList<>();
  ExecutorService pool=Executors.newFixedThreadPool(4);
  List<Callable<JSONObject>> tasks=new ArrayList<>();
  for(JSONObject h:candidates.values())tasks.add(()->category(lookup(h.getString("id"),h.getString("type")))==tab?h:null);
  try{
   int checked=0;
   for(Future<JSONObject> task:pool.invokeAll(tasks,35,TimeUnit.SECONDS))try{
    JSONObject h=task.get();checked++;if(h!=null)result.add(h);
   }catch(Exception ignored){}
   if(checked==0&&!tasks.isEmpty())throw new IOException();
  }finally{pool.shutdownNow();}
  result.sort(Comparator.comparing(h->!q.equalsIgnoreCase(h.optString("name"))));
  return result;
 }
 static byte[] art(String id,String art)throws Exception{
  if("scene".equals(art))return Cloud.request("https://images.metahub.space/background/medium/"+id+"/img",null,null,false);
  if("imdb".equals(art)){
   JSONObject item=Cloud.get("https://v3.sg.media-imdb.com/suggestion/t/"+id+".json").getJSONArray("d").getJSONObject(0);
   String url=item.getJSONObject("i").getString("imageUrl");
   if(item.getString("id").equals(id)&&url.startsWith("https://m.media-amazon.com/"))return Cloud.request(url.replace("._V1_.","._V1_UX480_."),null,null,false);
  }
  return Cloud.request("https://images.metahub.space/poster/small/"+id+"/img",null,null,false);
 }
 static String format(String id)throws Exception{
  JSONArray arr=Cloud.get("https://v3.sg.media-imdb.com/suggestion/t/"+id+".json").getJSONArray("d");
  for(int i=0;i<arr.length();i++){
   JSONObject d=arr.getJSONObject(i);if(!id.equals(d.optString("id")))continue;
   switch(d.optString("qid")){
    case "tvSeries":case "tvMiniSeries":return "series";
    case "movie":case "tvMovie":case "short":case "tvShort":case "video":return "movie";
   }
  }
  throw new IllegalArgumentException("Usa el enlace de IMDb de la ficha principal.");
 }
 static JSONObject film(String id,int tab)throws Exception{
  if(!id.matches("tt[0-9]+"))throw new IOException();
  String type=format(id);JSONObject d=lookup(id,type);int actual=category(d);
  if(actual<0)throw new IllegalArgumentException("No se pudo confirmar la categoría.");
  if(actual!=tab)throw new IllegalArgumentException("Añade este título desde "+tabs[actual]+".");
  JSONObject f=new JSONObject().put("id",id).put("name",d.getString("name")).put("tab",tab)
   .put("releaseInfo",str(d,"releaseInfo")).put("seen",false);
  JSONArray out=new JSONArray();f.put("videos",out);
  if(type.equals("movie"))return f;
  JSONArray extras=new JSONArray();f.put("extras",extras);
  TreeMap<Long,JSONObject> sorted=new TreeMap<>();
  JSONArray eps=d.optJSONArray("videos");
  if(eps!=null)for(int i=0;i<eps.length();i++){
   JSONObject e=eps.getJSONObject(i);int s=e.optInt("season"),n=e.optInt("episode");if(s<0||n<1)continue;
   JSONObject item=new JSONObject().put("season",s).put("episode",n).put("name",str(e,"name")).put("seen",false);
   try{item.put("released","/Date("+Instant.parse(e.getString("released")).toEpochMilli()+")/");}catch(Exception ignored){}
   if(s==0){if(tab==2)extras.put(item);continue;}
   sorted.put(((long)s<<32)+n,item);
  }
  for(JSONObject item:sorted.values())out.put(item);
  if(out.length()==0)throw new IllegalArgumentException("No hay capítulos disponibles.");
  try{
   JSONObject maze=Cloud.get("https://api.tvmaze.com/lookup/shows?imdb="+id);
   f.put("state",state(maze.getString("status"),out));
   if(tab==2){
    JSONArray aliases=new JSONArray(Cloud.text(Cloud.request("https://api.tvmaze.com/shows/"+maze.getInt("id")+"/akas",null,null,false)));
    for(int i=0;i<aliases.length();i++){
     JSONObject x=aliases.getJSONObject(i);if(x.isNull("country"))continue;
     String code=x.getJSONObject("country").optString("code"),name=x.getString("name");
     if(code.equals("JP")&&(f.isNull("jp")||name.matches(".*[ぁ-鿿].*")))f.put("jp",name);
     if((code.equals("ES")||code.equals("MX"))&&f.isNull("es"))f.put("es",name);
     if((code.equals("US")||code.equals("GB"))&&f.isNull("en"))f.put("en",name);
    }
   }
  }catch(Exception ignored){}
  return f;
 }
 static String state(String value,JSONArray eps)throws Exception{
  switch(value){
   case "Ended":return "Finalizada";
   case "Canceled":case "Cancelled":return "Cancelada";
   case "In Development":case "In Planning":return "En desarrollo";
   case "To Be Determined":return "Renovación pendiente";
   case "Running":
    long now=System.currentTimeMillis(),last=0,next=Long.MAX_VALUE;int season=0,future=0;
    for(int i=0;i<eps.length();i++){
     JSONObject e=eps.getJSONObject(i);String s=e.optString("released");if(s.isEmpty())continue;
     long t=Long.parseLong(s.substring(6,s.length()-2));
     if(t<=now&&t>last){last=t;season=e.getInt("season");}
     if(t>now&&t<next){next=t;future=e.getInt("season");}
    }
    if(future>0&&season==0)return "Próximo estreno";
    if(future>season)return "A la espera de nueva temporada";
    if(next-now<15L*86400000||now-last<14L*86400000)return "En emisión";
    return future==0?"Activa sin fecha anunciada":"En pausa";
   default:return "Sin confirmar";
  }
 }
}
