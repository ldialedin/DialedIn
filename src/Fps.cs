using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.IO.Pipes; using System.Linq; using System.Runtime.InteropServices; using System.Text; using System.Threading;
namespace DialedIn {
// Real FPS from Windows' own "frame presented" events. Nothing is injected into, or read from, the game.
// Windows only gives these events to an administrator, so a small copy of the app runs elevated and sends frame times back through a pipe.
public class FpsLink : IDisposable {
  readonly object gate=new object(); Dictionary<int,List<float>> buf=new Dictionary<int,List<float>>(); NamedPipeServerStream pipe; volatile bool dead; public volatile bool Live; public volatile string Error;
  public void Start(){ string name="DialedIn.Fps."+Process.GetCurrentProcess().Id; pipe=new NamedPipeServerStream(name,PipeDirection.In,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous);
    var t=new Thread(()=>{ try{ var i=new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName,"--fps "+name){Verb="runas",UseShellExecute=true,WindowStyle=ProcessWindowStyle.Hidden}; Process.Start(i); }catch{ Error="Windows permission was declined, so FPS isn't being measured."; return; }
      try{ var w=pipe.BeginWaitForConnection(null,null); if(!w.AsyncWaitHandle.WaitOne(20000)){ Error="FPS measuring didn't start."; return; } pipe.EndWaitForConnection(w); var r=new StreamReader(pipe,Encoding.ASCII); string s;
        while(!dead&&(s=r.ReadLine())!=null){ if(s.StartsWith("!")){ Error=s.Substring(1); break; } Live=true; if(s=="ok") continue; var p=s.Split(';'); int id=int.Parse(p[0]); var f=p[1].Split(',').Select(x=>int.Parse(x)/100f).ToList(); lock(gate){ List<float> l; if(!buf.TryGetValue(id,out l)) buf[id]=l=new List<float>(); l.AddRange(f); if(l.Count>20000) l.RemoveRange(0,l.Count-20000); } } }catch(Exception e){ if(!dead) Error="FPS measuring stopped: "+e.Message; } Live=false; }){IsBackground=true}; t.Start(); }
  public List<float> Take(ICollection<int> pids){ var r=new List<float>(); lock(gate){ foreach(var id in pids){ List<float> l; if(buf.TryGetValue(id,out l)&&l.Count>r.Count) r=l; } buf=new Dictionary<int,List<float>>(); } return r; }
  public Dictionary<int,List<float>> TakeAll(){ lock(gate){ var b=buf; buf=new Dictionary<int,List<float>>(); return b; } }
  public void Dispose(){ dead=true; try{ pipe.Dispose(); }catch{} }

  // ---- elevated side ----
  const string Trace="DialedInFrames"; static readonly Guid Dxgi=new Guid("ca11c036-0102-4a2d-a6ad-f03cfed5d3c9"), D3d9=new Guid("783aca0a-790e-4d7f-8451-aa850511c6b9"), Krnl=new Guid("802ec45a-1e99-4b83-9920-87c98277ba9d");
  class Src { public long Last; public List<int> Dt=new List<int>(); } static Dictionary<long,Src> seen=new Dictionary<long,Src>(); static object g2=new object(); static Callback cb;
  public static void Serve(string name){ if(!name.StartsWith("DialedIn.Fps.")) return;
    using(var c=new NamedPipeClientStream(".",name,PipeDirection.Out)){ c.Connect(10000); var w=new StreamWriter(c,Encoding.ASCII){AutoFlush=true}; ulong h=0; IntPtr props=Props();
      try{ if(IntPtr.Size!=8){ w.WriteLine("!FPS measuring needs 64-bit Windows."); return; } ControlTraceW(0,Trace,props,1); props=Props(); uint e=StartTraceW(out h,Trace,props); if(e!=0){ w.WriteLine("!Windows wouldn't start FPS measuring (error "+e+")."); return; }
        Enable(h,Dxgi,0,42,55); Enable(h,D3d9,0,1); Enable(h,Krnl,0x8000001,184);
        var lf=Marshal.AllocHGlobal(448); for(int i=0;i<448;i+=8) Marshal.WriteInt64(lf,i,0); Marshal.WriteIntPtr(lf,8,Marshal.StringToHGlobalUni(Trace)); Marshal.WriteInt32(lf,28,0x10000100); cb=OnEvent; Marshal.WriteIntPtr(lf,424,Marshal.GetFunctionPointerForDelegate(cb));
        ulong t=OpenTraceW(lf); if(t==ulong.MaxValue){ w.WriteLine("!Windows wouldn't open the frame events."); return; } new Thread(()=>ProcessTrace(new[]{t},1,IntPtr.Zero,IntPtr.Zero)){IsBackground=true}.Start();
        while(true){ Thread.Sleep(1000); w.WriteLine("ok"); Dictionary<long,Src> s; lock(g2){ s=seen.ToDictionary(x=>x.Key,x=>new Src{Dt=x.Value.Dt}); foreach(var x in seen.Values) x.Dt=new List<int>(); }
          foreach(var p in s.GroupBy(x=>x.Key>>8)){ var best=p.OrderBy(x=>x.Key&255).FirstOrDefault(x=>x.Value.Dt.Count>4); if(best.Value!=null) w.WriteLine(p.Key+";"+string.Join(",",best.Value.Dt)); } }
      }catch(IOException){}catch(ObjectDisposedException){} finally{ ControlTraceW(h,null,Props(),1); } } }
  static void OnEvent(IntPtr r){ int id=(ushort)Marshal.ReadInt16(r,40), pid=Marshal.ReadInt32(r,12); long t=Marshal.ReadInt64(r,16); int first=Marshal.ReadInt32(r,24); int rank=first==unchecked((int)0xca11c036)?(id==42?0:id==55?1:-1):first==0x783aca0a?(id==1?2:-1):(id==184?3:-1); if(rank<0||pid<=4) return;
    lock(g2){ long k=((long)pid<<8)|(uint)rank; Src s; if(!seen.TryGetValue(k,out s)) seen[k]=s=new Src(); if(s.Last>0){ long d=(t-s.Last)/100; if(d>5&&d<100000) s.Dt.Add((int)d); } s.Last=t; } }   // hundredths of a millisecond
  static IntPtr Props(){ int n=120+256; var p=Marshal.AllocHGlobal(n); for(int i=0;i<n;i+=8) Marshal.WriteInt64(p,i,0); Marshal.WriteInt32(p,0,n); Marshal.WriteInt32(p,40,1); Marshal.WriteInt32(p,44,0x20000); Marshal.WriteInt32(p,48,64); Marshal.WriteInt32(p,52,8); Marshal.WriteInt32(p,56,64); Marshal.WriteInt32(p,64,0x100); Marshal.WriteInt32(p,68,1); Marshal.WriteInt32(p,116,120); return p; }
  static void Enable(ulong h,Guid g,ulong kw,params ushort[] ids){ var f=Marshal.AllocHGlobal(4+ids.Length*2); Marshal.WriteByte(f,0,1); Marshal.WriteByte(f,1,0); Marshal.WriteInt16(f,2,(short)ids.Length); for(int i=0;i<ids.Length;i++) Marshal.WriteInt16(f,4+i*2,(short)ids[i]);
    var d=Marshal.AllocHGlobal(16); Marshal.WriteInt64(d,0,f.ToInt64()); Marshal.WriteInt32(d,8,4+ids.Length*2); Marshal.WriteInt32(d,12,unchecked((int)0x80000200)); var p=Marshal.AllocHGlobal(48); for(int i=0;i<48;i+=8) Marshal.WriteInt64(p,i,0); Marshal.WriteInt32(p,0,2); Marshal.WriteInt64(p,32,d.ToInt64()); Marshal.WriteInt32(p,40,1); EnableTraceEx2(h,ref g,1,5,kw,0,0,p); }
  delegate void Callback(IntPtr r);
  [DllImport("advapi32.dll",CharSet=CharSet.Unicode)] static extern uint StartTraceW(out ulong h,string n,IntPtr p);
  [DllImport("advapi32.dll",CharSet=CharSet.Unicode)] static extern uint ControlTraceW(ulong h,string n,IntPtr p,uint c);
  [DllImport("advapi32.dll")] static extern uint EnableTraceEx2(ulong h,ref Guid g,uint c,byte lvl,ulong any,ulong all,uint to,IntPtr p);
  [DllImport("advapi32.dll")] static extern ulong OpenTraceW(IntPtr l);
  [DllImport("advapi32.dll")] static extern uint ProcessTrace(ulong[] h,uint n,IntPtr a,IntPtr b);
}
public class Decision { public string Do="keep", Why=""; }
// Compares what a game really did with what DialedIn aimed for, then moves the settings one step at a time and remembers what failed.
public static class Brain {
  public static Decision Judge(Session s,GameState st,Hardware h){
    var d=new Decision(); if(s.Frames==null||s.Series.Count<40||s.Cap<=0||s.Typical<=0){ d.Do="none"; d.Why=s.Verdict(); return d; }
    double a=s.Typical/s.Cap, l=s.Low/s.Cap; string f=Math.Round(s.Typical)+" FPS, with dips to "+Math.Round(s.Low); bool cpu=s.Gpu<85&&s.Core>=75;
    if(s.Battery){ d.Why="It ran on battery, so DialedIn didn't learn from this one. Plug in for full speed."; return d; }
    foreach(var k in new[]{30.0,60}) if(a<0.9&&Math.Abs(s.Typical-k)<k*0.03&&s.Gpu<80&&s.Core<80){ d.Why="It sat at "+k+" FPS with power to spare, so the game or V-Sync is holding it there. Check the frame rate limit in its menu."; return d; }
    if(a<0.92||l<0.5){ if(st.Raised){ d.Do="revert"; d.Why="It managed "+f+", so the last picture upgrade was too much."; } else { d.Do=cpu?"cpu":"gpu"; d.Why="It managed "+f+". The "+(cpu?"processor":"graphics card")+" couldn't keep up."; } return d; }
    if(a>=0.96&&l>=0.7&&s.Gpu<65&&!st.Ceiling&&!s.Hotter){ d.Do="up"; d.Why="It held "+f+" with the graphics card only "+Math.Round(s.Gpu)+"% busy, so there's room for a better picture."; return d; }
    d.Why="It held "+f+". This is the sweet spot for your PC."; return d; }
  public static string Act(Game g,Hardware h,Decision d,double ratio){
    var st=g.State; var t=st.Tweak; Func<string> sig=()=>string.Join("|",g.CanTune?g.Changes.Select(c=>c.New):Tuner.Advice(g.Plan).Select(a=>a.Value)); string was=sig(); var old=new Tweak{Gpu=t.Gpu,Cpu=t.Cpu,Sharp=t.Sharp};
    if(d.Do=="revert"){ st.Tweak=st.Before??new Tweak(); st.Raised=false; st.Ceiling=true; }
    else if(d.Do=="up"){ st.Before=old; for(int i=0;i<4&&sig()==was;i++){ t.Gpu*=1.2; t.Cpu*=1.12; Finder.Refresh(g,h,g.Mode); } st.Raised=sig()!=was; if(!st.Raised){ st.Tweak=old; st.Ceiling=true; } }
    else if(d.Do=="gpu"||d.Do=="cpu"){ double k=Math.Max(0.6,Math.Min(0.88,ratio)); for(int i=0;i<4&&sig()==was;i++){ if(d.Do=="gpu") t.Gpu*=k; else t.Cpu*=k; Finder.Refresh(g,h,g.Mode); } st.Raised=false; if(sig()==was) st.Tweak=old; }
    Finder.Refresh(g,h,g.Mode); return sig()==was?null:d.Do=="up"?"Raised the picture quality one step":d.Do=="revert"?"Went back to the last settings that ran well":"Lowered the settings that load the "+(d.Do=="cpu"?"processor":"graphics card"); }
}}
