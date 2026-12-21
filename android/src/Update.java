package es.frikiteca.app;

import android.content.*;
import android.content.pm.*;
import android.database.*;
import android.net.Uri;
import android.os.ParcelFileDescriptor;
import java.io.*;
import java.util.Arrays;
import java.util.Base64;
import org.json.JSONObject;

/** Only the verified update package is exposed, through an expiring URI grant. */
public class Update extends ContentProvider {
 static final Uri URI=Uri.parse("content://es.frikiteca.app.update/Frikiteca.apk");
 static final String APK="application/vnd.android.package-archive";
 static File target(Context c){return new File(c.getCacheDir(),"Frikiteca.apk");}
 static boolean valid(Context c,File file)throws Exception{
  PackageManager pm=c.getPackageManager();
  PackageInfo local=pm.getPackageInfo(c.getPackageName(),PackageManager.GET_SIGNATURES);
  PackageInfo remote=pm.getPackageArchiveInfo(file.getAbsolutePath(),PackageManager.GET_SIGNATURES);
  return remote!=null&&remote.packageName.equals(local.packageName)&&remote.versionCode>local.versionCode&&
     local.signatures!=null&&local.signatures.length>0&&Arrays.equals(local.signatures,remote.signatures);
 }
 static synchronized boolean check(Context c)throws Exception{
  File path=target(c);
  // A declined or withdrawn package must never override the current release.
  if(path.exists()&&!path.delete())throw new IOException();
  JSONObject info=Cloud.github(Cloud.API+"/contents/android/dist/Frikiteca.apk?ref=main",null);
  String sha=info.getString("sha");
  SharedPreferences prefs=c.getSharedPreferences("updates",0);
  if(!sha.matches("[0-9a-f]{40,64}"))throw new IOException();
  PackageManager pm=c.getPackageManager();
  PackageInfo local=pm.getPackageInfo(c.getPackageName(),PackageManager.GET_SIGNATURES);
  String verified=local.versionCode+":"+sha;
  if(verified.equals(prefs.getString("verified","")))return false;
  byte[] bytes="base64".equals(info.optString("encoding"))?Base64.getMimeDecoder().decode(info.getString("content")):
      Cloud.request(Cloud.API+"/git/blobs/"+sha,null,null,true);
  File temp=new File(c.getCacheDir(),"incoming.apk");
  try{
   try(FileOutputStream s=new FileOutputStream(temp)){s.write(bytes);}
   PackageInfo candidate=pm.getPackageArchiveInfo(temp.getAbsolutePath(),PackageManager.GET_SIGNATURES);
   if(candidate==null||!candidate.packageName.equals(local.packageName)||local.signatures==null||local.signatures.length==0||!Arrays.equals(local.signatures,candidate.signatures)){
    throw new SecurityException();
   }
   if(candidate.versionCode<=local.versionCode){prefs.edit().putString("verified",verified).apply();return false;}
   if(!temp.renameTo(path))throw new IOException();
   return true;
  }finally{if(temp.exists())temp.delete();}
 }
 public boolean onCreate(){return true;}
 public ParcelFileDescriptor openFile(Uri uri,String mode)throws FileNotFoundException{
  if(!URI.equals(uri)||!"r".equals(mode))throw new FileNotFoundException();
  return ParcelFileDescriptor.open(target(getContext()),ParcelFileDescriptor.MODE_READ_ONLY);
 }
 public String getType(Uri uri){return URI.equals(uri)?APK:null;}
 public Cursor query(Uri uri,String[] fields,String s,String[] args,String sort){
  if(!URI.equals(uri))return null;
  String[] keys=fields==null?new String[]{"_display_name","_size"}:fields;
  MatrixCursor cursor=new MatrixCursor(keys);MatrixCursor.RowBuilder row=cursor.newRow();
  for(String key:keys)row.add("_display_name".equals(key)?"Frikiteca.apk":"_size".equals(key)?Long.valueOf(target(getContext()).length()):null);
  return cursor;
 }
 public Uri insert(Uri u,ContentValues v){throw new UnsupportedOperationException();}
 public int update(Uri u,ContentValues v,String s,String[] a){throw new UnsupportedOperationException();}
 public int delete(Uri u,String s,String[] a){throw new UnsupportedOperationException();}
}
