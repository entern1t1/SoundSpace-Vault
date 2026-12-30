using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Documents;
using System.Windows.Shapes;

namespace MusicVault {
 public static class AboutPage {
  public const string DeveloperUrl="https://github.com/entern1t1";
  public const string ProjectUrl="https://github.com/entern1t1/SoundSpace-Vault";
  public const string UpdateUrl="https://github.com/entern1t1/SoundSpace-Vault/releases/latest";
  public const string LicenseCode="PolyForm-Noncommercial-1.0.0";
  static Brush Color(string s){return (Brush)new BrushConverter().ConvertFromString(s);}
  static TextBlock Text(string s,double size,string color,bool bold=false){return new TextBlock{Text=s,FontSize=size,Foreground=Color(color),TextWrapping=TextWrapping.Wrap,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal};}
  static Border Card(UIElement child){return new Border{Background=Color("#232B30"),CornerRadius=new CornerRadius(18),Padding=new Thickness(16),Margin=new Thickness(0,0,0,12),Child=child};}
  static void Open(Window owner,string url) {
   if(url!=DeveloperUrl&&url!=ProjectUrl&&url!=UpdateUrl)return;
   try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
   catch(Exception){MessageBox.Show(owner,"无法打开默认浏览器，请复制地址后手动打开。","关于",MessageBoxButton.OK,MessageBoxImage.Information);}
  }
  static StackPanel LinkRow(Window owner,string title,string url){
   var p=new StackPanel{Margin=new Thickness(0,0,0,12)};
   p.Children.Add(Text(title,14,"#E6F0EE",true));
   var t=new TextBlock{FontSize=12,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,0)};
   var link=new Hyperlink(new Run(url)){NavigateUri=new Uri(url),Foreground=Color("#8BD3CB")};
   link.RequestNavigate+=(sender,e)=>{e.Handled=true;Open(owner,url);};
   t.Inlines.Add(link);p.Children.Add(t);return p;
  }
  public static Window Create(Window owner) {
   var w=new Window{Title="关于曲间云库",Width=510,Height=615,MinWidth=440,MinHeight=480,WindowStartupLocation=WindowStartupLocation.CenterOwner,Owner=owner,Background=Color("#171D21"),Foreground=Color("#F0F2EE"),FontFamily=owner.FontFamily,Icon=owner.Icon,ResizeMode=ResizeMode.CanResize};
   var dock=new DockPanel{Margin=new Thickness(22)};var close=new Button{Content="关闭",Padding=new Thickness(14,10,14,10),Background=Color("#354047"),Foreground=Color("#F0F2EE"),BorderThickness=new Thickness(0),HorizontalAlignment=HorizontalAlignment.Right,MinWidth=90,Margin=new Thickness(0,12,0,0),IsCancel=true};
   close.Click+=(s,e)=>w.Close();DockPanel.SetDock(close,Dock.Bottom);dock.Children.Add(close);
   var scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto};dock.Children.Add(scroll);var stack=new StackPanel();scroll.Content=stack;
   var heading=Text("曲间云库",28,"#F0F2EE",true);stack.Children.Add(heading);
   var v=typeof(AboutPage).Assembly.GetName().Version;var version=Text("Windows · "+v.ToString(3),14,"#9DB2B3");version.Margin=new Thickness(0,4,0,18);stack.Children.Add(version);
   var developer=new Grid();developer.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(72)});developer.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star)});
   BitmapImage avatar=new BitmapImage();
   using(var image=typeof(AboutPage).Assembly.GetManifestResourceStream("developer_avatar.jpg")){
    avatar.BeginInit();avatar.CacheOption=BitmapCacheOption.OnLoad;avatar.StreamSource=image;avatar.EndInit();avatar.Freeze();
   }
   var avatarEllipse=new Ellipse{Width=56,Height=56,Fill=new ImageBrush(avatar){Stretch=Stretch.UniformToFill},HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center,Stroke=Color("#445259"),StrokeThickness=1};developer.Children.Add(avatarEllipse);
   var info=new StackPanel();Grid.SetColumn(info,1);info.Children.Add(Text("开发者",12,"#9DB2B3"));info.Children.Add(Text("entern1t1",19,"#F0F2EE",true));info.Children.Add(LinkRow(w,"GitHub 个人主页",DeveloperUrl));developer.Children.Add(info);stack.Children.Add(Card(developer));
   var links=new StackPanel();links.Children.Add(LinkRow(w,"项目源码",ProjectUrl));links.Children.Add(LinkRow(w,"检查更新 · Windows",UpdateUrl));stack.Children.Add(Card(links));
   var license=new StackPanel();license.Children.Add(Text("许可证",15,"#E6F0EE",true));license.Children.Add(Text(LicenseCode,13,"#8BD3CB"));license.Children.Add(Text("个人学习、研究和其他非商业用途免费；商业用途须另行获得授权。再分发须保留许可声明。第三方组件遵循各自许可。",12,"#9DB2B3"));license.Children.Add(Text("Copyright © 2026 entern1t1",12,"#9DB2B3"));stack.Children.Add(Card(license));
   w.Content=dock;return w;
  }
  public static void Show(Window owner){Create(owner).ShowDialog();}
 }
}
