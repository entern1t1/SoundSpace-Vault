package com.xz1.musicvault;
import java.text.Normalizer;
import java.util.*;
import java.util.regex.Pattern;

/** Download the existing collection, never change remote data or original names. */
final class BatchPlan {
 static final Pattern AUDIO=Pattern.compile("(?i).+\\.(mp3|flac|wav|wave|m4a|aac|ogg|opus|wma|ape|alac|aiff|aif|wv|dsf|dff|mka|amr)$");
 static final Set<String> EXTRA=new HashSet<>(Arrays.asList("lrc","txt","yrc","srt","ass","ttml","jpg","jpeg","png","webp","bmp"));
 static final Set<String> IMAGE=new HashSet<>(Arrays.asList("jpg","jpeg","png","webp","bmp"));
 static final Set<String> COVER=new HashSet<>(Arrays.asList("cover","folder","front","album","封面"));
 static boolean audio(String n){return n!=null&&AUDIO.matcher(n).matches();}
 static String extension(String n){int i=n.lastIndexOf('.');return i>0?n.substring(i+1).toLowerCase(Locale.ROOT):"";}
 static String stem(String n){int i=n.lastIndexOf('.');return i>0?n.substring(0,i):n;}
 static String normalized(String n){return Normalizer.normalize(n,Normalizer.Form.NFC).toLowerCase(Locale.ROOT);}
 static boolean extra(String n){return n!=null&&EXTRA.contains(extension(n));}
 static boolean validSegment(String n){return n!=null&&!n.trim().isEmpty()&&!n.equals(".")&&!n.equals("..")&&!n.matches("(?s).*[/\\\\\\p{Cntrl}].*");}
 static boolean validPath(List<String> p){if(p==null||p.isEmpty()||p.size()>48)return false;for(String n:p)if(!validSegment(n))return false;return true;}
 static final class Entry{
  final String url,etag,name,path,dir;final List<String> parts;final long size;final boolean audio;
  Entry(String u,String t,List<String> p,long bytes){if(!validPath(p))throw new IllegalArgumentException("远端文件名或目录无效");url=u;etag=t;parts=Collections.unmodifiableList(new ArrayList<>(p));name=p.get(p.size()-1);dir=String.join("/",p.subList(0,p.size()-1));path=String.join("/",p);size=bytes>=0?bytes:-1;audio=audio(name);}
 }
 final List<Entry> files;final int songs,unknown;final long knownBytes;
 private BatchPlan(List<Entry> f){files=Collections.unmodifiableList(new ArrayList<>(f));int a=0,u=0;long k=0;for(Entry e:f){if(e.audio)a++;if(e.size<0)u++;else k=k>Long.MAX_VALUE-e.size?Long.MAX_VALUE:k+e.size;}songs=a;unknown=u;knownBytes=k;}
 static int comparePath(Entry a,Entry b){int c=DownloadOrder.compareText(a.path,b.path);return c!=0?c:DownloadOrder.compareText(a.url,b.url);}
 static boolean related(Entry song,Entry attachment){
  if(attachment.audio||!extra(attachment.name)||!song.dir.equals(attachment.dir))return false;
  String s=normalized(stem(song.name)),t=normalized(stem(attachment.name));
  if(t.equals(s)||normalized(attachment.name).equals(s+".tlyric.lrc"))return true;
  return IMAGE.contains(extension(attachment.name))&&COVER.contains(t);
 }
 static BatchPlan build(Collection<Entry> source){
  ArrayList<Entry> songs=new ArrayList<>();Map<String,List<Entry>> perStem=new HashMap<>(),shared=new HashMap<>();Set<String> seen=new HashSet<>();
  for(Entry e:source){
   if(!seen.add(e.path))continue;
   if(e.audio){songs.add(e);continue;}if(!extra(e.name))continue;
   String st=normalized(stem(e.name));if(normalized(e.name).endsWith(".tlyric.lrc"))st=normalized(e.name).substring(0,normalized(e.name).length()-".tlyric.lrc".length());
   perStem.computeIfAbsent(e.dir+((char)0)+st,k->new ArrayList<>()).add(e);
   if(IMAGE.contains(extension(e.name))&&COVER.contains(normalized(stem(e.name))))shared.computeIfAbsent(e.dir,k->new ArrayList<>()).add(e);
  }
  songs.sort((a,b)->{int x=DownloadOrder.ordinal(a.name,"",false),y=DownloadOrder.ordinal(b.name,"",false);if(x>0&&y>0&&x!=y)return Integer.compare(x,y);if((x>0)!=(y>0))return x>0?-1:1;return comparePath(a,b);});
  for(List<Entry> l:perStem.values())l.sort(BatchPlan::comparePath);for(List<Entry> l:shared.values())l.sort(BatchPlan::comparePath);
  ArrayList<Entry> result=new ArrayList<>();Set<String> added=new HashSet<>(),coveredDirs=new HashSet<>();
  for(Entry song:songs){
   result.add(song);
   for(Entry a:perStem.getOrDefault(song.dir+((char)0)+normalized(stem(song.name)),Collections.emptyList()))if(added.add(a.path))result.add(a);
   if(coveredDirs.add(song.dir))for(Entry a:shared.getOrDefault(song.dir,Collections.emptyList()))if(added.add(a.path))result.add(a);
  }  return new BatchPlan(result);
 }
 /** Keep already decided order for failed/unattempted files, including standalone sidecars. */
 static BatchPlan retry(List<Entry> files){return new BatchPlan(files);}
}
