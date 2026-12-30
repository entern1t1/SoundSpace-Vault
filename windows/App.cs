using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Markup;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using Forms=System.Windows.Forms;

namespace MusicVault{
 public sealed class AppUI {
  Window w; Dav dav; Account account; Uri current; int page; bool busy;
  readonly List<Track> tracks=new List<Track>(); List<RemoteItem> remote=new List<RemoteItem>();
  static SolidColorBrush Brush(string hex){return (SolidColorBrush)new BrushConverter().ConvertFromString(hex);}
  T Get<T>(string name) where T:class {return (T)w.FindName(name);}
  void Button(string name,Action act){Get<Button>(name).Click+=(s,e)=>{if(!busy)act();};}
  TextBlock Txt(string name){return Get<TextBlock>(name);}
  DataGrid Cloud{get{return Get<DataGrid>("RemoteGrid");}}
  DataGrid Queue{get{return Get<DataGrid>("TrackGrid");}}
  void SetStatus(string s){Txt("Status").Text=s;}
  public AppUI(bool smoke){
   using(var x=typeof(AppUI).Assembly.GetManifestResourceStream("Main.xaml"))w=(Window)XamlReader.Load(x);
   Button("NavCloud",()=>Page(0));Button("NavImport",()=>Page(1));Button("NavSettings",()=>Page(2));
   Button("Up",()=>{if(dav!=null)Load(dav.Parent(current));});Button("Refresh",()=>{if(dav!=null)Load(current);else Page(2);});
   Button("Connect",Connect);Button("PickFiles",PickFiles);Button("PickFolder",PickFolder);Button("EditTrack",Edit);Button("AttachExtras",AttachExtras);Button("ExtrasOnly",ExtrasOnly);
   Button("RemoveTrack",()=>{var t=Queue.SelectedItem as Track;if(t!=null){tracks.Remove(t);UpdateQueue();}});
   Button("Upload",Upload);Button("Download",Download);Button("Delete",Delete);Button("Organize",Organize);
   Cloud.MouseDoubleClick+=(s,e)=>{if(!busy){var r=Cloud.SelectedItem as RemoteItem;if(r!=null&&r.Folder)Load(r.Url);}};
   Get<TextBox>("Search").TextChanged+=(s,e)=>UpdateCloud();
   w.Closing+=(s,e)=>{if(busy){e.Cancel=true;SetStatus("操作进行中，请稍候。");}};
   w.Closed+=(s,e)=>{if(dav!=null)dav.Dispose();};
   if(!smoke){try{account=Account.Load();if(account!=null){Get<TextBox>("Url").Text=account.Url;Get<TextBox>("User").Text=account.User;dav=new Dav(account.Url,account.User,account.Password);current=dav.Root;}}catch(Exception){SetStatus("读取保存的连接失败，请重新设置。");}}
   if(smoke)tracks.Add(new Track{Title="示例曲目",Artist="示例歌手",Album="示例专辑",Length=12345678,FileName="示例曲目.flac",Status="待上传",EmbeddedCover=true,EmbeddedLyrics=true});Page(smoke?1:(dav!=null?0:2));
   if(!smoke&&dav!=null)w.Loaded+=(s,e)=>Load(current);
  }
  public Window Window{get{return w;}}
  void Page(int p){page=p;Get<Grid>("CloudPage").Visibility=p==0?Visibility.Visible:Visibility.Collapsed;Get<Grid>("ImportPage").Visibility=p==1?Visibility.Visible:Visibility.Collapsed;Get<ScrollViewer>("SettingsPage").Visibility=p==2?Visibility.Visible:Visibility.Collapsed;
   Txt("Heading").Text=new[]{"云端曲库","导入队列","连接设置"}[p];Txt("Subheading").Text=new[]{"专辑、歌手与原始音频文件","先预览分类，再批量上传","与鼠音使用同一个 WebDAV 目录"}[p];
   string[] ids={"NavCloud","NavImport","NavSettings"};for(int i=0;i<3;i++)Get<Button>(ids[i]).Background=Brush(i==p?"#27686B":"#354047");UpdateCloud();UpdateQueue();}
  void UpdateCloud(){string search=Get<TextBox>("Search").Text.Trim();Cloud.ItemsSource=remote.Where(x=>String.IsNullOrEmpty(search)||x.Name.IndexOf(search,StringComparison.CurrentCultureIgnoreCase)>=0).ToList();
   string label="未连接 · 请先在连接设置里添加账户";if(dav!=null&&current!=null){var parts=Dav.Parts(current).Skip(Dav.Parts(dav.Root).Length).ToArray();label=(parts.Length==0?"音乐库":String.Join(" / ",parts))+"  ·  "+remote.Count(x=>x.Folder)+" 个目录 · "+remote.Count(x=>!x.Folder&&Meta.Audio(x.Name))+" 首歌曲";}
   Txt("Breadcrumb").Text=label;
  }
  void UpdateQueue(){Queue.ItemsSource=null;Queue.ItemsSource=tracks;Txt("ImportCount").Text=tracks.Count+" 首歌曲 · "+tracks.Count(x=>x.Status!="已上传")+" 首待处理";}
  void Busy(bool on){busy=on;Get<ProgressBar>("Progress").Visibility=on?Visibility.Visible:Visibility.Collapsed;foreach(string n in new[]{"NavCloud","NavImport","NavSettings","Up","Refresh","Connect","PickFiles","PickFolder","EditTrack","AttachExtras","ExtrasOnly","RemoveTrack","Upload","Organize","Download","Delete"})Get<Button>(n).IsEnabled=!on;}
  async void Job<T>(string message,Func<T> action,Action<T> done){
   if(busy)return;Busy(true);SetStatus(message);
   try{T r=await Task.Run(action);Busy(false);done(r);}catch(Exception e){Busy(false);SetStatus("操作失败："+Error(e));}UpdateCloud();UpdateQueue();
  }
  static string Error(Exception e){if(e is DavError||e is IOException||e is ArgumentException)return e.Message;if(e is System.Net.Http.HttpRequestException)return "网络连接失败，请检查服务器或网络。";if(e is TaskCanceledException)return "网络请求超时。";return "操作失败："+e.GetType().Name;}
  void Connect(){
   string url=Get<TextBox>("Url").Text.Trim(),user=Get<TextBox>("User").Text.Trim(),pass=Get<PasswordBox>("Password").Password; if(String.IsNullOrWhiteSpace(pass)&&account!=null&&account.User==user&&account.Url.TrimEnd('/')==url.TrimEnd('/'))pass=account.Password;
   if(user==""||pass==""){SetStatus("请输入账号和应用专用密码。");return;}Dav candidate;
   try{candidate=new Dav(url,user,pass);}catch(Exception ex){SetStatus(Error(ex));return;}
   Account newAccount=new Account{Url=candidate.Root.AbsoluteUri,User=user,Password=pass};Job("正在连接 WebDAV…",()=>{try{candidate.Connect(true);var list=candidate.List(candidate.Root);newAccount.Save();return list;}catch{candidate.Dispose();throw;}},list=>{if(dav!=null)dav.Dispose();dav=candidate;account=newAccount;current=dav.Root;remote=list;Get<PasswordBox>("Password").Clear();Page(0);SetStatus("WebDAV 已连接，可以导入音乐。");});
  }
  void Load(Uri folder){if(dav==null||folder==null)return;Dav d=dav;Job("正在读取云端目录…",()=>d.List(folder),list=>{current=folder;remote=list;Get<TextBox>("Search").Clear();SetStatus("已刷新当前目录。");});}
  void PickFiles(){var dialog=new OpenFileDialog{Multiselect=true,Title="选取本地歌曲",Filter="音频文件|*.flac;*.mp3;*.m4a;*.wav;*.ogg;*.opus;*.aac;*.ape;*.wma;*.alac;*.aiff;*.wv;*.dsf;*.dff;*.mka|所有文件|*.*"};if(dialog.ShowDialog(w)==true)Scan(dialog.FileNames,null);}
  void PickFolder(){using(var dialog=new Forms.FolderBrowserDialog{Description="选择歌曲文件夹（包括子目录）",ShowNewFolderButton=false}){if(dialog.ShowDialog()==Forms.DialogResult.OK)Scan(null,dialog.SelectedPath);}}
  static IEnumerable<string> Walk(string root){var stack=new Stack<string>();stack.Push(root);while(stack.Count>0){string dir=stack.Pop();string[] files=new string[0],subs=new string[0];try{files=Directory.GetFiles(dir);subs=Directory.GetDirectories(dir);}catch(IOException){}catch(UnauthorizedAccessException){}foreach(var f in files)if(Meta.Audio(f))yield return f;foreach(var sub in subs){try{if((File.GetAttributes(sub)&FileAttributes.ReparsePoint)==0)stack.Push(sub);}catch(Exception){}}}}
  class ScanResult{public List<Track> Tracks=new List<Track>();public int Skipped;}
  void Scan(string[] files,string folder){Page(1);var existing=new HashSet<string>(tracks.Select(x=>x.LocalPath),StringComparer.OrdinalIgnoreCase);Job("正在扫描歌曲标签…",()=>{
    ScanResult r=new ScanResult();IEnumerable<string> paths=files!=null?(IEnumerable<string>)files:Walk(folder);foreach(var file in paths){if(!Meta.Audio(file)||!existing.Add(file))continue;try{r.Tracks.Add(Meta.Read(file));}catch(Exception){r.Skipped++;}}return r;
   },r=>{tracks.AddRange(r.Tracks);SetStatus("已导入 "+r.Tracks.Count+" 首，跳过 "+r.Skipped+" 个文件。请确认歌手和专辑分类。");});}
  void Edit(){Track t=Queue.SelectedItem as Track;if(t==null){SetStatus("请先选中歌曲。");return;}if(t.AudioUploaded||t.Status=="已上传"){SetStatus("已上传歌曲不能在导入队列修改云端路径。");return;}
   var editor=new Window{Title="编辑分类",Width=480,Height=330,WindowStartupLocation=WindowStartupLocation.CenterOwner,Owner=w,Background=Brush("#232B30"),Foreground=Brush("#E6F0EE"),FontFamily=w.FontFamily,ResizeMode=ResizeMode.NoResize};var panel=new StackPanel{Margin=new Thickness(20)};
   Func<string,string,TextBox> add=(title,value)=>{panel.Children.Add(new TextBlock{Text=title,Margin=new Thickness(0,0,0,5)});var field=new TextBox{Text=value,Background=Brush("#354047"),Foreground=Brush("#E6F0EE"),Padding=new Thickness(8),Margin=new Thickness(0,0,0,12)};panel.Children.Add(field);return field;};
   TextBox artist=add("专辑歌手",t.Artist),album=add("专辑",t.Album),name=add("文件名",t.FileName);var save=new Button{Content="保存分类",Padding=new Thickness(10),Background=Brush("#27686B"),Foreground=Brush("#FFFFFF")};panel.Children.Add(save);editor.Content=panel;save.Click+=(s,e)=>{string a=artist.Text.Trim(),b=album.Text.Trim(),n=name.Text.Trim();if(!Meta.ValidSegment(a)||!Meta.ValidSegment(b)||!Meta.Audio(n)||!Path.GetExtension(n).Equals(Path.GetExtension(t.LocalPath),StringComparison.OrdinalIgnoreCase)||!Meta.SafeFile(n).Equals(n,StringComparison.OrdinalIgnoreCase)){MessageBox.Show(editor,"请填写有效目录和保留原扩展名的文件名。");return;}t.Artist=a;t.Album=b;t.FileName=n;t.Status="待上传";editor.DialogResult=true;};editor.ShowDialog();UpdateQueue();
  }
  void AttachExtras(){var t=Queue.SelectedItem as Track;if(t==null){SetStatus("请先选择一首歌曲。");return;}
   var editor=new Window{Title="关联歌词与封面",Width=530,Height=330,WindowStartupLocation=WindowStartupLocation.CenterOwner,Owner=w,Background=Brush("#232B30"),Foreground=Brush("#E6F0EE"),FontFamily=w.FontFamily,ResizeMode=ResizeMode.NoResize};var panel=new StackPanel{Margin=new Thickness(20)};string lyric=t.LyricPath,cover=t.CoverPath;
   panel.Children.Add(new TextBlock{Text=t.Title,FontSize=18,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,16)});
   Action<string,bool> field=(label,isLyric)=>{var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,8,0,4)};var choose=new Button{Content=label,Padding=new Thickness(10),Background=Brush("#354047"),Foreground=Brush("#E6F0EE")};var clear=new Button{Content="清除",Padding=new Thickness(6),Margin=new Thickness(8,0,0,0),Background=Brush("#354047"),Foreground=Brush("#E6F0EE")};row.Children.Add(choose);row.Children.Add(clear);panel.Children.Add(row);var name=new TextBlock{Text=Path.GetFileName(isLyric?lyric:cover)??"未关联",TextTrimming=TextTrimming.CharacterEllipsis};panel.Children.Add(name);
    choose.Click+=(a,b)=>{var d=new OpenFileDialog{Filter=isLyric?"歌词|*.lrc;*.txt;*.srt;*.ass;*.ttml":"封面|*.jpg;*.jpeg;*.png;*.webp;*.bmp",InitialDirectory=Path.GetDirectoryName(t.LocalPath)};if(d.ShowDialog(editor)==true&&(isLyric?Extras.Lyrics(d.FileName):Extras.Cover(d.FileName))){if(isLyric)lyric=d.FileName;else cover=d.FileName;name.Text=Path.GetFileName(d.FileName);}};
    clear.Click+=(a,b)=>{if(isLyric)lyric=null;else cover=null;name.Text="未关联";};};
   field("选择本地歌词",true);field("选择本地封面",false);var save=new Button{Content="保存关联",Padding=new Thickness(10),Margin=new Thickness(0,16,0,0),Background=Brush("#27686B"),Foreground=Brush("#FFFFFF")};panel.Children.Add(save);editor.Content=panel;save.Click+=(a,b)=>{t.LyricPath=lyric;t.CoverPath=cover;t.Status="待上传";editor.DialogResult=true;};editor.ShowDialog();UpdateQueue();
  }

  void ExtrasOnly(){var t=Queue.SelectedItem as Track;if(t==null||dav==null){SetStatus("请连接云库并选择歌曲。");return;}if(t.LyricPath==null&&t.TranslatedLyricPath==null&&t.CoverPath==null){SetStatus("请先关联歌词或封面。");return;}
   if(MessageBox.Show(w,"为云端同目录同名歌曲补传歌词和封面？不会覆盖歌曲或既有附件。若之前上传到其他分类，请先调整分类匹配旧路径。","补传附件",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
   Dav d=dav;Uri view=current;Job("正在补传附件…",()=>{Uri target=d.Child(d.Child(d.Root,t.Artist,true),t.Album,true);if(!d.List(target).Any(x=>!x.Folder&&String.Equals(x.Name,t.FileName,StringComparison.OrdinalIgnoreCase)))throw new IOException("该分类没有同名歌曲，请确认分类。");foreach(string path in new[]{t.LyricPath,t.TranslatedLyricPath,t.CoverPath})if(path!=null)d.UploadFile(target,path,Extras.SideName(t,path),new FileInfo(path).Length,true);t.AudioUploaded=true;return d.List(view);},rows=>{remote=rows;t.Status="已上传";SetStatus("附件已补传；已有同名附件保持不变。");});
  }
  class UploadResult{public int Good,Failed;public List<RemoteItem> Rows;}
  void Upload(){
   if(dav==null){SetStatus("先连接云端曲库。");Page(2);return;}var pending=tracks.Where(t=>t.Status!="已上传").ToList();if(pending.Count==0){SetStatus("没有待上传的歌曲。");return;}
   if(MessageBox.Show(w,"将 "+pending.Count+" 首歌曲按专辑歌手 / 专辑上传到 "+dav.Root.AbsoluteUri+"，并同步关联的歌词和封面。FLAC 可把本地歌词、JPG/PNG 封面写入上传副本，不重新编码、不修改本地原文件。不覆盖同名文件。继续吗？","确认上传",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;
   Dav d=dav;Uri view=current;Job("正在上传 "+pending.Count+" 首歌曲…",()=>{
    var result=new UploadResult();var cache=new Dictionary<string,Uri>(StringComparer.OrdinalIgnoreCase);
    foreach(var t in pending){try{if(!Meta.ValidSegment(t.Artist)||!Meta.ValidSegment(t.Album))throw new IOException("无效分类");Uri target;string key=t.Artist+"/"+t.Album;if(!cache.TryGetValue(key,out target)){target=d.EnsureFolder(d.EnsureFolder(d.Root,t.Artist),t.Album);cache[key]=target;}if(!t.AudioUploaded){string staged=FlacExtras.Prepare(t);try{if(staged==null)d.Upload(target,t);else d.UploadFile(target,staged,t.FileName,new FileInfo(staged).Length,false);t.AudioUploaded=true;}finally{if(staged!=null&&File.Exists(staged))File.Delete(staged);}} foreach(string path in new[]{t.LyricPath,t.TranslatedLyricPath,t.CoverPath})if(path!=null)d.UploadFile(target,path,Extras.SideName(t,path),new FileInfo(path).Length,true);t.Status="已上传";result.Good++;}
      catch(Exception ex){t.Status="失败："+Error(ex);result.Failed++;}int done=result.Good+result.Failed;w.Dispatcher.Invoke(new Action(()=>{SetStatus("上传进度 "+done+"/"+pending.Count+" · 成功 "+result.Good+" · 失败 "+result.Failed);Queue.Items.Refresh();}));}
    try{result.Rows=d.List(view);}catch(Exception){}return result;
   },r=>{if(r.Rows!=null)remote=r.Rows;SetStatus("上传结束：成功 "+r.Good+" 首，失败 "+r.Failed+" 首。已上传文件无需重复上传。");});
  }
  void Organize(){if(dav==null){SetStatus("请先连接云库。");return;}Dav d=dav;Job("正在检查未分类歌曲…",()=>Organizer.Discover(d),plans=>{if(plans.Count==0){SetStatus("没有能从文件名明确识别的未分类歌曲。");return;}string preview=String.Join(Environment.NewLine,plans.Take(12).Select(x=>x.Song.Name+" → "+x.Artist+" / "+x.Album));if(plans.Count>12)preview+=Environment.NewLine+"…";if(MessageBox.Show(w,"将整理 "+plans.Count+" 首未分类歌曲，不覆盖已有文件，也不会删除音乐。"+Environment.NewLine+preview,"确认整理",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return;Job("正在整理云端歌曲…",()=>Organizer.Apply(d,plans),msg=>{MessageBox.Show(w,msg,"整理结果");Load(current);});});}
  void Download(){var item=Cloud.SelectedItem as RemoteItem;if(dav==null||item==null||item.Folder){SetStatus("请选择一首云端歌曲。");return;}var dialog=new SaveFileDialog{FileName=item.Name,Title="保存原始文件",OverwritePrompt=true};if(dialog.ShowDialog(w)!=true)return;string target=dialog.FileName;Dav d=dav;Job("正在下载原文件…",()=>{d.Download(item,target);return true;},x=>SetStatus("已下载："+Path.GetFileName(target)));}
  void Delete(){var item=Cloud.SelectedItem as RemoteItem;if(dav==null||item==null||item.Folder){SetStatus("请选择一首云端歌曲（不允许批量删除目录）。");return;}if(MessageBox.Show(w,"确定从云端删除 "+item.Name+"？本地原文件不会受影响。","删除确认",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;Dav d=dav;Uri view=current;Job("正在删除指定歌曲…",()=>{d.Delete(item);return d.List(view);},rows=>{remote=rows;SetStatus("云端文件已删除。");});}
 }
 public static class Entry {
  [STAThread] public static int Main(string[] args){
   try{System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;if(args.Length==2&&(args[0]=="--organize-preview"||args[0]=="--organize-apply")){var account=Account.Load();if(account==null)throw new IOException("No saved connection");using(var d=new Dav(account.Url,account.User,account.Password)){var plans=Organizer.Discover(d);string result=args[0]=="--organize-preview"?String.Join(Environment.NewLine,plans.Select(x=>x.Song.Name+" -> "+x.Artist+" / "+x.Album)):Organizer.Apply(d,plans);File.WriteAllText(args[1],result);return 0;}}var app=new Application();bool smoke=args.Length>0&&args[0]=="--smoke";var ui=new AppUI(smoke);
    if(smoke){ui.Window.Show();ui.Window.UpdateLayout();if(args.Length>1){int w=(int)ui.Window.ActualWidth,h=(int)ui.Window.ActualHeight;var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);bmp.Render(ui.Window);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));using(var stream=File.Create(args[1]))encoder.Save(stream);}ui.Window.Close();return 0;}
    return app.Run(ui.Window);
   }catch(Exception ex){if(args.Length==2&&args[0].StartsWith("--organize-")){File.WriteAllText(args[1],"Error: "+ex.Message);return 1;}if(args.Length>0&&args[0]=="--smoke"){File.WriteAllText(Path.Combine(Path.GetTempPath(),"MusicVault-smoke-error.txt"),ex.ToString());return 1;}MessageBox.Show("曲间云库启动失败："+ex.Message);return 1;}
  }
 }
}
