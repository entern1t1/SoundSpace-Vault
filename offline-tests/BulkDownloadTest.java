package com.xz1.musicvault;
import java.io.*;
import java.util.*;

public final class BulkDownloadTest{
 static int checks;
 static void ck(boolean yes,String msg){if(!yes)throw new AssertionError(msg);checks++;}
 static BatchPlan.Entry entry(String path,long size){return new BatchPlan.Entry("https://mock.invalid/music/"+path,null,Arrays.asList(path.split("/")),size);}
 static void ord(int n,String file){ck(DownloadOrder.ordinal(file,"",false)==n,"ordinal "+file);}
 static final class MemoryTarget implements BatchEngine.Target{
  final Map<String,byte[]> done=new LinkedHashMap<>();final Set<String> partial=new HashSet<>();
  public BatchEngine.Sink prepare(BatchPlan.Entry e)throws Exception{
   if(done.containsKey(e.path)){if(e.size>=0&&done.get(e.path).length!=e.size)throw new IOException("conflicting file");return new BatchEngine.Sink(){public boolean exists(){return true;}public OutputStream open(){return null;}public void commit(long n){}public void abort(){}};}
   return new BatchEngine.Sink(){ByteArrayOutputStream out;
    public boolean exists(){return false;}public OutputStream open(){partial.add(e.path);return out=new ByteArrayOutputStream();}
    public void commit(long total)throws Exception{ck(!done.containsKey(e.path),"no overwrite");done.put(e.path,out.toByteArray());partial.remove(e.path);}
    public void abort(){partial.remove(e.path);}
   };
  }
 }
 public static void main(String[] args)throws Exception{
  ord(1,"1. Demo - Artist.flac");ord(2,"002 - Demo - Artist.wav");ord(10,"10 Demo - Artist.flac");ord(100,"100、示例 - 歌手.flac");ord(659,"659. End - Singer.flac");ord(5,"5-Title - Performer.flac");ord(6,"6歌曲名 - 歌手.mp3");ord(4,"[04] Demo - Artist.flac");ord(5,"（005）Demo - Artist.mp3");ord(9,"9_Title - Artist.flac");ord(16,"16．标题 - 歌手.flac");ord(20,"20. 90210 - Artist.flac");ord(-1,"90210 - Artist.flac");ord(-1,"24 - Artist.flac");ord(-1,"1.5 - Artist.flac");ord(-1,"1,000 Dreams - Artist.mp3");ord(-1,"1989 Summer - Artist.flac");ord(-1,"No Number - Artist.flac");ord(-1,"0. Demo - Artist.flac");ord(-1,"2Fast - Performer.flac");
  BatchPlan.Entry a=entry("Zeta/Album/1. Zeta.wav",4),b=entry("Alpha/Album/2. Beta.wav",4),c=entry("Alpha/Album/10. Alpha.wav",4),d=entry("Other/Album/659. End.wav",4),e=entry("Other/Album/No Number.wav",4);
  BatchPlan.Entry lyric=entry("Zeta/Album/1. Zeta.lrc",3),translated=entry("Zeta/Album/1. Zeta.tlyric.lrc",2),cover=entry("Zeta/Album/cover.jpg",-1),word=entry("Alpha/Album/2. Beta.yrc",2);
  BatchPlan plan=BatchPlan.build(Arrays.asList(e,d,b,word,c,a,lyric,translated,cover,lyric,entry("Zeta/Elsewhere/1. Zeta.lrc",1),entry("Other/Album/unrelated.txt",1),entry("Other/Album/nonmedia.zip",5)));
  List<BatchPlan.Entry> expected=Arrays.asList(a,lyric,translated,cover,b,word,c,d,e);
  ck(plan.files.equals(expected),"globally numbered queue with sidecars directly following matched songs, unrelated excluded");ck(plan.songs==5&&plan.unknown==1&&plan.knownBytes==27,"counts and known bytes");
  ck(!BatchPlan.validSegment("../x")&&!BatchPlan.validSegment("a/b")&&!BatchPlan.validSegment("a\\b")&&!BatchPlan.validSegment(".."),"path safety");
  MemoryTarget target=new MemoryTarget();target.done.put(a.path,new byte[]{9,8,7,6});
  final boolean[] fail={true};List<String> fetches=new ArrayList<>();BatchEngine.Source src=(item,out,ctl,bytes)->{fetches.add(item.path);int n=(int)(item.size>=0?item.size:1);out.write(new byte[n]);bytes.update(n);ctl.check();if(item==b&&fail[0])throw new IOException("injected HTTP 503");return n;};
  BatchEngine.Result result=BatchEngine.run(plan,src,target,new BatchEngine.Control(),(x,y,z,item,stage)->{});
  ck(result.saved==7&&result.skipped==1&&result.failed==1&&result.retry.equals(Collections.singletonList(b)),"single failure and skip");
  ck(target.partial.isEmpty(),"partial deleted after error");ck(Arrays.equals(target.done.get(a.path),new byte[]{9,8,7,6}),"existing bytes unchanged");
  fail[0]=false;result=BatchEngine.run(BatchPlan.retry(result.retry),src,target,new BatchEngine.Control(),(x,y,z,item,stage)->{});
  ck(result.saved==1&&result.retry.isEmpty()&&target.done.size()==9,"retry only failed file");ck(fetches.get(fetches.size()-1).equals(b.path),"retry correct file");
  result=BatchEngine.run(plan,src,target,new BatchEngine.Control(),(x,y,z,item,stage)->{});ck(result.saved==0&&result.skipped==9,"repeat skips all existing");
  MemoryTarget cancelled=new MemoryTarget();BatchEngine.Control ctl=new BatchEngine.Control();
  result=BatchEngine.run(plan,(item,out,control,bytes)->{out.write(new byte[(int)Math.max(1,item.size)]);if(item==lyric)control.cancel();return Math.max(1,item.size);},cancelled,ctl,(x,y,z,item,stage)->{});
  ck(result.cancelled&&result.saved==1&&result.retry.size()==8&&cancelled.partial.isEmpty(),"cancel keeps completed file and clears incomplete");
  ck(cancelled.done.containsKey(a.path)&&!cancelled.done.containsKey(lyric.path),"cancel doesn't promote partial");
  System.out.println(checks+" bulk/order/sidecar/overwrite/retry/cancel checks passed");
 }
}
