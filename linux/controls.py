"""SDL2 gamepad, XTest and consent-based Wayland portal input."""
import ctypes as ct
from dataclasses import dataclass
import os
import re
import time
import uuid

from gi.repository import Gdk, Gio, GLib, Gtk

WAYLAND = bool(os.environ.get("WAYLAND_DISPLAY") or os.environ.get("XDG_SESSION_TYPE")=="wayland")
BITS = (4096,8192,16384,32768,32,0,16,64,128,256,512,1,2,4,8)
NAMES = {1:"up",2:"down",4:"left",8:"right",16:"menu",32:"view",256:"lb",512:"rb",4096:"a",
         8192:"b",16384:"x",32768:"y",65536:"lt",131072:"rt"}


def family_for(kind, vendor, name):
    # SDL_GameControllerType is authoritative, including paired and single Joy-Cons.
    if kind in (1,2):
        return "xbox"
    if kind in (3,4,7):
        return "ps"
    if kind in (5,11,12,13):
        return "switch"
    if vendor==0x054c or re.search(r"dual[ -]?(sense|shock)|playstation|\bps[345]\b", name, re.I):
        return "ps"
    if vendor==0x057e or re.search(r"nintendo|\bswitch\b|joy[ -]?con", name, re.I):
        return "switch"
    if vendor==0x045e or re.search(r"x[ -]?box|\bxinput\b", name, re.I):
        return "xbox"
    return "generic"


def display_name(raw):
    name = (raw or b"").decode("utf-8", errors="replace")
    return " ".join("".join(c if c.isprintable() and c not in '<>&"' else " " for c in name).split())[:80] or "Controller"


@dataclass
class Device:
    ptr: int
    slot: int
    name: str
    family: str
    mask: int = 0
    axes: tuple = (0,0,0,0)
    armed: bool = False


class Controller:
    def __init__(self):
        self.devices={}
        self.active=None
        self.changed=False
        self.old=0
        self.repeat=self.recheck=0
        self.sdl=ct.CDLL("libSDL2-2.0.so.0")
        for name,out,types in [
            ("GameControllerOpen",ct.c_void_p,[ct.c_int]),("GameControllerClose",None,[ct.c_void_p]),
            ("JoystickGetDeviceInstanceID",ct.c_int32,[ct.c_int]),
            ("GameControllerGetType",ct.c_int,[ct.c_void_p]),
            ("GameControllerGetVendor",ct.c_uint16,[ct.c_void_p]),
            ("GameControllerName",ct.c_char_p,[ct.c_void_p]),
            ("GameControllerGetAttached",ct.c_int,[ct.c_void_p]),
            ("GameControllerGetAxis",ct.c_int16,[ct.c_void_p,ct.c_int]),
            ("GameControllerGetButton",ct.c_uint8,[ct.c_void_p,ct.c_int])]:
            if name=="GameControllerGetType" and not hasattr(self.sdl,"SDL_"+name):
                continue
            fn=getattr(self.sdl,"SDL_"+name)
            fn.restype=out
            fn.argtypes=types
        self.sdl.SDL_SetHint(b"SDL_GAMECONTROLLER_USE_BUTTON_LABELS",b"0")
        self.sdl.SDL_SetHint(b"SDL_JOYSTICK_ALLOW_BACKGROUND_EVENTS",b"1")
        self.sdl.SDL_InitSubSystem(0x2000)
        self.sdl.SDL_GameControllerEventState(0)

    def status(self, override):
        pad=self.active
        detected=pad.family if pad else "generic"
        return dict(connected=bool(pad),slot=pad.slot if pad else 0,device=pad.name if pad else "",
                    buttons=pad.mask if pad else 0,detected=detected,
                    family=override if override in ("ps","xbox","switch") else detected)

    def discover(self):
        s=self.sdl
        for i in range(s.SDL_NumJoysticks()):
            ident=s.SDL_JoystickGetDeviceInstanceID(i)
            if ident<0 or ident in self.devices or not s.SDL_IsGameController(i):
                continue
            ptr=s.SDL_GameControllerOpen(i)
            if not ptr:
                continue
            name=display_name(s.SDL_GameControllerName(ptr))
            kind=s.SDL_GameControllerGetType(ptr) if hasattr(s,"SDL_GameControllerGetType") else 0
            family=family_for(kind,s.SDL_GameControllerGetVendor(ptr),name)
            slots={p.slot for p in self.devices.values()}
            slot=next(n for n in range(1,len(slots)+2) if n not in slots)
            self.devices[ident]=Device(ptr,slot,name,family)

    def read(self):
        s=self.sdl
        now=time.monotonic()
        s.SDL_PumpEvents()
        s.SDL_FlushEvents(0,0xffff)
        s.SDL_GameControllerUpdate()
        previous=self.active
        for ident,pad in list(self.devices.items()):
            if not s.SDL_GameControllerGetAttached(pad.ptr):
                s.SDL_GameControllerClose(pad.ptr)
                del self.devices[ident]
                if pad is self.active:
                    self.active=None
                self.recheck=0
        if now>=self.recheck:
            self.recheck=now+.75
            self.discover()
        if not self.active:
            self.active=next(iter(self.devices.values()),None)
            if self.active:
                self.active.armed=False
        for pad in self.devices.values():
            axes=[s.SDL_GameControllerGetAxis(pad.ptr,i)/32768 for i in range(6)]
            mask=sum(bit for i,bit in enumerate(BITS) if bit and s.SDL_GameControllerGetButton(pad.ptr,i))
            if axes[4]>.48:
                mask|=65536
            if axes[5]>.48:
                mask|=131072
            # Stick drift or a button already down at connect cannot steal control.
            if pad.armed and mask and not pad.mask:
                self.active=pad
            pad.mask=mask
            pad.axes=tuple(axes[:4])
            if not mask and max(map(abs,pad.axes))<.45:
                pad.armed=True
        self.changed=previous is not self.active
        if self.changed:
            self.old=self.repeat=0
        if not self.active or not self.active.armed:
            return 0,0,0,(0,0,0,0)
        return self.edges(self.active.mask,self.active.axes,now)

    def edges(self,mask,axes,now):
        nav=mask
        x,y=axes[:2]
        if max(abs(x),abs(y))>.58:
            nav|=(4 if x<0 else 8) if abs(x)>abs(y) else (1 if y<0 else 2)
        edge=nav&~self.old
        if edge:
            self.repeat=now+.38
        elif nav&15 and now>self.repeat:
            edge=nav&15
            self.repeat=now+.095
        self.old=nav
        return mask,edge,nav,axes[:4]


class XDesktop:
    ready=True
    def __init__(self):
        from Xlib import display,X
        from Xlib.ext import xtest
        self.d=display.Display()
        self.X,self.xtest=X,xtest
        self.root=self.d.screen().root

    def emit(self,kind,detail):
        self.xtest.fake_input(self.d,kind,detail)
        self.d.flush()

    def move(self,dx,dy):
        self.xtest.fake_input(self.d,self.X.MotionNotify,1,x=dx,y=dy)
        self.d.flush()

    def mouse(self,button,down):
        self.emit(self.X.ButtonPress if down else self.X.ButtonRelease,button)

    def scroll(self,direction):
        self.mouse(5 if direction>0 else 4,True)
        self.mouse(5 if direction>0 else 4,False)

    def key(self,sym,down):
        code=self.d.keysym_to_keycode(sym)
        if code:
            self.emit(self.X.KeyPress if down else self.X.KeyRelease,code)

    def prop(self,win,key):
        p=win.get_full_property(self.d.intern_atom(key),self.X.AnyPropertyType)
        return p.value if p is not None else []

    def active(self):
        try:
            xid=self.prop(self.root,"_NET_ACTIVE_WINDOW")[0]
            win=self.d.create_resource_object("window",int(xid))
            pid=int(self.prop(win,"_NET_WM_PID")[0])
            return (pid,int(xid),self.d.intern_atom("_NET_WM_STATE_FULLSCREEN") in self.prop(win,"_NET_WM_STATE"))
        except Exception:
            return (0,0,False)

    def activate(self,xid):
        from Xlib.protocol.event import ClientMessage
        win=self.d.create_resource_object("window",xid)
        win.map()
        event=ClientMessage(window=win,client_type=self.d.intern_atom("_NET_ACTIVE_WINDOW"),data=(32,[2,0,0,0,0]))
        self.root.send_event(event,event_mask=self.X.SubstructureRedirectMask|self.X.SubstructureNotifyMask)
        self.d.flush()


class Portal:
    """Request keyboard and mouse control only after an explicit user action."""
    busname="org.freedesktop.portal.Desktop"
    obj="/org/freedesktop/portal/desktop"
    iface="org.freedesktop.portal.RemoteDesktop"
    ready=False
    pending=False
    handle=None

    def __init__(self):
        self.bus=Gio.bus_get_sync(Gio.BusType.SESSION,None)
        self.waiting={}
        self.bus.signal_subscribe(self.busname,"org.freedesktop.portal.Request","Response",None,None,0,self.response)
        self.bus.signal_subscribe(self.busname,"org.freedesktop.portal.Session","Closed",None,None,0,self.closed)

    def closed(self,bus,sender,path,*args):
        if path==self.handle:
            self.ready=self.pending=False
            self.handle=None

    def close(self):
        if self.handle:
            self.bus.call(self.busname,self.handle,"org.freedesktop.portal.Session","Close",None,None,0,-1,None,None)
            self.handle=None
        self.ready=self.pending=False

    def response(self,bus,sender,path,iface,name,params):
        next_step=self.waiting.pop(path,None)
        if next_step:
            code,result=params.unpack()
            if code:
                self.close()
                self.notice("Desktop permission declined.")
            else:
                next_step(result)

    def request(self,name,types,args,options,step):
        token="vibe"+uuid.uuid4().hex
        caller=self.bus.get_unique_name()[1:].replace(".","_")
        identifier=self.obj+"/request/"+caller+"/"+token
        self.waiting[identifier]=step
        options["handle_token"]=GLib.Variant("s",token)
        def done(bus,result):
            try:
                actual=bus.call_finish(result).unpack()[0]
                if identifier in self.waiting and actual!=identifier:
                    self.waiting[actual]=self.waiting.pop(identifier)
            except GLib.Error:
                self.waiting.pop(identifier,None)
                self.close()
                self.notice("No compatible desktop control portal. Use an X11 session for desktop control.")
        self.bus.call(self.busname,self.obj,self.iface,name,GLib.Variant("("+types+"a{sv})",args+(options,)),
                      GLib.VariantType.new("(o)"),0,10000,None,done)

    def connect(self,notice):
        if self.pending or self.ready:
            return
        self.notice=notice
        self.pending=True
        def created(result):
            self.handle=result["session_handle"]
            self.request("SelectDevices","o",(self.handle,),{"types":GLib.Variant("u",3)},selected)
        def selected(result):
            self.request("Start","os",(self.handle,""),{},started)
        def started(result):
            self.pending=False
            self.ready=(result.get("devices",0)&3)==3
            if not self.ready:
                self.close()
            self.notice("Desktop controls connected." if self.ready else "Allow both pointer and keyboard.")
        self.request("CreateSession","",(),{"session_handle_token":GLib.Variant("s","vibe"+uuid.uuid4().hex)},created)

    def emit(self,op,types,*args):
        if self.ready:
            self.bus.call(self.busname,self.obj,self.iface,"Notify"+op,
                          GLib.Variant("(oa{sv}"+types+")",(self.handle,{},*args)),None,0,-1,None,None)

    def move(self,x,y):
        self.emit("PointerMotion","dd",x,y)

    def mouse(self,button,down):
        self.emit("PointerButton","iu",272 if button==1 else 273,int(down))

    def scroll(self,direction):
        self.emit("PointerAxisDiscrete","ui",0,direction)

    def key(self,sym,down):
        self.emit("KeyboardKeysym","iu",sym,int(down))

    def active(self):
        return (0,0,False)


class Keyboard:
    layouts=[["1234567890","qwertyuiop","asdfghjkl","zxcvbnm.,-"],["!@#$%^&*()","QWERTYUIOP","ASDFGHJKL","ZXCVBNM?_/"]]
    legends={
        "xbox": ("A","B","X","Y","LB","RB / Menu","LT"),
        "ps": ("Cross","Circle","Square","Triangle","L1","R1 / Options","L2"),
        "switch": ("B","A","Y","X","L","R / +","ZL"),
        "generic": ("Bottom","Right","Left","Top","LB","RB / Menu","LT")
    }

    def __init__(self,send,on_hide=None):
        self.send=send
        self.on_hide=on_hide
        self.family="generic"
        self.window=Gtk.Window()
        self.window.set_title("Vibe Pad · QWERTY")
        self.window.set_keep_above(True)
        self.window.set_decorated(False)
        self.window.set_accept_focus(False)
        self.window.set_focus_on_map(False)
        self.window.set_skip_taskbar_hint(True)
        self.window.set_type_hint(Gdk.WindowTypeHint.UTILITY)
        self.window.set_position(Gtk.WindowPosition.CENTER)
        self.window.connect("delete-event",lambda *a:self.hide() or True)
        self.reset()
        self.row=self.col=0
        self.buttons=[]
        style=Gtk.CssProvider()
        style.load_from_data(b"window.padkeys { background:#171320; padding:10px;} .padkeys button {color:white; background:#302741; border:0; border-radius:10px; font-size:18px; box-shadow:none; text-shadow:none;} .padkeys button.selected {color:#18121d; background:#ffb476;} .padkeys .shortcuts {color:#f4deff; font-size:14px; padding-top:6px;}")
        Gtk.StyleContext.add_provider_for_screen(Gdk.Screen.get_default(),style,Gtk.STYLE_PROVIDER_PRIORITY_APPLICATION)
        self.window.get_style_context().add_class("padkeys")

    def reset(self):
        self.shift=self.caps=False
        self.erase_at=0

    def hide(self):
        self.reset()
        self.window.hide()
        if self.on_hide:
            self.on_hide()

    def set_family(self,family):
        if family!=self.family:
            self.family=family
            if self.window.is_visible():
                self.hints.set_text(self.shortcuts())

    def shortcuts(self):
        bottom,right,left,top,lb,rb,lt=self.legends[self.family]
        return (f"{bottom} Type   ·   {left} Backspace   ·   {top} Space   ·   {right} Hide\n"
                f"{lb} Shift   ·   {lt} Caps   ·   {rb} Enter")

    def show(self,size):
        self.reset()
        self.scale=size/100
        self.row=self.col=0
        self.draw()

    def rows(self):
        lines=self.layouts[int(self.shift)]
        if self.caps:
            lines=[line.swapcase() for line in lines]
        return lines+[["Shift ✓" if self.shift else "Shift","Caps ✓" if self.caps else "Caps",
                       "Space","Backspace","Enter","Done"]]

    def draw(self):
        if self.window.get_child():
            self.window.remove(self.window.get_child())
        self.buttons=[]
        box=Gtk.Box(orientation=Gtk.Orientation.VERTICAL,spacing=6,margin=12)
        self.window.add(box)
        for line in self.rows():
            row=Gtk.Box(spacing=6,homogeneous=True)
            keys=[]
            for key in line:
                btn=Gtk.Button(label=key)
                btn.set_size_request(int(54*self.scale),int(43*self.scale))
                btn.connect("clicked",lambda widget,k=key:self.type(k))
                row.pack_start(btn,True,True,0)
                keys.append(btn)
            box.pack_start(row,True,True,0)
            self.buttons.append(keys)
        self.hints=Gtk.Label(label=self.shortcuts())
        self.hints.set_justify(Gtk.Justification.CENTER)
        self.hints.get_style_context().add_class("shortcuts")
        box.pack_start(self.hints,False,False,0)
        self.highlight()
        self.window.show_all()
        screen=self.window.get_screen()
        w,h=self.window.get_size()
        self.window.move(max(0,(screen.get_width()-w)//2),max(0,screen.get_height()-h-50))

    def highlight(self):
        for r,row in enumerate(self.buttons):
            for c,b in enumerate(row):
                ctx=b.get_style_context()
                (ctx.add_class if (r,c)==(self.row,self.col) else ctx.remove_class)("selected")

    def type(self,key):
        key=key.removesuffix(" ✓")
        if key=="Done":
            self.hide()
        elif key in ("Shift","Caps"):
            if key=="Shift":
                self.shift=not self.shift
            else:
                self.caps=not self.caps
            self.draw()
        else:
            if self.shift and (len(key)==1 or key=="Space"):
                self.shift=False
                self.draw()
            self.send(key)

    def input(self,edge,mask,now):
        if not mask&16384:
            self.erase_at=0
        if edge&8192:
            self.hide()
            return
        if edge&15:
            self.row=(self.row+bool(edge&2)-bool(edge&1))%len(self.buttons)
            row=self.buttons[self.row]
            self.col=(min(len(row)-1,self.col)+bool(edge&8)-bool(edge&4))%len(row)
            self.highlight()
        if edge&256:
            self.type("Shift")
        if edge&65536:
            self.type("Caps")
        if edge&16384:
            self.type("Backspace")
            self.erase_at=now+.42
        elif edge&(512|16):
            self.type("Enter")
        elif edge&32768:
            self.type("Space")
        elif edge&4096:
            self.type(self.buttons[self.row][self.col].get_label())
        elif self.erase_at and now>=self.erase_at:
            self.type("Backspace")
            self.erase_at=now+.085
