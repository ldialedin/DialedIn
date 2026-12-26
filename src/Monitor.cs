using System; using System.Collections.Generic; using System.Linq; using System.Runtime.InteropServices;
namespace DialedIn {
public class Sample { public double Gpu=-1, Vram=-1, Cpu=-1, Core=-1, RamUsed=-1, Temp=-1, Hot=-1, Watts=-1; }

// Reads Windows' own counters plus the temperature the installed AMD or NVIDIA driver already reports. No admin rights, no extra driver, nothing touches the game.
public class Monitor : IDisposable {
  IntPtr q, cGpu, cVram, cCpu; bool ok; Func<Sample,bool> temp;
  public Monitor(){
    ok=PdhOpenQueryW(null,IntPtr.Zero,out q)==0;
    if(ok){ PdhAddEnglishCounterW(q,@"\GPU Engine(*)\Utilization Percentage",IntPtr.Zero,out cGpu); PdhAddEnglishCounterW(q,@"\GPU Adapter Memory(*)\Dedicated Usage",IntPtr.Zero,out cVram); PdhAddEnglishCounterW(q,@"\Processor(*)\% Processor Time",IntPtr.Zero,out cCpu); PdhCollectQueryData(q); }
    try{ temp=Amd(); }catch{} if(temp==null) try{ temp=Nvidia(); }catch{}
  }
  public Sample Read(){
    var s=new Sample();
    if(ok&&PdhCollectQueryData(q)==0){
      var g=Array(cGpu).Where(x=>x.Key.IndexOf("_luid_")>0).GroupBy(x=>x.Key.Substring(x.Key.IndexOf("_luid_"))).Select(x=>x.Sum(y=>y.Value)).ToList(); if(g.Count>0) s.Gpu=Math.Min(100,g.Max());
      var v=Array(cVram); if(v.Count>0) s.Vram=v.Max(x=>x.Value)/1073741824.0;
      foreach(var c in Array(cCpu)) if(c.Key=="_Total") s.Cpu=c.Value; else s.Core=Math.Max(s.Core,c.Value);
    }
    var m=new MEM(); m.len=(uint)Marshal.SizeOf(m); if(GlobalMemoryStatusEx(ref m)) s.RamUsed=(m.total-m.avail)/1073741824.0;
    if(temp!=null) try{ temp(s); }catch{ temp=null; }
    return s;
  }
  static List<KeyValuePair<string,double>> Array(IntPtr c){
    var l=new List<KeyValuePair<string,double>>(); if(c==IntPtr.Zero) return l; uint size=0,n=0; PdhGetFormattedCounterArrayW(c,0x200,ref size,out n,IntPtr.Zero); if(size==0) return l;
    IntPtr b=Marshal.AllocHGlobal((int)size); try{ if(PdhGetFormattedCounterArrayW(c,0x200,ref size,out n,b)==0) for(int i=0;i<n;i++){ var p=IntPtr.Add(b,i*24); if(Marshal.ReadInt32(p,8)<=1) l.Add(new KeyValuePair<string,double>(Marshal.PtrToStringUni(Marshal.ReadIntPtr(p)),BitConverter.Int64BitsToDouble(Marshal.ReadInt64(p,16)))); } }finally{ Marshal.FreeHGlobal(b); } return l;
  }
  delegate IntPtr Alloc(int n); static Alloc alloc=n=>Marshal.AllocCoTaskMem(n);
  static Func<Sample,bool> Amd(){
    IntPtr ctx; if(ADL2_Main_Control_Create(alloc,1,out ctx)!=0) return null; int found=-1; var buf=Marshal.AllocHGlobal(4+256*8);
    Func<int,int,double> get=(a,id)=>Marshal.ReadInt32(buf,4+id*8)!=0?Marshal.ReadInt32(buf,8+id*8):-1;
    for(int i=0;i<32&&found<0;i++){ for(int k=0;k<4+256*8;k+=4) Marshal.WriteInt32(buf,k,0); if(ADL2_New_QueryPMLogData_Get(ctx,i,buf)==0&&get(i,8)>0) found=i; }
    if(found<0) return null;
    return s=>{ if(ADL2_New_QueryPMLogData_Get(ctx,found,buf)!=0) return false; s.Temp=get(found,8); s.Hot=get(found,27); s.Watts=get(found,23); return true; };
  }
  static Func<Sample,bool> Nvidia(){ if(nvmlInit_v2()!=0) return null; IntPtr d; if(nvmlDeviceGetHandleByIndex_v2(0,out d)!=0) return null; return s=>{ uint t,w; if(nvmlDeviceGetTemperature(d,0,out t)==0) s.Temp=t; if(nvmlDeviceGetPowerUsage(d,out w)==0) s.Watts=w/1000.0; return true; }; }
  public void Dispose(){ if(ok) PdhCloseQuery(q); ok=false; }
  [StructLayout(LayoutKind.Sequential)] struct MEM { public uint len,load; public ulong total,avail,a,b,c,d,e; }
  [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEM m);
  [DllImport("pdh.dll",CharSet=CharSet.Unicode)] static extern uint PdhOpenQueryW(string s,IntPtr u,out IntPtr q);
  [DllImport("pdh.dll",CharSet=CharSet.Unicode)] static extern uint PdhAddEnglishCounterW(IntPtr q,string p,IntPtr u,out IntPtr c);
  [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(IntPtr q);
  [DllImport("pdh.dll")] static extern uint PdhCloseQuery(IntPtr q);
  [DllImport("pdh.dll",CharSet=CharSet.Unicode)] static extern uint PdhGetFormattedCounterArrayW(IntPtr c,uint f,ref uint size,out uint n,IntPtr b);
  [DllImport("atiadlxx.dll",CallingConvention=CallingConvention.Cdecl)] static extern int ADL2_Main_Control_Create(Alloc a,int connected,out IntPtr ctx);
  [DllImport("atiadlxx.dll",CallingConvention=CallingConvention.Cdecl)] static extern int ADL2_New_QueryPMLogData_Get(IntPtr ctx,int adapter,IntPtr o);
  [DllImport("nvml.dll")] static extern int nvmlInit_v2();
  [DllImport("nvml.dll")] static extern int nvmlDeviceGetHandleByIndex_v2(uint i,out IntPtr d);
  [DllImport("nvml.dll")] static extern int nvmlDeviceGetTemperature(IntPtr d,int s,out uint t);
  [DllImport("nvml.dll")] static extern int nvmlDeviceGetPowerUsage(IntPtr d,out uint mw);
}}
