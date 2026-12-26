using System; using System.Collections.Generic; using System.Globalization; using System.Linq; using System.Windows; using System.Windows.Input; using System.Windows.Media; using System.Windows.Media.Animation; using System.Windows.Media.Imaging;
namespace DialedIn {
public class Theme { public Color Accent, Ground, Rail; public Brush A { get { return Fz(Accent); } } public Brush G { get { return Fz(Ground); } }
  static Brush Fz(Color c){ var b=new SolidColorBrush(c); b.Freeze(); return b; } public Brush On { get { return Fz(Accent.R*0.3+Accent.G*0.59+Accent.B*0.11>125?Color.FromRgb(14,14,16):Colors.White); } }
  public static Color Hsl(double h,double s,double l){ double c=(1-Math.Abs(2*l-1))*s, x=c*(1-Math.Abs(h/60%2-1)), m=l-c/2, r=0,g=0,b=0; if(h<60){r=c;g=x;}else if(h<120){r=x;g=c;}else if(h<180){g=c;b=x;}else if(h<240){g=x;b=c;}else if(h<300){r=x;b=c;}else{r=c;b=x;} return Color.FromRgb((byte)((r+m)*255),(byte)((g+m)*255),(byte)((b+m)*255)); }
  public static Theme From(double hue,double sat){ return new Theme{Accent=Hsl(hue,Math.Max(0.62,Math.Min(0.95,sat)),hue>215&&hue<300?0.68:0.58),Ground=Hsl(hue,0.22,0.062),Rail=Hsl(hue,0.2,0.1)}; }
  // The strongest colour in the game's art becomes the colour of its screen.
  public static Theme FromArt(BitmapSource src,double fallback){ if(src==null) return From(fallback,0.8); try{ var f=new FormatConvertedBitmap(new TransformedBitmap(src,new ScaleTransform(28.0/src.PixelWidth,28.0/src.PixelHeight)),PixelFormats.Bgra32,null,0); int w=f.PixelWidth,h=f.PixelHeight; var p=new byte[w*h*4]; f.CopyPixels(p,w*4,0); var bin=new double[24]; var sat=new double[24]; var hu=new double[24];
      for(int i=0;i<p.Length;i+=4){ if(p[i+3]<128) continue; double b=p[i]/255.0,g=p[i+1]/255.0,r=p[i+2]/255.0,mx=Math.Max(r,Math.Max(g,b)),mn=Math.Min(r,Math.Min(g,b)),d=mx-mn; if(d<0.12||mx<0.2) continue; double q=mx==r?60*(((g-b)/d+6)%6):mx==g?60*((b-r)/d+2):60*((r-g)/d+4); int k=(int)(q/15)%24; double wt=d*mx; bin[k]+=wt; sat[k]+=wt*(d/mx); hu[k]+=wt*q; }
      int best=Array.IndexOf(bin,bin.Max()); return bin[best]<1.5?From(fallback,0.7):From(hu[best]/bin[best],sat[best]/bin[best]); }catch{ return From(fallback,0.8); } }
}
public abstract class Inst : FrameworkElement {
  protected static readonly FontFamily Num=new FontFamily("Bahnschrift, Segoe UI"); public Brush Accent=Brushes.White;
  protected static Brush W(double a){ var b=new SolidColorBrush(Color.FromArgb((byte)(a*255),255,255,255)); b.Freeze(); return b; }
  protected FormattedText Tx(string s,double size,Brush b,bool bold=false,bool cond=false){
    #pragma warning disable 618
    return new FormattedText(s,CultureInfo.CurrentCulture,FlowDirection.LeftToRight,new Typeface(size>=15||cond?Num:new FontFamily("Segoe UI"),FontStyles.Normal,bold?FontWeights.Bold:FontWeights.Normal,cond?FontStretches.Condensed:FontStretches.Normal),size,b); }
  public static readonly DependencyProperty ValueProperty=DependencyProperty.Register("Value",typeof(double),typeof(Inst),new FrameworkPropertyMetadata(0.0,FrameworkPropertyMetadataOptions.AffectsRender)); public double Value { get { return (double)GetValue(ValueProperty); } set { SetValue(ValueProperty,value); } }
  public void To(double v,int ms=650){ if(!SystemParameters.ClientAreaAnimation){ BeginAnimation(ValueProperty,null); Value=v; return; } BeginAnimation(ValueProperty,new DoubleAnimation(v,TimeSpan.FromMilliseconds(ms)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}}); }
}
public class Dial : Inst { public double Max=120, Target=-1; public string Text, Label, Sub; public bool Small;
  protected override void OnRender(DrawingContext d){ double s=Math.Min(ActualWidth,ActualHeight), r=s/2-s*0.045; var c=new Point(ActualWidth/2,ActualHeight/2); double v=Math.Max(0,Math.Min(1,Value/Max)); int n=s>180?60:40;
    Func<double,double,Point> at=(t,q)=>{ double a=(135+270*t)*Math.PI/180; return new Point(c.X+Math.Cos(a)*q,c.Y+Math.Sin(a)*q); };
    d.DrawEllipse(new RadialGradientBrush(Color.FromArgb(150,0,0,0),Color.FromArgb(70,0,0,0)),null,c,r*1.05,r*1.05);
    for(int i=0;i<=n;i++){ double t=i/(double)n; bool big=i%(n/10)==0, on=t<=v+0.0001; var pen=new Pen(on?Accent:W(big?0.4:0.2),(big?3:1.7)*s/260){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round}; d.DrawLine(pen,at(t,r*(big?0.83:0.88)),at(t,r*0.96)); }
    if(Target>0){ double t=Math.Min(1,Target/Max); var a=at(t,r*0.8); d.DrawEllipse(Brushes.White,null,a,s*0.013,s*0.013); }
    d.DrawLine(new Pen(Brushes.White,s*0.012){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round},at(v,r*(Small?0.7:0.6)),at(v,r*(Small?0.82:0.78)));
    var x=Tx(Text??Math.Round(Value).ToString(),s*(Text!=null&&Text.Length>4?0.17:0.27),Brushes.White,true,true); d.DrawText(x,new Point(c.X-x.Width/2,c.Y-x.Height*0.56)); if(Small){ var l=Tx(Label??"",15,W(0.85)); d.DrawText(l,new Point(c.X-l.Width/2,c.Y+r*0.8)); if(Sub!=null){ var u=Tx(Sub,13,W(0.7)); d.DrawText(u,new Point(c.X-u.Width/2,c.Y+x.Height*0.36)); } } else if(Label!=null){ var l=Tx(Label,Math.Max(13,s*0.056),W(0.78)); d.DrawText(l,new Point(c.X-l.Width/2,c.Y+x.Height*0.36)); if(Sub!=null){ var u=Tx(Sub,Math.Max(13,s*0.052),W(0.62)); d.DrawText(u,new Point(c.X-u.Width/2,c.Y+x.Height*0.36+l.Height*1.05)); } } }
}
public class Fader : Inst { public int Max=3, Old=-1, Level; public string Label="", Word=""; public bool ReadOnly, Pinned; public Action<int> Changed; bool drag; const double T=34, B=52;
  public Fader(){ Width=88; Height=214; Focusable=true; }
  double Y(double l){ return ActualHeight-B-(ActualHeight-T-B)*l/Max; }
  protected override void OnRender(DrawingContext d){ double x=ActualWidth/2; d.DrawRectangle(Brushes.Transparent,null,new Rect(RenderSize)); if(IsKeyboardFocused) d.DrawRoundedRectangle(null,new Pen(W(0.8),1.5),new Rect(3,2,ActualWidth-6,ActualHeight-4),8,8);
    for(int i=0;i<=Max;i++){ d.DrawLine(new Pen(W(0.28),1.5),new Point(x-20,Y(i)),new Point(x-9,Y(i))); d.DrawLine(new Pen(W(0.28),1.5),new Point(x+9,Y(i)),new Point(x+20,Y(i))); }
    d.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(190,0,0,0)),null,new Rect(x-3.5,Y(Max)-6,7,Y(0)-Y(Max)+12),3.5,3.5); d.DrawRoundedRectangle(Accent,null,new Rect(x-2,Y(Value),4,Math.Max(0,Y(0)-Y(Value)+4)),2,2);
    if(Old>=0&&Old!=Level) d.DrawRoundedRectangle(null,new Pen(W(0.55),1.3){DashStyle=DashStyles.Dash},new Rect(x-17,Y(Old)-8,34,16),4,4);
    var cap=new LinearGradientBrush(Color.FromRgb(250,250,250),Color.FromRgb(176,178,182),90); d.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(120,0,0,0)),null,new Rect(x-18,Y(Value)-6,36,18),4,4); d.DrawRoundedRectangle(cap,null,new Rect(x-18,Y(Value)-9,36,18),4,4); d.DrawRectangle(Accent,null,new Rect(x-18,Y(Value)-1.5,36,3));
    var w=Tx(Word,17,Brushes.White,true,true); d.DrawText(w,new Point(x-w.Width/2,4)); var l=Tx(Label,13,W(0.8)); l.MaxTextWidth=ActualWidth; l.TextAlignment=TextAlignment.Center; d.DrawText(l,new Point(0,ActualHeight-36)); if(Pinned) d.DrawEllipse(Accent,null,new Point(x+w.Width/2+8,14),3.5,3.5); }
  void Pick(Point p){ int l=(int)Math.Round((ActualHeight-B-p.Y)/(ActualHeight-T-B)*Max); Value=0+Value; Set(Math.Max(0,Math.Min(Max,l))); }
  int want=-1; void Set(int l){ want=l; To(l,120); }
  void Commit(){ if(want>=0&&want!=Level&&Changed!=null){ int w=want; want=-1; Changed(w); } want=-1; }
  protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e){ if(ReadOnly) return; Focus(); drag=true; CaptureMouse(); Pick(e.GetPosition(this)); e.Handled=true; }
  protected override void OnMouseMove(MouseEventArgs e){ if(drag) Pick(e.GetPosition(this)); } protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e){ if(!drag) return; drag=false; ReleaseMouseCapture(); Commit(); }
  protected override void OnKeyDown(KeyEventArgs e){ if(ReadOnly||(e.Key!=Key.Up&&e.Key!=Key.Down)) return; e.Handled=true; Set(Math.Max(0,Math.Min(Max,Level+(e.Key==Key.Up?1:-1)))); Commit(); }
  protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e){ InvalidateVisual(); } protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e){ InvalidateVisual(); }
}
public class Graph : Inst { public List<double> Points; public double Target; public Graph(){ Height=150; }
  protected override void OnRender(DrawingContext d){ if(Points==null||Points.Count<2) return; double top=Math.Max(Target,Points.Max())*1.12, L=44, w=ActualWidth-L, h=ActualHeight-6; Func<int,Point> p=i=>new Point(L+w*i/(Points.Count-1),h-(h-8)*Points[i]/top); double ty=h-(h-8)*Target/top;
    var g=new StreamGeometry(); using(var c=g.Open()){ c.BeginFigure(p(0),false,false); for(int i=1;i<Points.Count;i++) c.LineTo(p(i),true,true); } var f=new StreamGeometry(); using(var c=f.Open()){ c.BeginFigure(new Point(L,h),true,true); for(int i=0;i<Points.Count;i++) c.LineTo(p(i),false,false); c.LineTo(new Point(L+w,h),false,false); }
    var a=((SolidColorBrush)Accent).Color; d.DrawGeometry(new LinearGradientBrush(Color.FromArgb(110,a.R,a.G,a.B),Color.FromArgb(8,a.R,a.G,a.B),90),null,f); d.DrawLine(new Pen(W(0.55),1.2){DashStyle=new DashStyle(new double[]{4,4},0)},new Point(L,ty),new Point(L+w,ty)); d.DrawGeometry(null,new Pen(Accent,2.4){LineJoin=PenLineJoin.Round},g);
    var t=Tx(Math.Round(Target).ToString(),15,W(0.8),false,true); d.DrawText(t,new Point(L-t.Width-10,ty-t.Height/2)); var z=Tx("0",15,W(0.6),false,true); d.DrawText(z,new Point(L-z.Width-10,h-z.Height)); }
}}
