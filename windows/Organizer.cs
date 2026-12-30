using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
namespace MusicVault {
 public static class Organizer {
  public sealed class Plan {public RemoteItem Song; public string Artist,Album; public List<RemoteItem> Extras=new List<RemoteItem>();}
  public static bool Unknown(string s){return String.IsNullOrWhiteSpace(s)||new[]{"未知歌手","未知艺术家","未知艺人","未知专辑","未命名专辑","未分类专辑","unknown artist","unknown album","unknown","未分类"}.Contains(s.Trim(),StringComparer.OrdinalIgnoreCase);}
  public static string Artist(string file){
   string artist=Extras.PrimaryArtist(Extras.NameParts(file)[0]);return Unknown(artist)?null:artist;
  }
  public static List<Plan> Discover(Dav d){
   var plans=new List<Plan>();var root=d.List(d.Root);Scan(d,root,null,plans);
   foreach(var artistDir in root.Where(x=>x.Folder&&Unknown(x.Name))){var contents=d.List(artistDir.Url);Scan(d,contents,null,plans);foreach(var album in contents.Where(x=>x.Folder)){Scan(d,d.List(album.Url),album.Name,plans);}}
   return plans;
  }
  static void Scan(Dav d,List<RemoteItem> files,string album,List<Plan> result){
   foreach(var f in files.Where(x=>!x.Folder&&Meta.Audio(x.Name))){
    string artist=Artist(f.Name);if(artist==null)continue;
    var p=new Plan{Song=f,Artist=artist,Album=Unknown(album)?"未命名专辑":Meta.Safe(album,"未命名专辑")};
    string stem=Path.GetFileNameWithoutExtension(f.Name);
    p.Extras=files.Where(x=>!x.Folder&&!Meta.Audio(x.Name)&&Extras.Supported(x.Name)&&String.Equals(Path.GetFileNameWithoutExtension(x.Name),stem,StringComparison.OrdinalIgnoreCase)).ToList();
    result.Add(p);
   }
  }
  public static string Apply(Dav d,List<Plan> plans){
   int good=0,failed=0;var detail=new StringBuilder();
   foreach(var p in plans){try{
    Uri dir=d.EnsureFolder(d.EnsureFolder(d.Root,p.Artist),p.Album);
    var existing=d.List(dir);var files=new[]{p.Song}.Concat(p.Extras).ToArray();
    if(files.Any(f=>existing.Any(x=>String.Equals(x.Name,f.Name,StringComparison.OrdinalIgnoreCase))))throw new IOException("目标存在同名文件，已跳过");
    foreach(var f in files)d.Move(f,dir);
    good++;
   }catch(Exception e){failed++;detail.AppendLine(p.Song.Name+"： "+e.Message);}}
   return "已整理 "+good+" 首；未完成 "+failed+" 首。"+Environment.NewLine+detail.ToString();
  }
 }
}