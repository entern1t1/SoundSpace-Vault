package com.xz1.musicvault;
import okhttp3.*;import java.io.*;import java.nio.*;import java.nio.charset.StandardCharsets;import java.util.*;
/** Test-only intercepted HTTPS WebDAV. No network calls, no real music. */
final class MockWebDav implements Interceptor{
 static final LinkedHashMap<String,byte[]> FILES=new LinkedHashMap<>();
 static final byte[] WAV=silent();
 static byte[] silent(){int n=16000;ByteBuffer b=ByteBuffer.allocate(44+n).order(ByteOrder.LITTLE_ENDIAN);b.put("RIFF".getBytes(StandardCharsets.US_ASCII)).putInt(36+n).put("WAVEfmt ".getBytes(StandardCharsets.US_ASCII)).putInt(16).putShort((short)1).putShort((short)1).putInt(8000).putInt(16000).putShort((short)2).putShort((short)16).put("data".getBytes(StandardCharsets.US_ASCII)).putInt(n);return b.array();}
 static void file(String name,byte[] bytes){FILES.put(name,bytes);}
 static byte[] text(String s){return s.getBytes(StandardCharsets.UTF_8);}
 static{file("/Music/Alpha/Album/10. Sample.wav",WAV);file("/Music/Beta/Album/2. Sample.wav",WAV);file("/Music/Zeta/Album/1. Sample.wav",WAV);file("/Music/Alpha/Album/Unnumbered.wav",WAV);file("/Music/Zeta/Album/1. Sample.lrc",text("[00:00.00]Synthetic test only"));file("/Music/Zeta/Album/1. Sample.tlyric.lrc",text("[00:00.00]合成测试"));file("/Music/Zeta/Album/封面.png",android.util.Base64.decode("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+/7ZkAAAAASUVORK5CYII=",0));file("/Music/Zeta/Album/unrelated.txt",text("should not download"));}
 static String escape(String s){return s.replace("&","&amp;").replace("<","&lt;").replace(">","&gt;");}
 @Override public Response intercept(Chain chain)throws IOException{
  Request req=chain.request();if(!req.url().host().equals("mock.invalid"))throw new IOException("Test build forbids external network");
  String path=String.join("/",req.url().pathSegments());if(!path.startsWith("/"))path="/"+path;
  byte[] bytes;int code=200;String type="application/octet-stream";
  if(req.method().equals("PROPFIND")){
   code=207;type="text/xml";StringBuilder xml=new StringBuilder("<d:multistatus xmlns:d='DAV:'>");Set<String> children=new LinkedHashSet<>();
   if(!path.endsWith("/"))path+="/";
   for(String f:FILES.keySet())if(f.startsWith(path)){String tail=f.substring(path.length());if(tail.isEmpty())continue;int slash=tail.indexOf('/');children.add(path+(slash>=0?tail.substring(0,slash+1):tail));}
   for(String child:children){boolean dir=child.endsWith("/");String href=new HttpUrl.Builder().scheme("https").host("mock.invalid").encodedPath("/").build().newBuilder().addPathSegments(child.substring(1)).build().encodedPath();
    xml.append("<d:response><d:href>").append(escape(href)).append("</d:href><d:propstat><d:prop><d:resourcetype>").append(dir?"<d:collection/>":"").append("</d:resourcetype>");if(!dir)xml.append("<d:getcontentlength>").append(FILES.get(child).length).append("</d:getcontentlength>");xml.append("</d:prop><d:status>HTTP/1.1 200 OK</d:status></d:propstat></d:response>");}
   bytes=text(xml.append("</d:multistatus>").toString());
  }else if(req.method().equals("GET")&&FILES.containsKey(path)){
   android.util.Log.i("VaultMock","GET "+path);bytes=FILES.get(path);
  }else{code=404;bytes=text("not found");}
  return new Response.Builder().request(req).protocol(Protocol.HTTP_1_1).code(code).message("Mock").body(ResponseBody.create(bytes,MediaType.get(type))).build();
 }
}
