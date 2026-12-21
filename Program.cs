using System;
using System.IO;
using System.Text;
using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Diagnostics;
using System.Linq;
using System.Collections.Generic;
using Microsoft.Win32;

namespace ScreenEvidenceRecorder {
 static class Program {
  [STAThread] static void Main() { Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); Application.Run(new Recorder()); }
 }
 class Recorder : ApplicationContext {
  [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int max);
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [StructLayout(LayoutKind.Sequential)] struct RECT { public int L,T,R,B; }
  NotifyIcon tray; Timer timer; bool paused=false, left=false, right=false; IntPtr lastWindow=IntPtr.Zero; DateTime lastCapture=DateTime.MinValue; ulong lastFingerprint=0; string folder, config; int interval=3, delay=300, quality=65, maxMB=5120; bool clicks=true, changes=true, periodic=true; string ignored=""; bool pending=false; DateTime pendingAt; string pendingReason="";
  public Recorder() {
   folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"ScreenRecorder");
   config=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"ScreenEvidenceRecorder","settings.ini");
   Load(); Directory.CreateDirectory(folder);
   var menu=new ContextMenuStrip();
   menu.Items.Add("Pause / Resume",null,(s,e)=>{paused=!paused; tray.Text=paused?"Screen Evidence Recorder (paused)":"Screen Evidence Recorder (recording)";});
   menu.Items.Add("Capture now",null,(s,e)=>Capture("manual"));
   menu.Items.Add("Open captures",null,(s,e)=>Process.Start("explorer.exe", "\""+folder+"\""));
   menu.Items.Add("Edit settings",null,(s,e)=>{if(!File.Exists(config)) Save(); Process.Start("notepad.exe","\""+config+"\""); MessageBox.Show("Save the settings file, then click Reload settings in the tray menu.","Settings");});
   menu.Items.Add("Reload settings",null,(s,e)=>{Load(); Directory.CreateDirectory(folder);});
   menu.Items.Add("Start with Windows (toggle)",null,(s,e)=>ToggleStartup());
   menu.Items.Add("Exit",null,(s,e)=>{timer.Stop();tray.Visible=false;tray.Dispose();ExitThread();});
   tray=new NotifyIcon {Icon=SystemIcons.Application, Text="Screen Evidence Recorder (recording)", Visible=true, ContextMenuStrip=menu};
   timer=new Timer {Interval=100}; timer.Tick+=(s,e)=>Tick(); timer.Start();
  }
  void ToggleStartup() { try {using(var key=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run",true)) {string name="ScreenEvidenceRecorder"; if(key.GetValue(name)!=null){key.DeleteValue(name);MessageBox.Show("Autostart disabled.");}else{key.SetValue(name,"\""+Application.ExecutablePath+"\"");MessageBox.Show("Autostart enabled.");}}}catch(Exception ex){MessageBox.Show(ex.Message);} }
  void Tick() {
   try {
    bool l=(GetAsyncKeyState(1)&0x8000)!=0, r=(GetAsyncKeyState(2)&0x8000)!=0;
    IntPtr w=GetForegroundWindow(); bool change=w!=lastWindow && w!=IntPtr.Zero;
    if(!paused) {
     if(changes && change) Schedule("window");
     if(clicks && ((l&&!left)||(r&&!right))) Schedule("click");
     if(periodic && (DateTime.Now-lastCapture).TotalSeconds>=interval && !pending) Schedule("interval");
     if(pending && DateTime.Now>=pendingAt) {pending=false;Capture(pendingReason);}
    }
    left=l;right=r;lastWindow=w;
   } catch(Exception ex) { Log(ex); }
  }
  void Schedule(string reason) {pending=true;pendingReason=reason;pendingAt=DateTime.Now.AddMilliseconds(delay);}
  void Capture(string reason) {
   if(paused && reason!="manual") return;
   IntPtr w=GetForegroundWindow(); if(w==IntPtr.Zero)return;
   var sb=new StringBuilder(512);GetWindowText(w,sb,sb.Capacity); string title=sb.ToString();
   uint pid;GetWindowThreadProcessId(w,out pid);string proc="unknown";
   try{proc=Process.GetProcessById((int)pid).ProcessName;}catch{}
   if((";"+ignored.ToLowerInvariant()+";").Contains(";"+proc.ToLowerInvariant()+";"))return;
   RECT rect;if(!GetWindowRect(w,out rect))return;
   Rectangle bounds=Rectangle.FromLTRB(rect.L,rect.T,rect.R,rect.B);
   Rectangle virtualScreen=SystemInformation.VirtualScreen; bounds=Rectangle.Intersect(bounds,virtualScreen);
   if(bounds.Width<20||bounds.Height<20)return;
   using(var bmp=new Bitmap(bounds.Width,bounds.Height)) {
    using(var g=Graphics.FromImage(bmp))g.CopyFromScreen(bounds.Location,Point.Empty,bounds.Size);
    ulong fingerprint=Fingerprint(bmp);
    if(fingerprint==lastFingerprint && reason!="manual")return;
    Directory.CreateDirectory(folder);
    string stamp=DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss-fff");
    string name=stamp+"_"+Safe(title.Length==0?proc:title)+"_"+reason+".jpg";
    string path=Path.Combine(folder,name);
    var encoder=ImageCodecInfo.GetImageEncoders().First(x=>x.MimeType=="image/jpeg");
    using(var ep=new EncoderParameters(1)){ep.Param[0]=new EncoderParameter(System.Drawing.Imaging.Encoder.Quality,(long)quality);bmp.Save(path,encoder,ep);}
    lastFingerprint=fingerprint;lastCapture=DateTime.Now;
    Trim();
   }
  }
  static ulong Fingerprint(Bitmap b) {ulong h=1469598103934665603UL;for(int y=0;y<8;y++)for(int x=0;x<8;x++){Color c=b.GetPixel(x*(b.Width-1)/7,y*(b.Height-1)/7);int v=((c.R>>5)<<6)|((c.G>>5)<<3)|(c.B>>5);h=(h^(uint)v)*1099511628211UL;}return h;}
  static string Safe(string s){foreach(char c in Path.GetInvalidFileNameChars())s=s.Replace(c,'_');s=s.Replace(' ','_').Trim('_');return s.Length>90?s.Substring(0,90):s;}
  void Trim() {var d=new DirectoryInfo(folder);var files=d.GetFiles("*.jpg").OrderBy(x=>x.CreationTimeUtc).ToArray();long bytes=files.Sum(x=>x.Length);long limit=(long)maxMB*1024*1024;foreach(var f in files){if(bytes<=limit)break;try{long len=f.Length;f.Delete();bytes-=len;}catch{}}}
  void Load(){try {if(!File.Exists(config)){Save();return;}foreach(var line in File.ReadAllLines(config)){if(line.StartsWith("#")||!line.Contains("="))continue;int p=line.IndexOf('=');string k=line.Substring(0,p).Trim(),v=line.Substring(p+1).Trim();int n;bool b;switch(k){case "Folder":if(v.Length>0)folder=Environment.ExpandEnvironmentVariables(v);break;case "MaxMB":if(int.TryParse(v,out n))maxMB=Math.Max(10,Math.Min(n,102400));break;case "Quality":if(int.TryParse(v,out n))quality=Math.Max(20,Math.Min(n,95));break;case "IntervalSeconds":if(int.TryParse(v,out n))interval=Math.Max(1,Math.Min(n,3600));break;case "DelayMs":if(int.TryParse(v,out n))delay=Math.Max(0,Math.Min(n,3000));break;case "Clicks":if(bool.TryParse(v,out b))clicks=b;break;case "WindowChanges":if(bool.TryParse(v,out b))changes=b;break;case "Periodic":if(bool.TryParse(v,out b))periodic=b;break;case "IgnoredProcesses":ignored=v;break;}}}catch(Exception ex){Log(ex);}}
  void Save(){Directory.CreateDirectory(Path.GetDirectoryName(config));File.WriteAllText(config,"# Edit, save, then Reload settings from tray menu\r\nFolder="+folder+"\r\nMaxMB="+maxMB+"\r\nQuality="+quality+"\r\nIntervalSeconds="+interval+"\r\nDelayMs="+delay+"\r\nClicks="+clicks+"\r\nWindowChanges="+changes+"\r\nPeriodic="+periodic+"\r\nIgnoredProcesses="+ignored+"\r\n");}
  void Log(Exception ex){try{Directory.CreateDirectory(Path.GetDirectoryName(config));File.AppendAllText(Path.Combine(Path.GetDirectoryName(config),"errors.log"),DateTime.Now+" "+ex+Environment.NewLine);}catch{}}
 }
}
