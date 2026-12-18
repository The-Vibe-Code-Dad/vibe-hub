$('#logo').innerHTML=brand('Pad');$('#hub').innerHTML=icon('layout-grid',18)+'VibeHub';$('#kbd').innerHTML=icon('keyboard');
$('#kbd').onclick=()=>{$('input').focus();api('board')};

$('#pause').onclick=()=>api('pause');
$('#dash').onclick=()=>tab(false);$('#prefs').onclick=()=>tab(true);
function tab(v){$('main').hidden=v;$('section').hidden=!v;$('#prefs').classList.toggle('active',v);$('#dash').classList.toggle('active',!v)}
$('#mapping').innerHTML='<h3>Button guide</h3>'+[['Left stick','Move pointer · LT slows down',64],['Right stick','Scroll',128],['A / RT','Click or hold to drag',135168],['B','Right-click',8192],['X / Y','Keyboard / Start menu',49152],['D-pad','Arrow keys',15],['LB / RB','Previous / next field',768],['View / Menu','Switch app / Enter',48],['View + Menu','Hold to pause or resume',48],['L3 + R3','Open VibeHub',192]].map(([key,txt,k])=>`<div class="row between"><kbd data-k="${k}">${key}</kbd>${txt}</div>`).join('');
window.receive=d=>{
 if(!d.status)return;
 const {paused,connected,game,buttons}=d;
 $('#state').innerHTML=`<span class="dot"></span>${connected?'Controller '+d.slot:'Disconnected'}`;
 $('#state').style.color=connected?'':'#ebbc89';
 $('#battery').textContent=d.battery&&('Power · '+d.battery);
 $('#mode').textContent=paused?'Controls paused':game?'Game mode':'Desktop controls';
 $('#hint').textContent=paused?'Resume to control Windows with your gamepad.':game?'Mouse mapping paused for the active game.':connected?'Move the left stick to control your cursor.':'Pair an Xbox or XInput controller to start.';
 $('#pause').innerHTML=icon(paused?'play':'pause',18)+(paused?'Resume':'Pause');
 $('#live').textContent=connected?(buttons?'Button pressed':Math.max(Math.abs(d.x),Math.abs(d.y),Math.abs(d.rx),Math.abs(d.ry))>.21?'Stick moving':'Ready'):'Waiting for controller';
 $$('[data-k]').forEach(b=>b.classList.toggle('lit',!!(+b.dataset.k&buttons)));
 $('#ls').setAttribute('transform',`translate(${d.x*10} ${-d.y*10})`);$('#rs').setAttribute('transform',`translate(${d.rx*10} ${-d.ry*10})`);
};
api('init').then(({settings,startup,version})=>{
 $('footer span').textContent='v'+version+'  ·  '+$('footer span').textContent;
 const defaults={speed:1150,dead:21,size:100,scroll:14,auto:true,guard:true,fullscreen:true};let s={...defaults,...settings};
 const options=[['auto','Automatic QWERTY','Only A or RT on the controller opens it in text fields.'],['guard','Game mode','Pause mappings for emulators and games launched in Vibe.'],['fullscreen','Protect full-screen apps','Extend game mode to borderless full-screen windows.'],['speed','Pointer speed','Pixels per second at full tilt.',300,2800,50],['dead','Stick dead zone','Increase if the pointer drifts.',8,45,1],['scroll','Scroll speed','Wheel steps per second.',3,35,1],['size','Keyboard size','Percentage of the standard width.',80,125,5],['startup','Start with Windows','Run in the system tray when you sign in.']];
 function draw(){
 $('.settings').innerHTML=options.map(([id,title,sub,min,max,step])=>`<div class="row"><div class="grow"><h3>${title}</h3><small>${sub}</small></div>${min?`<input type="range" aria-label="${title}" min="${min}" max="${max}" step="${step}" value="${s[id]}" id="${id}"><b>${s[id]}</b>`:`<button class="switch ${(id=='startup'?startup:s[id])?'on':''}" aria-label="${title}" id="${id}"></button>`}</div>`).join('')+'<button style="margin-top:1rem" id="reset">Restore control defaults</button>';
 for(let [id,,,min] of options){let el=$('#'+id);if(min){el.oninput=()=>{s[id]=+el.value;el.nextSibling.textContent=el.value};el.onchange=()=>api('save',{v:s})}
 else el.onclick=async()=>{if(id=='startup'){await api('startup',{v:!startup});startup=!startup}else{s[id]=!s[id];await api('save',{v:s})}el.classList.toggle('on')}}
 $('#reset').onclick=()=>{s={...defaults};api('save',{v:s});draw()};
 }draw()
})
