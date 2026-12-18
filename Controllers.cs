// Standardized button positions are shared by the desktop, Hub and keyboard.
// SDL2 is loaded only from the installation directory. XInput is a fallback.
using static System.Runtime.InteropServices.CallingConvention;
static class PadLayout {
 public static string Identify(int type,int vendor,string name){
  if(type is 3 or 4 or 7)return "ps";
  if(type is 5 or 11 or 12 or 13)return "switch";
  if(type is 1 or 2)return "xbox";
  var n=name.ToLowerInvariant();
  if(vendor==0x054c||n.Contains("dualsense")||n.Contains("dualshock")||n.Contains("playstation")||n.Contains("ps4 controller")||n.Contains("ps5 controller"))return "ps";
  if(vendor==0x057e||n.Contains("nintendo")||n.Contains("switch pro")||n.Contains("joy-con"))return "switch";
  if(vendor==0x045e||n.Contains("xbox")||n.Contains("xinput"))return "xbox";
  return "generic";
 }
 public static string Use(string detected,string choice)=>choice is "ps" or "switch" or "xbox"?choice:detected;
 public static string[] Labels(string family)=>family switch{
  "ps"=>["×","○","□","△","L1","R1","L2","R2","Create","Options"],
  "switch"=>["B","A","Y","X","L","R","ZL","ZR","−","+"],
  _=>["A","B","X","Y","LB","RB","LT","RT","View","Menu"]};
 public static string? Keyboard(int bits){
  if((bits&8192)!=0)return "Done";
  if((bits&65536)!=0)return "Caps";
  if((bits&256)!=0)return "Shift";
  if((bits&(512|16))!=0)return "Enter";
  if((bits&16384)!=0)return "Back";
  if((bits&32768)!=0)return "Space";
  if((bits&4096)!=0)return "Select";
  return null;
 }
}
sealed class Controller:IDisposable {
 const string dll="SDL2.dll";
 const uint Controllers=0x2000;
 [DllImport(dll,CallingConvention=Cdecl)] static extern int SDL_SetHint(string key,string val);
 [DllImport(dll,CallingConvention=Cdecl)] static extern int SDL_InitSubSystem(uint flags);
 [DllImport(dll,CallingConvention=Cdecl)] static extern void SDL_QuitSubSystem(uint flags);
 [DllImport(dll,CallingConvention=Cdecl)] static extern void SDL_PumpEvents();
 [DllImport(dll,CallingConvention=Cdecl)] static extern void SDL_FlushEvents(uint first,uint last);
 [DllImport(dll,CallingConvention=Cdecl)] static extern int SDL_GameControllerEventState(int enabled);
 [DllImport(dll,CallingConvention=Cdecl)] static extern void SDL_GameControllerUpdate();
 [DllImport(dll,CallingConvention=Cdecl)] static extern int SDL_NumJoysticks();
 [DllImport(dll,CallingConvention=Cdecl)] static extern int SDL_IsGameController(int i);
 [DllImport(dll,CallingConvention=Cdecl)] static extern int SDL_JoystickGetDeviceInstanceID(int i);
 [DllImport(dll,CallingConvention=Cdecl)] static extern nint SDL_GameControllerOpen(int i);
 [DllImport(dll,CallingConvention=Cdecl)] static extern void SDL_GameControllerClose(nint p);
 [DllImport(dll,CallingConvention=Cdecl)] static extern int SDL_GameControllerGetAttached(nint p);
 [DllImport(dll,CallingConvention=Cdecl)] static extern nint SDL_GameControllerName(nint p);
 [DllImport(dll,CallingConvention=Cdecl)] static extern int SDL_GameControllerGetType(nint p);
 [DllImport(dll,CallingConvention=Cdecl)] static extern ushort SDL_GameControllerGetVendor(nint p);
 [DllImport(dll,CallingConvention=Cdecl)] static extern byte SDL_GameControllerGetButton(nint p,int b);
 [DllImport(dll,CallingConvention=Cdecl)] static extern short SDL_GameControllerGetAxis(nint p,int axis);
 [DllImport(dll,CallingConvention=Cdecl)] static extern nint SDL_GameControllerGetJoystick(nint p);
 [DllImport(dll,CallingConvention=Cdecl)] static extern int SDL_JoystickCurrentPowerLevel(nint p);
 [DllImport("xinput1_4.dll")] static extern uint XInputGetState(int index,out PadState state);
 [DllImport("xinput1_4.dll")] static extern uint XInputGetBatteryInformation(int index,byte kind,out ushort info);
 static readonly int[] Bits=[4096,8192,16384,32768,32,0,16,64,128,256,512,1,2,4,8];
 sealed class Device(int id,nint ptr,string name,string family){
  public readonly int Id=id;
  public readonly nint Ptr=ptr;
  public readonly string Name=name,Family=family;
  public int Prior;
  public bool Armed;
  public PadState State;
 }
 readonly List<Device> devices=[];
 Device? current;
 bool initialized,sdl;
 long discover,repeat,checkSettings;
 int held;
 string choice="auto";
 public int index=-1;
 public string DeviceName=>current?.Name??(index<0?"":"XInput controller");
 public string Detected=>current?.Family??(index<0?"generic":"xbox");
 public string Family=>PadLayout.Use(Detected,choice);
 public bool Changed {get;private set;}
 public bool UsingSDL=>current!=null;
 public string Battery {
  get{
   if(current!=null)return SDL_JoystickCurrentPowerLevel(SDL_GameControllerGetJoystick(current.Ptr)) switch{
    0=>"Empty",1=>"Low",2=>"Medium",3=>"Full",4=>"USB",_=>""};
   if(index<0||XInputGetBatteryInformation(index,0,out ushort b)!=0)return "";
   return (b&255)==1?"USB":(b&255)==0?"":new[]{"Empty","Low","Medium","Full"}[Math.Min(3,b>>8)];
  }
 }
 public void Preference(string value){choice=value;checkSettings=Environment.TickCount64+1600;}
 void Init(){
  initialized=true;
  string file=Path.Combine(Env.Root,dll);
  if(!File.Exists(file))return;
  try{
   NativeLibrary.SetDllImportResolver(typeof(Controller).Assembly,(name,asm,flags)=>name==dll?NativeLibrary.Load(file):0);
  }catch(InvalidOperationException){} // A second Controller in the test process.
  try{
   SDL_SetHint("SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS","1");
   SDL_SetHint("SDL_GAMECONTROLLER_USE_BUTTON_LABELS","0");
   SDL_SetHint("SDL_WINDOWS_ENABLE_MESSAGELOOP","0");
   sdl=SDL_InitSubSystem(Controllers)==0;
   if(sdl)SDL_GameControllerEventState(0);
  }catch(Exception e)when(e is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException){Env.Log(e);sdl=false;}
 }
 void Discover(long now){
  discover=now+850;
  int count=SDL_NumJoysticks();
  for(int i=0;i<count;i++){
   int id=SDL_JoystickGetDeviceInstanceID(i);
   if(id<0||devices.Any(p=>p.Id==id)||SDL_IsGameController(i)==0)continue;
   var ptr=SDL_GameControllerOpen(i);if(ptr==0)continue;
   string name=Marshal.PtrToStringUTF8(SDL_GameControllerName(ptr))??"Gamepad";
   devices.Add(new(id,ptr,name,PadLayout.Identify(SDL_GameControllerGetType(ptr),SDL_GameControllerGetVendor(ptr),name)));
  }
 }
 static PadState Poll(nint p){
  int buttons=0;
  for(int i=0;i<Bits.Length;i++)if(Bits[i]!=0&&SDL_GameControllerGetButton(p,i)!=0)buttons|=Bits[i];
  short axis(int i)=>SDL_GameControllerGetAxis(p,i);
  static short invert(short v)=>(short)Math.Min(32767,-(int)v);
  return new(){buttons=(ushort)buttons,lx=axis(0),ly=invert(axis(1)),rx=axis(2),ry=invert(axis(3)),
   lt=(byte)Math.Clamp(axis(4)/128,0,255),rt=(byte)Math.Clamp(axis(5)/128,0,255)};
 }
 public bool Read(out PadState state){
  state=default;
  var now=Environment.TickCount64;
  if(now>=checkSettings)Preference(Env.Load("pad.json").S("family"));
  if(!initialized)Init();
  var before=current;int previousIndex=index;
  if(sdl){
   SDL_PumpEvents();SDL_FlushEvents(0,0xffff);SDL_GameControllerUpdate();
   for(int i=devices.Count-1;i>=0;i--){
    var d=devices[i];if(SDL_GameControllerGetAttached(d.Ptr)!=0)continue;
    if(current==d)current=null;
    SDL_GameControllerClose(d.Ptr);devices.RemoveAt(i);discover=0;
   }
   if(now>=discover)Discover(now);
   if(current==null&&devices.Count>0){
    current=devices[0];current.Armed=false;
   }
   foreach(var d in devices){
    var sample=Poll(d.Ptr);
    if(!d.Armed&&sample.Nav==0&&Math.Abs((int)sample.rx)<15000&&Math.Abs((int)sample.ry)<15000)d.Armed=true;
    d.State=d.Armed?sample:default;
    if(d.State.Keys!=0&&d.Prior==0)current=d;
    d.Prior=d.State.Keys;
   }
  }
  if(current!=null){
   index=devices.IndexOf(current);
   state=current.State;
  }else{
   index=-1;
   for(int i=0;i<4;i++)if(XInputGetState(i,out state)==0){index=i;break;}
   if(index<0)state=default;
  }
  Changed=before!=current||(current==null&&previousIndex!=index);
  if(Changed)held=0;
  return index>=0;
 }
 public void Dispose(){
  foreach(var d in devices)SDL_GameControllerClose(d.Ptr);
  current=null;devices.Clear();
  if(sdl)SDL_QuitSubSystem(Controllers);
  sdl=false;
 }
 public int Edges(int keys,int repeatMask=15){
  int result=keys&~held;long now=Environment.TickCount64;
  if(keys!=held)repeat=now+410;
  else if((keys&repeatMask)!=0&&now>=repeat){result|=keys&repeatMask;repeat=now+100;}
  held=keys;return result;
 }
}
