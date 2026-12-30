using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
class RenderIcon {
 [STAThread] static int Main(string[] a) {
  XNamespace n="http://schemas.android.com/apk/res/android";var doc=XDocument.Load(a[0]);
  var sizes=new[]{16,24,32,48,64,96,128,256};
  byte[][] frames=new byte[sizes.Length][];
  for(int i=0;i<sizes.Length;i++){
   int s=sizes[i];var visual=new DrawingVisual();
   using(var dc=visual.RenderOpen()){
    dc.PushTransform(new ScaleTransform(s/108.0,s/108.0));
    foreach(var p in doc.Root.Elements("path")){
     var g=Geometry.Parse((string)p.Attribute(n+"pathData"));
     Pen pen=null;var sc=(string)p.Attribute(n+"strokeColor");if(sc!=null){pen=new Pen(new SolidColorBrush((Color)ColorConverter.ConvertFromString(sc)),Double.Parse((string)p.Attribute(n+"strokeWidth"),System.Globalization.CultureInfo.InvariantCulture));pen.LineJoin=PenLineJoin.Round;pen.StartLineCap=PenLineCap.Round;pen.EndLineCap=PenLineCap.Round;}
dc.DrawGeometry(new SolidColorBrush((Color)ColorConverter.ConvertFromString((string)p.Attribute(n+"fillColor"))),pen,g);
    }
    dc.Pop();
   }
   var bmp=new RenderTargetBitmap(s,s,96,96,PixelFormats.Pbgra32);bmp.Render(visual);
   var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bmp));
   using(var m=new MemoryStream()){encoder.Save(m);frames[i]=m.ToArray();}
   if(s==96)File.WriteAllBytes(a[2],frames[i]);
  }
  using(var b=new BinaryWriter(File.Create(a[1]))) {
   b.Write((ushort)0);b.Write((ushort)1);b.Write((ushort)sizes.Length);int offset=6+16*sizes.Length;
   for(int i=0;i<sizes.Length;i++){b.Write((byte)(sizes[i]%256));b.Write((byte)(sizes[i]%256));b.Write((byte)0);b.Write((byte)0);b.Write((ushort)1);b.Write((ushort)32);b.Write(frames[i].Length);b.Write(offset);offset+=frames[i].Length;}
   foreach(var f in frames)b.Write(f);
  }
  using(var stream=File.OpenRead(a[1])){var decoder=new IconBitmapDecoder(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);Console.WriteLine(String.Join(",",decoder.Frames.Select(f=>f.PixelWidth+"x"+f.PixelHeight)));if(decoder.Frames.Count!=sizes.Length)return 1;}
  return 0;
 }
}
