using System;using System.IO;using System.Linq;using System.Collections.Generic;using System.Windows;using System.Windows.Controls;using System.Windows.Documents;using System.Windows.Media;using System.Windows.Media.Imaging;using System.Windows.Shapes;using System.Windows.Threading;using MusicVault;
class AboutTest{
 static IEnumerable<DependencyObject> All(DependencyObject o){yield return o;foreach(var c in LogicalTreeHelper.GetChildren(o).OfType<DependencyObject>())foreach(var t in All(c))yield return t;}
 [STAThread] static int Main(){
  var app=new Application();var ui=new AppUI(true);ui.Window.Show();ui.Window.UpdateLayout();Exception failure=null;bool tested=false;
  var button=(Button)ui.Window.FindName("About");if(button==null||button.Content.ToString()!="关于")throw new Exception("About entry missing");
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(300)};
  timer.Tick+=(s,e)=>{
   timer.Stop();Window about=null;
   try{
    about=ui.Window.OwnedWindows.Cast<Window>().Single(w=>w.Title=="关于曲间云库");about.UpdateLayout();
    var all=All(about).ToArray();var text=all.OfType<TextBlock>().Select(x=>x.Text).ToArray();if(!text.Contains("Windows · 1.0.5")||!text.Contains("entern1t1")||!text.Contains(AboutPage.LicenseCode))throw new Exception("version/profile/license missing");
    var links=all.OfType<TextBlock>().SelectMany(t=>t.Inlines.OfType<Hyperlink>()).Select(l=>l.NavigateUri.AbsoluteUri).ToArray();if(links.Length!=3||!links.Contains(AboutPage.DeveloperUrl)||!links.Contains(AboutPage.ProjectUrl)||!links.Contains(AboutPage.UpdateUrl))throw new Exception("links wrong");
    var image=all.OfType<Ellipse>().Single();var brush=(ImageBrush)image.Fill;var bitmap=(BitmapSource)brush.ImageSource;if(bitmap.PixelWidth!=96||bitmap.PixelHeight!=96)throw new Exception("avatar wrong");
    var snap=new RenderTargetBitmap((int)about.ActualWidth,(int)about.ActualHeight,96,96,PixelFormats.Pbgra32);snap.Render(about);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(snap));using(var stream=File.Create(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"windows-about.png")))png.Save(stream);
    tested=true;
   }catch(Exception x){failure=x;}finally{if(about!=null)about.Close();}
  };
  timer.Start();button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));ui.Window.Close();if(failure!=null)throw failure;if(!tested)throw new Exception("about test not exercised");Console.WriteLine("About button opened actual WPF dialog; version, developer 96px embedded avatar, 3 exact HTTPS links, license, screenshot and close passed.");return 0;
 }
}
