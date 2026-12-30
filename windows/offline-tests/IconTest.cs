using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Drawing.Imaging;
using MusicVault;
class IconTest {
 [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd,uint msg,IntPtr wp,IntPtr lp);
 [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern uint PrivateExtractIcons(string file,int index,int cx,int cy,IntPtr[] icons,uint[] ids,uint n,uint flags);
 [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr i);
 [STAThread] static int Main() {
  string root=AppDomain.CurrentDomain.BaseDirectory;
  using(var s=File.OpenRead(Path.Combine(root,"MusicVault.ico"))){
   var frames=new IconBitmapDecoder(s,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames;
   int[] expected={16,24,32,48,64,96,128,256};
   if(!frames.Select(x=>x.PixelWidth).SequenceEqual(expected)||!frames.Select(x=>x.PixelHeight).SequenceEqual(expected))throw new Exception("wrong ICO dimensions");
  }
  string exe=Path.Combine(root,"MusicVault.exe");
  foreach(int size in new[]{16,24,32,48,64,96,128,256}){
   IntPtr[] handles=new IntPtr[1];uint[] ids=new uint[1];
   if(PrivateExtractIcons(exe,0,size,size,handles,ids,1,0)!=1||handles[0]==IntPtr.Zero)throw new Exception("PE extraction "+size);
   try{
    using(Icon icon=Icon.FromHandle(handles[0])) using(Bitmap bitmap=icon.ToBitmap()){
     if(bitmap.Width!=size||bitmap.Height!=size)throw new Exception("Wrong PE size");
     var bg=bitmap.GetPixel(size/8,size/8);
     if(bg.R!=242||bg.G!=238||bg.B!=229)throw new Exception("Wrong PE color at "+size+" "+bg);
     if(size==96)bitmap.Save(Path.Combine(root,"exe-icon-96.png"),ImageFormat.Png);
    }
   }finally{DestroyIcon(handles[0]);}
  }
  var app=new Application();var ui=new AppUI(true);ui.Window.Show();ui.Window.UpdateLayout();
  var frame=ui.Window.Icon as BitmapSource;if(frame==null||frame.PixelWidth!=32||frame.PixelHeight!=32)throw new Exception("WPF icon source missing");
  var hwnd=new WindowInteropHelper(ui.Window).Handle;
  if(SendMessage(hwnd,0x7F,(IntPtr)1,IntPtr.Zero)==IntPtr.Zero&&SendMessage(hwnd,0x7F,IntPtr.Zero,IntPtr.Zero)==IntPtr.Zero)throw new Exception("No native WPF HICON");
  ui.Window.Close();
  Console.WriteLine("ICO eight dimensions, PE icon extracted at all 8 dimensions, WPF icon source and native HICON passed.");
  return 0;
 }
}
