partial class Hub {
 bool Current(JsonNode d)=>!string.IsNullOrWhiteSpace(d.S("owner"))&&Env.Load("profiles.json").S("current")==d.S("owner");

 async Task<bool> Handoff(JsonNode d){
  var s=sessions.SingleOrDefault(x=>x.key==d.S("session")&&x.game.id==d.S("game"));
  if(!Current(d)||s==null||s.slot==null||s.proc==null||s.busy||s.proc.HasExited)
   throw new IOException("This game needs a manual save. Leave it open.");
  s.busy=true;
  try{
   FinishPreview(s);
   return await RetroHandoff.SaveAndExit(s.proc,s.slot,()=>Current(d)&&sessions.Contains(s));
  }finally{
   s.busy=false;MonitorGames();base.Open();
  }
 }
}
