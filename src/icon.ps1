# Draws icon.ico (a tuning knob) at every size Windows uses.
Add-Type -ReferencedAssemblies PresentationCore,WindowsBase,System.Xaml -TypeDefinition @'
using System; using System.IO; using System.Collections.Generic; using System.Windows; using System.Windows.Media; using System.Windows.Media.Imaging;
public static class Ico {
  static Point At(double deg,double r){ double a=deg*Math.PI/180; return new Point(128+Math.Cos(a)*r,128+Math.Sin(a)*r); }
  static BitmapSource Draw(int px){ var v=new DrawingVisual(); bool tiny=px<=24, small=px<48; using(var d=v.RenderOpen()){ d.PushTransform(new ScaleTransform(px/256.0,px/256.0));
      d.DrawRoundedRectangle(new LinearGradientBrush(Color.FromRgb(255,138,76),Color.FromRgb(240,74,36),90),null,new Rect(tiny?4:8,tiny?4:8,tiny?248:240,tiny?248:240),56,56);
      var dark=new SolidColorBrush(Color.FromRgb(28,16,14));
      if(!small){ for(int i=0;i<=10;i++){ double a=135+27*i; d.DrawLine(new Pen(i<=7?Brushes.White:new SolidColorBrush(Color.FromArgb(120,28,16,14)),11){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},At(a,86),At(a,100)); } }
      double r=tiny?88:small?84:66; d.DrawEllipse(dark,null,new Point(128,128),r,r); if(!small) d.DrawEllipse(new LinearGradientBrush(Color.FromRgb(74,54,50),Color.FromRgb(34,21,19),90),null,new Point(128,128),r-6,r-6);
      d.DrawLine(new Pen(Brushes.White,tiny?34:small?26:17){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},At(324,tiny?14:small?20:22),At(324,r-(tiny?22:20))); d.Pop(); }
    var b=new RenderTargetBitmap(px,px,96,96,PixelFormats.Pbgra32); b.Render(v); return new FormatConvertedBitmap(b,PixelFormats.Bgra32,null,0); }
  static byte[] Png(BitmapSource b){ var e=new PngBitmapEncoder(); e.Frames.Add(BitmapFrame.Create(b)); var m=new MemoryStream(); e.Save(m); return m.ToArray(); }
  static byte[] Dib(BitmapSource b){ int n=b.PixelWidth, mask=((n+31)/32)*4*n; var p=new byte[n*n*4]; b.CopyPixels(p,n*4,0); var m=new MemoryStream(); var w=new BinaryWriter(m); w.Write(40); w.Write(n); w.Write(n*2); w.Write((short)1); w.Write((short)32); w.Write(0); w.Write(n*n*4+mask); w.Write(0); w.Write(0); w.Write(0); w.Write(0); for(int y=n-1;y>=0;y--) w.Write(p,y*n*4,n*4); w.Write(new byte[mask]); return m.ToArray(); }
  public static void Make(string ico,string sheet){ int[] s={16,20,24,32,40,48,64,128,256}; var data=new List<byte[]>(); foreach(int n in s) data.Add(n==256?Png(Draw(n)):Dib(Draw(n))); using(var w=new BinaryWriter(File.Create(ico))){ w.Write((short)0); w.Write((short)1); w.Write((short)s.Length); int off=6+16*s.Length; for(int i=0;i<s.Length;i++){ byte z=(byte)(s[i]==256?0:s[i]); w.Write(z); w.Write(z); w.Write((short)0); w.Write((short)1); w.Write((short)32); w.Write(data[i].Length); w.Write(off); off+=data[i].Length; } foreach(var d in data) w.Write(d); }
    if(sheet!=null){ var v=new DrawingVisual(); using(var d=v.RenderOpen()){ d.DrawRectangle(new SolidColorBrush(Color.FromRgb(32,32,32)),null,new Rect(0,0,680,150)); d.DrawRectangle(new SolidColorBrush(Color.FromRgb(240,240,240)),null,new Rect(0,150,680,150)); d.DrawImage(Draw(256),new Rect(410,20,256,256)); for(int k=0;k<2;k++){ double x=16; foreach(int n in new[]{16,24,32,48,64,128}){ d.DrawImage(Draw(n),new Rect(x,11+150*k,n,n)); x+=n+14; } } } var b=new RenderTargetBitmap(680,300,96,96,PixelFormats.Pbgra32); b.Render(v); File.WriteAllBytes(sheet,Png(b)); } }
}
'@
[Ico]::Make("$PSScriptRoot\icon.ico",$args[0])
