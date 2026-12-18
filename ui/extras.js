// Shared controller surfaces. Program paths are local, API credentials live only in the request.
const extraTools=(()=>{
 const request=(cmd,args={})=>api('extras',{cmd,...args});
 const handler=g=>lib.cfg.overrides?.[g.id]||lib.cfg.players[g.platform];
 const signature=g=>{let k=0;for(let c of JSON.stringify([handler(g)?.exe,handler(g)?.args,g.path.split('.').pop()]))k=(k*31+c.charCodeAt(0))|0;return String(k)};
 const modern=g=>['PlayStation 4','PlayStation 5','Xbox Series X|S'].includes(g.platform);
 const playerName=id=>db.players.find(p=>p.id===id)?.name||'Another player';
 function checkCore(g){
  const p=handler(g);
  if(!p)return '';
  const note=(lib.suggestions[g.platform]||[]).find(o=>o.player?.exe===p.exe&&o.player?.args===p.args)?.note||'';
  const ext=g.path.split('.').pop().toUpperCase(),types=note.match(/Supported formats · ([^\n]+)/)?.[1].split('|');
  if(note.includes('Check required firmware')||note.includes('Check the regional BIOS'))return 'Check firmware';
  if(types&&!types.includes(ext)&&!['ZIP','7Z','M3U'].includes(ext))return 'Check format';
  return '';
 }
 const health=g=>!g.online?'Offline':g.kind!='rom'?'Ready':!handler(g)?modern(g)?'Catalog only':'Needs setup':!lib.checks?.[lib.cfg.overrides?.[g.id]?g.id:g.platform]?'Program or core missing':/retroarch/i.test(handler(g).exe)&&!/(?:^|\s)(-L|--libretro)\s/.test(handler(g).args)?'Choose a core':checkCore(g)|| (modern(g)&&P.meta[g.id]?.verified!==signature(g)?'Catalog only':'Ready');
 const entry=(cmd,v,ic,label,more='',on=false)=>option('extra-'+cmd,v,ic,label,more,on);
 const button=(cmd,v,ic,label,cl='')=>btn('extra-'+cmd,v,ic,label,cl);
 const backToGame=()=>details(context);
 const name=path=>path?.split(/[\\/]/).pop()||'Unassigned';
 const addonMenu=()=>show('addons','Add-ons & recovery',`<div class="stack extras">
  ${entry('tool','','archive','Ludusavi',lib.cfg.ludusavi||'Choose the installed Ludusavi program')}
  <div class="row wrap">${btn('link','ludusavi','download','Get Ludusavi')+(lib.cfg.ludusavi?button('openTool','','square-arrow-out-up-right','Open Ludusavi'):'')}</div>
  <p>Open Ludusavi once to update its game list. In a game’s Save & backup menu, preview the files before enabling local backups on clean exit. Add custom entries in Ludusavi for missing games.</p>
  ${entry('thumbnail','','images','RetroArch thumbnails',lib.cfg.thumbnails||'Detect local artwork or choose the thumbnails folder')}
  ${lib.cfg.thumbnails?button('resetThumbnail','','rotate-ccw','Use detected folders'):''}
  ${entry('raHelp','','trophy','RetroAchievements','Open a game’s Achievements tab to sync this player')}
  ${sect('Save files')+entry('files','','archive','Back up saves','All Hub states across players plus your choice of save files')+entry('recover','','folder-open','Recover to a new folder','Keep original saves untouched')+entry('undo','','rotate-ccw','Undo last profile restore','Recover the previous players after restarting')}
  </div>`,()=>settings('System'));
 function what(){show('notes','What’s new · '+version,`<div class="stack extras updates">
 <div class="inset lead"><b>PLAYER HANDOFF</b><h2>Save & switch</h2><p>${window.wayland!==undefined?'Hub now handles RetroArch’s second quit request on Linux.':'Windows can now save a minimized RetroArch game through its own menu.'} A new checkpoint has to pass validation before Hub requests an exit.</p></div>
 <div class="update-grid">${[['archive','Continue playing','Open a game from the library and choose whether to load your existing private checkpoint or start fresh.'],['trophy','Achievements','Browse your synced goals by status. Check unlocked points and Hardcore progress for each game.'],['circle-check-big','Backup results','See the latest Ludusavi result per game. Empty saves and missing matches now get separate warnings.'],['gamepad-2','Changing players','Hub checks the next game before a handoff. A running backup can finish before another player opens the same title.']].map(([i,t,s])=>'<div class="inset"><b class="row">'+icon(i,20)+t+'</b><p>'+s+'</p></div>').join('')}</div>
 ${button('addons','','settings-2','Open add-ons','primary')}</div>`,()=>settings('System'))}
 function readiness(g){
  let p=handler(g),custom=lib.cfg.overrides?.[g.id],ext=name(g.path).split('.').pop().toUpperCase();
  let choice=(lib.suggestions[g.platform]||[]).filter(o=>o.installed&&o.player);
  const core=p?.args?.match(/(?:^|\s)(?:-L|--libretro)\s+(?:"([^"]+)"|(\S+))/);
  show('health','Launch check',`<div class="stack extras">
   <div class="inset"><b>${q(health(g))} · ${q(g.platform)} · ${q(ext)}</b><p>${q(custom?'Game override':'Platform default')} · ${q(name(p?.exe))}${core?' · '+q(name(core[1]||core[2])):''}</p>
   <small>${q(choice.find(o=>o.player?.exe===p?.exe&&o.player?.args===p?.args)?.note||'Check firmware and file format in the emulator. Availability does not guarantee compatibility.')}</small></div>
   <div class="row wrap">${g.online&&p?button('test',g.id,'play','Test launch','primary'):''}${modern(g)&&p&&P.log.some(s=>s.id===g.id&&s.last)?button('verify',g.id,'check',P.meta[g.id]?.verified===signature(g)?'Clear verification':'Confirm it worked'):''}${btn('playerConfig',g.platform,'cpu','Platform settings')}${custom?button('override','','rotate-ccw','Use default'):''}</div>
   ${sect('Only for this game')+choice.map(o=>entry('override',o.key,'cpu',o.title,o.note,p?.exe===o.player.exe&&p?.args===o.player.args)).join('')}
   <label>Custom program arguments<input id="vargs" value="${q(p?.args||'"{rom}"')}" maxlength="1024"></label>
   ${button('override','browse','folder','Choose program')}</div>`,backToGame)
 }
 const jobs=new Map();
 function recordBackup(d){
  let id=d.backupGame,owner=db?.players?.find(p=>p.id===d.backupOwner);
  if(!id)return;
  if(d.backupPending){
   let done;const wait=new Promise(resolve=>{done=resolve});
   jobs.set(id,{wait,done});return
  }
  if(typeof d.backupOK!=='boolean')return;
  const job=jobs.get(id);jobs.delete(id);job?.done(d.backupOK);
  if(owner){
   (owner.meta[id]??={}).backupResult={ok:d.backupOK,time:Date.now(),message:String(d.notice||'').slice(0,200)};
   save();
   if(P.id===owner.id&&modal==='backups'&&context===id)backup(byID[id])
  }
 }
 function backup(g){
  let m=P.meta[g.id]||{},result=m.backupResult;
  show('backups','Save & backup',`<div class="stack extras"><div class="inset"><b>${q(nm(g))}</b><p>${P.privateSaves&&P.autoState!==false&&!P.hardcore&&/retroarch/i.test(handler(g)?.exe||'')?'Private RetroArch in-game saves enabled for this player.':'Hub checkpoints are private. In-game saves may be shared. Enable private RetroArch saves in System to keep separate progress.'}</p></div>
   ${g.kind==='rom'&&/retroarch/i.test(handler(g)?.exe||'')?button('recovery',g.id,'rotate-ccw','Recover last checkpoint'):''}
   ${jobs.has(g.id)?'<p>Backing up saves…</p>':result?'<div class="inset"><b>'+q(result.ok?'Last backup check':'Backup needs attention')+' · '+q(saveTime(result.time))+'</b><p>'+q(result.message)+'</p></div>':''}
   ${!lib.cfg.ludusavi?entry('addons','','archive','Connect Ludusavi','Choose a trusted installation first'):`<label>Ludusavi game name<input id="backupName" value="${q(m.backupTitle||g.name)}" maxlength="300"></label><div class="row wrap">${button('preview',g.id,'search','Preview files','primary')+button('openTool','','archive','Open Ludusavi')}</div>
   ${m.automatic?entry('autoOff',g.id,'check','Automatic backup on','Select to disable for this game',true):'<p>Preview files before enabling automatic backup.</p>'}`}
  </div>`,backToGame)
 }
 function achievements(g){
  const m=P.meta[g.id]||{},r=m.ra;
  return `<div class="inset extras"><b>RetroAchievements · ${q(P.name)}</b>${r?`<p>${q(r.title)} · ${q(r.normal)} / ${q(r.total)} earned · ${q(r.hard)} Hardcore · ${q(date(r.time))}</p><progress max="${Number(r.total)||1}" value="${Number(r.normal)||0}"></progress>`:'<p>Check your achievement progress for this game.</p>'}
  <div class="row wrap">${button('ra',g.id,'trophy','Sync progress','primary')+button('hardcore',g.id,'shield','Hardcore safety '+(P.hardcore?'on':'off'))}</div><small>Hardcore safety disables Hub state shortcuts and automatic handoff for this player. Set Hardcore in your emulator separately.</small></div>`
 }
 let pending=null,inFlight=false;
 async function launch(g,resume=false,skip=false,approved=0,choice=false){
  if(!g||inFlight)return;
  if(active[g.id]?.detached)return toast('Use the launcher to return. Waiting for a verified game window.');
  const who=P.id;
  if(!isLive(g)&&(!g.online||g.kind==='rom'&&(!handler(g)||health(g)==='Program or core missing'))){
   if(modal==='saving')close();
   return details(g.id);
  }
  if(jobs.has(g.id)){
   const current=jobs.get(g.id);
   show('saving','Finishing backup','<div class="stack extras"><p>Waiting for Ludusavi before reopening the same game.</p><progress></progress>'+btn('cancelNext','','x','Cancel next launch')+'</div>');
   const cancel=dialog.querySelector('[data-a="cancelNext"]');
   const ok=await current.wait;
   if(P.id!==who||modal!=='saving'||!cancel?.isConnected)return;
   if(!ok)return show('problem','Backup needs attention','<p>Ludusavi did not confirm a backup. Check the save files before continuing.</p>'+btn('back','','check','Got it'));
   close();
  }
  let cp=checkpoints[g.id];
  if(!isLive(g)&&g.kind==='rom'&&!choice&&!skip&&!P.hardcore&&P.autoState!==false&&/retroarch/i.test(handler(g)?.exe||'')){
   const initial=modal;
   inFlight=true;
   try{
    const result=await api('resumeMeta',{ids:[g.id],owner:who,capture:P.previews!==false});
    if(P.id!==who||modal!==initial)return;
    cp=result?.[g.id];if(cp)checkpoints[g.id]=cp;
   }finally{inFlight=false}
   if(cp?.incompatible)return show('problem','Core changed','<p>Use the original core or version to protect your checkpoint. You can also turn off managed checkpoints in Settings.</p>'+button('health',g.id,'cpu','Check emulator'));
   if(!resume&&cp?.mode==='retro'&&!cp.shared){
    return show('continueChoice','Continue playing?',`<div class="stack extras"><div class="inset"><b>${q(nm(g))}</b><p>${q(P.name)} · Saved ${q(saveTime(cp.save))}</p><small>Starting fresh keeps the existing checkpoint as the previous copy. The game may still load its own saves.</small></div>${button('loadMine',g.id,'play','Load my checkpoint','primary')+button('startFresh',g.id,'rotate-ccw','Start without checkpoint')+btn('back','','x','Cancel')}</div>`);
   }
  }
  const other=active[g.id]||Object.values(active).filter(s=>byID[s.id]?.kind!=='app'&&!s.detached).sort((a,b)=>b.last-a.last)[0];
  if(!skip&&g.kind!='app'&&other&&(other.id!==g.id||other.owner!==P.id)){
   const old=byID[other.id],same=g.id===other.id;
   pending={target:g.id,resume,who:P.id,session:other.key,game:other.id};
   return show('handoff','A game is open',`<div class="stack extras"><div class="inset"><b>${q(playerName(other.owner))} · ${q(old?nm(old):other.name)}</b><p>${other.managed?'Save a private RetroArch checkpoint, then close normally to free resources. The previous player does not need to be present. If the save fails, Hub will leave the game running.':'This game needs a manual save. Hub will leave it running.'}</p><small>In-game saves may be shared. Save & switch protects the player’s emulator state.</small></div>
    ${other.managed?button('handoff','','archive','Save & switch','primary'):''}${other.owner===P.id?button('return',other.id,'play','Return to save and quit'):''}
    ${!same?button('parallel','','play','Keep running & launch'):''}${btn('back','','x','Cancel')}</div>`)
  }
  const m=P.meta[g.id]||{};
  if(!active[g.id]&&resume&&cp?.incompatible&&!P.hardcore&&P.autoState!==false)return toast('Checkpoint uses a different core. Check the emulator.');
  if(!active[g.id]&&resume&&cp?.shared&&!approved&&!P.hardcore&&(cp.mode==='dolphin'||P.autoState!==false)){
   return show('shared','Import a shared checkpoint?',`<div class="stack extras"><div class="inset"><b>${q(P.name)} · ${q(nm(g))}</b><p>${q(cp.file)} · ${q(saveTime(cp.save))}</p><small>${q(name(handler(g)?.exe))} · ${q(handler(g)?.args)}<br>Confirm this belongs to you and uses the same core. The source file will remain unchanged.</small></div>
    ${button('approved',g.id,'check','Use this state','primary')+button('fresh',g.id,'play','Open without state')+btn('back','','x','Cancel')}</div>`)
  }
  inFlight=true;
  try{
   music(false);close();toast((isLive(g)?'Resuming ':'Opening ')+nm(g));
   await api('play',{game:g.id,owner:who,resume:resume&&!P.hardcore,capture:P.previews!==false,autoState:P.autoState!==false&&!P.hardcore,hardcore:!!P.hardcore,privateSaves:!!P.privateSaves,approved,automatic:!!m.automatic,backupTitle:m.backupTitle||g.name});
  }finally{inFlight=false}
 }
 return {handler,health,launch,achievements,entry,button,recordBackup,
  async run(cmd,v){
   let g=byID[context],who=P.id;
   if(cmd==='addons')return addonMenu();
   if(cmd==='notes')return what();
   if(cmd==='health'){context=v;return readiness(byID[v])}
   if(cmd==='backups'){context=v;return backup(byID[v])}
   if(cmd==='verify'){let m=P.meta[v]??={};m.verified=m.verified===signature(g)?'':signature(g);save();return readiness(g)}
   if(cmd==='test')return launch(byID[v]);
   if(cmd==='loadMine'||cmd==='startFresh')return launch(byID[v],cmd==='loadMine',false,0,true);
   if(cmd==='fresh'||cmd==='approved'||cmd==='return')return launch(byID[v],cmd=='approved',true,cmd==='approved'?checkpoints[v]?.save:0);
   if(cmd==='parallel'||cmd==='handoff'){
    let hand=pending;if(!hand||P.id!==hand.who||inFlight)return;
    if(cmd==='handoff'){
     inFlight=true;
     try{
      show('saving','Protecting progress',`<div class="stack extras"><p>Waiting for a fresh checkpoint. The game stays open if a valid save cannot be verified.</p><progress></progress></div>`);
      if(!await api('handoff',{game:hand.game,owner:who,session:hand.session}))throw Error('The handoff was interrupted. Check the open game.');
      if(active[hand.game]?.key===hand.session)delete active[hand.game];
      if(P.id!==who||modal!=='saving')return;
      await refreshResume();
     }catch(err){close();show('problem','Switch paused',`<div class="stack"><p>${q(err.message)}</p>${btn('back','','check','Got it')}</div>`);return}
     finally{inFlight=false}
    }
    if(P.id===who)return launch(byID[hand.target],hand.resume,true)
   }
   if(cmd==='override'){
    let data=await request(cmd,{game:context,key:v,args:$('#vargs')?.value||''});if(!data)return;
    setLib(data);render();return readiness(byID[context])
   }
   if(cmd==='hardcore'){P.hardcore=!P.hardcore;save();render();return details(v,'Achievements')}
   if(cmd==='raHelp')return show('help','RetroAchievements','<p>Choose a game and press Y. Open Achievements → Sync progress. Enter the numeric game ID from the game page, your username and Web API key.</p>'+btn('link','retro','medal','Visit RetroAchievements'),addonMenu);
   if(cmd==='ra')return show('sync','RetroAchievements',`<div class="stack extras"><label>Username<input id="rauser" maxlength="64" value="${q(P.meta[v]?.ra?.user||P.raUser)}"></label><label>Game ID<input id="raid" inputmode="numeric" maxlength="10" value="${q(P.meta[v]?.ra?.id)}"></label><label>Web API key<input type="password" autocomplete="off" id="token"></label><small>Sent only to RetroAchievements. The key is discarded after this request. Your profile stores progress and username.</small>${button('sync',v,'refresh-cw','Sync progress','primary')}</div>`,()=>details(v,'Achievements'));
   if(cmd==='sync'){
    const user=$('#rauser').value.trim(),raId=$('#raid').value.trim(),token=$('#token').value.trim();$('#token').value='';
    const progress=await request('ra',{user,raId,token});if(!progress||who!==P.id)return;
    P.raUser=user;(P.meta[v]??={}).ra={...progress,id:raId,user,time:Date.now()};save();return details(v,'Achievements')
   }
   if(cmd==='autoOff'){(P.meta[v]??={}).automatic=false;save();return backup(g)}
   if(cmd==='preview'){
    const title=$('#backupName').value.trim()||g.name;
    toast('Checking local save files…');const result=await request(cmd,{game:v,backupTitle:title});
    if(!result||P.id!==who||context!==v)return;
    show('previewBackup','Ludusavi · '+title,`<div class="stack extras"><pre>${q(result)}</pre><p>Review coverage first. Backups use your local Ludusavi path. Cloud sync is off for this action.</p><div class="row wrap">${button('saveNow',v,'archive','Back up now','primary')+button('autoOn',v,'check','Back up after clean exit')}</div></div>`,()=>backup(g));
    dialog.dataset.title=title;return
   }
   if(cmd==='autoOn'){Object.assign(P.meta[v]??={},{automatic:true,backupTitle:dialog.dataset.title});save();return backup(g)}
   if(cmd==='saveNow'){
    if(jobs.has(v))return toast('A backup is already running.');
    const title=dialog.dataset.title;recordBackup({backupGame:v,backupPending:true,backupOwner:who});
    try{
     const result=await request(cmd,{game:v,backupTitle:title});
     if(!result)throw Error('Ludusavi did not confirm a backup.');
     recordBackup({backupGame:v,backupOK:true,backupOwner:who,notice:result});toast(result)
    }catch(error){recordBackup({backupGame:v,backupOK:false,backupOwner:who,notice:error.message});toast(error.message)}
    if(modal==='previewBackup'&&context===v&&P.id===who)backup(g);
    return
   }
   if(cmd==='recovery'){
    return show('recover','Recover a checkpoint?',`<div class="stack extras"><p>Restore the last verified handoff or a previous checkpoint for this game. Hub will keep a copy of your current checkpoint.</p>${button('restoreState',v,'rotate-ccw','Restore handoff')+button('restorePrev',v,'archive','Restore previous')+btn('back','','x','Cancel')}</div>`,()=>backup(g))
   }
   if(cmd==='restoreState'||cmd==='restorePrev'){
    if(await api('recoverState',{owner:who,game:v,previous:cmd==='restorePrev'})){await refreshResume();details(v);toast('Checkpoint restored')}return
   }
   const result=await request(cmd);
   if(result==null||cmd==='openTool')return;
   if(cmd==='undo'){useDb(result);go('Home');toast('Previous players recovered');return}
   if(cmd==='files'||cmd==='recover')return show('report','Save files',`<div class="stack extras"><p>${q(result)}</p>${button('addons','','check','Done')}</div>`,addonMenu);
   setLib(result);render();addonMenu()
  }
 }
})();
