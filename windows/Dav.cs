using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using System.Security.Cryptography;

namespace MusicVault {
 public sealed class RemoteItem {
  public Uri Url; public string Name {get;set;} public bool Folder; public long Length; public string ETag;
  public string Kind {get{return Folder?"目录":Extras.Kind(Name);}}
  public string Size {get;set;}
 }
 public sealed class Dav : IDisposable {
  public readonly Uri Root; readonly HttpClient client; readonly string auth;
  public static Uri RootUri(string s){
   Uri u; if(!Uri.TryCreate(s.Trim(),UriKind.Absolute,out u)||u.Scheme!="https"||u.UserInfo!=""||u.Query!=""||u.Fragment!=""||Parts(u).Length==0)throw new ArgumentException("请输入专用音乐目录的 HTTPS 完整地址。");
   if(!u.AbsolutePath.EndsWith("/"))u=new Uri(u.AbsoluteUri+"/");
   if(EncodedSeparator(u)||Parts(u).Any(p=>!ValidPart(p)))throw new ArgumentException("云库路径无效。");
   return u;
  }
  public Dav(string url,string user,string pass){Root=RootUri(url);auth=Convert.ToBase64String(Encoding.UTF8.GetBytes(user+":"+pass)); client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate});client.Timeout=TimeSpan.FromMinutes(10);}
  public static string[] Parts(Uri u){return u.AbsolutePath.Split(new[]{'/'},StringSplitOptions.RemoveEmptyEntries).Select(Uri.UnescapeDataString).ToArray();}
  static bool EncodedSeparator(Uri u){return System.Text.RegularExpressions.Regex.IsMatch(u.OriginalString,"% (?:25)*(?:2f|5c|00|2e)".Replace(" ",""),System.Text.RegularExpressions.RegexOptions.IgnoreCase);}
  static bool ValidPart(string s){return !String.IsNullOrWhiteSpace(s)&&s!="."&&s!=".."&&s.IndexOfAny(new[]{'/','\\'})<0&&!s.Any(Char.IsControl);}
  public bool Inside(Uri u){if(u==null||!u.IsAbsoluteUri||u.Scheme!="https"||!String.Equals(u.Host,Root.Host,StringComparison.OrdinalIgnoreCase)||u.Port!=Root.Port||u.UserInfo!=""||u.Query!=""||u.Fragment!=""||EncodedSeparator(u))return false;var p=Parts(u);var r=Parts(Root);return p.Length>=r.Length&&p.Take(r.Length).SequenceEqual(r)&&p.All(ValidPart);}
  public bool Same(Uri a,Uri b){return Inside(a)&&Inside(b)&&Parts(a).SequenceEqual(Parts(b));}
  public Uri Child(Uri d,string name,bool folder){if(!Inside(d)||!ValidPart(name))throw new ArgumentException("文件名或目录无效");var u=new Uri(d.AbsoluteUri.TrimEnd('/')+"/"+Uri.EscapeDataString(name)+(folder?"/":""));if(!Inside(u))throw new ArgumentException("路径不在音乐库");return u;}
  public Uri Parent(Uri u){if(!Inside(u)||Same(u,Root))return Root;var parts=Parts(u).Skip(Parts(Root).Length).ToArray();Uri result=Root;foreach(var p in parts.Take(parts.Length-1))result=Child(result,p,true);return result;}
  HttpRequestMessage Request(string method,Uri u){if(!Inside(u))throw new ArgumentException("路径不在音乐库");var req=new HttpRequestMessage(new HttpMethod(method),u);req.Headers.Authorization=new AuthenticationHeaderValue("Basic",auth);return req;}
  HttpResponseMessage Send(HttpRequestMessage r){return client.SendAsync(r,HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult();}
  static void Check(HttpResponseMessage r){if(!r.IsSuccessStatusCode)throw new DavError((int)r.StatusCode);}
  public void Connect(bool create){try{List(Root);}catch(DavError e){if(e.Code!=404||!create)throw;using(var req=Request("MKCOL",Root))using(var r=Send(req)){if((int)r.StatusCode!=405)Check(r);}List(Root);}}
  public List<RemoteItem> List(Uri dir){
   const string xml="<?xml version=\"1.0\"?><d:propfind xmlns:d=\"DAV:\"><d:prop><d:resourcetype/><d:getetag/><d:getcontentlength/></d:prop></d:propfind>";
   using(var req=Request("PROPFIND",dir)){req.Headers.TryAddWithoutValidation("Depth","1");req.Content=new StringContent(xml,Encoding.UTF8,"application/xml");
    using(var resp=Send(req)){Check(resp);using(var stream=resp.Content.ReadAsStreamAsync().GetAwaiter().GetResult())using(var reader=XmlReader.Create(stream,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=10000000})){
     XNamespace ns="DAV:";var doc=XDocument.Load(reader);var items=new List<RemoteItem>();var seen=new HashSet<string>(StringComparer.Ordinal);
     foreach(var e in doc.Descendants(ns+"response")){
      var href=(string)e.Element(ns+"href");Uri u;if(String.IsNullOrEmpty(href)||!Uri.TryCreate(dir,href.Trim(),out u)||!Inside(u)||Same(u,dir))continue;var p=Parts(u);var d=Parts(dir);if(p.Length!=d.Length+1||!p.Take(d.Length).SequenceEqual(d))continue;
      var good=e.Elements(ns+"propstat").Where(x=>((string)x.Element(ns+"status")??"").Contains(" 200 ")).Select(x=>x.Element(ns+"prop")).Where(x=>x!=null).ToList();
      if(good.Count==0)continue;var type=good.Select(x=>x.Element(ns+"resourcetype")).FirstOrDefault(x=>x!=null);bool folder=(type!=null&&type.Element(ns+"collection")!=null)||u.AbsolutePath.EndsWith("/");
      string name=p[p.Length-1];if(!folder&&!Extras.Supported(name))continue;if(folder&&!u.AbsolutePath.EndsWith("/"))u=new Uri(u.AbsoluteUri+"/");if(!seen.Add(u.AbsoluteUri))continue;
      long length=0;long.TryParse(good.Select(x=>(string)x.Element(ns+"getcontentlength")).FirstOrDefault(x=>x!=null),out length);
      items.Add(new RemoteItem{Url=u,Folder=folder,Name=name,ETag=good.Select(x=>(string)x.Element(ns+"getetag")).FirstOrDefault(x=>x!=null),Length=length,Size=folder?"":Meta.Bytes(length)});
     }
     return items.OrderBy(x=>!x.Folder).ThenBy(x=>x.Name,StringComparer.CurrentCultureIgnoreCase).ToList();
    }}
   }
  }
  public Uri EnsureFolder(Uri parent,string name){
   var old=List(parent).FirstOrDefault(x=>String.Equals(x.Name.Normalize(),name.Normalize(),StringComparison.OrdinalIgnoreCase));if(old!=null){if(!old.Folder)throw new IOException("同名文件占用了目录："+name);return old.Url;}
   Uri folder=Child(parent,name,true);using(var req=Request("MKCOL",folder))using(var r=Send(req)){if((int)r.StatusCode!=405&&(int)r.StatusCode!=409)Check(r);}
   var found=List(parent).FirstOrDefault(x=>x.Folder&&Same(x.Url,folder));if(found==null)throw new IOException("无法确认目录已创建："+name);return found.Url;
  }
  public void Upload(Uri dir,Track t){if(!Meta.Audio(t.FileName))throw new IOException("无效音频文件名");UploadFile(dir,t.LocalPath,t.FileName,t.Length,false);} public void UploadFile(Uri dir,string path,string name,long length,bool skipExisting){if(!Extras.Supported(name)||!Meta.SafeFile(name).Equals(name,StringComparison.OrdinalIgnoreCase))throw new IOException("无效文件名");
   if(List(dir).Any(x=>String.Equals(x.Name.Normalize(),name.Normalize(),StringComparison.OrdinalIgnoreCase))){if(skipExisting)return;throw new IOException("同名文件已存在，未覆盖");}
   Uri u=Child(dir,name,false);using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){if(input.Length!=length||input.Length<=0)throw new IOException("文件已改变或为空");
    using(var req=Request("PUT",u)){req.Headers.TryAddWithoutValidation("If-None-Match","*");req.Content=new StreamContent(input);req.Content.Headers.ContentType=new MediaTypeHeaderValue("application/octet-stream");req.Content.Headers.ContentLength=input.Length;using(var r=Send(req))Check(r);}
   }
  }
  public void Download(RemoteItem item,string target){if(item.Folder||!Extras.Supported(item.Name)||!Inside(item.Url))throw new IOException("只能下载音频文件");string temp=target+"."+Guid.NewGuid().ToString("N")+".part";try{using(var req=Request("GET",item.Url))using(var r=Send(req)){Check(r);using(var src=r.Content.ReadAsStreamAsync().GetAwaiter().GetResult())using(var dst=new FileStream(temp,FileMode.CreateNew,FileAccess.Write)){src.CopyTo(dst);if(r.Content.Headers.ContentLength.HasValue&&dst.Length!=r.Content.Headers.ContentLength.Value)throw new IOException("下载长度不符");}}
    if(File.Exists(target))File.Replace(temp,target,null);else File.Move(temp,target);
   }finally{if(File.Exists(temp))File.Delete(temp);}
  }
  public void Delete(RemoteItem item){if(item.Folder||!Extras.Supported(item.Name)||!Inside(item.Url)||Same(item.Url,Root))throw new IOException("只允许删除单个歌曲");using(var req=Request("DELETE",item.Url)){if(!String.IsNullOrWhiteSpace(item.ETag))req.Headers.TryAddWithoutValidation("If-Match",item.ETag);using(var r=Send(req))Check(r);}}
  public void Move(RemoteItem item,Uri folder){if(item.Folder||!Extras.Supported(item.Name)||!Inside(item.Url)||!Inside(folder)||Same(item.Url,Root))throw new IOException("只可整理音乐库中的单个文件");Uri to=Child(folder,item.Name,false);if(Same(item.Url,to))return;using(var req=Request("MOVE",item.Url)){req.Headers.TryAddWithoutValidation("Destination",to.AbsoluteUri);req.Headers.TryAddWithoutValidation("Overwrite","F");if(!String.IsNullOrWhiteSpace(item.ETag))req.Headers.TryAddWithoutValidation("If-Match",item.ETag);using(var r=Send(req))Check(r);}}
  // Read only the bounded metadata prefix of an existing user-owned cloud track.
  public T Header<T>(RemoteItem item,Func<Stream,T> parse){if(item.Folder||!Meta.Audio(item.Name)||!Inside(item.Url))throw new IOException("无效音频路径");using(var req=Request("GET",item.Url)){req.Headers.Range=new RangeHeaderValue(0,16L*1024*1024-1);req.Headers.TryAddWithoutValidation("Accept-Encoding","identity");if(!String.IsNullOrWhiteSpace(item.ETag)&&!item.ETag.StartsWith("W/"))req.Headers.TryAddWithoutValidation("If-Match",item.ETag);using(var resp=Send(req)){Check(resp);if(resp.StatusCode==HttpStatusCode.PartialContent&&resp.Content.Headers.ContentRange!=null&&resp.Content.Headers.ContentRange.From!=0)throw new IOException("非文件开头");using(var stream=resp.Content.ReadAsStreamAsync().GetAwaiter().GetResult())return parse(stream);}}}
  public void UploadBytes(Uri dir,string name,byte[] bytes){if(bytes==null||bytes.Length==0||bytes.Length>16*1024*1024||(!Extras.Lyrics(name)&&!Extras.Cover(name))||!Path.GetFileName(name).Equals(name,StringComparison.Ordinal))throw new IOException("无效附件");Uri u=Child(dir,name,false);using(var req=Request("PUT",u)){req.Headers.TryAddWithoutValidation("If-None-Match","*");req.Content=new ByteArrayContent(bytes);req.Content.Headers.ContentType=new MediaTypeHeaderValue("application/octet-stream");using(var resp=Send(req))Check(resp);}}
  public long? QuotaAvailable(){const string xml="<?xml version=\"1.0\"?><d:propfind xmlns:d=\"DAV:\"><d:prop><d:quota-available-bytes/></d:prop></d:propfind>";using(var req=Request("PROPFIND",Root)){req.Headers.TryAddWithoutValidation("Depth","0");req.Content=new StringContent(xml,Encoding.UTF8,"application/xml");using(var resp=Send(req)){Check(resp);using(var st=resp.Content.ReadAsStreamAsync().GetAwaiter().GetResult())using(var r=XmlReader.Create(st,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=1000000})){XNamespace ns="DAV:";var doc=XDocument.Load(r);foreach(var el in doc.Descendants(ns+"quota-available-bytes")){long n;if(long.TryParse(el.Value,out n)&&n>=0)return n;}}}}return null;}
  public void Dispose(){client.Dispose();}
 }
 public sealed class DavError:IOException{public int Code;public DavError(int c):base("WebDAV HTTP "+c){Code=c;}}
 public sealed class Account {
  public string Url,User,Password;
  static string ProfileDirectory {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MusicVault");}}
  static string FilePath(string dir,bool pending){return Path.Combine(dir,pending?"connection.pending.xml":"connection.xml");}
  static XElement ReadXml(string path){
   using(var r=XmlReader.Create(path,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=100000}))return XElement.Load(r);
  }
  public bool Matches(string url,string user){try{return String.Equals(User,user,StringComparison.Ordinal)&&String.Equals(Dav.RootUri(Url).AbsoluteUri,Dav.RootUri(url).AbsoluteUri,StringComparison.Ordinal);}catch(Exception){return false;}}
  public static Account LoadAt(string dir,bool pending){
   string path=FilePath(dir,pending);if(!File.Exists(path))return null;var e=ReadXml(path);var cipher=Convert.FromBase64String((string)e.Element("password"));
   var a=new Account{Url=(string)e.Element("url"),User=(string)e.Element("user"),Password=Encoding.UTF8.GetString(ProtectedData.Unprotect(cipher,null,DataProtectionScope.CurrentUser))};
   if(String.IsNullOrEmpty(a.Url)||String.IsNullOrEmpty(a.User)||String.IsNullOrEmpty(a.Password))throw new IOException("原保存凭据不完整，请重新输入密码一次。");return a;
  }
  public static Account Load(){return LoadAt(ProfileDirectory,false);}
  public static Account LoadPending(){return LoadAt(ProfileDirectory,true);}
  public static Account Identity(){foreach(bool pending in new[]{false,true})try{string p=FilePath(ProfileDirectory,pending);if(File.Exists(p)){var e=ReadXml(p);return new Account{Url=(string)e.Element("url"),User=(string)e.Element("user")};}}catch(Exception){}return null;}
  public static bool HasSaved(){return File.Exists(FilePath(ProfileDirectory,false))||File.Exists(FilePath(ProfileDirectory,true));}
  public void SaveAt(string dir,bool pending){
   if(String.IsNullOrEmpty(User)||String.IsNullOrEmpty(Password))throw new ArgumentException("连接信息不完整。");
   string canonical=Dav.RootUri(Url).AbsoluteUri,path=FilePath(dir,pending),temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";Directory.CreateDirectory(dir);
   byte[] b=ProtectedData.Protect(Encoding.UTF8.GetBytes(Password),null,DataProtectionScope.CurrentUser);
   try{
    using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){new XElement("connection",new XElement("url",canonical),new XElement("user",User),new XElement("password",Convert.ToBase64String(b))).Save(output);output.Flush(true);}
    if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
   }finally{if(File.Exists(temp))File.Delete(temp);}
   if(!pending){try{string staged=FilePath(dir,true);if(File.Exists(staged))File.Delete(staged);}catch(IOException){}catch(UnauthorizedAccessException){}}
  }
  public void Save(){SaveAt(ProfileDirectory,false);}
  public void SavePending(){SaveAt(ProfileDirectory,true);}
  public static void ClearAt(string dir){foreach(bool pending in new[]{false,true}){string p=FilePath(dir,pending);if(File.Exists(p))File.Delete(p);}}
  public static void Clear(){ClearAt(ProfileDirectory);}
 }
}
