using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
namespace MusicVault {
 public static class Extras {
  public static bool Lyrics(string p){return !String.IsNullOrEmpty(p)&&new[]{".lrc",".txt",".srt",".ass",".ttml"}.Contains(Path.GetExtension(p).ToLowerInvariant());}
  public static bool Cover(string p){return !String.IsNullOrEmpty(p)&&new[]{".jpg",".jpeg",".png",".webp",".bmp"}.Contains(Path.GetExtension(p).ToLowerInvariant());}
  public static bool Supported(string p){return Meta.Audio(p)||Lyrics(p)||Cover(p);}
  public static string Kind(string p){return Lyrics(p)?"歌词":Cover(p)?"封面":"音乐文件";}
  public static string[] NameParts(string p){
   string s=Path.GetFileNameWithoutExtension(p).Trim();
   // The owner's downloads use TITLE - ARTIST. Prefer spaced delimiters; preserve hyphenated artist names.
   s=Regex.Replace(s,@"^\s*\d{1,3}\s*[-–—._]\s+(?=.+\s+[-–—－]\s+.+)","");
   MatchCollection separators=Regex.Matches(s,@"\s+[-–—－]\s+|[—－]");
   int i=-1,n=0;
   if(separators.Count>0){Match m=separators[separators.Count-1];i=m.Index;n=m.Length;}
   else if(s.Count(x=>x=='-')==1){i=s.IndexOf('-');n=1;}
   if(i>0&&i+n<s.Length){string artist=s.Substring(i+n).Trim(),title=s.Substring(0,i).Trim();if(artist.Length>0&&title.Length>0)return new[]{artist,title};}
   return new[]{"",s};
  }
  public static string PrimaryArtist(string raw){if(String.IsNullOrWhiteSpace(raw))return "";string v=raw.Split(new[]{'_',';','\0'},StringSplitOptions.RemoveEmptyEntries).FirstOrDefault()??"";v=v.Trim();if(new[]{"Various Artists","VA","群星","未知歌手"}.Contains(v,StringComparer.OrdinalIgnoreCase))return "";return Meta.Safe(v,"");}
  public static string ChooseArtist(string filenameArtist,string tagArtist){string name=PrimaryArtist(filenameArtist),tag=PrimaryArtist(tagArtist);return name.Length>0?(String.Equals(name,tag,StringComparison.OrdinalIgnoreCase)?tag:name):tag;}
  public static void Find(Track t){
   string dir=Path.GetDirectoryName(t.LocalPath),stem=Path.GetFileNameWithoutExtension(t.LocalPath);
   try{
    var files=Directory.EnumerateFiles(dir).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase).ToArray();
    Func<string,bool> same=x=>String.Equals(Path.GetFileNameWithoutExtension(x),stem,StringComparison.OrdinalIgnoreCase);
    t.LyricPath=files.FirstOrDefault(x=>same(x)&&Lyrics(x)&&Path.GetExtension(x).Equals(".lrc",StringComparison.OrdinalIgnoreCase))??files.FirstOrDefault(x=>same(x)&&Lyrics(x));
    t.TranslatedLyricPath=files.FirstOrDefault(x=>String.Equals(Path.GetFileName(x),stem+".tlyric.lrc",StringComparison.OrdinalIgnoreCase));
    t.CoverPath=files.FirstOrDefault(x=>same(x)&&Cover(x))??files.FirstOrDefault(x=>Cover(x)&&new[]{"cover","folder","front","album","封面"}.Contains(Path.GetFileNameWithoutExtension(x),StringComparer.OrdinalIgnoreCase));
    if(files.Count(Meta.Audio)==1){if(t.LyricPath==null){var l=files.Where(Lyrics).ToArray();if(l.Length==1)t.LyricPath=l[0];}if(t.CoverPath==null){var c=files.Where(Cover).ToArray();if(c.Length==1)t.CoverPath=c[0];}}
   }catch(IOException){}catch(UnauthorizedAccessException){}
  }
  public static string SideName(Track t,string path){return Path.GetFileNameWithoutExtension(t.FileName)+(path.EndsWith(".tlyric.lrc",StringComparison.OrdinalIgnoreCase)?".tlyric.lrc":Path.GetExtension(path).ToLowerInvariant());}
 }
}