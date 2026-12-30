using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media.Imaging;
namespace MusicVault {
 public static class FlacExtras {
  sealed class Block {public int Kind; public byte[] Bytes;}
  static void Big(BinaryWriter w,int n){w.Write((byte)(n>>24));w.Write((byte)(n>>16));w.Write((byte)(n>>8));w.Write((byte)n);}
  static byte[] Picture(string path){
   if(new FileInfo(path).Length>12*1024*1024)return null;var data=File.ReadAllBytes(path);
   string mime=data.Length>8&&data[0]==137&&data[1]==80&&data[2]==78&&data[3]==71?"image/png":data.Length>3&&data[0]==255&&data[1]==216?"image/jpeg":null;
   if(mime==null)return null;
   int width,height,depth;using(var ms=new MemoryStream(data)){var frame=BitmapDecoder.Create(ms,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames[0];width=frame.PixelWidth;height=frame.PixelHeight;depth=frame.Format.BitsPerPixel;}
   using(var ms=new MemoryStream())using(var w=new BinaryWriter(ms)){Big(w,3);var m=Encoding.ASCII.GetBytes(mime);Big(w,m.Length);w.Write(m);Big(w,0);Big(w,width);Big(w,height);Big(w,depth);Big(w,0);Big(w,data.Length);w.Write(data);return ms.ToArray();}
  }
  static string ReadLyric(string path){
   if(new FileInfo(path).Length>1024*1024)return "";
   byte[] b=File.ReadAllBytes(path);if(b.Length==0)return "";
   if(b.Length>=2&&((b[0]==255&&b[1]==254)||(b[0]==254&&b[1]==255)))return (b[0]==255?Encoding.Unicode:Encoding.BigEndianUnicode).GetString(b).TrimStart('\ufeff');
   try{return new UTF8Encoding(false,true).GetString(b).TrimStart('\ufeff');}catch(DecoderFallbackException){return Encoding.GetEncoding(54936).GetString(b);}
  }
  static byte[] Comments(byte[] orig,string lyric){
   byte[] vendor=Encoding.UTF8.GetBytes("MusicVault");var tags=new List<byte[]>();
   if(orig!=null){using(var ms=new MemoryStream(orig))using(var r=new BinaryReader(ms)){uint n=r.ReadUInt32();if(n>ms.Length-ms.Position)throw new InvalidDataException();vendor=r.ReadBytes((int)n);uint count=r.ReadUInt32();if(count>10000)throw new InvalidDataException();for(int i=0;i<count;i++){n=r.ReadUInt32();if(n>ms.Length-ms.Position)throw new InvalidDataException();tags.Add(r.ReadBytes((int)n));}}}
   tags.Add(Encoding.UTF8.GetBytes("LYRICS="+lyric));
   using(var ms=new MemoryStream())using(var w=new BinaryWriter(ms)){w.Write(vendor.Length);w.Write(vendor);w.Write(tags.Count);foreach(var t in tags){w.Write(t.Length);w.Write(t);}return ms.ToArray();}
  }
  public static string Prepare(Track t){
   if(!Path.GetExtension(t.LocalPath).Equals(".flac",StringComparison.OrdinalIgnoreCase)||((t.LyricPath==null||t.EmbeddedLyrics)&&(t.CoverPath==null||t.EmbeddedCover)))return null;
   string tmp=null;
   try{using(var src=File.OpenRead(t.LocalPath))using(var r=new BinaryReader(src)){
    if(Encoding.ASCII.GetString(r.ReadBytes(4))!="fLaC")return null;var blocks=new List<Block>();bool last=false;long total=0;
    while(!last&&blocks.Count<512){byte h=r.ReadByte();last=(h&128)!=0;int n=(r.ReadByte()<<16)|(r.ReadByte()<<8)|r.ReadByte();total+=n;if(total>64L*1024*1024||n>src.Length-src.Position)return null;blocks.Add(new Block{Kind=h&127,Bytes=r.ReadBytes(n)});}
    if(!last||blocks.Count==0||blocks[0].Kind!=0||blocks[0].Bytes.Length!=34)return null;
    bool changed=false;
    if(t.LyricPath!=null&&!t.EmbeddedLyrics&&(Path.GetExtension(t.LyricPath).Equals(".lrc",StringComparison.OrdinalIgnoreCase)||Path.GetExtension(t.LyricPath).Equals(".txt",StringComparison.OrdinalIgnoreCase))){string lyric=ReadLyric(t.LyricPath);if(!String.IsNullOrWhiteSpace(lyric)){var c=blocks.FirstOrDefault(x=>x.Kind==4);if(c==null){c=new Block{Kind=4};blocks.Add(c);}c.Bytes=Comments(c.Bytes,lyric);changed=true;}}
    if(t.CoverPath!=null&&!t.EmbeddedCover&&!blocks.Any(x=>x.Kind==6)){byte[] pic=Picture(t.CoverPath);if(pic!=null){blocks.Add(new Block{Kind=6,Bytes=pic});changed=true;}}
    if(!changed)return null;
    tmp=Path.Combine(Path.GetTempPath(),"MusicVault-"+Guid.NewGuid().ToString("N")+".flac");
    using(var dst=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write))using(var w=new BinaryWriter(dst)){
     w.Write(Encoding.ASCII.GetBytes("fLaC"));for(int i=0;i<blocks.Count;i++){var b=blocks[i];int n=b.Bytes.Length;if(n>0xffffff)throw new IOException("FLAC 标签过大");w.Write((byte)(b.Kind|(i==blocks.Count-1?128:0)));w.Write((byte)(n>>16));w.Write((byte)(n>>8));w.Write((byte)n);w.Write(b.Bytes);}w.Flush();src.CopyTo(dst);}
    return tmp;
   }}catch{if(tmp!=null&&File.Exists(tmp))File.Delete(tmp);return null;}
  }
 }
}