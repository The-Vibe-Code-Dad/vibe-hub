global using System.IO;
global using System.Diagnostics;
global using System.Runtime.InteropServices;
global using System.Text;
global using System.Text.Json;
global using System.Text.Json.Nodes;
global using Microsoft.Web.WebView2.Core;
global using Microsoft.Web.WebView2.WinForms;
global using Timer = System.Windows.Forms.Timer;

static class Env {
 public static string Version=>Application.ProductVersion.Split('+')[0];
 public static readonly string Root=AppContext.BaseDirectory;
 public static readonly string Local=Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
 public static readonly string Home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
 public static readonly string Data=Directory.CreateDirectory(Path.Combine(Local,Test?(Environment.GetEnvironmentVariable("VIBE_CLEAN_TEST")=="1"?"VibeSetupLab":"VibeLab"):"VibePC","Data")).FullName;
 public static bool Test=>Environment.GetEnvironmentVariable("VIBE_LAB")=="1";
 public static string PathOf(string name)=>Path.Combine(Data,name);
 public static JsonNode? Load(string name){
  foreach(var suffix in new[]{"",".bak"})try{return JsonNode.Parse(File.ReadAllText(PathOf(name)+suffix));}catch{}
  return null;
 }
 public static void Save(string name,object? o){
  var p=PathOf(name); File.WriteAllText(p+".tmp",JsonSerializer.Serialize(o));
  if(File.Exists(p))File.Replace(p+".tmp",p,p+".bak");else File.Move(p+".tmp",p);
 }
 public static void Log(Exception e){try{File.AppendAllText(PathOf("diagnostics.log"),DateTime.Now+" "+e+"\r\n");}catch{}}
 public static string S(this JsonNode? node,string key)=>node?[key]?.ToString()??"";
 public static bool B(this JsonNode? node,string key,bool def=false)=>node?[key]?.GetValue<bool>()??def;
 public static string Name(string s)=>"Local\\VibePC."+(Test?"Lab.":"")+s;
 public static bool Signal(string s){try{using var ev=EventWaitHandle.OpenExisting(Name(s)); ev.Set(); return true;}catch{return false;}}
 public static bool Active(string s){try{using var ev=EventWaitHandle.OpenExisting(Name(s));return ev.WaitOne(0);}catch{return false;}}
 public static Process? Start(string file,params string[] args){
  var info=new ProcessStartInfo(file){ UseShellExecute=true };
  if(File.Exists(file))info.WorkingDirectory=Path.GetDirectoryName(file)!;
  foreach(string a in args)info.ArgumentList.Add(a);
  return Process.Start(info);
 }
 public static void Companion(string name,bool quiet=false){
  string path=Path.Combine(Root,"Vibe"+name+".exe");
  if(File.Exists(path)&&(!quiet||!Active(name+"Alive"))) {if(quiet)Start(path,"--tray");else Start(path);}
 }
 public static void Run(string name,Func<Form> factory) {
  Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  Application.ThreadException+=(_,e)=>{Log(e.Exception); MessageBox.Show(e.Exception.Message,"Vibe "+name);};
  using var alive=new EventWaitHandle(true,EventResetMode.ManualReset,Name(name+"Alive"),out var first);
  if(!first){
   if(Environment.GetCommandLineArgs().Contains("--tray"))return;
   foreach(var proc in Process.GetProcessesByName("Vibe"+name))using(proc)try{
    if(proc.Id!=Environment.ProcessId&&proc.MainModule?.FileName==Environment.ProcessPath)Native.AllowSetForegroundWindow(proc.Id);
   }catch{}
   Signal("Open"+name);return;
  }
  using var main=factory();
  Application.Run(main);
 }
 public static void Startup(string name,bool enabled){
  using var k=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
  if(enabled){
   string exe=Path.Combine(Root,"Vibe"+name+".exe");
   if(!File.Exists(exe))throw new FileNotFoundException(exe);
   k.SetValue("Vibe"+name,"\""+exe+"\""+(name=="Pad"?" --tray":" --signin"));
  }
  else k.DeleteValue("Vibe"+name,false);
 }
 public static bool Startup(string name)=>Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run","Vibe"+name,null)!=null;
}

[StructLayout(LayoutKind.Sequential)]
struct PadState {
 public uint packet; public ushort buttons; public byte lt,rt; public short lx,ly,rx,ry;
 public int Keys=>buttons | (lt>100?65536:0) | (rt>100?131072:0);
 public int Nav=> Keys | (lx>17000?8:lx< -17000?4:0) | (ly>17000?1:ly< -17000?2:0);
 public static readonly Dictionary<int,string> Labels=new(){{1,"up"},{2,"down"},{4,"left"},{8,"right"},{16,"menu"},{32,"view"},{64,"ls"},{128,"rs"},{256,"lb"},{512,"rb"},{4096,"a"},{8192,"b"},{16384,"x"},{32768,"y"},{65536,"lt"},{131072,"rt"}};
}
class Controller {
 [DllImport("xinput1_4.dll")] static extern uint XInputGetState(int index,out PadState state);
 [DllImport("xinput1_4.dll")] static extern uint XInputGetBatteryInformation(int index,byte kind,out ushort info);
 public int index=-1; long retry; long repeat; int held;
 public string Battery {get{if(index<0||XInputGetBatteryInformation(index,0,out ushort b)!=0)return "";return (b&255)==1?"USB":(b&255)==0?"":new[]{"Empty","Low","Medium","Full"}[Math.Min(3,b>>8)];}}
 public bool Read(out PadState state){
  state=default;if(index>=0&&XInputGetState(index,out state)==0)return true;
  index=-1;if(Environment.TickCount64<retry)return false;
  retry=Environment.TickCount64+950;
  for(int i=0;i<4;i++)if(XInputGetState(i,out state)==0){index=i;return true;}
  return false;
 }
 public int Edges(int keys,int repeatMask=15){
  int result=keys&~held;long now=Environment.TickCount64;
  if(keys!=held)repeat=now+410;
  else if((keys&repeatMask)!=0&&now>=repeat){result|=keys&repeatMask;repeat=now+100;}
  held=keys;return result;
 }
}
static class Native {
 [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
 [DllImport("user32")] public static extern bool AllowSetForegroundWindow(int pid);
 [DllImport("user32")] public static extern bool IsZoomed(IntPtr w);
 [DllImport("user32")] public static extern bool SetForegroundWindow(IntPtr w);
 [DllImport("user32")] public static extern uint GetWindowThreadProcessId(IntPtr w,out int pid);
 [DllImport("user32")] public static extern bool ShowWindow(IntPtr w,int cmd);
 [DllImport("user32")] public static extern bool IsIconic(IntPtr w);
 [DllImport("user32")] public static extern short GetAsyncKeyState(int key);
 [DllImport("user32")] public static extern bool SetCursorPos(int x,int y);
 [DllImport("user32")] public static extern void mouse_event(uint flags,int dx,int dy,int data,UIntPtr extra);
 [DllImport("user32")] public static extern void keybd_event(byte key,byte scan,uint flags,UIntPtr extra);
 public static void Key(int k,bool down)=>keybd_event((byte)k,0,(down?0u:2u)|((k>=33&&k<=46)||k>=160?1u:0u),0);
 public static void Tap(int key,params int[] modifiers){foreach(var k in modifiers)Key(k,true);Key(key,true);Key(key,false);foreach(var k in modifiers.Reverse())Key(k,false);}
 public static int Pid(IntPtr h){ GetWindowThreadProcessId(h,out var id);return id; }
 public static void Restore(IntPtr w){ if(IsIconic(w))ShowWindow(w,9); SetForegroundWindow(w); }
}

abstract class Shell : Form {
 protected WebView2 view=new(){Dock=DockStyle.Fill,DefaultBackgroundColor=Color.FromArgb(16,19,25)};
 protected bool ready; protected string kind;
 readonly EventWaitHandle wake;
 protected Timer events=new(){Interval=150};
 protected Shell(string name){
  kind=name;Text=kind=="Hub"?"VibeHub":"Vibe Pad";StartPosition=FormStartPosition.CenterScreen;
  BackColor=view.DefaultBackgroundColor;
  Icon=Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
  Controls.Add(view);
  wake=new(false,EventResetMode.AutoReset,Env.Name("Open"+name));
  events.Tick+=(_,_)=>{if(wake.WaitOne(0))Open();};events.Start();
  FormClosed+=(_,_)=>{events.Dispose();wake.Dispose();};
  Shown+=async(_,_)=>{try{await Init();}catch(Exception ex){Env.Log(ex);MessageBox.Show(ex.Message,Text);}};
 }
 public virtual void Open(){if(!Visible)Show();Native.Restore(Handle);Activate();view.Focus();}
 protected virtual void Resource(CoreWebView2WebResourceRequestedEventArgs e){}
 async Task Init(){
  var environment=await CoreWebView2Environment.CreateAsync(null,Env.PathOf("Web"+kind));
  await view.EnsureCoreWebView2Async(environment);
  var core=view.CoreWebView2;
  core.Settings.AreDefaultContextMenusEnabled=false;core.Settings.AreDevToolsEnabled=false;
  core.Settings.IsStatusBarEnabled=false;core.Settings.IsZoomControlEnabled=false;
  core.Settings.AreBrowserAcceleratorKeysEnabled=false;
  core.Settings.IsBuiltInErrorPageEnabled=false;
  core.PermissionRequested+=(_,e)=>e.State=CoreWebView2PermissionState.Deny;
  core.NewWindowRequested+=(_,e)=>e.Handled=true;
  core.DownloadStarting+=(_,e)=>e.Cancel=true;
  string entry="https://vibe.local/"+kind.ToLowerInvariant()+".html";
  core.NavigationStarting+=(_,e)=>{e.Cancel=e.Uri!=entry;};
  core.SetVirtualHostNameToFolderMapping("vibe.local",Path.Combine(Env.Root,"ui"),CoreWebView2HostResourceAccessKind.DenyCors);
  core.AddWebResourceRequestedFilter("https://assets.vibe.local/media/*",CoreWebView2WebResourceContext.All);
  core.WebResourceRequested+=(_,e)=>Resource(e);
  core.WebMessageReceived+=async(_,e)=>{
   if(e.Source!=entry)return;
   int id=-1;
   try{
    var data=JsonNode.Parse(e.WebMessageAsJson)!;id=(int)data["id"]!;ready=true;
    var op=data.S("op");object? response=null;
    switch(op){
     case "min":WindowState=FormWindowState.Minimized;break;
     case "close":Close();return;
     case "startup":Env.Startup(kind,data.B("v"));break;
     case "companion":Env.Companion(kind=="Pad"?"Hub":"Pad");break;
     default:response=await Request(op,data);break;
    }
    Send(new{id,response});
   }catch(Exception ex){Env.Log(ex);Send(new{id,error=ex.Message});}
  };
  core.Navigate(entry);
 }
 protected abstract Task<object?> Request(string op,JsonNode data);
 protected void Send(object value){if(ready&&!view.IsDisposed&&view.CoreWebView2!=null)view.CoreWebView2.PostWebMessageAsJson(JsonSerializer.Serialize(value));}
}
