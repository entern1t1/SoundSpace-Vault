using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace MusicVault {
 public sealed class Track {
  public string LocalPath {get;set;}
  public string Title {get;set;}
  public string Artist {get;set;}
  public string Album {get;set;}
  public string FileName {get;set;}
  public string Status {get;set;}
  public string Number {get;set;} public string LyricPath {get;set;} public string TranslatedLyricPath {get;set;} public string CoverPath {get;set;} public bool EmbeddedLyrics {get;set;} public bool EmbeddedCover {get;set;} public bool AudioUploaded {get;set;} public string LyricStatus {get{return TranslatedLyricPath!=null?"双语":LyricPath!=null?"外置":EmbeddedLyrics?"内嵌":"—";}} public string CoverStatus {get{return CoverPath!=null?"外置":EmbeddedCover?"内嵌":"—";}}
  public long Length {get;set;}
  public string Size {get{return Meta.Bytes(Length);}}
  public string Destination {get{return Artist+" / "+Album+" / "+FileName;}}
 }
 public static class Meta {
  static readonly HashSet<string> extensions=new HashSet<string>(StringComparer.OrdinalIgnoreCase){".mp3",".flac",".wav",".wave",".m4a",".aac",".ogg",".opus",".wma",".ape",".alac",".aiff",".aif",".wv",".dsf",".dff",".mka",".amr"};
  public static bool Audio(string s){return !String.IsNullOrWhiteSpace(s)&&extensions.Contains(Path.GetExtension(s));}
  public static string Bytes(long n){return n>=1048576?String.Format("{0:0.0} MB",(double)n/1048576):String.Format("{0:0} KB",(double)n/1024);}
  public static string Safe(string raw,string fallback){
   if(raw==null)raw="";raw=raw.Normalize().Trim();var b=new StringBuilder();
   foreach(char ch in raw){b.Append(Char.IsControl(ch)||"\\/:*?\"<>|".Contains(ch.ToString())?'_':ch);}
   string s=b.ToString().Trim().TrimEnd('.',' ');if(s.Length>100)s=s.Substring(0,100).TrimEnd('.',' ');if(String.IsNullOrWhiteSpace(s)||s=="."||s=="..")return fallback;return s;
  }
  public static string SafeFile(string raw){return Safe(Path.GetFileNameWithoutExtension(raw),"track")+Path.GetExtension(raw).ToLowerInvariant();}
  public static bool ValidSegment(string s){return !String.IsNullOrWhiteSpace(s)&&s==Safe(s,"")&&s!="."&&s!="..";}
  static string First(params string[] a){return a.FirstOrDefault(x=>!String.IsNullOrWhiteSpace(x))??"";}
  static string Value(Dictionary<string,string> d,string key){string s;return d.TryGetValue(key,out s)?s:"";}
  public static Track Read(string path){
   var f=new FileInfo(path);if(!f.Exists||!Audio(f.Name)||f.Length<=0)throw new IOException("文件不可用或格式不支持");
   var tags=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
   if(f.Extension.Equals(".flac",StringComparison.OrdinalIgnoreCase)){try{tags=Flac(path);}catch(Exception){}}
   if(!tags.ContainsKey("ARTIST")||!tags.ContainsKey("ALBUM")||!tags.ContainsKey("TITLE")){
    var shell=ShellTags(f);foreach(var p in shell){if(!tags.ContainsKey(p.Key)||String.IsNullOrWhiteSpace(tags[p.Key]))tags[p.Key]=p.Value;}
   }
   var names=Extras.NameParts(f.Name); var track=new Track{LocalPath=f.FullName,Length=f.Length,FileName=SafeFile(f.Name),Title=First(Value(tags,"TITLE"),names[1]),Artist=Safe(Extras.ChooseArtist(names[0],First(Value(tags,"ALBUMARTIST"),Value(tags,"ALBUM ARTIST"),Value(tags,"ARTIST"))),"未知歌手"),Album=Safe(Value(tags,"ALBUM"),"未分类专辑"),Number=Value(tags,"TRACKNUMBER"),Status="待上传",EmbeddedLyrics=tags.Keys.Any(k=>k.IndexOf("LYRICS",StringComparison.OrdinalIgnoreCase)>=0),EmbeddedCover=tags.ContainsKey("__PICTURE")}; Extras.Find(track);return track;
  }
  static Dictionary<string,string> ShellTags(FileInfo f){
   var tags=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);object shell=null,folder=null,item=null;
   try{var type=Type.GetTypeFromProgID("Shell.Application");if(type==null)return tags;shell=Activator.CreateInstance(type);folder=((dynamic)shell).NameSpace(f.DirectoryName);if(folder==null)return tags;item=((dynamic)folder).ParseName(f.Name);if(item==null)return tags;
    string[,] props={{"ALBUMARTIST","System.Music.AlbumArtist"},{"ARTIST","System.Music.Artist"},{"ALBUM","System.Music.AlbumTitle"},{"TITLE","System.Title"},{"TRACKNUMBER","System.Music.TrackNumber"}};
    for(int i=0;i<props.GetLength(0);i++){try{object v=((dynamic)item).ExtendedProperty(props[i,1]);string s=v is Array?String.Join("; ",((Array)v).Cast<object>().Select(x=>Convert.ToString(x))):Convert.ToString(v);if(!String.IsNullOrWhiteSpace(s))tags[props[i,0]]=s;}catch(Exception){}}
   }catch(Exception){}finally{foreach(object o in new[]{item,folder,shell})if(o!=null&&Marshal.IsComObject(o))try{Marshal.ReleaseComObject(o);}catch(Exception){}}
   return tags;
  }
  static byte[] ReadExact(BinaryReader r,int length){var b=r.ReadBytes(length);if(b.Length!=length)throw new EndOfStreamException();return b;}
  public static Dictionary<string,string> Flac(string path){
   var tags=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
   using(var f=File.OpenRead(path))using(var r=new BinaryReader(f)){
    if(Encoding.ASCII.GetString(ReadExact(r,4))!="fLaC")return tags;
    bool last=false;int blocks=0;while(!last&&blocks++<512&&f.Position+4<=f.Length){byte h=r.ReadByte();last=(h&128)!=0;int type=h&127;int len=(r.ReadByte()<<16)|(r.ReadByte()<<8)|r.ReadByte();if(f.Position+len>f.Length)throw new InvalidDataException("FLAC 元数据长度异常");
     if(type==6&&len>0)tags["__PICTURE"]="1"; if(type!=4||len>8*1024*1024){f.Seek(len,SeekOrigin.Current);continue;}
     using(var mem=new MemoryStream(ReadExact(r,len)))using(var c=new BinaryReader(mem)){
      uint vendor=c.ReadUInt32();if(vendor>mem.Length-mem.Position)throw new InvalidDataException();mem.Seek(vendor,SeekOrigin.Current);uint n=c.ReadUInt32();if(n>10000)throw new InvalidDataException();
      for(int j=0;j<n;j++){uint k=c.ReadUInt32();if(k>mem.Length-mem.Position)throw new InvalidDataException();string x=Encoding.UTF8.GetString(ReadExact(c,(int)k));int eq=x.IndexOf('=');if(eq<=0)continue;string key=x.Substring(0,eq),value=x.Substring(eq+1);if(!tags.ContainsKey(key))tags[key]=value;}
     }
    }
   }return tags;
  }
 }
}
