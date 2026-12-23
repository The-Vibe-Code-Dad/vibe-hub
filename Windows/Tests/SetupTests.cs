using System.Text.Json;
static class SetupTests {
 public static void Run(){
  ScanReviewTests.Run();
  FirmwareChecks.Run();
  static void Assert(bool ok,string message){if(!ok)throw new Exception(message);}
  var blank=Library.Initial();
  var empty=new Library();empty.Scan(blank);empty.Recommend(blank);
  Assert(blank.setupVersion==0&&!blank.esde&&!blank.steam&&!blank.shortcuts&&blank.sources.Count==0&&
   blank.players.Count==0&&empty.games.Count==0&&empty.detected.Count==0,"New libraries must start empty.");
  var root=Directory.CreateDirectory(Path.Combine(Env.Data,"setup-"+Guid.NewGuid().ToString("N"))).FullName;
  File.WriteAllText(Path.Combine(root, ".vibehubignore"), "");
  string Make(string rel,string text="Test only"){
   var path=Path.Combine(root,rel);
   Directory.CreateDirectory(Path.GetDirectoryName(path)!);
   if (path.EndsWith(".exe")) File.Copy(Environment.ProcessPath!,path);
   else if (path.EndsWith(".dll")) File.Copy(typeof(JsonSerializer).Assembly.Location,path);
   else File.WriteAllText(path,text);
   return path;
  }
  var old=Path.Combine(root,"Old location");
  var now=Path.Combine(root,"Moved library");
  var example=Make(@"Moved library\gb\Example.gb");
  var id=Library.Id(Path.Combine(old,@"gb\Example.gb"));
  var map=Make("test.vibefolders",JsonSerializer.Serialize(new {version=1,folders=new[]{new Source(old)},players=new{unknown="ignored"},launchers=new[]{"ignored"}}));
  var incoming=Make("linux.vibefolders",JsonSerializer.Serialize(new {version=1,folders=new[]{new Source("/media/games")}}));
  var imported=Locations.ReadMap(incoming).folders.Single();
  var linuxCfg=Library.Initial();Locations.Link(linuxCfg,imported with {path=now,origin=imported.path});
  var portable=new Library();portable.Scan(linuxCfg);
  var key=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData("/media/games/gb/Example.gb"u8))[..20];
  Assert(portable.games[key].path==example,"Preserve case-sensitive Linux identity on Windows");
  var setup=Library.Initial();var item=Locations.ReadMap(map).folders.Single();
  Locations.Link(setup,item with{path=now,origin=item.path});
  var scan=new Library();scan.Scan(setup);
  Assert(scan.games.Count==1&&scan.games[id].path==example&&scan.games[id].online&&setup.launchers.Count==0&&setup.players.Count==0,"Folder map should relink without copying program settings.");
  bool duplicate=false;
  try{Locations.Link(setup,new(now.ToUpperInvariant()+Path.DirectorySeparatorChar));}catch(IOException){duplicate=true;}
  Assert(duplicate&&setup.sources.Count==1,"Equivalent locations must be rejected.");
  Locations.Link(setup,setup.sources[0] with{deep=false},0);
  var flat=new Library();flat.Scan(setup);
  Assert(flat.games.Count==0,"Respect subfolder choice.");
  var next=Path.Combine(root,"Moved twice");
  var moved=Make(@"Moved twice\gb\Example.gb");
  Locations.Link(setup,setup.sources[0] with{path=next,deep=true},0);
  Locations.Link(setup,new(Path.Combine(root,"Disconnected")));
  var twice=new Library();twice.Scan(setup);
  Assert(twice.games[id].path==moved&&twice.warnings.Count==1&&File.Exists(example),"Preserve identity on repeat moves, leave originals in place and report unavailable folders.");
  var invalid=Make("invalid.vibefolders","{\"version\":1,\"folders\":[{\"path\":\"..\"}]}");
  try{Locations.ReadMap(invalid);throw new Exception("Relative folder map was accepted.");}catch(IOException){}
  Console.WriteLine("PASS empty first run, maps, repeated moves, duplicate folders, recursion, offline paths and invalid map");
  string ra=Make(@"Tools here\Portable build\retroarch.exe");
  Make(@"Tools here\Portable build\retroarch.cfg","libretro_directory = \":\\Custom Cores\"\nlibretro_info_path = \":\\Custom Info\"");
  var core=Make(@"Tools here\Portable build\Custom Cores\gambatte_libretro.dll");
  Make(@"Tools here\Portable build\Custom Cores\blastem_libretro.dll");
  File.WriteAllText(Path.Combine(root,@"Tools here\Portable build\Custom Cores\genesis_plus_gx_libretro.dll"),"stub");
  File.WriteAllText(Path.Combine(root,@"Tools here\mgba.exe"),"Test only");
  Make(@"Tools here\Portable build\Custom Info\gambatte_libretro.info","corename = \"Gambatte Test\"\nsupported_extensions = \"gb|gbc\"");
  var dolphin=Make(@"Tools here\Different folder\Dolphin.exe");
  Make(@"Not selected\mgba.exe");
  var before=new Library();before.Recommend(setup);
  Assert(before.suggestions["Game Boy"].All(c=>!c.installed),"Do not search unselected locations.");
  setup.programFolders.Add(Path.Combine(root,"Tools here"));
  var apps=new Library();apps.Recommend(setup);
  var candidate=apps.suggestions["Game Boy"].First();
  var genesis=apps.suggestions["Genesis"];
  Assert(genesis[0].installed && genesis[0].player!.args.Contains("blastem") && genesis.Any(o=>o.install) &&
      genesis.Count(o=>o.installed)==1,"Prefer an installed core to an offer and skip invalid core files.");
  Assert(apps.suggestions["Sega Model 3"].Any(o=>o.title=="Supermodel"&&!o.installed&&!o.install),"Manual option for a newly mapped system.");
  Assert(Library.RomFolders.Where(r=>r.Value.formats.Length>0).All(r=>apps.suggestions[r.Key].Count>0),"Every ROM system needs a suggestion or a manual setup option.");
  Assert(apps.suggestions["Switch 2"].Single() is { key:"example", installed:false, install:false, player:null }, "Experimental options never imply an installation.");
  Assert(candidate.installed&&candidate.player?.exe==ra&&candidate.player.args.Contains(core)&&candidate.title.Contains("Gambatte Test"),"Custom RetroArch directories and core metadata");
  Assert(apps.suggestions["Game Boy"].Count(o=>o.installed)==1&&apps.suggestions["Wii"].First().player?.exe==dolphin&&setup.players.Count==0,"Suggest detected apps without auto-binding.");
  var missing=new Player(ra,"-L \"missing_libretro.dll\" \"{rom}\"");
  Assert(!Library.Available(missing),"Missing cores must stay unavailable.");
  setup.players["Game Boy"]=candidate.player!;
  var restore=JsonSerializer.Deserialize<Setup>(JsonSerializer.Serialize(setup))!;
  var interrupted=new Library{cancellation=new CancellationToken(true)};
  try{interrupted.Scan(restore);throw new Exception("Cancellation ignored.");}catch(OperationCanceledException){}
  Assert(interrupted.games.Count==0,"Cancelled scan should not index games.");
  var after=new Library();after.Recommend(restore);
  Assert(after.suggestions["Game Boy"].First().current&&restore.sources[0].origin==old,"Preserve exact mappings on restart.");
  Console.WriteLine("PASS program discovery, custom core directories, missing cores, opt-in assignment and persisted choices");
  var batch=Library.Initial();
  var one=Path.Combine(root,"ROM Drive 1");var two=Path.Combine(root,"ROM Drive 2");
  Make(@"ROM Drive 1\Game.gb");Make(@"ROM Drive 2\Game.gba");
  Make(@"ROM Drive 1\Mesen.exe");Make(@"ROM Drive 2\Apps\mgba.exe");Make(@"ROM Drive 2\Apps\Discord.exe");
  Make(@"ROM Drive 2\Apps\fakeDolphin.exe");
  Locations.AddFolders(batch,[one,two,one.ToUpperInvariant()],"",false);
  Locations.AddFolders(batch,[one],"NES",true);
  Assert(batch.sources.Count==2&&!batch.sources[0].deep&&batch.sources[0].platform=="","Repeated choices must not replace existing links.");
  var shallow=new Library();shallow.FindPrograms(batch);
  Assert(shallow.detected.Single().title=="Mesen","Automatic detection respects top-level only.");
  Locations.Link(batch,batch.sources[1] with{deep=true},1);
  var auto=new Library();auto.FindPrograms(batch,shallow);
  Assert(auto.detected.Count==2&&auto.detected.All(x=>x.emulator),"Nested detection without unrelated programs.");
  var extraA=Path.GetDirectoryName(ra)!;var extraB=Path.GetDirectoryName(dolphin)!;
  Locations.AddFolders(batch,[extraA,extraB,extraA,two],programs:true);
  var combined=new Library();combined.Scan(batch);combined.Recommend(batch);
  Assert(combined.games.Count==2&&combined.detected.Count==5&&combined.detected.Count(p=>p.emulator)==4,"Deduplicate programs across scans.");
  Assert(batch.players.Count==0&&batch.launchers.Count==0&&combined.suggestions["Game Boy"].Any(c=>c.installed&&c.player?.exe==ra),"Detect without binding a program.");
  var beforeBatch=batch.sources.Count;
  try{Locations.AddFolders(batch,[extraA,Path.Combine(root,"Missing")]);throw new Exception("Invalid batch accepted.");}catch(IOException){}
  Assert(batch.sources.Count==beforeBatch,"Partial selection was saved.");
  batch.sources.RemoveAt(0);
  var afterUnlink=new Library();afterUnlink.FindPrograms(batch,combined);
  Assert(!afterUnlink.detected.Any(p=>p.title=="Mesen"),"Unlinked program retained.");
  Console.WriteLine("PASS Windows multi-folder selection, automatic emulator discovery, overlap, removal and atomic batch validation");
 }
}
