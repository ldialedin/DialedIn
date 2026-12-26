using System; using System.Net; using System.Text; using System.Text.RegularExpressions;
namespace DialedIn {
// Asks GitHub for the newest version number. Nothing about the PC or its games is sent, and nothing is downloaded or installed by itself.
public static class Update { public const string Repo="ldialedin/DialedIn";   // "owner/name" of the GitHub page; empty turns the check off
  public static string Page(string repo){ return "https://github.com/"+repo+"/releases/latest"; }
  public static string Newer(string repo,Version mine){ if(string.IsNullOrEmpty(repo)) return null; try{ ServicePointManager.SecurityProtocol|=(SecurityProtocolType)3072; var q=(HttpWebRequest)WebRequest.Create("https://api.github.com/repos/"+repo+"/releases/latest"); q.UserAgent="DialedIn"; q.Accept="application/vnd.github+json"; q.Timeout=8000;
      using(var r=q.GetResponse()) using(var s=new System.IO.StreamReader(r.GetResponseStream(),Encoding.UTF8)){ var m=Regex.Match(s.ReadToEnd(),"\"tag_name\"\\s*:\\s*\"[vV]?(\\d+(?:\\.\\d+){1,3})"); if(!m.Success) return null; var a=new Version(m.Groups[1].Value); return new Version(a.Major,a.Minor,Math.Max(0,a.Build))>new Version(mine.Major,mine.Minor,Math.Max(0,mine.Build))?m.Groups[1].Value:null; } }catch{ return null; } }
}}
