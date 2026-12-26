using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Linq; using System.Text.RegularExpressions; using System.Web.Script.Serialization; using System.Xml; using Microsoft.Win32;
namespace DialedIn {
public class Game { public string Name, Source, Dir, Config, AppId, Art, Cover, Icon; public HashSet<string> Exes; public GameState State=new GameState(); public string Kind="ue"; public List<string> Paths=new List<string>(); public Mode Mode { get { return State.Mode=="Quality"?DialedIn.Mode.Quality:DialedIn.Mode.Performance; } } public Profile Prof; public Plan Plan; public List<Change> Changes=new List<Change>(); public string Error;
  public bool CanTune { get { return Config!=null&&Changes.Count>0; } } public int Pending { get { return Changes.Count(c=>c.Differs); } } }

public static class Finder {
  static string Local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
  static void Try(Action a){ try{ a(); }catch{} }
  static string Norm(string s){ return Regex.Replace(s.ToLowerInvariant(),"[^a-z0-9]",""); }
  static object Reg(RegistryKey r,string k,string v){ using(var x=r.OpenSubKey(k)) return x==null?null:x.GetValue(v); }

  public static List<Game> Find(){
    var l=new List<Game>(); Func<string,string,string,Game> add=(n,s,d)=>{ if(string.IsNullOrWhiteSpace(n)||l.Any(x=>Norm(x.Name)==Norm(n))) return new Game(); var g=new Game{Name=n.Replace("™","").Replace("®","").Trim(),Source=s,Dir=d}; l.Add(g); return g; };
    string steam=null; Try(()=>steam=((string)Reg(Registry.CurrentUser,@"Software\Valve\Steam","SteamPath")).Replace('/','\\'));
    if(steam!=null) Try(()=>{
      var libs=Regex.Matches(File.ReadAllText(Path.Combine(steam,@"steamapps\libraryfolders.vdf")),"\"path\"\\s+\"([^\"]+)\"").Cast<Match>().Select(m=>m.Groups[1].Value.Replace(@"\\",@"\"));
      foreach(var lib in libs) Try(()=>{ foreach(var f in Directory.GetFiles(Path.Combine(lib,"steamapps"),"appmanifest_*.acf")) Try(()=>{
        var t=File.ReadAllText(f); string n=Regex.Match(t,"\"name\"\\s+\"([^\"]+)\"").Groups[1].Value, d=Regex.Match(t,"\"installdir\"\\s+\"([^\"]+)\"").Groups[1].Value;
        if(Regex.IsMatch(n,@"redistributable|^proton|steam linux|^dsx$|steamvr|wallpaper engine|dedicated server|\bsdk\b|soundpad|3dmark",RegexOptions.IgnoreCase)) return;
        var g=add(n,"Steam",Path.Combine(lib,"steamapps","common",d)); g.AppId=Regex.Match(t,"\"appid\"\\s+\"(\\d+)\"").Groups[1].Value;
        Try(()=>{ var c=Directory.GetFiles(Path.Combine(steam,"appcache","librarycache",g.AppId),"*.jpg",SearchOption.AllDirectories); g.Art=c.FirstOrDefault(x=>x.EndsWith("library_hero.jpg"))??c.FirstOrDefault(x=>x.EndsWith("header.jpg")); g.Cover=c.FirstOrDefault(x=>x.EndsWith("library_600x900.jpg"))??c.FirstOrDefault(x=>x.EndsWith("library_capsule.jpg"))??c.FirstOrDefault(x=>x.EndsWith("header.jpg")); }); }); }); });
    Try(()=>{ var js=new JavaScriptSerializer(); foreach(var f in Directory.GetFiles(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),@"Epic\EpicGamesLauncher\Data\Manifests"),"*.item")) Try(()=>{
      var o=js.Deserialize<Dictionary<string,object>>(File.ReadAllText(f)); if(o.ContainsKey("MainGameAppName")&&o.ContainsKey("AppName")&&(string)o["MainGameAppName"]!=""&&(string)o["MainGameAppName"]!=(string)o["AppName"]) return; add((string)o["DisplayName"],"Epic",(string)o["InstallLocation"]); }); });
    foreach(var sf in new[]{Environment.SpecialFolder.DesktopDirectory,Environment.SpecialFolder.CommonDesktopDirectory,Environment.SpecialFolder.Programs}) Try(()=>{
      foreach(var f in Directory.GetFiles(Environment.GetFolderPath(sf),"*.url",SearchOption.AllDirectories)) Try(()=>{ var t=File.ReadAllText(f); if(t.Contains("com.epicgames.launcher://apps/")){ var g=add(Path.GetFileNameWithoutExtension(f),"Epic",null); g.Icon=Regex.Match(t,"(?m)^IconFile=(.+?)\\s*$").Groups[1].Value; } }); });
    foreach(var dr in DriveInfo.GetDrives().Where(d=>d.DriveType==DriveType.Fixed&&d.IsReady)) Try(()=>{ foreach(var d in Directory.GetDirectories(Path.Combine(dr.Name,"XboxGames"))) Try(()=>{
      var f=Path.Combine(d,@"Content\MicrosoftGame.config"); if(!File.Exists(f)) return; var x=new XmlDocument(); x.Load(f); string n=((XmlElement)x.GetElementsByTagName("ShellVisuals")[0]).GetAttribute("DefaultDisplayName"); if(n.StartsWith("ms-resource")) n=Path.GetFileName(d); if(!n.Contains("Launcher")){ var g=add(n,"Xbox",d); var v=(XmlElement)x.GetElementsByTagName("ShellVisuals")[0]; Func<string,string> im=k=>{ var y=v.GetAttribute(k); y=y==""?null:Path.Combine(d,"Content",y); return y!=null&&File.Exists(y)?y:null; }; g.Cover=im("Square480x480Logo")??im("Square150x150Logo")??im("StoreLogo"); g.Art=im("SplashScreenImage"); } }); });
    Try(()=>{ if(Directory.Exists(Path.Combine(Local,@"Roblox\Versions"))) add("Roblox","Roblox",null); });
    Try(()=>{ if(Directory.Exists(@"C:\Riot Games\VALORANT")) add("VALORANT","Riot",@"C:\Riot Games\VALORANT"); if(Directory.Exists(@"C:\Riot Games\League of Legends")) add("League of Legends","Riot",@"C:\Riot Games\League of Legends"); });
    Try(()=>{ using(var k=Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\GOG.com\Games")) if(k!=null) foreach(var s in k.GetSubKeyNames()) using(var g=k.OpenSubKey(s)) add(g.GetValue("gameName") as string,"GOG",g.GetValue("path") as string); });

    foreach(var x in Store.Added()) if(File.Exists(x)){ var g=add(Path.GetFileNameWithoutExtension(x),"Added by you",Path.GetDirectoryName(x)); g.Icon=x; }
    var cfg=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    Try(()=>{ foreach(var d in Directory.GetDirectories(Local)) Try(()=>{ var c=Path.Combine(d,@"Saved\Config"); if(!Directory.Exists(c)) return;
      var f=Directory.GetFiles(c,"GameUserSettings.ini",SearchOption.AllDirectories).Where(x=>!x.Contains("CrashReportClient")).OrderByDescending(File.GetLastWriteTime).FirstOrDefault(); if(f!=null) cfg[Path.GetFileName(d)]=f; }); });
    foreach(var g in l) Try(()=>{ g.Prof=Tuner.ProfileFor(g.Name); string key=null;
      if(g.Prof.Match=="fortnite") key="FortniteGame"; else if(g.Prof.Match=="pubg") key="TslGame";
      else key=cfg.Keys.FirstOrDefault(k=>Norm(k)==Norm(g.Name))??(g.Dir!=null?cfg.Keys.FirstOrDefault(k=>Directory.Exists(Path.Combine(g.Dir,k,"Binaries"))||Directory.Exists(Path.Combine(g.Dir,"Content",k,"Binaries"))):null);
      if(key!=null&&cfg.ContainsKey(key)) g.Config=cfg[key];
      if(g.Prof.Match=="counter-strike 2"&&steam!=null){ var ud=Path.Combine(steam,"userdata"); object u=Reg(Registry.CurrentUser,@"Software\Valve\Steam\ActiveProcess","ActiveUser"); string f=null;
        if(u is int&&(int)u!=0) f=Path.Combine(ud,((uint)(int)u).ToString(),@"730\local\cfg\cs2_video.txt");
        if(f==null||!File.Exists(f)) f=Directory.GetDirectories(ud).Select(d=>Path.Combine(d,@"730\local\cfg\cs2_video.txt")).Where(File.Exists).OrderByDescending(File.GetLastWriteTime).FirstOrDefault();
        g.Config=f; g.Kind="cs2"; }
      if(g.Config==null&&g.Prof.Match=="counter-strike"&&steam!=null&&g.AppId!=null){ g.Kind="csgo"; g.Config=Directory.GetDirectories(Path.Combine(steam,"userdata")).Select(d=>Path.Combine(d,g.AppId,@"local\cfg\video.txt")).Where(File.Exists).OrderByDescending(File.GetLastWriteTime).FirstOrDefault(); }
      if(g.Prof.Match=="roblox"){ g.Kind="roblox"; g.Config=Directory.GetFiles(Path.Combine(Local,"Roblox"),"GlobalBasicSettings_*.xml").Where(f=>!f.Contains("Studio")).OrderByDescending(File.GetLastWriteTime).FirstOrDefault(); }
      if(g.Prof.Match=="minecraft"){ var ad=Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData); if(g.Name.Contains("Java")){ g.Kind="mcjava"; var f=Path.Combine(ad,@".minecraft\options.txt"); if(File.Exists(f)) g.Config=f; }
        else { g.Kind="mcbed"; foreach(var r in new[]{Path.Combine(ad,"Minecraft Bedrock"),Path.Combine(Local,@"Packages\Microsoft.MinecraftUWP_8wekyb3d8bbwe\LocalState")}) if(g.Config==null&&Directory.Exists(r)) g.Config=Directory.GetFiles(r,"options.txt",SearchOption.AllDirectories).OrderByDescending(File.GetLastWriteTime).FirstOrDefault(); } } });
    return l.OrderBy(g=>g.Config==null).ThenBy(g=>g.Name).ToList();
  }
  public static void Refresh(Game g,Hardware h,Mode m){ g.Error=null; g.Changes=new List<Change>(); if(g.Prof==null) g.Prof=Tuner.ProfileFor(g.Name); g.Plan=Tuner.Make(h,g.Prof,m,g.State.Tweak); if(g.Config!=null) try{ g.Changes=Tuner.Changes(g.Config,g.Kind,g.Plan,g.Prof); foreach(var c in g.Changes) if(g.State.Pins.ContainsKey(c.Key)) c.Pin(g.State.Pins[c.Key]); }catch(Exception e){ g.Error=e.Message; } }

  // A running game rewrites its settings when it closes, so changes are refused until it is shut.
  public static HashSet<string> Exes(Game g){ if(g.Exes!=null) return g.Exes;
    var names=new HashSet<string>(g.Prof.Procs,StringComparer.OrdinalIgnoreCase);
    if(g.Dir!=null) Try(()=>{ var q=new Queue<KeyValuePair<string,int>>(); q.Enqueue(new KeyValuePair<string,int>(g.Dir,0)); while(q.Count>0){ var d=q.Dequeue(); Try(()=>{ foreach(var f in Directory.GetFiles(d.Key,"*.exe")){ var n=Path.GetFileNameWithoutExtension(f); if(!Regex.IsMatch(n,"crash|redist|cef|webhelper|report|updater|benchmark|setup|install|anticheat|launcher|service|^start_",RegexOptions.IgnoreCase)) { names.Add(n); g.Paths.Add(f); } } if(d.Value<4) foreach(var s in Directory.GetDirectories(d.Key)) if(!Regex.IsMatch(Path.GetFileName(s),"^(Paks|Movies|Engine)$",RegexOptions.IgnoreCase)) q.Enqueue(new KeyValuePair<string,int>(s,d.Value+1)); }); } });
    if(g.Name=="Minecraft: Java Edition") names.Add("javaw"); if(g.Name=="Minecraft for Windows") names.Add("Minecraft.Windows"); return g.Exes=names;
  }
  public static bool Running(Game g){ var e=Exes(g); return Process.GetProcesses().Any(p=>e.Contains(p.ProcessName)); }
}}
