using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.Linq; using System.Security.Cryptography; using System.Text; using System.Text.RegularExpressions;
namespace DialedIn {
public enum Mode { Performance, Quality }
public class Profile { public string Match; public double Demand; public bool PresetCap; public string Tip; public string[] Procs=new string[0]; }

public class Tweak { public double Gpu=1, Cpu=1; public int Sharp; public bool Gentle; public bool Any { get { return Gpu!=1||Cpu!=1||Sharp!=0||Gentle; } } }
public class Plan { public int Fps, Overall, Textures, Shadows, View, Effects, Post, Aa, Light, Foliage, Shading, Landscape, Scale, Sharp; public double CapFps, Room; public bool? VSync; }

public class Change { public string File, Key, Label, Old, New, OldText, NewText; public bool Pinned; public Func<string,string> Show; public void Pin(string v){ New=v; NewText=Show(v); Pinned=true; } public int Max; public int Level(string v){ int i; return Max>0&&int.TryParse(v,out i)?Math.Max(0,Math.Min(Max,i)):-1; } public bool Differs { get { return Old!=New; } } }

public static class Tuner {
  static Profile P(string m,double d,string tip,bool cap,params string[] procs){ return new Profile{Match=m,Demand=d,Tip=tip,PresetCap=cap,Procs=procs}; }
  // Demand: 0.25 old, 0.5 light, 1 normal, 1.7 heavy
  static readonly Profile[] Known={
    P("fortnite",1,"For the highest frame rate, open the game's video settings and choose the Performance rendering mode. Turn Nanite off if you stay on DirectX 12.",true,"FortniteClient-Win64-Shipping"),
    P("pubg",1,"Sharp textures and a clean picture matter more here than shadows or effects.",true,"TslGame"),
    P("counter-strike 2",0.5,"Turn on your graphics card's low latency option in the video settings.",false,"cs2"),
    P("counter-strike",0.25,"This older game runs easily, so everything can stay on high.",false,"csgo","hl","cstrike"),
    P("black ops ii",0.25,"This older game runs easily. Raise the frame rate limit in its video settings.",false,"t6sp","t6mp","t6zm"),
    P("bodycam",1.7,"This is a very demanding game. Turn on FSR or DLSS upscaling at Quality if it still feels slow.",false,"Bodycam-Win64-Shipping"),
    P("hood warfare",1.7,"Turn on upscaling at Quality if it still feels slow.",false),
    P("digging a hole",0.5,null,false), P("schedule i",0.5,null,false),
    P("roblox",0.5,"If Roblox shows graphics as Automatic, switch it to Manual so these settings stick.",false,"RobloxPlayerBeta"),
    P("vrchat",1.2,"Busy rooms are limited by the processor. Lower the number of avatars shown in full detail.",false,"VRChat"),
    P("undisputed",1,null,false,"Undisputed"),
    P("minecraft",0.5,"View distance matters most. Lower it first if a world with lots of builds stutters.",false),
    P("valorant",0.4,null,false,"VALORANT-Win64-Shipping"), P("league of legends",0.4,null,false,"League of Legends"),
    P("rocket league",0.5,null,false,"RocketLeague"), P("apex legends",0.9,null,false,"r5apex","r5apex_dx12"), P("overwatch",0.7,null,false,"Overwatch"),
    P("grand theft auto v",0.8,"Lower grass quality and advanced graphics first if it stutters.",false,"GTA5","GTA5_Enhanced"),
    P("cyberpunk",1.8,"Leave ray tracing off in Performance mode and use upscaling at Quality.",false,"Cyberpunk2077"), P("red dead",1.5,null,false,"RDR2"),
    P("alan wake 2",2.0,"Use upscaling at Quality or Balanced.",false), P("black myth",2.0,"Use upscaling at Quality or Balanced.",false), P("starfield",1.7,null,false,"Starfield"),
    P("elden ring",1.1,"This game is locked to 60 FPS.",false,"eldenring"), P("call of duty",1.2,null,false,"cod"), P("dota 2",0.5,null,false,"dota2"), P("rust",1.1,null,false,"RustClient"),
    P("ark: survival ascended",2.0,null,false,"ArkAscended"), P("stalker 2",2.0,null,false), P("terraria",0.2,null,false,"Terraria"), P("stardew",0.2,null,false),
  };
  public static Profile ProfileFor(string name){ string n=name.ToLowerInvariant().Replace(":"," ").Replace("  "," "); return Known.FirstOrDefault(p=>n.Contains(p.Match.Replace(":"," ").Replace("  "," ")))??new Profile{Match="",Demand=1}; }

  static int Tier(double h){ return h>=70?3:h>=40?2:h>=20?1:0; }
  static double Headroom(Hardware h,double demand,double fps,Tweak k){ return k.Gpu*h.GpuScore/(Math.Pow(h.W*(double)h.H/2073600.0,0.8)*demand*Math.Pow(fps/60.0,0.77)); }

  public static Plan Make(Hardware h,Profile p,Mode mode,Tweak k=null){ k=k??new Tweak();
    bool perf=mode==Mode.Performance; double t=perf&&!h.OnBattery?h.Hz:Math.Min(60,h.Hz); if(k.Gentle) t=Math.Min(t,t>=100?72:60);
    while(Headroom(h,p.Demand,t,k)<20&&t/2>=55) t=Math.Floor(t/2);           // a steady half rate beats an unsteady full rate
    double room=Headroom(h,p.Demand,t,k); int q=Tier(room);
    double c=k.Cpu*h.CpuScore/(Math.Pow(t/120.0,0.8)*(p.Demand<=0.3?0.4:p.Demand<=0.6?0.7:1)); int cpu=c>=110?3:c>=80?2:c>=45?1:0;
    double px=h.W*(double)h.H/2073600.0; double v=h.VramGb<3&&h.GpuScore<45?(h.RamGb>=15?4:2):h.VramGb;   // built-in graphics borrow normal memory
    int tex=v>=10?3:v>=7.5?(px>1.5?2:3):v>=5.5?2:v>=3.5?1:0; if(p.Demand<=0.5) tex=Math.Min(3,tex+1);
    var r=new Plan{Fps=(int)Math.Round(t),Overall=q,Textures=tex};
    r.Shadows=Math.Min(perf?Math.Min(q,2):q,cpu); r.View=Math.Min(cpu,Math.Min(3,q+1)); r.Effects=Math.Min(q,cpu); r.Foliage=Math.Min(q,cpu);
    r.Post=perf?Math.Min(q,1):q; r.Aa=Math.Max(1,q); r.Light=perf?Math.Max(0,q-1):q; r.Shading=q; r.Landscape=Math.Min(3,q+1);
    r.Room=room; r.Scale=room<12?60:room<20?75:100;
    if(k.Sharp>0){ r.Scale=100; r.Post=0; r.Aa=Math.Min(3,r.Aa+(p.Match=="pubg"?1-k.Sharp:1)); r.Sharp=k.Sharp; }
    r.CapFps=(perf&&t>=100&&!p.PresetCap)?t-3:t; if(perf&&h.Hz>=100) r.VSync=false;
    return r;
  }
  public static string Word(int q){ return q<=0?"Low":q==1?"Medium":q==2?"High":q==3?"Epic":"Cinematic"; }
  static string PubgWord(int q){ return q<=0?"Very low":q==1?"Low":q==2?"Medium":q==3?"High":"Ultra"; }

  public static List<KeyValuePair<string,string>> Advice(Plan p){
    Func<int,string> w=q=>q>=3?"Highest":Word(q);
    var l=new List<KeyValuePair<string,string>>(); Action<string,string> a=(x,y)=>l.Add(new KeyValuePair<string,string>(x,y));
    a("Frame rate limit",Num(p.CapFps)+" FPS"); a("Textures",w(p.Textures)); a("Shadows",w(p.Shadows)); a("View distance",w(p.View)); a("Effects",w(p.Effects)); a("Post-processing",w(p.Post)); a("Lighting and reflections",w(p.Light)); a("Anti-aliasing",w(p.Aa));
    if(p.VSync==false) a("V-Sync","Off"); a("Resolution scale",p.Scale+"%"); return l;
  }
  static string Num(double d){ return d.ToString("0",CultureInfo.InvariantCulture); }

  // ---- reading and changing settings files -------------------------------------------------
  class Doc { public string Text; public Encoding Enc; public byte[] Bom; }
  static Doc Load(string f){ var b=File.ReadAllBytes(f); var d=new Doc{Bom=new byte[0],Enc=Encoding.GetEncoding(28591)};   // Latin-1 keeps every byte intact
    if(b.Length>=2&&b[0]==0xFF&&b[1]==0xFE){ d.Enc=Encoding.Unicode; d.Bom=new byte[]{0xFF,0xFE}; }
    d.Text=d.Enc.GetString(b,d.Bom.Length,b.Length-d.Bom.Length); return d; }
  static void Save(string f,Doc d){ var tmp=f+".dialedin.tmp"; File.WriteAllBytes(tmp,d.Bom.Concat(d.Enc.GetBytes(d.Text)).ToArray()); try{ File.Replace(tmp,f,null); }catch{ File.Copy(tmp,f,true); File.Delete(tmp); } }
  static Match Find(string text,string key){ if(key.StartsWith("xml:")) return Regex.Match(text,"name=\""+Regex.Escape(key.Substring(4))+"\">([^<]*)<"); if(key.StartsWith("opt:")) return Regex.Match(text,"(?m)^"+Regex.Escape(key.Substring(4))+":([^\\r\\n]*)"); return Regex.Match(text,key.StartsWith("setting.")?"(?m)^[ \\t]*\""+Regex.Escape(key)+"\"[ \\t]+\"([^\"\\r\\n]*)\"":"(?m)^"+Regex.Escape(key)+"=([^\\r\\n]*)"); }
  static string SetKey(string text,string key,string val){ var g=Find(text,key).Groups[1]; return text.Substring(0,g.Index)+val+text.Substring(g.Index+g.Length); }

  public static List<Change> Changes(string file,string kind,Plan p,Profile prof){
    var l=new List<Change>(); string text=Load(file).Text; bool pubg=prof.Match=="pubg", fn=prof.Match=="fortnite";
    Action<string,string,string,Func<string,string>> add=(key,label,val,show)=>{ var m=Find(text,key); if(!m.Success) return; string old=m.Groups[1].Value; double x,y; 
      if(double.TryParse(old,NumberStyles.Float,CultureInfo.InvariantCulture,out x)&&double.TryParse(val,NumberStyles.Float,CultureInfo.InvariantCulture,out y)&&x==y) val=old; 
      l.Add(new Change{File=file,Key=key,Label=label,Old=old,New=val,OldText=show(old),NewText=show(val),Show=show}); };
    Func<string,string> onoff=s=>s.Equals("true",StringComparison.OrdinalIgnoreCase)||s=="1"?"On":"Off";
    Func<string,string> fps=s=>{ double d; return double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out d)&&d>0&&d<900?Num(d)+" FPS":"No limit"; };
    Func<string,string> pct=s=>{ double d; return double.TryParse(s,NumberStyles.Float,CultureInfo.InvariantCulture,out d)?Num(d)+"%":s; };
    Func<int,int[],string> at=(i,v)=>v[Math.Max(0,Math.Min(v.Length-1,i))].ToString();
    if(kind=="roblox"){ int lv=new[]{3,5,8,10}[Math.Max(0,Math.Min(3,Math.Min(p.Overall,p.View)))]; int cap=new[]{240,165,144,120,60}.First(x=>x<=Math.Max(60,p.Fps));
      add("xml:FramerateCap","Frame rate limit",cap.ToString(),s=>s=="-1"||s=="0"?"Automatic":s+" FPS"); add("xml:SavedQualityLevel","Graphics quality",lv.ToString(),s=>s=="0"?"Automatic":s+" of 10"); if(l.Any(c=>c.Key=="xml:SavedQualityLevel"&&c.Differs)) add("xml:GraphicsQualityLevel","Detail level",(lv*2+1).ToString(),s=>s+" of 21"); return l; }
    if(kind=="mcjava"){ add("opt:maxFps","Frame rate limit",Math.Max(30,Math.Min(250,p.Fps/10*10)).ToString(),s=>s=="260"?"No limit":s+" FPS"); if(p.VSync==false) add("opt:enableVsync","V-Sync","false",onoff); add("opt:renderDistance","View distance",at(p.View,new[]{8,12,16,20}),s=>s+" chunks"); add("opt:simulationDistance","Simulation distance",at(p.View,new[]{5,8,10,12}),s=>s+" chunks"); add("opt:entityShadows","Entity shadows",p.Shadows>=1?"true":"false",onoff); add("opt:biomeBlendRadius","Biome blend",at(p.View,new[]{0,1,2,2}),s=>s=="0"?"Off":s); return l; }
    if(kind=="mcbed"){ add("opt:gfx_viewdistance","View distance",at(p.View,new[]{160,256,384,640}),s=>{ int i; return int.TryParse(s,out i)?i/16+" chunks":s; }); add("opt:gfx_msaa","Anti-aliasing",at(p.Aa,new[]{1,2,4,4}),s=>s=="1"?"Off":s+"x"); return l; }
    if(kind=="csgo"){ if(p.VSync==false) add("setting.mat_vsync","V-Sync","0",onoff); add("setting.mat_motion_blur_enabled","Motion blur","0",onoff); return l; }
    if(kind=="cs2"){
      Func<string[],Func<string,string>> names=n=>(s=>{ int i; return int.TryParse(s,out i)&&i>=0&&i<n.Length?n[i]:s; }); var lmh=names(new[]{"Low","Medium","High","Very high"});
      add("setting.videocfg_texture_detail","Textures",Math.Min(2,p.Textures).ToString(),lmh);
      add("setting.videocfg_shadow_quality","Shadows",Math.Min(2,Math.Max(1,p.Shadows)).ToString(),lmh);
      add("setting.shaderquality","Shader detail",p.Post>=2?"1":"0",names(new[]{"Low","High"}));
      add("setting.videocfg_particle_detail","Effects",Math.Min(2,p.Post).ToString(),lmh);
      add("setting.videocfg_ao_detail","Ambient shadows",p.Post>=2?"2":"0",names(new[]{"Off","Low","Medium","High"}));
      add("setting.msaa_samples","Anti-aliasing",p.Overall>=2?"4":p.Overall==1?"2":"0",s=>s=="0"?"Off":s+"x");
      if(p.VSync==false) add("setting.mat_vsync","V-Sync","0",onoff);
      foreach(var c in l) c.Max=c.Label=="Textures"?2:c.Label=="Shader detail"?1:c.Label=="Shadows"||c.Label=="Effects"||c.Label=="Ambient shadows"?3:0; return l;
    }
    int up=pubg?1:0; Func<string,string> w=s=>{ int i; return int.TryParse(s,out i)?(pubg?PubgWord(i):Word(i)):s; };
    Action<string,string,int> sg=(k,label,q)=>{ int n=l.Count; add("sg."+k+"Quality",label,(q+up).ToString(),w); if(l.Count>n) l[n].Max=3+up; };
    if(!pubg) add("FrameRateLimit","Frame rate limit",p.CapFps.ToString("0.000000",CultureInfo.InvariantCulture),fps);
    if(p.VSync==false) add("bUseVSync","V-Sync","False",onoff);
    if(pubg) add("ScreenScale","Resolution scale",(p.Sharp>0||p.Room>=55?120:p.Room>=45?110:Math.Max(70,p.Scale))+".000000",pct);   // above 100% keeps PUBG sharp in motion
    else if(!fn){ var m=Find(text,"sg.ResolutionQuality"); double cur; if(m.Success&&double.TryParse(m.Groups[1].Value,NumberStyles.Float,CultureInfo.InvariantCulture,out cur)&&cur>0) add("sg.ResolutionQuality","Resolution scale",p.Scale.ToString(),pct); }
    if(p.VSync==false||p.Sharp>0) add("bMotionBlur","Motion blur","False",onoff);
    sg("Texture","Textures",p.Textures); sg("Shadow","Shadows",p.Shadows); sg("ViewDistance","View distance",p.View); sg("Effects","Effects",p.Effects); sg("Foliage","Foliage",p.Foliage); sg("PostProcess","Post-processing",p.Post); sg("AntiAliasing","Anti-aliasing",p.Aa);
    if(!fn){ sg("GlobalIllumination","Lighting",p.Light); sg("Reflection","Reflections",p.Light); }
    sg("Shading","Shading",p.Shading); sg("Landscape","Landscape",p.Landscape);
    return l;
  }

  // ---- apply / undo: only the changed keys are remembered, so key binds saved in the same file survive an undo
  public static string DataDir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DialedIn");
  static string Record(string file,string ext){ using(var m=MD5.Create()) return Path.Combine(DataDir,"backups",BitConverter.ToString(m.ComputeHash(Encoding.UTF8.GetBytes(file.ToLowerInvariant()))).Replace("-","").Substring(0,16)+ext); }
  public static bool CanUndo(string file){ return file!=null&&File.Exists(Record(file,".undo")); }
  public static int Apply(string file,List<Change> ch){
    var todo=ch.Where(c=>c.Differs).ToList(); if(todo.Count==0) return 0;
    if((File.GetAttributes(file)&FileAttributes.ReadOnly)!=0) throw new IOException("This game's settings file is locked as read-only, so it was left alone.");
    string rec=Record(file,".undo"); Directory.CreateDirectory(Path.GetDirectoryName(rec));
    var saved=File.Exists(rec)?File.ReadAllLines(rec).ToList():new List<string>();
    if(!File.Exists(rec)) File.Copy(file,Record(file,".original"),true);
    var d=Load(file);
    foreach(var c in todo){ if(!saved.Any(s=>s.StartsWith(c.Key+"\t"))) saved.Add(c.Key+"\t"+c.Old); d.Text=SetKey(d.Text,c.Key,c.New); }
    File.WriteAllLines(rec,saved); Save(file,d); return todo.Count;
  }
  public static int Undo(string file){ string rec=Record(file,".undo"); var d=Load(file); int n=0; foreach(var s in File.ReadAllLines(rec)){ var p=s.Split(new[]{'\t'},2); if(p.Length==2&&Find(d.Text,p[0]).Success){ d.Text=SetKey(d.Text,p[0],p[1]); n++; } } Save(file,d); File.Delete(rec); return n; }
}}
