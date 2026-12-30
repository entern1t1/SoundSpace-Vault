package com.xz1.musicvault;
import java.io.*;
import java.util.*;
import java.util.concurrent.atomic.AtomicBoolean;

/** Low-memory serial streaming. A sink must expose only fully committed files. */
final class BatchEngine {
 static final class Control{
  private final AtomicBoolean cancelled=new AtomicBoolean();private Runnable active;
  boolean cancelled(){return cancelled.get();}
  void check()throws InterruptedIOException{if(cancelled()||Thread.currentThread().isInterrupted())throw new InterruptedIOException("已取消");}
  synchronized void attach(Runnable cancel)throws InterruptedIOException{if(cancelled()){cancel.run();check();}active=cancel;}
  synchronized void clear(Runnable cancel){if(active==cancel)active=null;}
  void cancel(){Runnable current; synchronized(this){cancelled.set(true);current=active;}if(current!=null)current.run();}
 }
 interface Bytes{void update(long current);}
 interface Source{long fetch(BatchPlan.Entry entry,OutputStream out,Control ctl,Bytes bytes)throws Exception;}
 interface Sink{
  boolean exists();
  OutputStream open()throws Exception;
  void commit(long actual)throws Exception;
  void abort();
 }
 interface Target{Sink prepare(BatchPlan.Entry entry)throws Exception;}
 interface Listener{void update(int completed,int total,long written,BatchPlan.Entry entry,String stage);}
 static final class Result{
  int saved,skipped,failed;boolean cancelled;
  final ArrayList<BatchPlan.Entry> retry=new ArrayList<>();
  final ArrayList<String> errors=new ArrayList<>();
 }
 static Result run(BatchPlan plan,Source source,Target target,Control ctl,Listener listener){
  Result result=new Result();long doneBytes=0;int complete=0,total=plan.files.size();
  for(int index=0;index<total;index++){
   BatchPlan.Entry entry=plan.files.get(index);Sink sink=null;boolean committed=false;
   if(ctl.cancelled()||Thread.currentThread().isInterrupted()){result.cancelled=true;result.retry.addAll(plan.files.subList(index,total));break;}
   try{
    listener.update(complete,total,doneBytes,entry,"检查目标文件");
    sink=target.prepare(entry);ctl.check();
    if(sink.exists()){result.skipped++;complete++;listener.update(complete,total,doneBytes,entry,"已存在，跳过");continue;}
    final long before=doneBytes;final int progress=complete;
    long written;
    try(OutputStream out=sink.open()){
     if(out==null)throw new IOException("无法写入目标文件");
     written=source.fetch(entry,out,ctl,n->listener.update(progress,total,before+n,entry,"下载中"));out.flush();
    }
    ctl.check();
    if(written<0||entry.size>=0&&written!=entry.size||entry.audio&&written==0)throw new IOException("文件长度不一致");
    sink.commit(written);committed=true;doneBytes+=written;result.saved++;complete++;listener.update(complete,total,doneBytes,entry,"已保存");
   }catch(Exception e){
    if(ctl.cancelled()||Thread.currentThread().isInterrupted()){result.cancelled=true;result.retry.addAll(plan.files.subList(index,total));break;}
    result.failed++;result.retry.add(entry);if(result.errors.size()<8)result.errors.add(entry.path+"："+(e.getMessage()==null?"下载失败":e.getMessage()));complete++;
    listener.update(complete,total,doneBytes,entry,"失败，可重试");
   }finally{if(sink!=null&&!committed&&!sink.exists())sink.abort();}
  }
  return result;
 }
}
