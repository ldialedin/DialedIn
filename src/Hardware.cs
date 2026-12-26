using System; using System.Collections.Generic; using System.Linq; using System.Management; using System.Runtime.InteropServices; using System.Text.RegularExpressions; using Microsoft.Win32;
namespace DialedIn {
public class Hardware {
  public string Gpu="Unknown graphics", Cpu="Unknown processor"; public double VramGb, RamGb; public int Cores=4, W=1920, H=1080, Hz=60;
  public double GpuScore, CpuScore; public bool GpuKnown, Laptop, Dual; public bool? ForceBattery;
  public bool OnBattery { get { if(ForceBattery.HasValue) return ForceBattery.Value; if(!Laptop) return false; POWER p; return GetSystemPowerStatus(out p)&&p.ac==0; } }
  struct POWER { public byte ac,flag,pct,saver; public int left,full; } [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out POWER p);

  // Relative 1080p gaming strength, RTX 4060 = 100. Approximate by design: only used to pick a quality tier.
  static readonly Dictionary<string,double> G=Parse(
   "rtx 5090:330,rtx 5080:235,rtx 5070 ti:210,rtx 5070:170,rtx 5060 ti:130,rtx 5060:115,rtx 5050:78,"+
   "rtx 4090:270,rtx 4080 super:220,rtx 4080:215,rtx 4070 ti super:190,rtx 4070 ti:178,rtx 4070 super:168,rtx 4070:145,rtx 4060 ti:115,rtx 4060:100,rtx 4050:75,"+
   "rtx 3090 ti:185,rtx 3090:165,rtx 3080 ti:165,rtx 3080:150,rtx 3070 ti:125,rtx 3070:118,rtx 3060 ti:105,rtx 3060:80,rtx 3050 ti:60,rtx 3050:55,"+
   "rtx 2080 ti:118,rtx 2080 super:100,rtx 2080:95,rtx 2070 super:90,rtx 2070:80,rtx 2060 super:75,rtx 2060:65,"+
   "gtx 1660 ti:55,gtx 1660 super:55,gtx 1660:48,gtx 1650 super:45,gtx 1650 ti:40,gtx 1650:35,gtx 1080 ti:85,gtx 1080:65,gtx 1070 ti:60,gtx 1070:55,gtx 1060:38,gtx 1050 ti:22,gtx 1050:17,gtx 980 ti:52,gtx 980:40,gtx 970:34,gtx 960:21,"+
   "rx 9070 xt:215,rx 9070:185,rx 9060 xt:125,rx 9060:105,rx 7900 xtx:235,rx 7900 xt:205,rx 7900 gre:170,rx 7800 xt:155,rx 7700 xt:135,rx 7600 xt:105,rx 7600:98,"+
   "rx 6950 xt:180,rx 6900 xt:165,rx 6800 xt:155,rx 6800:135,rx 6750 xt:118,rx 6700 xt:110,rx 6700:95,rx 6650 xt:88,rx 6600 xt:82,rx 6600:72,rx 6500 xt:35,rx 6400:26,"+
   "rx 5700 xt:80,rx 5700:70,rx 5600 xt:63,rx 5500 xt:40,rx 590:40,rx 580:36,rx 570:32,rx 560:18,rx 550:10,rx vega 64:58,rx vega 56:50,"+
   "arc b580:108,arc b570:95,arc a770:85,arc a750:78,arc a580:70,arc a380:28,arc graphics:28,radeon 890m:36,radeon 880m:32,radeon 780m:30,radeon 760m:24,radeon 680m:25,radeon 660m:16,iris xe graphics:14,uhd graphics:6,hd graphics:4,vega 8 graphics:10,radeon graphics:11");
  static Dictionary<string,double> Parse(string s){ return s.Split(',').Select(x=>x.Split(':')).ToDictionary(x=>x[0],x=>double.Parse(x[1],System.Globalization.CultureInfo.InvariantCulture)); }

  static string Clean(string s){ return " "+Regex.Replace(Regex.Replace(s.ToLowerInvariant(),@"\((tm|r|c)\)|™|®"," "),@"\s+"," ").Trim()+" "; }
  public static double RateGpu(string name,double vram,out bool known){
    string n=Clean(name); known=true;
    foreach(var k in G.OrderByDescending(x=>x.Key.Length)) if(n.Contains(" "+k.Key+" ")) return k.Value*(n.Contains("laptop")||n.Contains("mobile")||n.Contains("max-q")?0.8:1);
    known=false; return vram>=15?130:vram>=11?100:vram>=7?70:vram>=5?45:vram>=3?25:8;
  }
  public static double RateCpu(string name,int cores){
    string n=Clean(name); double s=80; Match m;
    if((m=Regex.Match(n,@"ryzen (?:ai )?\d+ (?:pro )?(\d)(\d)\d\d(\w*)")).Success){
      int gen=int.Parse(m.Groups[1].Value); string suf=m.Groups[3].Value;
      s=gen==1?52:gen==2?60:gen==3?75:gen==4?68:gen==5?100:gen==6?95:gen==7?125:gen==8?115:gen>=9?140:80;
      if(n.Contains("ryzen 5 4500 ")||n.Contains("ryzen 3 4100 ")) s=62;
      if(suf.Contains("x3d")) s*=1.32;
      if(suf=="u") s*=0.78;
    } else if((m=Regex.Match(n,@"i([3579])-(\d{4,5})(\w*)")).Success){
      string d=m.Groups[2].Value; int gen=d.Length==5?int.Parse(d.Substring(0,2)):int.Parse(d.Substring(0,1));
      s=gen>=13?130:gen==12?115:gen==11?95:gen==10?85:gen==9?80:gen==8?75:gen==7?62:gen==6?58:gen==4?48:gen<4?38:75;
      if(d.Length==4&&d.StartsWith("1")) s=90;
      int t=int.Parse(m.Groups[1].Value); s*=t==3?0.9:t==7?1.05:t==9?1.08:1;
      if(m.Groups[3].Value=="u") s*=0.78;
    } else if(n.Contains("core ultra")) s=125;
    else if(Regex.IsMatch(n,"celeron|pentium|athlon|atom")) s=35;
    return s*(cores<=2?0.5:cores<6?0.85:1);
  }
  void Rate(){ GpuScore=RateGpu(Gpu,VramGb,out GpuKnown); CpuScore=RateCpu(Cpu,Cores); }

  // "gpu|vram|cpu|cores|ram|width|height|hz" - lets the tuning be tested for PCs that are not this one.
  public static Hardware Simulate(string s){ var p=s.Split('|'); var h=new Hardware{Gpu=p[0],VramGb=double.Parse(p[1]),Cpu=p[2],Cores=int.Parse(p[3]),RamGb=double.Parse(p[4]),W=int.Parse(p[5]),H=int.Parse(p[6]),Hz=int.Parse(p[7]),ForceBattery=p.Length>8&&p[8]=="battery"}; h.Rate(); return h; }

  public static Hardware Detect(){
    var h=new Hardware();
    try{ foreach(ManagementObject o in new ManagementObjectSearcher("select Name,NumberOfCores from Win32_Processor").Get()){ h.Cpu=Regex.Replace(((string)o["Name"]).Trim(),@"\s+"," "); h.Cores=Convert.ToInt32(o["NumberOfCores"]); } }catch{}
    try{ foreach(ManagementObject o in new ManagementObjectSearcher("select TotalPhysicalMemory from Win32_ComputerSystem").Get()) h.RamGb=Math.Round(Convert.ToDouble(o["TotalPhysicalMemory"])/1073741824.0); }catch{}
    var mem=new Dictionary<string,double>();
    try{ using(var k=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
      foreach(var sub in k.GetSubKeyNames()) try{ using(var a=k.OpenSubKey(sub)){ var d=a.GetValue("DriverDesc") as string; var v=a.GetValue("HardwareInformation.qwMemorySize"); if(d!=null&&v is long) mem[d]=(long)v/1073741824.0; } }catch{} }catch{}
    try{ foreach(ManagementObject o in new ManagementObjectSearcher("select Name from Win32_Battery").Get()) h.Laptop=true; }catch{}
    try{ double best=-1; int real=0; foreach(ManagementObject o in new ManagementObjectSearcher("select Name,AdapterRAM from Win32_VideoController").Get()){
      string n=(string)o["Name"]; if(n==null||Regex.IsMatch(n,"basic|remote|virtual|parsec|displaylink",RegexOptions.IgnoreCase)) continue;
      double v=mem.ContainsKey(n)?mem[n]:Convert.ToDouble(o["AdapterRAM"]??0)/1073741824.0; bool kn; double sc=RateGpu(n,v,out kn);
      if(v>0||kn) real++; h.Dual=h.Laptop&&real>1; if(sc>best){ best=sc; h.Gpu=n; h.VramGb=Math.Round(v,1); } } }catch{}
    try{ var dm=new DEVMODE(); dm.dmSize=(short)Marshal.SizeOf(dm); if(EnumDisplaySettingsW(null,-1,ref dm)){ h.W=dm.w; h.H=dm.h; h.Hz=dm.hz; } }catch{}
    if(h.Hz==59||h.Hz==119||h.Hz==143) h.Hz++; if(h.Hz<30) h.Hz=60;
    h.Rate(); return h;
  }
  [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct DEVMODE { [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string n; public short a,b; public short dmSize; public short d; public int f,x,y,o,fo; public short g,h1,i,j,k; [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string fn; public short lp; public int bpp,w,h,fl,hz,m1,m2,m3,m4,m5,m6,m7,m8; }
  [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool EnumDisplaySettingsW(string n,int i,ref DEVMODE d);
}}
