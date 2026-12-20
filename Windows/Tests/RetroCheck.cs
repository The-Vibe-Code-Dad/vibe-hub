// Opt-in only. The caller supplies a trusted RetroArch executable, a compatible core
// and a disposable test ROM. No emulator, game or personal configuration is bundled.
static class RetroCheck {
 public static async Task Run(string exe,string core,string rom){
  exe=Path.GetFullPath(exe);core=Path.GetFullPath(core);rom=Path.GetFullPath(rom);
  if(!new[]{exe,core,rom}.All(File.Exists))throw new IOException("Supply a trusted emulator, core and test game.");
  var root=Directory.CreateDirectory(Path.Combine(Environment.CurrentDirectory,"work","handoff-"+Guid.NewGuid().ToString("N"))).FullName;
  var test=Path.Combine(root,"Test"+Path.GetExtension(rom));
  File.Copy(rom,test);
  string config=Path.Combine(root,"test.cfg"),log=Path.Combine(root,"session.log");
  string folder=root.Replace('\\','/');
  File.WriteAllLines(config,[
   "video_driver = \"d3d11\"","audio_enable = \"false\"","video_fullscreen = \"false\"",
   "history_list_enable = \"false\"","config_save_on_exit = \"false\"","video_scale = \"1.0\"",
   "savefile_directory = \""+folder+"\"","savestate_directory = \""+folder+"\"","system_directory = \""+folder+"\""
  ]);
  var g=new Title(Library.Id(test),"Test","Test",test,"rom",true);
  var cfg=new Setup();
  cfg.players[g.platform]=new(exe,$"-v --log-file=\"{log}\" -c \"{config}\" -L \"{core}\" --max-frames=36000 \"{{rom}}\"");
  var store=new ResumeStore(root);
  string Slot(string who)=>Path.Combine(store.Slot(who,g),"Test.state.auto");
  async Task<Process> Launch(string who,bool resume){
   var args=store.Arguments(who,g,cfg,resume,true,false,0,true);
   var p=Library.Launch(g,cfg,args)??throw new IOException("Test launch failed.");
   for(int i=0;i<60&&!p.HasExited&&p.MainWindowHandle==0;i++){await Task.Delay(100);p.Refresh();}
   if(p.HasExited||p.MainWindowHandle==0)throw new IOException("Test window unavailable. Check "+log);
   await Task.Delay(1100);
   Native.ShowWindow(p.MainWindowHandle,6);
   await Task.Delay(400);
   return p;
  }
  static string Digest(string path)=>Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path)));
  string first="";
  foreach(string who in new[]{"A","B"}){
   using var p=await Launch(who,false);
   try{
    if(!await RetroHandoff.SaveAndExit(p,Slot(who),()=>true)||!p.HasExited||!StateCheck.Valid(Slot(who)+".handoff"))throw new IOException("Handoff failed.");
    if(!StateCheck.Valid(Slot(who)))throw new IOException("Exit did not preserve the state.");
    if(who=="A"&&File.Exists(Slot("B")))throw new IOException("Incorrect player isolation.");
    if(who=="A")first=Digest(Slot("A"));
    else if(Digest(Slot("A"))!=first)throw new IOException("Player B altered A’s state.");
    Console.WriteLine("PASS minimized "+who+" · fresh state, validated recovery, clean exit");
   }finally{if(!p.HasExited)p.CloseMainWindow();}
  }
  var second=Digest(Slot("B"));
  File.Move(log,log+".first");
  using(var p=await Launch("A",true)){
   if(!p.CloseMainWindow())throw new IOException("Test window unavailable.");
   await p.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(8));
  }
  var lines=File.ReadAllLines(log).Where(l=>l.Contains("state",StringComparison.OrdinalIgnoreCase)).ToArray();
  if(second!=Digest(Slot("B")))throw new IOException("Player A altered B’s state.");
  if(!lines.Any(l=>l.Contains("Auto-loading save state",StringComparison.OrdinalIgnoreCase)&&
                  l.Replace('\\','/').Contains(Slot("A").Replace('\\','/'),StringComparison.OrdinalIgnoreCase)&&
                  l.Contains("succeeded",StringComparison.OrdinalIgnoreCase))||
     lines.Any(l=>l.Contains("failed",StringComparison.OrdinalIgnoreCase)))throw new IOException("State load not confirmed. Check "+log);
  Console.WriteLine("PASS player A reload after player B");
 }
}
