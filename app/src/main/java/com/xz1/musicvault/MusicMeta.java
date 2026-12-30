package com.xz1.musicvault;

import android.content.Context;
import android.database.Cursor;
import android.media.MediaMetadataRetriever;
import android.net.Uri;
import android.provider.OpenableColumns;
import java.text.Normalizer;
import java.util.Locale;
import java.util.regex.Pattern;

final class MusicMeta {
 static final String UNKNOWN_ARTIST="未知歌手", UNKNOWN_ALBUM="未分类专辑";
 static final Pattern AUDIO=Pattern.compile("(?i).+\\.(mp3|flac|wav|wave|m4a|aac|ogg|opus|wma|ape|alac|aiff|aif|wv|dsf|dff|mka|amr)$");
 static boolean audio(String name){return name!=null&&AUDIO.matcher(name).matches();}
 static String safe(String raw,String fallback){
  String value=raw==null?"":Normalizer.normalize(raw,Normalizer.Form.NFC).trim();
  value=value.replaceAll("[\\\\/:*?\"<>|\\p{Cntrl}]","_").replaceAll("[. ]+$","").trim();
  if(value.length()>100)value=value.substring(0,100).replaceAll("[. ]+$","");
  if(value.isEmpty()||value.equals(".")||value.equals(".."))return fallback;
  return value;
 }
 static boolean validSegment(String s){return s!=null&&!s.trim().isEmpty()&&s.equals(safe(s,""))&&!s.equals(".")&&!s.equals("..");}
 static String nonempty(String... values){for(String s:values)if(s!=null&&!s.trim().isEmpty())return s.trim();return "";}
 static String base(String filename){int i=filename.lastIndexOf('.');return i>0?filename.substring(0,i):filename;}
 static String extension(String filename){int i=filename.lastIndexOf('.');return i>0?filename.substring(i):"";}
 static String safeFile(String name){String ext=extension(name);return safe(base(name),"track")+ext.toLowerCase(Locale.ROOT);}
 static final class Track {
  final Uri uri;final String original,ext;final long bytes;String artist,album,title,number,filename,status="待上传";
  Track(Uri u,String n,long b,String aa,String ar,String al,String ti,String tr){
   uri=u;original=n;bytes=b;ext=extension(n);artist=safe(nonempty(aa,ar),UNKNOWN_ARTIST);album=safe(al,UNKNOWN_ALBUM);title=nonempty(ti,base(n));number=nonempty(tr);filename=safeFile(n);
  }
  String path(){return artist+"/"+album+"/"+filename;}
 }
 static Track read(Context c,Uri u)throws Exception{
  String name=null;long bytes=-1;
  try(Cursor cursor=c.getContentResolver().query(u,new String[]{OpenableColumns.DISPLAY_NAME,OpenableColumns.SIZE},null,null,null)){if(cursor!=null&&cursor.moveToFirst()){name=cursor.getString(0);if(!cursor.isNull(1))bytes=cursor.getLong(1);}}
  if(name==null||!audio(name))throw new IllegalArgumentException("不支持的音频文件");
  if(bytes>DavClient.LIMIT)throw new IllegalArgumentException("单首歌曲超过512 MiB");
  MediaMetadataRetriever mm=new MediaMetadataRetriever();String aa="",ar="",al="",ti="",tr="";
  try{mm.setDataSource(c,u);aa=mm.extractMetadata(MediaMetadataRetriever.METADATA_KEY_ALBUMARTIST);ar=mm.extractMetadata(MediaMetadataRetriever.METADATA_KEY_ARTIST);al=mm.extractMetadata(MediaMetadataRetriever.METADATA_KEY_ALBUM);ti=mm.extractMetadata(MediaMetadataRetriever.METADATA_KEY_TITLE);tr=mm.extractMetadata(MediaMetadataRetriever.METADATA_KEY_CD_TRACK_NUMBER);}catch(RuntimeException ignored){}finally{try{mm.release();}catch(Exception ignored){}}
  return new Track(u,name,bytes,aa,ar,al,ti,tr);
 }
}
