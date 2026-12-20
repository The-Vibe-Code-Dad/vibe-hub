static class Verify {
 public static void Main(string[] args){
  if(args.Length==4&&args[0]=="--test-retro"){RetroCheck.Run(args[1],args[2],args[3]).GetAwaiter().GetResult();return;}
  if(args.Length!=0){Environment.Exit(args.Length==2&&args[0]=="-test"&&args[1].EndsWith("Sample game.gb")&&File.Exists(args[1])?0:1);return;}
  SetupTests.Run();
  string dir=Path.Combine(Env.Data,"test-library","gb");
  Directory.CreateDirectory(dir);var rom=Path.Combine(dir,"Sample game.gb");File.WriteAllText(rom,"Launch check");
  var deep=Path.Combine(Directory.GetParent(dir)!.FullName,"Mixed","More","Extra","Nested","n64");
  Directory.CreateDirectory(deep);
  var n64=Path.Combine(deep,"Example.z64");File.WriteAllText(n64,"Example");
  var mixed=Directory.GetParent(deep)!.FullName;
  var unknown=Path.Combine(mixed,"Unidentified.iso");File.WriteAllText(unknown,"Example");
  var archive=Path.Combine(mixed,"sample.zip");using(var z=new System.IO.Compression.ZipArchive(File.Create(archive),System.IO.Compression.ZipArchiveMode.Create)){
   using var sw=new StreamWriter(z.CreateEntry("Example.gba").Open());sw.WriteLine("Example");
  }
  File.WriteAllText(Path.Combine(mixed,"notes.md"),"Documentation");
  string Sample(string file){
   string path=Path.Combine(mixed,file);Directory.CreateDirectory(Path.GetDirectoryName(path)!);File.WriteAllText(path,"Example");return path;
  }
  var ps4=Sample(@"First\eboot.bin");Sample(@"First\sce_sys\param.sfo");
  var ps5=Sample(@"Second\eboot.bin");Sample(@"Second\sce_sys\param.json");
  var series=Sample(@"Xbox Series X\Test.xvc");var small=Sample(@"Xbox Series S\Test.xvc");
  var generic=Sample("Unknown.xvc");var pkg=Sample("PPSA00001-demo.pkg");var pc=Sample("Game.msixvc");
  var modern=Sample(@"Test\MicrosoftGame.config");File.WriteAllText(modern,"<Game configVersion='1'><TargetDeviceFamily Name='Scarlett'/></Game>");
  var unknownPkg=Sample("unsure.pkg");
  var s=new Setup{esde=false,steam=false};s.launchers.Add(Environment.ProcessPath!);s.sources.Add(new(Directory.GetParent(dir)!.FullName));var lib=new Library();lib.Scan(s);lib.Recommend(s);
  foreach(var (sample,platform) in new[]{(ps4,"PlayStation 4"),(ps5,"PlayStation 5"),(pkg,"PlayStation 5"),(series,"Xbox Series X|S"),(small,"Xbox Series X|S"),(modern,"Xbox Series X|S"),(pc,"PC"),(Environment.ProcessPath!,"Launchers")}){
   if(lib.games[Library.Id(sample)].platform!=platform)throw new Exception("Wrong system "+sample);
  }
  if(!lib.review.ContainsKey(Library.Id(generic))||!lib.review.ContainsKey(Library.Id(unknownPkg)))throw new Exception("Ambiguity handling");
  s.labels[Library.Id(generic)]="Xbox Series X|S";var again=new Library();again.Scan(s);
  if(again.games[Library.Id(generic)].platform!="Xbox Series X|S")throw new Exception("User classification");
  Console.WriteLine("PASS PS4, PS5, Xbox Series X and S, PC, launcher, file review and reassignment");
  if(lib.games[Library.Id(archive)].platform!="Game Boy Advance"||lib.games[Library.Id(n64)].platform!="Nintendo 64"||!lib.review.ContainsKey(Library.Id(unknown))||lib.games.ContainsKey(Library.Id(Path.Combine(mixed,"notes.md"))))throw new Exception("Scan classification failed");
  if(lib.suggestions["GameCube"].Count==0||!lib.suggestions["Nintendo 64"].Any(c=>c.recommended && (c.key=="mupen64plus_next" || c.install && c.title.Contains("Mupen64Plus-Next"))))throw new Exception("Emulator matching failed");
  foreach(var group in lib.games.Values.Where(x=>!x.online).GroupBy(x=>x.platform)){
    var opt=lib.suggestions[group.Key].FirstOrDefault();
    Console.WriteLine(group.Key+" • "+opt?.title+" • "+opt?.installed+" • "+opt?.current);
  }
  Console.WriteLine("PASS ZIP entries, nested ROMs, ambiguous file review, ignoring notes and emulator suggestions");
  Console.WriteLine("Apps: "+lib.games.Values.Count(g=>g.kind=="app")+"  Offline: "+lib.games.Values.Count(g=>!g.online)+"  Mappings: "+s.players.Count);
  var g=lib.games[Library.Id(rom)];if(!g.online||g.platform!="Game Boy")throw new Exception("Scan failure");
  s.players[g.platform]=new(Environment.ProcessPath!,"-test \"{rom}\"");using var p=Library.Launch(g,s)!;p.WaitForExit();
  if(p.ExitCode!=0)throw new Exception("Emulator arguments failed");
  Console.WriteLine("PASS folder scan, platform detection, launching, path with spaces.");
  var temp=Directory.CreateDirectory(Path.Combine(Env.Data,"resume-"+Guid.NewGuid().ToString("N"))).FullName;
  var resume=new ResumeStore(temp);
  var card=resume.Preview("owner",g.id);
  resume.ReplacePreview("owner",g.id,[1,2]);resume.ReplacePreview("owner",g.id,[7,9,11]);
  if(!File.ReadAllBytes(card).SequenceEqual(new byte[]{7,9,11})||Directory.GetFiles(Path.GetDirectoryName(card)!).Length!=1)throw new Exception("Preview replacement");
  resume.ReplacePreview("other",g.id,[10,20]);
  for(int n=0;n<6;n++)resume.ReplacePreview("owner",n.ToString(),[(byte)n]);
  if(Directory.GetFiles(Path.GetDirectoryName(card)!,"*.jpg").Length!=5||File.ReadAllBytes(resume.Preview("other",g.id))[0]!=10)throw new Exception("Four per player");
  var linkedSave=Path.Combine(temp,"game.sav");
  var png=Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mP8z8DwHwAFgAI/ScL1WQAAAABJRU5ErkJggg==");
  File.WriteAllBytes(linkedSave,[4,3,2,1,..png,0,0]);
  if(ResumeStore.Embedded(linkedSave) is not { } found||!found.image.SequenceEqual(png))throw new Exception("Embedded PNG preview");
  var archived=Path.Combine(temp,"state.p2s");
  using(var z=new System.IO.Compression.ZipArchive(File.Create(archived),System.IO.Compression.ZipArchiveMode.Create)){
   using var entry=z.CreateEntry("Screenshot.png").Open();entry.Write(png);
  }
  if(ResumeStore.Embedded(archived)?.image.Length!=png.Length)throw new Exception("Zipped state preview");
  File.WriteAllBytes(linkedSave+".png",png);
  resume.Link("owner",g.id,linkedSave);
  if(resume.Find("owner",g,s)?.picture!=linkedSave+".png"||resume.HasLink("other",g.id))throw new Exception("Save image or player link");
  var slot=Path.Combine(temp,"game.state1");
  byte[] fixture="RASTATE\x01MEM \x01\0\0\0z\0\0\0\0\0\0\0END \0\0\0\0"u8.ToArray();
  File.WriteAllBytes(slot,fixture);
  s.players[g.platform]=new(Path.Combine(temp,"retroarch.exe"),"\"{rom}\"");
  resume.Link("owner",g.id,slot);
  var launch=resume.Arguments("owner",g,s,true,true,true,resume.Find("owner",g,s)!.written);
  if(!launch.Contains("--appendconfig")||!File.ReadAllBytes(slot).SequenceEqual(fixture)||Directory.GetFiles(temp,"*.state.auto",SearchOption.AllDirectories).Length!=1)throw new Exception("Load state copy");
  string priv=Directory.GetFiles(temp,"*.state.auto",SearchOption.AllDirectories).Single();
  fixture[16]=(byte)'q';File.WriteAllBytes(priv,fixture);
  resume.Arguments("owner",g,s,true,true);
  if(!File.ReadAllBytes(priv).SequenceEqual(fixture)||File.ReadAllBytes(slot)[16]=='q')throw new Exception("Stale link overwrote progress");
  File.WriteAllBytes(slot,[]);
  if(resume.Find("owner",g,s)?.file!=priv)throw new Exception("Empty state selected");
  if(!StateCheck.Valid(priv)||StateCheck.Valid(slot))throw new Exception("State verification");
  RetroHandoff.KeepPrevious(priv);
  File.WriteAllBytes(priv,[1,2,3]);
  RetroHandoff.KeepPrevious(priv);
  if(!File.ReadAllBytes(priv+".previous").SequenceEqual(fixture))throw new Exception("Damaged state replaced recovery");
  File.WriteAllBytes(priv,fixture);
  Console.WriteLine("PASS retry keeps the known-good previous checkpoint");
  var single=new Library();single.Scan(new Setup{manual=[archive]});
  if(single.games[Library.Id(archive)].platform!="Game Boy Advance")throw new Exception("File and folder ZIP mismatch");
  Console.WriteLine("PASS private state beats stale link, empty state rejected, ZIP parity");
  s.players[g.platform]=new(Path.Combine(temp,"Dolphin.exe"),"-b -e \"{rom}\"");
  File.WriteAllText(slot+".s01","example");resume.Link("owner",g.id,slot+".s01");
  if(!resume.Arguments("owner",g,s,true,true,true,resume.Find("owner",g,s)!.written).Contains("--save_state=")||resume.Arguments("owner",g,s,false,true).Contains("--save_state="))throw new Exception("Dolphin arguments");
  s.players[g.platform]=new(Environment.ProcessPath!,"");
  Console.WriteLine("PASS four previews, replacement, profile isolation, embedded and adjacent images, state loading");
  using var pad=new Controller();if(pad.Edges(4096)!=4096||pad.Edges(4096)!=0||pad.Edges(0)!=0||pad.Edges(8192)!=8192)throw new Exception("Edges");
  Console.WriteLine("PASS button press, hold and release. Connected: "+pad.Read(out var state)+" "+pad.Battery);
  Console.WriteLine($"Controller source {(pad.UsingSDL?"SDL":"XInput")} · {pad.DeviceName} · {pad.Detected}");
  foreach(var (kind,family) in new[]{(1,"xbox"),(2,"xbox"),(3,"ps"),(4,"ps"),(7,"ps"),(5,"switch"),(11,"switch"),(12,"switch"),(13,"switch"),(0,"generic")}){
   if(PadLayout.Identify(kind,0,"")!=family)throw new Exception("Controller type");
  }
  if(PadLayout.Identify(0,0x054c,"")!="ps"||PadLayout.Identify(0,0x057e,"")!="switch"||PadLayout.Identify(0,0,"DualSense")!="ps")throw new Exception("Vendor and model detection");
  foreach(var (bit,action) in new[]{(4096,"Select"),(8192,"Done"),(32768,"Space"),(16384,"Back"),(65536,"Caps"),(512,"Enter"),(16,"Enter"),(256,"Shift")})
   if(PadLayout.Keyboard(bit)!=action)throw new Exception("Keyboard mapping "+action);
  if(PadLayout.Use("generic","ps")!="ps"||PadLayout.Use("switch","auto")!="switch"||PadLayout.Labels("ps")[2]!="□"||PadLayout.Labels("switch")[0]!="B")throw new Exception("Button legends");
  Console.WriteLine("PASS Xbox, PlayStation, Switch and Joy-Con layouts, override and keyboard shortcuts");
  foreach(var x in s.players.Where(x=>!File.Exists(x.Value.exe)))Console.WriteLine("Missing: "+x.Key);
 }
}
