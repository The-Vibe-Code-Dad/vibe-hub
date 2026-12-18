static class Verify {
 public static void Main(string[] args){
  if(args.Length!=0){Environment.Exit(args.Length==2&&args[0]=="-test"&&args[1].EndsWith("Sample game.gb")&&File.Exists(args[1])?0:1);return;}
  string dir=Path.Combine(Environment.CurrentDirectory,"work","test-library","gb");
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
  if(lib.suggestions["GameCube"].Count==0||lib.suggestions["Nintendo 64"].All(c=>c.key!="mupen64plus_next"))throw new Exception("Emulator matching failed");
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
  var pad=new Controller();if(pad.Edges(4096)!=4096||pad.Edges(4096)!=0||pad.Edges(0)!=0||pad.Edges(8192)!=8192)throw new Exception("Edges");
  Console.WriteLine("PASS button press, hold and release. Connected: "+pad.Read(out var state)+" "+pad.Battery);
  foreach(var x in s.players.Where(x=>!File.Exists(x.Value.exe)))Console.WriteLine("Missing: "+x.Key);
 }
}
