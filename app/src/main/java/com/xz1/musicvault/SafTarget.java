package com.xz1.musicvault;
import android.content.ContentResolver;
import android.database.Cursor;
import android.net.Uri;
import android.provider.DocumentsContract;
import static android.provider.DocumentsContract.Document.*;
import java.io.*;
import java.util.*;
import java.text.Normalizer;

/** Writes only within the explicitly authorized tree via SAF; never uses a filesystem path. */
final class SafTarget implements BatchEngine.Target{
 final ContentResolver resolver;final Uri tree,root;final Map<String,Uri> folders=new HashMap<>();
 SafTarget(ContentResolver r,Uri t)throws IOException{resolver=r;tree=t;if(tree==null||!"content".equals(tree.getScheme())||!DocumentsContract.isTreeUri(tree))throw new IOException("请选择有效的下载文件夹");try{root=DocumentsContract.buildDocumentUriUsingTree(tree,DocumentsContract.getTreeDocumentId(tree));}catch(Exception e){throw new IOException("无法打开所选目录");}folders.put("",root);}
 static final class Doc{final Uri uri;final String name,mime;final long size,flags;Doc(Uri u,String n,String m,long s,long f){uri=u;name=n;mime=m;size=s;flags=f;}}
 static String key(String s){return Normalizer.normalize(s,Normalizer.Form.NFC).toLowerCase(Locale.ROOT);}
 static String mime(String name){switch(BatchPlan.extension(name)){case "mp3":return "audio/mpeg";case "flac":return "audio/flac";case "wav":case "wave":return "audio/wav";case "m4a":case "alac":return "audio/mp4";case "aac":return "audio/aac";case "ogg":case "opus":return "audio/ogg";case "jpg":case "jpeg":return "image/jpeg";case "png":return "image/png";case "webp":return "image/webp";case "bmp":return "image/bmp";case "txt":case "lrc":case "yrc":case "srt":case "ass":case "ttml":return "text/plain";default:return "application/octet-stream";}}
 Doc read(Uri uri)throws IOException{
  try(Cursor c=resolver.query(uri,new String[]{COLUMN_DISPLAY_NAME,COLUMN_MIME_TYPE,COLUMN_SIZE,COLUMN_FLAGS},null,null,null)){
   if(c==null||!c.moveToFirst())throw new IOException("无法核对目标文件");
   return new Doc(uri,c.getString(0),c.getString(1),c.isNull(2)?-1:c.getLong(2),c.isNull(3)?0:c.getLong(3));
  }catch(RuntimeException e){throw new IOException("无法读取目标文件属性",e);}
 }
 Doc child(Uri parent,String name)throws IOException{
  Uri children=DocumentsContract.buildChildDocumentsUriUsingTree(tree,DocumentsContract.getDocumentId(parent));Doc found=null;String normalized=key(name);
  try(Cursor c=resolver.query(children,new String[]{COLUMN_DOCUMENT_ID,COLUMN_DISPLAY_NAME,COLUMN_MIME_TYPE,COLUMN_SIZE,COLUMN_FLAGS},null,null,null)){
   if(c==null)throw new IOException("无法读取目标目录，请检查授权");
   while(c.moveToNext()){
    String n=c.getString(1);if(n==null||!normalized.equals(key(n)))continue;
    Doc d=new Doc(DocumentsContract.buildDocumentUriUsingTree(tree,c.getString(0)),n,c.getString(2),c.isNull(3)?-1:c.getLong(3),c.isNull(4)?0:c.getLong(4));
    if(found!=null)throw new IOException("目标目录有多个相似名称："+name);found=d;
   }
  }catch(RuntimeException e){throw new IOException("无法读取目标目录，请检查授权",e);}return found;
 }
 Uri folder(List<String> segments)throws IOException{
  Uri dir=root;String path="";
  for(String name:segments){
   if(!BatchPlan.validSegment(name))throw new IOException("目录名称无效");
   path+="/"+name;Uri cached=folders.get(path);if(cached!=null){dir=cached;continue;}
   Doc old=child(dir,name);if(old!=null){if(!name.equals(old.name)||!MIME_TYPE_DIR.equals(old.mime))throw new IOException("本地目录同名冲突："+name);dir=old.uri;}
   else{
    Uri created=DocumentsContract.createDocument(resolver,dir,MIME_TYPE_DIR,name);if(created==null)throw new IOException("无法创建目录："+name);
    Doc check=read(created);if(!name.equals(check.name)||!MIME_TYPE_DIR.equals(check.mime))throw new IOException("存储提供方未保留原目录名："+name);
    dir=created;
   }
   folders.put(path,dir);
  }
  return dir;
 }
 @Override public BatchEngine.Sink prepare(BatchPlan.Entry entry)throws Exception{
  if(!BatchPlan.validPath(entry.parts))throw new IOException("路径无效");
  Uri dir=folder(entry.parts.subList(0,entry.parts.size()-1));Doc existing=child(dir,entry.name);
  if(existing!=null){
   if(!entry.name.equals(existing.name)||MIME_TYPE_DIR.equals(existing.mime))throw new IOException("本地同名目录或大小写冲突，未覆盖");
   if(entry.size>=0&&existing.size>=0&&entry.size!=existing.size)throw new IOException("本地同名文件长度不同，未覆盖");
   return new Skip();
  }
  return new Pending(dir,entry);
 }
 static final class Skip implements BatchEngine.Sink{public boolean exists(){return true;}public OutputStream open(){return null;}public void commit(long n){}public void abort(){}}
 final class Pending implements BatchEngine.Sink{
  final Uri dir;final BatchPlan.Entry entry;Uri temp;boolean committed;
  Pending(Uri d,BatchPlan.Entry e){dir=d;entry=e;}
  public boolean exists(){return false;}
  public OutputStream open()throws Exception{
   String tmp="曲间下载-"+UUID.randomUUID()+".part";
   temp=DocumentsContract.createDocument(resolver,dir,mime(entry.name),tmp);if(temp==null)throw new IOException("无法创建临时文件");
   Doc created=read(temp);if(!created.name.startsWith(tmp)||MIME_TYPE_DIR.equals(created.mime)||(created.flags&FLAG_SUPPORTS_RENAME)==0)throw new IOException("所选存储不支持安全保存，请选择手机内部存储");
   OutputStream stream=resolver.openOutputStream(temp,"w");if(stream==null)throw new IOException("无法写入临时文件");return stream;
  }
  public void commit(long actual)throws Exception{
   if(temp==null)throw new IOException("临时文件缺失");
   Doc before=read(temp);if(before.size>=0&&before.size!=actual)throw new IOException("本地保存长度不完整");
   if(child(dir,entry.name)!=null)throw new IOException("下载期间出现同名文件，未覆盖");
   Uri renamed=DocumentsContract.renameDocument(resolver,temp,entry.name);if(renamed==null)throw new IOException("无法安全保存原文件名");
   temp=renamed;Doc after=read(renamed);
   if(!entry.name.equals(after.name)||after.size>=0&&after.size!=actual)throw new IOException("存储提供方修改了文件名或大小，未保留");
   committed=true;temp=null;
  }
  public void abort(){if(!committed&&temp!=null){try{DocumentsContract.deleteDocument(resolver,temp);}catch(Exception ignored){}temp=null;}}
 }
 static long available(ContentResolver r,Uri tree){
  try{
   String id=DocumentsContract.getTreeDocumentId(tree);int colon=id.indexOf(':');String volume=colon>=0?id.substring(0,colon):id;if("com.android.externalstorage.documents".equals(tree.getAuthority())&&"primary".equalsIgnoreCase(volume))try{return new android.os.StatFs(android.os.Environment.getExternalStorageDirectory().getAbsolutePath()).getAvailableBytes();}catch(RuntimeException ignored){}
   // Root availability belongs to a specific root, never treat unrelated roots as target free space.
   Uri roots=DocumentsContract.buildRootsUri(tree.getAuthority());
   try(Cursor c=r.query(roots,new String[]{DocumentsContract.Root.COLUMN_ROOT_ID,DocumentsContract.Root.COLUMN_AVAILABLE_BYTES},null,null,null)){
    if(c!=null)while(c.moveToNext())if(volume.equalsIgnoreCase(c.getString(0))&&!c.isNull(1)){long n=c.getLong(1);if(n>=0)return n;}
   }
  }catch(Exception ignored){}return -1;
 }
 static String folderName(Uri tree){try{String id=DocumentsContract.getTreeDocumentId(tree);int slash=id.lastIndexOf('/');return slash>=0?id.substring(slash+1):id.indexOf(':')>=0?id.substring(id.indexOf(':')+1):id;}catch(Exception e){return "所选文件夹";}}
}
