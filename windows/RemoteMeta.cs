using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Collections.Generic;
namespace MusicVault {
 public sealed class RemoteMeta {
  public string Artist="",AlbumArtist="",Album="",Title="",Lyrics="",CoverExt="";
  public byte[] Cover;int pictureRank=-1;
  public static RemoteMeta Read(Stream input){var m=new RemoteMeta();try{using(var r=new BinaryReader(input,Encoding.UTF8,true)){byte[] h=r.ReadBytes(4);if(h.Length!=4)return m;string magic=Encoding.ASCII.GetString(h);if(magic=="fLaC")m.Flac(r);else if(h[0]==73&&h[1]==68&&h[2]==51)m.Id3(r,h[3]);}}catch(IOException){}catch(ArgumentException){}return m;}
  static byte[] Exact(BinaryReader r,int n){if(n<0||n>16*1024*1024)throw new InvalidDataException();var b=r.ReadBytes(n);if(b.Length!=n)throw new EndOfStreamException();return b;}
  static void Skip(BinaryReader r,int n){byte[] b=new byte[8192];while(n>0){int k=r.Read(b,0,Math.Min(n,b.Length));if(k<=0)throw new EndOfStreamException();n-=k;}}
  static int Big(BinaryReader r){return (r.ReadByte()<<24)|(r.ReadByte()<<16)|(r.ReadByte()<<8)|r.ReadByte();}
  static int BigAt(byte[] b,int i){return (b[i]<<24)|(b[i+1]<<16)|(b[i+2]<<8)|b[i+3];}
  static int SafeInt(byte[] b,int i){return (b[i]<<21)|(b[i+1]<<14)|(b[i+2]<<7)|b[i+3];}
  void Flac(BinaryReader r){int total=4;bool last=false;for(int k=0;k<512&&!last;k++){byte h=r.ReadByte();last=(h&128)!=0;int len=(r.ReadByte()<<16)|(r.ReadByte()<<8)|r.ReadByte();total+=4+len;if(total>16*1024*1024)return;int kind=h&127;if(kind!=4&&kind!=6){Skip(r,len);continue;}var bytes=Exact(r,len);using(var s=new MemoryStream(bytes))using(var c=new BinaryReader(s)){if(kind==4){uint v=c.ReadUInt32();if(v>s.Length-s.Position)continue;s.Seek(v,SeekOrigin.Current);uint count=c.ReadUInt32();if(count>10000)continue;for(int i=0;i<count;i++){uint n=c.ReadUInt32();if(n>s.Length-s.Position)break;string line=Encoding.UTF8.GetString(Exact(c,(int)n));int eq=line.IndexOf('=');if(eq>0)Tag(line.Substring(0,eq),line.Substring(eq+1));}}else{try{int type=Big(c),ml=Big(c);string mime=Encoding.ASCII.GetString(Exact(c,ml));int dl=Big(c);Skip(c,dl);for(int j=0;j<4;j++)Big(c);int n=Big(c);if(n>0&&n<=s.Length-s.Position)Picture(type,Exact(c,n));}catch(IOException){}}}}}
  void Tag(string key,string value){value=(value??"").Trim('\0',' ','\r','\n');if(String.IsNullOrWhiteSpace(value))return;switch(key.ToUpperInvariant().Replace(" ","")){case "ARTIST":if(Artist=="")Artist=value;break;case "ALBUMARTIST":if(AlbumArtist=="")AlbumArtist=value;break;case "ALBUM":Album=value;break;case "TITLE":Title=value;break;case "LYRICS":case "UNSYNCEDLYRICS":case "SYNCEDLYRICS":case "UNSYNCEDLYRIC":case "LYRIC":if(Lyrics==""||value.Contains("[00:"))Lyrics=value;break;}}
  void Picture(int type,byte[] b){string ext=b.Length>8&&b[0]==137&&b[1]==80&&b[2]==78&&b[3]==71?".png":b.Length>3&&b[0]==255&&b[1]==216?".jpg":b.Length>12&&Encoding.ASCII.GetString(b,0,4)=="RIFF"&&Encoding.ASCII.GetString(b,8,4)=="WEBP"?".webp":"";int rank=type==3?2:1;if(ext!=""&&b.Length<=12*1024*1024&&rank>pictureRank){Cover=b;CoverExt=ext;pictureRank=rank;}}
  static Encoding Enc(int method){switch(method){case 0:return Encoding.GetEncoding(28591);case 1:return Encoding.Unicode;case 2:return Encoding.BigEndianUnicode;default:return Encoding.UTF8;}}
  static string Text(byte[] b,int start,int end,int method){if(end<=start)return "";Encoding e=Enc(method);if(method==1&&end-start>=2&&b[start]==254&&b[start+1]==255)e=Encoding.BigEndianUnicode;return e.GetString(b,start,end-start).Trim('\ufeff','\0');}
  static int Terminator(byte[] b,int pos,int e){int step=e==1||e==2?2:1;for(int i=pos;i+step-1<b.Length;i+=step)if(b[i]==0&&(step==1||b[i+1]==0))return i;return b.Length;}
  static int After(byte[] b,int pos,int e){int n=Terminator(b,pos,e);return Math.Min(b.Length,n+(e==1||e==2?2:1));}
  void Id3(BinaryReader r,int ver){if(ver!=3&&ver!=4)return;byte rev=r.ReadByte(),flags=r.ReadByte();byte[] size=Exact(r,4);if(size.Any(x=>x>=128))return;int len=SafeInt(size,0);if(len<=0||len>16*1024*1024-10)return;byte[] b=Exact(r,len);if((flags&128)!=0){var list=new List<byte>();for(int j=0;j<b.Length;j++){list.Add(b[j]);if(b[j]==255&&j+1<b.Length&&b[j+1]==0)j++;}b=list.ToArray();}
   int p=0;if((flags&64)!=0&&b.Length>=4){int x=ver==4?SafeInt(b,0):BigAt(b,0)+4;if(x<4||x>b.Length)return;p=x;}
   while(p+10<=b.Length){if(b[p]==0)break;string id=Encoding.ASCII.GetString(b,p,4);int n=ver==4?SafeInt(b,p+4):BigAt(b,p+4);byte fl=b[p+9];p+=10;if(n<=0||n>b.Length-p)break;byte[] f=new byte[n];Buffer.BlockCopy(b,p,f,0,n);p+=n;if(fl!=0||f.Length<1||f[0]>3)continue;int enc=f[0];if(id=="TIT2")Tag("TITLE",Text(f,1,f.Length,enc));else if(id=="TPE1")Tag("ARTIST",Text(f,1,f.Length,enc));else if(id=="TPE2")Tag("ALBUMARTIST",Text(f,1,f.Length,enc));else if(id=="TALB")Tag("ALBUM",Text(f,1,f.Length,enc));else if(id=="USLT"&&f.Length>4){int q=After(f,4,enc);Tag("LYRICS",Text(f,q,f.Length,enc));}else if(id=="TXXX"){int q=Terminator(f,1,enc);string key=Text(f,1,q,enc);Tag(key,Text(f,After(f,1,enc),f.Length,enc));}else if(id=="APIC"){int q=After(f,1,0);if(q<f.Length){int type=f[q];q=After(f,q+1,enc);if(q<f.Length){byte[] pic=new byte[f.Length-q];Buffer.BlockCopy(f,q,pic,0,pic.Length);Picture(type,pic);}}}else if(id=="SYLT"&&f.Length>6&&f[4]==2){int q=After(f,6,enc);var text=new StringBuilder();while(q<f.Length){int z=Terminator(f,q,enc);string line=Text(f,q,z,enc);q=After(f,q,enc);if(q+4>f.Length)break;int ms=BigAt(f,q);q+=4;if(ms<0)continue;text.AppendFormat("[{0:00}:{1:00}.{2:00}]{3}\n",ms/60000,ms/1000%60,ms/10%100,line);}Tag("SYNCEDLYRICS",text.ToString());}}
  }
  public string LyricExt {get{return System.Text.RegularExpressions.Regex.IsMatch(Lyrics??"",@"\[\d{1,3}:\d{2}")?".lrc":".txt";}}
 }
}
