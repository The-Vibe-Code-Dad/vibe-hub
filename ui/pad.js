$('#logo').innerHTML=brand('Pad');$('#hub').innerHTML=icon('layout-grid',18)+'VibeHub';$('#kbd').innerHTML=icon('keyboard');
$('#kbd').onclick=()=>{$('input').focus();api('board')};

$('#pause').onclick=()=>api('pause');
$('#dash').onclick=()=>tab(false);$('#prefs').onclick=()=>tab(true);
function tab(v){$('main').hidden=v;$('section').hidden=!v;$('#prefs').classList.toggle('active',v);$('#dash').classList.toggle('active',!v)}
let keyGuide=false,wasTyping=false,knownFamily='';
function guide(showKeys=keyGuide){
 keyGuide=showKeys;
 $('#desktopGuide').setAttribute('aria-pressed',String(!keyGuide));
 $('#keysGuide').setAttribute('aria-pressed',String(keyGuide));
 const fmt=padGuide.label;
 const shortcuts=[['D-pad','Move between keys',15],['A','Type selected key',4096],['X','Backspace · hold to repeat',16384],['Y','Space',32768],['LB','Shift once',256],['LT','Toggle Caps',65536],['RB / Menu','Enter',528],['B','Hide keyboard',8192]];
 const desktop=[['Left stick','Move pointer · '+fmt('LT')+' slows down',64],['Right stick','Scroll',128],['A / RT','Click or drag',135168],['B','Right-click',8192],['X / Y','Keyboard / Start menu',49152],['D-pad','Arrow keys',15],['LB / RB','Previous / next field',768],['View / Menu','Switch app / Enter',48],['View + Menu','Hold to pause or resume',48],['L3 + R3','Open VibeHub',192]];
 $('#mapping').innerHTML=(keyGuide?shortcuts:desktop).map(([k,txt,bits])=>`<div class="row between"><kbd data-k="${bits}">${esc(fmt(k))}</kbd>${esc(txt)}</div>`).join('')+(keyGuide?'<small>Caps affects letters on this keyboard until you close it.</small>':'');
 $('#tryHint').textContent=fmt('Select with A or RT, or press X.');
}
$('#desktopGuide').onclick=()=>guide(false);$('#keysGuide').onclick=()=>guide(true);
function layout(family){
 padGuide.set(family);knownFamily=padGuide.family();
 const ps=knownFamily==='ps',swap=ps?'translate(-55 -55)':'translate(0 0)';
 $('#ls').setAttribute('x',ps?165:110);$('#ls').setAttribute('y',ps?156:101);
 $('#dpadBase').setAttribute('transform',swap);$('#dpadArrows').setAttribute('transform',swap);
 $('#pad').setAttribute('aria-label',padGuide.title()+' controller');
 $$('#faces text').forEach((el,i)=>{
  el.textContent=padGuide.label(['Y','A','X','B'][i]);
  el.setAttribute('fill',ps?['#78efc6','#84c5ff','#ff9de0','#ff909d'][i]:knownFamily==='switch'?'#f0f6fb':['#ffd472','#77e9a0','#75baff','#ff8080'][i]);
 });
 guide();
}
layout('generic');
window.receive=d=>{
 if(!d.status)return;
 const {paused,connected,game,buttons}=d;
 if(d.family&&d.family!==knownFamily)layout(d.family);
 if(!!d.typing!==wasTyping){wasTyping=!!d.typing;guide(wasTyping)}
 $('#state').innerHTML=`<span class="dot"></span>${connected?padGuide.title()+' · '+Number(d.slot||1):'Disconnected'}`;
 $('#state').title=d.device||'';
 if($('#detected'))$('#detected').textContent=connected?'Detected · '+(d.device||padGuide.title()):'Waiting for a controller';
 $('#state').style.color=connected?'':'#ebbc89';
 $('#battery').textContent=d.battery&&('Power · '+d.battery);
 $('#mode').textContent=paused?'Controls paused':game?'Game mode':'Desktop controls';
 $('#hint').textContent=paused?'Resume to control Windows with your gamepad.':game?'Mouse mapping paused for the active game.':connected?'Move the left stick to control your cursor.':'Connect an Xbox, PlayStation or Switch controller.';
 $('#pause').innerHTML=icon(paused?'play':'pause',18)+(paused?'Resume':'Pause');
 $('#live').textContent=connected?(buttons?'Button pressed':Math.max(Math.abs(d.x),Math.abs(d.y),Math.abs(d.rx),Math.abs(d.ry))>.21?'Stick moving':'Ready'):'Waiting for controller';
 $$('[data-k]').forEach(b=>b.classList.toggle('lit',!!(+b.dataset.k&buttons)));
 $('#ls').setAttribute('transform',`translate(${d.x*10} ${-d.y*10})`);$('#rs').setAttribute('transform',`translate(${d.rx*10} ${-d.ry*10})`);
};
api('init').then(({settings,startup,version})=>{
 $('footer span').textContent='v'+version+'  ·  '+$('footer span').textContent;
 const defaults={family:'auto',speed:1150,dead:21,size:100,scroll:14,auto:true,guard:true,fullscreen:true};let s={...defaults,...settings};
 const options=[['auto','Automatic QWERTY','Open on a controller click in a text field. Mouse clicks stay separate.'],['guard','Game mode','Pause mappings for emulators and games launched in Vibe.'],['fullscreen','Protect full-screen apps','Extend game mode to borderless full-screen windows.'],['speed','Pointer speed','Pixels per second at full tilt.',300,2800,50],['dead','Stick dead zone','Increase if the pointer drifts.',8,45,1],['scroll','Scroll speed','Wheel steps per second.',3,35,1],['size','Keyboard size','Percentage of the standard width.',80,125,5],['startup','Start with Windows','Run in the system tray when you sign in.']];
 function draw(){
 $('.settings').innerHTML=`<div class="row"><div class="grow"><h3>Controller labels</h3><small id="detected">Detecting your controller…</small><small>Choose a layout if an adapter hides the model. Button positions stay the same.</small></div><select id="family" aria-label="Controller labels"><option value="auto">Automatic</option><option value="xbox">Xbox</option><option value="ps">PlayStation</option><option value="switch">Nintendo Switch</option></select></div>`+options.map(([id,title,sub,min,max,step])=>`<div class="row"><div class="grow"><h3>${title}</h3><small>${sub}</small></div>${min?`<input type="range" aria-label="${title}" min="${min}" max="${max}" step="${step}" value="${s[id]}" id="${id}"><b>${s[id]}</b>`:`<button class="switch ${(id=='startup'?startup:s[id])?'on':''}" aria-label="${title}" id="${id}"></button>`}</div>`).join('')+'<button style="margin-top:1rem" id="reset">Restore control defaults</button>';
 $('#family').value=s.family;$('#family').onchange=async()=>{s.family=$('#family').value;await api('save',{v:s});if(s.family!=='auto')layout(s.family)};
 for(let [id,,,min] of options){let el=$('#'+id);if(min){el.oninput=()=>{s[id]=+el.value;el.nextSibling.textContent=el.value};el.onchange=()=>api('save',{v:s})}
 else el.onclick=async()=>{if(id=='startup'){await api('startup',{v:!startup});startup=!startup}else{s[id]=!s[id];await api('save',{v:s})}el.classList.toggle('on')}}
 $('#reset').onclick=()=>{s={...defaults};api('save',{v:s});draw()};
 }draw()
})
