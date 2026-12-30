package com.xz1.musicvault;
import okhttp3.*;import java.io.*;import java.nio.charset.StandardCharsets;
/** Test-only HTTPS WebDAV mock: no request ever reaches a real host. */
final class MockCredentials implements Interceptor {
 @Override public Response intercept(Chain chain)throws IOException{
  Request req=chain.request();String host=req.url().host();int code=207;
  if("offline.invalid".equals(host))throw new IOException("Simulated offline");
  if(!"credential-ok.invalid".equals(host))code=401;
  if(!Credentials.basic("synthetic-user","synthetic-pass",StandardCharsets.UTF_8).equals(req.header("Authorization")))code=401;
  if(!"PROPFIND".equals(req.method()))code=404;
  android.util.Log.i("VaultCredMock",host+" "+req.url().encodedPath()+" "+code);
  String xml="<d:multistatus xmlns:d='DAV:'><d:response><d:href>/Music/</d:href><d:propstat><d:prop><d:resourcetype><d:collection/></d:resourcetype></d:prop><d:status>HTTP/1.1 200 OK</d:status></d:propstat></d:response></d:multistatus>";
  return new Response.Builder().request(req).protocol(Protocol.HTTP_1_1).code(code).message("Mock").body(ResponseBody.create(xml,MediaType.get("application/xml; charset=utf-8"))).build();
 }
}
