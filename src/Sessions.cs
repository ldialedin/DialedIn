using System; using System.Collections.Generic; using System.Diagnostics; using System.Diagnostics.Eventing.Reader; using System.IO; using System.Linq; using System.Management; using System.Text.RegularExpressions; using System.Web.Script.Serialization; using Microsoft.Win32;
namespace DialedIn {
public class GameState { public string Mode="Performance", Feel; public Tweak Tweak=new Tweak(); public Session Last; public Dictionary<string,string> Pins=new Dictionary<string,string>(); public Tweak Before; public bool Raised, Ceiling; public List<string> Log=new List<string>(); }
public class Settings { public bool Fps, Auto=true; public List<string> Added=new List<string>(); }
public class Session { public string Game, Note; public DateTime Start, Beat; public int N; public double Gpu, Cpu, Core, Vram, Hot, MaxHot=-1, EndHot=-1, EndGpu=-1; public bool Crashed, Battery; public double Cap, Typical, Low; public List<double> Series=new List<double>(); [ScriptIgnore] public int[] Frames; [ScriptIgnore] List<double> all=new List<double>(); public bool Hotter { get { return MaxHot>=100; } }
  public void AddFrames(List<float> f){ if(f.Count<10) return; if(Frames==null) Frames=new int[2500]; double sum=0; foreach(var x in f){ sum+=x; Frames[Math.Min(2499,(int)(x*10))]++; } if(sum<=0) return; all.Add(1000.0*f.Count/sum); var o=all.OrderBy(x=>x).ToList(); Typical=o[o.Count/2]; long n=0,t=Frames.Sum(x=>(long)x); for(int i=2499;i>=0;i--){ n+=Frames[i]; if(n>=t*0.01){ Low=Math.Min(Typical,10000.0/(i+0.5)); break; } }
    int step=Math.Max(1,(int)Math.Ceiling(all.Count/160.0)); Series=Enumerable.Range(0,(all.Count+step-1)/step).Select(i=>Math.Round(all.Skip(i*step).Take(step).Average(),1)).ToList(); }
  public double Minutes { get { return (Beat-Start).TotalMinutes; } }
  public void Add(Sample s){ N++; Beat=DateTime.Now; Gpu+=(s.Gpu-Gpu)/N; Cpu+=(s.Cpu-Cpu)/N; Core+=(s.Core-Core)/N; Vram=Math.Max(Vram,s.Vram); double h=Math.Max(s.Hot,s.Temp); if(h>0){ MaxHot=Math.Max(MaxHot,h); EndHot=h; } EndGpu=s.Gpu; }
  public string Limit { get { return N<20?"short":Gpu>=93?"gpu":Core>=88&&Gpu<85?"cpu":Gpu<70?"room":"ok"; } }
  public string Verdict(){ switch(Limit){ case "short": return "That was too short to judge. Play for a few minutes and this will fill in.";
    case "gpu": return "The graphics card was working flat out. If it felt slow, tell me below and I'll lower the settings that load it most.";
    case "cpu": return "The processor was the limit, not the graphics card. If it stuttered, tell me below and I'll lower shadows, view distance and effects.";
    case "room": return "The graphics card had plenty to spare. If it felt smooth, you can ask for a better picture below."; default: return "The load was well balanced for this PC."; } }
}
public static class Store {
  static string S { get { return Path.Combine(Tuner.DataDir,"settings.json"); } } public static Settings Opt=new Settings(); public static void LoadOpt(){ Opt=Read<Settings>(S); } public static void SaveOpt(){ Write(S,Opt); } public static List<string> Added(){ return Opt.Added??new List<string>(); }
  static string P { get { return Path.Combine(Tuner.DataDir,"games.json"); } } static string L { get { return Path.Combine(Tuner.DataDir,"playing.json"); } } static string H { get { return Path.Combine(Tuner.DataDir,"shutdowns.json"); } }
  static JavaScriptSerializer J=new JavaScriptSerializer();
  static T Read<T>(string f) where T:new(){ try{ if(File.Exists(f)) return J.Deserialize<T>(File.ReadAllText(f)); }catch{} return new T(); }
  static void Write(string f,object o){ try{ Directory.CreateDirectory(Tuner.DataDir); File.WriteAllText(f+".tmp",J.Serialize(o)); if(File.Exists(f)) File.Replace(f+".tmp",f,null); else File.Move(f+".tmp",f); }catch{} }
  public static void Load(List<Game> l){ var d=Read<Dictionary<string,GameState>>(P); foreach(var g in l) if(d.ContainsKey(g.Name)&&d[g.Name]!=null){ g.State=d[g.Name]; if(g.State.Tweak==null) g.State.Tweak=new Tweak(); if(g.State.Pins==null) g.State.Pins=new Dictionary<string,string>(); if(g.State.Log==null) g.State.Log=new List<string>(); if(g.State.Last!=null) Local(g.State.Last); } }
  static void Local(Session s){ s.Start=s.Start.ToLocalTime(); s.Beat=s.Beat.ToLocalTime(); }
  public static void Save(List<Game> l){ var d=Read<Dictionary<string,GameState>>(P); foreach(var g in l) d[g.Name]=g.State; Write(P,d); }
  public static void Beat(Session s){ Write(L,s); } public static void EndPlaying(){ try{ File.Delete(L); }catch{} }
  public static List<Session> Shutdowns(){ var l=Read<List<Session>>(H); l.ForEach(Local); return l; }
  // A session file left behind from before this Windows start means the PC went down while that game was running.
  public static Session Recover(DateTime boot,List<DateTime> bad){ if(!File.Exists(L)) return null; var s=Read<Session>(L); EndPlaying(); if(s.Game==null) return null; Local(s);
    if(s.Beat<boot&&bad.Any(b=>b>=s.Beat.AddMinutes(-2)&&b<=boot.AddMinutes(15))){ s.Crashed=true; var h=Shutdowns(); h.Add(s); Write(H,h); return s; } return null; }
}
public class HealthInfo { public List<DateTime> Shutdowns=new List<DateTime>(), Hangs=new List<DateTime>(); public string Driver=""; public DateTime Boot=DateTime.Now; public bool Failed; }
public static class Health {
  public static HealthInfo Read(){
    var h=new HealthInfo();
    try{ foreach(ManagementObject o in new ManagementObjectSearcher("select LastBootUpTime from Win32_OperatingSystem").Get()) h.Boot=ManagementDateTimeConverter.ToDateTime((string)o["LastBootUpTime"]); }catch{}
    try{ Q("System","*[System[Provider[@Name='Microsoft-Windows-Kernel-Power'] and EventID=41 and TimeCreated[timediff(@SystemTime)<=1209600000]]]",e=>h.Shutdowns.Add(e.TimeCreated.Value));
      Q("System","*[System[Provider[@Name='Display'] and EventID=4101 and TimeCreated[timediff(@SystemTime)<=1209600000]]]",e=>h.Hangs.Add(e.TimeCreated.Value));
      Q("Application","*[System[Provider[@Name='Windows Error Reporting'] and EventID=1001 and TimeCreated[timediff(@SystemTime)<=1209600000]]]",e=>{ if(e.Properties.Count>5&&(e.Properties[2].Value as string)=="LiveKernelEvent"&&Regex.IsMatch(e.Properties[5].Value as string??"","^(117|141|1a8|1b8)$",RegexOptions.IgnoreCase)) h.Hangs.Add(e.TimeCreated.Value); }); }catch{ h.Failed=true; }
    h.Shutdowns.Sort(); h.Hangs.Sort(); var u=new List<DateTime>(); foreach(var t in h.Hangs) if(u.Count==0||(t-u[u.Count-1]).TotalMinutes>10) u.Add(t); h.Hangs=u;   // Windows writes several reports per hang
    return h;
  }
  static void Q(string log,string x,Action<EventRecord> a){ using(var r=new EventLogReader(new EventLogQuery(log,PathType.LogName,x))){ EventRecord e; while((e=r.ReadEvent())!=null) using(e) if(e.TimeCreated.HasValue) a(e); } }
}
public class Hog { public string Name, Note; public double Gb; public List<int> Ids=new List<int>(); public bool CanClose; }
public static class FastGpu {   // laptops with two graphics chips: make Windows run games on the fast one
  const string K=@"Software\Microsoft\DirectX\UserGpuPreferences"; public static int Set(IEnumerable<string> exes,string key=K){ int n=0; using(var k=Registry.CurrentUser.CreateSubKey(key)) foreach(var e in exes.Distinct()) if(k.GetValue(e)==null){ k.SetValue(e,"GpuPreference=2;"); n++; } return n; } }
public static class Background {
  static readonly string Skip="^(dwm|explorer|svchost|system|idle|memory compression|registry|csrss|lsass|wininit|winlogon|services|msmpeng|searchhost|searchindexer|startmenuexperiencehost|shellexperiencehost|textinputhost|runtimebroker|applicationframehost|dialedin.*|fontdrvhost|audiodg|radeonsoftware|amdrs.*|nvcontainer|secure system|vmmem.*|conhost|wmiprvse|sihost|taskhostw)$";
  static readonly Dictionary<string,string> Nice=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){{"steamwebhelper","Steam"},{"asus_framework","ASUS software"},{"EpicWebHelper","Epic Games Launcher"},{"msedgewebview2","Web parts of other apps"},{"CefSharp.BrowserSubprocess","Web parts of other apps"},{"GalaxyClient Helper","GOG Galaxy"},{"llama-server","AI model server"}};
  public static List<Hog> Find(HashSet<string> games){ var l=new List<Hog>();
    foreach(var g in Process.GetProcesses().GroupBy(p=>p.ProcessName)){ if(Regex.IsMatch(g.Key,Skip,RegexOptions.IgnoreCase)||games.Contains(g.Key)) continue; double gb=0; bool win=false; var h=new Hog{Name=g.Key};
      foreach(var p in g) try{ gb+=p.PrivateMemorySize64/1073741824.0; h.Ids.Add(p.Id); if(p.MainWindowHandle!=IntPtr.Zero){ win=true; try{ var d=p.MainModule.FileVersionInfo.FileDescription; if(!string.IsNullOrWhiteSpace(d)) h.Name=d.Trim(); }catch{} } }catch{}
      if(Nice.ContainsKey(g.Key)) h.Name=Nice[g.Key]; h.Gb=gb; h.CanClose=win; h.Note=win?"":"Runs in the background. Close the app that started it."; if(gb>=0.8) l.Add(h); }
    return l.OrderByDescending(x=>x.Gb).Take(6).ToList(); }
  public static bool Close(Hog h){ bool sent=false; foreach(var id in h.Ids) try{ using(var p=Process.GetProcessById(id)) if(p.MainWindowHandle!=IntPtr.Zero) sent|=p.CloseMainWindow(); }catch{} return sent; }
}
public class WinTweak { public string Name, Why, Key, Val; public object On, Off; public bool DefaultOn, Remove;
  public bool IsOn { get { object v=null; try{ using(var k=Registry.CurrentUser.OpenSubKey(Key)) if(k!=null) v=k.GetValue(Val); }catch{} if(v==null) return DefaultOn; if(On is string) return ((string)v).Contains((string)On); return v.Equals(On); } }
  public void Set(bool on){ using(var k=Registry.CurrentUser.CreateSubKey(Key)){ if(Remove){ if(on) k.SetValue(Val,On); else k.DeleteValue(Val,false); } else if(On is string){ var c=Regex.Replace((k.GetValue(Val) as string)??"",@"SwapEffectUpgradeEnable=\d;",""); k.SetValue(Val,c+(on?(string)On:(string)Off)); } else k.SetValue(Val,on?On:Off,RegistryValueKind.DWord); } }
  public static readonly WinTweak[] All={
    new WinTweak{Name="Start with Windows",Why="Opens DialedIn minimized, so it's always watching your games.",Key=@"Software\Microsoft\Windows\CurrentVersion\Run",Val="DialedIn",On="\""+Process.GetCurrentProcess().MainModule.FileName+"\" --min",Remove=true},
    new WinTweak{Name="Game Mode",Why="Puts your game ahead of background work.",Key=@"Software\Microsoft\GameBar",Val="AutoGameModeEnabled",On=1,Off=0,DefaultOn=true},
    new WinTweak{Name="Windowed game boost",Why="Cuts input delay in older games that run in a window.",Key=@"Software\Microsoft\DirectX\UserGpuPreferences",Val="DirectXUserGlobalSettings",On="SwapEffectUpgradeEnable=1;",Off="SwapEffectUpgradeEnable=0;"},
    new WinTweak{Name="Turn off game recording",Why="Stops Windows from capturing games. Xbox Game Bar can't save clips while this is on.",Key=@"Software\Microsoft\Windows\CurrentVersion\GameDVR",Val="AppCaptureEnabled",On=0,Off=1} };
}}
