using System.Windows.Automation;

class PadWindow : Shell {
 [STAThread] static void Main()=>Env.Run("Pad",()=>new PadWindow());
 readonly Controller pad=new(); readonly Board board=new();
 readonly Timer tick=new(){Interval=10};
 readonly NotifyIcon tray; readonly ToolStripMenuItem toggle;
 readonly EventWaitHandle boardRequest=new(false,EventResetMode.AutoReset,Env.Name("ShowBoard"));
 readonly EventWaitHandle hideRequest=new(false,EventResetMode.AutoReset,Env.Name("HideBoard"));
 JsonNode settings=Env.Load("pad.json")??new JsonObject();
 int previous=-1,clickId,block; long lastTime,report,chord,toggleAt,checkAt; IntPtr lastWindow;
 bool left,right,paused,game,hub,exit; double dx,dy,scroll;
 string current="";
 delegate IntPtr MouseCallback(int code,IntPtr msg,IntPtr data);
 [DllImport("user32.dll",SetLastError=true)] static extern IntPtr SetWindowsHookEx(int type,MouseCallback proc,IntPtr hmod,int thread);
 [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr h);
 [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h,int code,IntPtr msg,IntPtr data);
 [DllImport("kernel32.dll")] static extern IntPtr GetModuleHandle(string? module);
 readonly MouseCallback cb; IntPtr hook;
 const uint PadMarker=0x4F524254;
 [DllImport("user32",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr window,StringBuilder name,int count);
 [StructLayout(LayoutKind.Sequential)] struct MouseData{public Point pt;public uint mouseData,flags,time;public UIntPtr extra;}
 bool startingHidden=Environment.GetCommandLineArgs().Contains("--tray");
 protected override bool ShowWithoutActivation=>startingHidden;
 [StructLayout(LayoutKind.Sequential)] struct CursorInfo{public int size,flags;public IntPtr cursor;public Point pos;}
 [DllImport("user32")] static extern bool GetCursorInfo(ref CursorInfo info);
 [DllImport("user32")] static extern bool GetWindowRect(IntPtr h,out RECT rect);
 [StructLayout(LayoutKind.Sequential)] struct RECT{public int l,t,r,b;}
 static readonly string[] emulators=GameProcesses();
 static string[] GameProcesses(){
  try{
   var catalog=JsonNode.Parse(File.ReadAllText(Path.Combine(Env.Root,"ui","emulators.json")))!;
   var prefixes=catalog["gameProcesses"]!.Deserialize<string[]>()!;
   var names=catalog["apps"]!.AsArray().Where(x=>x?["systems"] is JsonArray a&&a.Count>0)
     .SelectMany(x=>x!["files"]!.Deserialize<string[]>()!).Select(file=>Path.GetFileNameWithoutExtension(file));
   return prefixes.Concat(names).Where(n=>!string.IsNullOrWhiteSpace(n)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
  }catch(Exception e){Env.Log(e);return [];}
 }
 
 int SizeOfBoard=>settings["size"]?.GetValue<int>()??100;
 public PadWindow():base("Pad"){
  var area=Screen.PrimaryScreen!.WorkingArea;
  ClientSize=new(Math.Min(1030,area.Width-55),Math.Min(840,area.Height-72));MinimumSize=new(670,490);
  var menu=new ContextMenuStrip();
  tray=new NotifyIcon{Icon=Icon,Text="Vibe Pad",ContextMenuStrip=menu,Visible=true};
  tray.DoubleClick+=(_,_)=>Open();
  menu.Items.Add("Open Vibe Pad",null,(_,_)=>Open());
  menu.Items.Add("Open VibeHub",null,(_,_)=>Env.Companion("Hub"));
  toggle=new ToolStripMenuItem("Pause desktop controls",null,(_,_)=>Pause());menu.Items.Add(toggle);
  menu.Items.Add("Exit Vibe Pad",null,(_,_)=>{exit=true;Close();});
  cb=(code,msg,data)=>{
   if(code>=0&&(msg==(IntPtr)0x201||msg==(IntPtr)0x204)&&!IsDisposed){
    var evt=Marshal.PtrToStructure<MouseData>(data);
    if(evt.extra!=PadMarker&&(!board.Visible||!board.Bounds.Contains(evt.pt))){
     ++clickId;
     if(board.Visible)BeginInvoke(()=>board.Hide());
    }
   }
   return CallNextHookEx(hook,code,msg,data);
  };
  hook=SetWindowsHookEx(14,cb,GetModuleHandle(null),0);
  board.VisibleChanged+=(_,_)=>{if(board.Visible){if(pad.Read(out var state))swallow=state.Nav;navHeld=0;}else swallow=0;};
  tick.Tick+=(_,_)=>Step();tick.Start();
  if(startingHidden)Opacity=0;
  Shown+=(_,_)=>{if(startingHidden){Hide();startingHidden=false;Opacity=1;}};
  FormClosing+=(_,e)=>{if(!exit&&e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();}};
  FormClosed+=(_,_)=>{tick.Dispose();pad.Dispose();UnhookWindowsHookEx(hook);Release();board.Dispose();tray.Visible=false;tray.Dispose();boardRequest.Dispose();hideRequest.Dispose();};
  events.Tick+=(_,_)=>{
   if(hideRequest.WaitOne(0))board.Hide();
   if(boardRequest.WaitOne(0)){Detect(Native.GetForegroundWindow());if(hub)ShowBoard();}
  };
 }
 void Pause(){
  paused=!paused;Release();if(paused)board.Hide();
  tray.Text=paused?"Vibe Pad • Paused":"Vibe Pad";toggle.Text=paused?"Resume desktop controls":"Pause desktop controls";
  var labels=PadLayout.Labels(pad.Family);
  tray.ShowBalloonTip(1600,"Vibe Pad",paused?$"Desktop controls paused. {labels[8]} + {labels[9]} to resume.":"Desktop controls resumed.",ToolTipIcon.Info);
  report=0;
 }
 static bool TextField(Point screenPoint,bool ibeam){
  try{
   var e=AutomationElement.FromPoint(new System.Windows.Point(screenPoint.X,screenPoint.Y));
   var focused=AutomationElement.FocusedElement;
   foreach(var element in new[]{e,focused}){
    if(element==null)continue;
    var info=element.Current;
    if(!info.IsEnabled||!info.BoundingRectangle.Contains(screenPoint.X,screenPoint.Y))continue;
    if(info.ControlType==ControlType.Button||info.ControlType==ControlType.Hyperlink)return false;
    if(info.ControlType==ControlType.Edit||info.IsPassword||info.ControlType==ControlType.ComboBox&&ibeam){
     if(element.TryGetCurrentPattern(ValuePattern.Pattern,out var pattern)&&((ValuePattern)pattern).Current.IsReadOnly)continue;
     return true;
    }
    if(info.ControlType==ControlType.Document&&info.HasKeyboardFocus&&ibeam&&element.TryGetCurrentPattern(ValuePattern.Pattern,out var pv)&&!((ValuePattern)pv).Current.IsReadOnly)return true;
   }
  }catch{}
  return ibeam;
 }
 async void AfterControllerClick(Point at){
  if(Environment.TickCount64-lastDirect<275)return;
  int n=++clickId;
  await Task.Delay(100);
  if(IsDisposed||n!=clickId||paused||game)return;
  if(!settings.B("auto",true)){board.Hide();return;}
  var h=Native.GetForegroundWindow();
  CursorInfo ci=new(){size=Marshal.SizeOf<CursorInfo>()};
  bool caret=GetCursorInfo(ref ci)&&ci.cursor==Cursors.IBeam.Handle&&Math.Abs(at.X-ci.pos.X)<30&&Math.Abs(at.Y-ci.pos.Y)<30;
  try{
   bool edit=await Task.Run(()=>TextField(at,caret)).WaitAsync(TimeSpan.FromMilliseconds(1100));
   if(!edit&&!board.Visible&&n==clickId){await Task.Delay(105);edit=await Task.Run(()=>TextField(at,false)).WaitAsync(TimeSpan.FromMilliseconds(850));}
   if(IsDisposed||n!=clickId||h!=Native.GetForegroundWindow()||paused||game)return;
   if(edit)board.Present(h,at,SizeOfBoard);else board.Hide();
  }catch(TimeoutException){if(caret&&n==clickId&&h==Native.GetForegroundWindow()&&!paused&&!game&&!IsDisposed)board.Present(h,at,SizeOfBoard);}
 }
 long lastDirect;
 void ShowBoard(){
  lastDirect=Environment.TickCount64;
  ++clickId;var h=Native.GetForegroundWindow();
  var area=Screen.FromHandle(h).WorkingArea;
  board.Present(h,new Point(area.Left+area.Width/2,area.Top+100),SizeOfBoard);
 }
 void Release(){
  if(left)Native.mouse_event(4,0,0,0,0);if(right)Native.mouse_event(16,0,0,0,0);left=right=false;
 }
 void Detect(IntPtr win){
  lastWindow=win; current="";
  try{using var p=Process.GetProcessById(Native.Pid(win)); current=p.ProcessName.ToLowerInvariant();}catch{}
  hub=current=="vibehub";game=false;
  if(hub){var cls=new StringBuilder(256);GetClassName(win,cls,cls.Capacity);if(cls.ToString()=="#32770")hub=false;}
  if(hub||current=="vibepad"||current=="explorer"||current=="searchhost"||current=="startmenuexperiencehost"||current=="")return;
  if(!settings.B("guard",true))return;
  game=emulators.Any(s=>current.StartsWith(s,StringComparison.OrdinalIgnoreCase))||Env.Active("Playing"+Native.Pid(win));
  if(!game&&settings.B("fullscreen",true)&&!Native.IsZoomed(win)&&GetWindowRect(win,out var r)){
   var b=Screen.FromHandle(win).Bounds;
   game=r.l==b.Left&&r.r==b.Right&&r.t==b.Top&&r.b==b.Bottom;
  }
 }
 double Axis(short v){
  double dead=(settings["dead"]?.GetValue<double>()??21)*.01;
  var value=Math.Clamp((Math.Abs((double)v)/32768-dead)/(1-dead),0,1);
  return Math.Sign(v)*Math.Pow(value,1.65);
 }
 bool rearm=true;
 void Step(){
  var now=Environment.TickCount64;var dt=Math.Clamp(now-lastTime,1,50)/1000d;lastTime=now;
  var fg=Native.GetForegroundWindow();
  if(fg!=lastWindow||now>checkAt){Detect(fg);checkAt=now+1200;}
  if(board.Visible&&fg==board.Handle){Native.SetForegroundWindow(board.Target);return;}
  if(board.Visible&&(fg!=board.Target||(Native.GetAsyncKeyState(27)&0x8000)!=0)){++clickId;board.Hide();}
  bool connected=pad.Read(out var p);
  tick.Interval=connected?10:65;
  board.SetFamily(pad.Family);
  if(pad.Changed){
   if(left||right)rearm=true;
   Release();++clickId;block=swallow=navHeld=0;chord=0;previous=0;
   menuKey=viewKey=false;report=0;dx=dy=scroll=0;
   if(!connected){board.Hide();rearm=true;}
  }

  if(ready&&Visible&&WindowState!=FormWindowState.Minimized&&(now>report||p.Keys!=previous)){
   report=now+280;Send(new{status=true,connected,paused,game,family=pad.Family,detected=pad.Detected,device=pad.DeviceName,typing=board.Visible,battery=pad.Battery,slot=pad.index+1,buttons=p.Keys,x=p.lx/32768d,y=p.ly/32768d,rx=p.rx/32768d,ry=p.ry/32768d});
  }
  var keys=p.Keys; int rising=keys&~previous; previous=keys;
  if(!connected){rearm=true;++clickId;menuKey=viewKey=false;navHeld=0;Release();pad.Edges(0);return;}
  if(rearm){rearm=keys!=0;Release();return;}
  if((keys&48)==48){
   if(chord==0)chord=now;
   if(now-chord>520&&now>toggleAt){Pause();toggleAt=now+1500;chord=long.MaxValue/2;}
   menuKey=viewKey=false;block=48;return;
  }else chord=0;
  if((keys&192)==192){
   if((block&192)==0){Release();board.Hide();Env.Companion("Hub");}block=192;return;
  }
  if((block&keys)!=0)return;block=0;
  if(board.Visible){menuKey=viewKey=false;Release();swallow&=p.Nav;board.Input(lastEdges(p.Nav&~swallow));if(!board.Visible)rearm=true;return;}
  navHeld=0;
  if(paused||game||hub){menuKey=viewKey=false;Release();pad.Edges(keys);return;}
  if((rising&16384)!=0){Release();ShowBoard();return;}
  double speed=(settings["speed"]?.GetValue<int>()??1150)*dt*(p.lt>60?.28:1);
  dx+=speed*Axis(p.lx);dy-=speed*Axis(p.ly);
  if(Math.Abs(dx)>=1||Math.Abs(dy)>=1){var c=Cursor.Position;Native.SetCursorPos(c.X+(int)dx,c.Y+(int)dy);dx-=(int)dx;dy-=(int)dy;}
  scroll+=Axis(p.ry)*dt*(settings["scroll"]?.GetValue<int>()??14);
  if(Math.Abs(scroll)>=1){Native.mouse_event(2048,0,0,120*(int)scroll,0);scroll-=(int)scroll;}
  if((rising&(4096|131072))!=0&&!left){Native.mouse_event(2,0,0,0,PadMarker);left=true;}
  if((keys&(4096|131072))==0&&left){var at=Cursor.Position;Native.mouse_event(4,0,0,0,PadMarker);left=false;
   if(settings.B("auto",true))AfterControllerClick(at);}
  if((rising&8192)!=0&&!right){Native.mouse_event(8,0,0,0,0);right=true;}
  if((keys&8192)==0&&right){Native.mouse_event(16,0,0,0,0);right=false;}
  if((rising&32768)!=0)Native.Tap(91);
  var action=pad.Edges(keys,15|256|512);
  if((action&1)!=0)Native.Tap(38);if((action&2)!=0)Native.Tap(40);if((action&4)!=0)Native.Tap(37);if((action&8)!=0)Native.Tap(39);
  if((action&256)!=0)Native.Tap(9,16);if((action&512)!=0)Native.Tap(9);
  if((rising&16)!=0)menuKey=true;if((rising&32)!=0)viewKey=true;
  if(menuKey&&(keys&16)==0){menuKey=false;Native.Tap(13);}if(viewKey&&(keys&32)==0){viewKey=false;Native.Tap(9,18);}
 }
 bool menuKey,viewKey;int navHeld,swallow;long repeat;
 int lastEdges(int k){
  var now=Environment.TickCount64;var v=k&~navHeld;
  if(navHeld!=k)repeat=now+420;else if(now>repeat){v|=k&(15|16384|4096);repeat=now+90;}
  navHeld=k;return v;
 }
 protected override Task<object?> Request(string op,JsonNode data){
  object? result=null;
  switch(op){
   case "init":result=new{version=Env.Version,settings,startup=Env.Startup(kind)};report=0;break;
   case "save":settings=data["v"]!.DeepClone();Env.Save("pad.json",settings);pad.Preference(settings.S("family"));board.SetFamily(pad.Family);report=0;Detect(Native.GetForegroundWindow());break;

   case "board":ShowBoard();break;
   case "pause":Pause();break;
   case "hide":Hide();break;
   case "exit":exit=true;Close();break;
  }
  return Task.FromResult(result);
 }
}
