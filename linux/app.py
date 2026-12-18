#!/usr/bin/python3
import copy
import json
import os
from pathlib import Path
import queue
import re
import shutil
import subprocess
import sys
import threading
import time
import traceback
from urllib.parse import quote
from uuid import uuid4

import gi
gi.require_version("Gtk","3.0")
gi.require_version("Gdk","3.0")
gi.require_version("WebKit2","4.1")
from gi.repository import Gtk, Gdk, Gio, GLib
from engine import DATA, ROOT, HERE, CONFIG, VERSION, CAT, read, write, available, arguments
from service import Service, Cancelled
from controls import Controller, XDesktop, Portal, Keyboard, WAYLAND, NAMES
from web import View, configure


from statecheck import valid


def signature(file):
    if file.is_file() and not file.is_symlink():
        st=file.stat()
        return (st.st_size,st.st_mtime_ns)
    return (0,0)


def checkpoint_copy(file,snap,suffix):
    # A failed save may have damaged the current slot. Never replace the last
    # good recovery copy until the staged file is complete and valid.
    temp=file.with_name(uuid4().hex+".tmp")
    try:
        shutil.copyfile(file,temp)
        with temp.open("r+b") as stream:
            os.fsync(stream.fileno())
        if signature(file)!=snap or temp.stat().st_size!=snap[0] or not valid(temp):
            return False
        temp.replace(str(file)+suffix)
        return True
    finally:
        temp.unlink(missing_ok=True)


def save_ready(file,before,attempts):
    for _ in range(attempts):
        time.sleep(.15)
        snap=signature(file)
        if snap!=before and snap[0]>0:
            time.sleep(.4)
            if signature(file)==snap and checkpoint_copy(file,snap,".handoff"):
                return True
    return False


def current(d):
    return bool(d.get("owner")) and (read("profiles") or {}).get("current")==d["owner"]


def now():
    return int(time.time()*1000)


def desktop_entry(role,install,background=False):
    script=str(install/"linux/app.py")
    escaped=re.sub(r'(["\\$' + chr(96) + r'])',lambda m:'\\'+m[1],script).replace("%","%%")
    arg=("--tray" if role=="pad" else "--signin") if background else "--"+role
    name="VibeHub" if role=="hub" else "Vibe Pad"
    return ("[Desktop Entry]\nType=Application\nName="+name+"\nCategories=Game;Utility;\n"
            +'Exec=/usr/bin/python3 "'+escaped+'" '+arg+'\nIcon='+str(install/"linux"/(role+".svg"))+
            "\nTerminal=false\nStartupNotify=false\n")


def startup(role,value=None):
    dest=CONFIG/"autostart"/("vibe-"+role+".desktop")
    if value is not None:
        if value:
            dest.parent.mkdir(parents=True,exist_ok=True)
            dest.write_text(desktop_entry(role,ROOT,True))
        else:
            dest.unlink(missing_ok=True)
    return dest.exists()


class Vibe(Gtk.Application):
    def __init__(self):
        super().__init__(application_id="io.github.thevibecodedad.VibePC",flags=Gio.ApplicationFlags.HANDLES_COMMAND_LINE)
        self.main=threading.current_thread()
        self.views={}
        self.sessions={}
        self.dialog=None
        self.busy=self.paused=self.shifted=self.sticks=self.armed=False
        self.full=self.launch_full=read("launch",{}).get("full",True)
        self.pad_on=True
        self.settings=read("pad",{})
        self.settings.setdefault("family","auto")
        self.last_pad_status=None
        self.speed_x=self.speed_y=self.wheel=self.last_tick=self.last_status=self.combo=0
        self.rearm=True
        self.click_at=0
        self.buttons=set()
        self.editor=None
        self.last_focus=None
        self.last_focus_at=0
        self.focus_time=0

    def do_startup(self):
        Gtk.Application.do_startup(self)
        self.hold()
        self.service=Service(self.pick,self.confirm)
        configure(self.service)
        self.pad=Controller()
        try:
            self.desktop=Portal() if WAYLAND else XDesktop()
        except Exception:
            self.desktop=Portal()
        self.board=Keyboard(self.type_key,self.board_closed)
        try:
            gi.require_version("Atspi","2.0")
            from gi.repository import Atspi
            Atspi.init()
            self.atspi=Atspi
            self.listener=Atspi.EventListener.new(self.focused,None)
            self.listener.register("object:state-changed:focused")
        except Exception:
            self.listener=None
        GLib.timeout_add(16,self.tick)
        GLib.timeout_add(650,self.monitor)

    def do_command_line(self,cmd):
        args=cmd.get_arguments()
        if "--quit" in args:
            self.quit()
        elif "--tray" in args:
            self.pad_on=True
        else:
            if "--signin" in args and "pad" not in self.views:
                self.pad_on=startup("pad")
            self.show("pad" if "--pad" in args else "hub")
        return 0

    def show(self,role):
        if role=="pad":
            self.pad_on=True
        if role not in self.views:
            self.views[role]=View(self,role)
        self.views[role].open(role=="hub" and self.full)

    def close_view(self,role):
        self.board.hide()
        self.views[role].window.hide()
        if not self.pad_on and not any(v.window.get_visible() for v in self.views.values()):
            self.quit()

    def alert(self,text):
        if "pad" in self.views:
            self.views["pad"].js("toast("+json.dumps(text)+")")

    def ui_call(self,fn):
        if threading.current_thread() is self.main:
            return fn()
        answer=queue.Queue()
        def invoke():
            try:
                answer.put(fn())
            except Exception as exc:
                answer.put(exc)
            return False
        GLib.idle_add(invoke)
        value=answer.get()
        if isinstance(value,Exception):
            raise value
        return value

    def pick(self,title,folder=False,save=None,multiple=False):
        def choose():
            action=Gtk.FileChooserAction.SELECT_FOLDER if folder else Gtk.FileChooserAction.SAVE if save else Gtk.FileChooserAction.OPEN
            box=Gtk.FileChooserDialog(title=title,transient_for=self.views["hub"].window,action=action)
            self.dialog=box
            box.add_buttons("Cancel",Gtk.ResponseType.CANCEL,"Save" if save else "Choose",Gtk.ResponseType.OK)
            box.set_default_response(Gtk.ResponseType.OK)
            box.set_local_only(True)
            box.set_select_multiple(multiple)
            if save:
                box.set_current_name(save)
                box.set_do_overwrite_confirmation(True)
            try:
                if box.run()!=Gtk.ResponseType.OK or not box.get_filenames():
                    raise Cancelled()
                files=[Path(p) for p in box.get_filenames()]
                return files if multiple else files[0]
            finally:
                self.dialog=None
                box.destroy()
        return self.ui_call(choose)

    def confirm(self,message):
        def ask():
            box=Gtk.MessageDialog(transient_for=self.views["hub"].window,modal=True,message_type=Gtk.MessageType.QUESTION,
                                  buttons=Gtk.ButtonsType.YES_NO,text=message)
            self.dialog=box
            try:
                return box.run()==Gtk.ResponseType.YES
            finally:
                self.dialog=None
                box.destroy()
        return self.ui_call(ask)

    def request(self,view,d):
        op=d["op"]
        def done(response=None,error=None):
            view.send(id=d["id"],response=response,error=error)
            return False
        if op=="setup" and d.get("cmd")=="stopScan":
            self.service.stop.set()
            return done()
        heavy=op in {"extras","handoff","setup","scan","add","addLauncher","addFolder","unlink","source","classify","player","usePlayer",
                     "backup","restore","exportFolders","art","music","shots","getArt","searchArt"} or view.role=="hub" and op=="init"
        if heavy and self.busy:
            return done(error="A library operation is already running.")
        if heavy:
            self.busy=True
            self.service.stop.clear()
        def run():
            value=error=None
            try:
                value=self.action(view,op,d)
            except (Cancelled,InterruptedError):
                pass
            except Exception as exc:
                traceback.print_exc()
                error=str(exc) or "Please try again."
            def finish():
                if heavy:
                    self.busy=False
                return done(value,error)
            if heavy:
                GLib.idle_add(finish)
            else:
                finish()
        if heavy:
            threading.Thread(target=run,daemon=True).start()
        else:
            run()

    def action(self,view,op,d):
        role=view.role
        v=d.get("v")
        lib=self.service.lib
        if op=="startup":
            return startup(role,v)
        if op=="companion":
            self.show("pad" if role=="hub" else "hub")
            return True
        if op in ("keyboard","board"):
            self.open_board(view)
            return True
        if op=="dismiss":
            self.board.hide()
            return True
        if role=="pad":
            if op=="init":
                return dict(settings=self.settings,startup=startup("pad"),version=VERSION)
            if op=="save":
                self.settings=v
                self.settings.setdefault("family","auto")
                write("pad",v)
            elif op=="pause":
                self.paused=not self.paused
                self.release()
            elif op=="portal" and isinstance(self.desktop,Portal):
                self.desktop.connect(self.alert)
            elif op=="exit":
                self.release()
                self.pad_on=False
                if isinstance(self.desktop,Portal):
                    self.desktop.close()
                self.close_view("pad")
            return True
        if op=="extras":
            return self.service.extras(d, set(self.sessions))
        if op=="recoverState":
            game=d["game"]
            if game in self.sessions or not current(d):
                raise ValueError("Exit the game before recovering.")
            dest=self.service.slot(d["owner"],game)/(Path(lib.games[game]["path"]).stem+".state.auto")
            state=Path(str(dest)+(".previous" if d.get("previous") else ".handoff"))
            if not valid(state):
                raise ValueError("No valid recovery state found.")
            tmp=Path(str(dest)+".restore")
            shutil.copyfile(state,tmp)
            if not valid(tmp):
                raise ValueError("Recovery file changed.")
            if dest.exists():
                shutil.copyfile(dest,str(dest)+".before-recovery")
            tmp.replace(dest)
            return True
        if op=="handoff":
            return self.handoff(d)
        if op=="init":
            return dict(version=VERSION,library=lib.scan().state(),players=read("profiles"),
                        startup=startup("hub"),padStart=startup("pad"),launchFull=self.launch_full,full=self.full,
                        running=[s["info"] for s in self.sessions.values()])
        if op=="full":
            self.full=not self.full
            (view.window.fullscreen if self.full else view.window.unfullscreen)()
            return self.full
        if op=="close":
            self.close_view("hub")
        elif op=="min":
            view.window.iconify()
        elif op=="launchFull":
            self.launch_full=bool(v)
            write("launch",{"full":self.launch_full})
            return self.launch_full
        elif op=="padStart":
            return startup("pad",v)
        elif op=="save":
            write("profiles",v)
        elif op=="setup":
            return self.service.setup(d)
        elif op in ("scan","add","addFolder","addLauncher","classify","source","unlink","player","usePlayer"):
            return self.service.update(op,d)
        elif op=="restore" and self.sessions:
            raise ValueError("Finish running games first.")
        elif op=="linkSave":
            return self.service.save_link(d)
        elif op=="resumeMeta":
            return {key:self.service.metadata(d["owner"],key,d.get("capture",True)) for key in d["ids"][:4] if key in lib.games}
        elif op=="previewSetting":
            for session in self.sessions.values():
                if session["info"]["owner"]==d["owner"]:
                    session["capture"]=d["capture"]
        elif op=="play":
            self.play(d)
        elif op=="stop":
            s=self.sessions.get(d["game"])
            if not s or s.get("busy") or not current(d) or s["info"]["owner"]!=d["owner"] or s["info"]["key"]!=d.get("session"):
                raise ValueError("Only the active player who started a game can close it.")
            if not s["xid"] or not hasattr(self.desktop,"activate"):
                raise ValueError("Use the desktop switcher to save and quit in game.")
            self.desktop.activate(s["xid"])
            s["parked"]=False
            self.views["hub"].window.iconify()
            return "manual"
        elif op=="transport":
            self.tap({"prev":"XF86AudioPrev","play":"XF86AudioPlay","next":"XF86AudioNext","up":"XF86AudioRaiseVolume",
                      "down":"XF86AudioLowerVolume","mute":"XF86AudioMute"}[d["key"]])
        elif op=="link":
            self.open_link(d)
        else:
            return self.service.assets(op,d)
        return True

    def open_link(self,d):
        key=d["key"]
        panel={"wifi":"wifi","bt":"bluetooth","display":"display","audio":"sound","quiet":"notifications","power":"power"}
        if key in panel:
            for program in ("gnome-control-center","systemsettings","xfce4-settings-manager"):
                if shutil.which(program):
                    subprocess.Popen([program]+([panel[key]] if program=="gnome-control-center" else []))
                    return
            raise ValueError("Open your desktop’s settings to change this option.")
        title=quote(d.get("title",""))
        url={"ludusavi":"https://github.com/mtkennerly/ludusavi/releases/latest","data":DATA.as_uri(),"cores":"https://docs.libretro.com/guides/download-cores/",
             "friends":"steam://open/friends","big":"steam://open/bigpicture","discord":"https://discord.com/channels/@me",
             "retro":"https://retroachievements.org/","steam":"https://steamcommunity.com/my/games/",
             "achievements":"https://steamcommunity.com/my/stats/"+quote(str(d.get("game",""))),
             "time":"https://howlongtobeat.com/?q="+title,"trailer":"https://www.youtube.com/results?search_query="+title+"+game+trailer"}[key]
        Gio.AppInfo.launch_default_for_uri(url,None)

    def play(self,d):
        if not current(d):
            raise ValueError("Switch to the current player first.")
        if any(s.get("busy") for s in self.sessions.values()):
            raise ValueError("Wait for Save & switch to finish.")
        key=d["game"]
        lib=self.service.lib
        g=lib.games[key]
        hub=self.views["hub"].window
        if key in self.sessions:
            s=self.sessions[key]
            if s.get("busy") or d["owner"]!=s["info"]["owner"]:
                raise ValueError("Switch to the player who opened this game.")
            if s["xid"] and hasattr(self.desktop,"activate"):
                self.desktop.activate(s["xid"])
            elif not s.get("proc"):
                raise ValueError("Open the launcher to return to this title.")
            s["parked"]=False
            hub.iconify()
            return
        p=Path(g["path"])
        job=self.service.backup_job(d,g)
        proc=slot=None
        if g["kind"]=="steam":
            Gio.AppInfo.launch_default_for_uri("steam://rungameid/"+str(int(g["steam"])),None)
        elif not p.exists():
            raise ValueError("Reconnect the game drive and rescan.")
        elif g["kind"]=="rom":
            player=lib.player_for(g)
            if not available(player):
                raise ValueError("Choose a compatible emulator in Settings.")
            launch=arguments(player,p)
            extra=self.service.checkpoint_args(d) if not any(a.startswith(("--appendconfig","--savestate")) for a in launch) else []
            args=launch+extra
            if "--appendconfig" in extra and not d.get("hardcore"):
                slot=self.service.slot(d["owner"],key)/(p.stem+".state.auto")
            proc=subprocess.Popen(args,cwd=Path(args[0]).parent,start_new_session=True,stdin=subprocess.PIPE if slot else None)
        elif p.suffix==".desktop":
            entry=Gio.DesktopAppInfo.new_from_filename(str(p))
            if not entry:
                raise ValueError("Invalid desktop entry.")
            entry.launch([],None)
        else:
            proc=subprocess.Popen([str(p)],cwd=p.parent,start_new_session=True)
        if g["kind"]=="app":
            return
        begin=now()
        info=dict(key=uuid4().hex,id=key,owner=d["owner"],name=g["name"],begin=begin,last=0,seconds=0,managed=bool(slot),detached=not proc)
        self.sessions[key]=dict(proc=proc,info=info,slot=slot,backup=job,parked=False,xid=0,capture=d.get("capture",True),
                                played=0,updated=begin,sent=begin,frame=0)
        self.views["hub"].send(session=info,end=False)
        hub.iconify()

    def auto_backup(self,job,game,owner):
        ok=False
        try:
            message=self.service.ludusavi(*job,False)
            ok=True
        except ValueError as exc:
            message=str(exc)
        except Exception:
            message="Automatic backup failed. Check Ludusavi."
        GLib.idle_add(lambda:self.views["hub"].send(notice=message,backupGame=game,backupOwner=owner,backupOK=ok))

    def handoff(self,d):
        s=self.sessions.get(d["game"])
        if not s or s["info"]["key"]!=d.get("session") or not current(d) or not s.get("slot") or s.get("busy"):
            raise ValueError("Leave this game running until it can be saved manually.")
        proc=s["proc"]
        def command(value):
            proc.stdin.write((value+"\n").encode())
            proc.stdin.flush()
        s["busy"]=True
        try:
            self.ui_call(lambda:self.capture(s))
            slot=s["slot"]
            before=signature(slot)
            if before[0]:
                checkpoint_copy(slot,before,".previous")
            command("SAVE_STATE")
            if not save_ready(slot,before,12):
                if not s["xid"] or not hasattr(self.desktop,"activate"):
                    raise ValueError("No new checkpoint. Game left open.")
                self.ui_call(lambda:self.desktop.activate(s["xid"]))
                time.sleep(.45)
                def hotkey():
                    if self.desktop.active()[:2]!=(proc.pid,s["xid"]) or not current(d):
                        raise ValueError("Game window unavailable. Game left open.")
                    code=Gdk.keyval_from_name("F2")
                    self.desktop.key(code,True)
                    GLib.timeout_add(125,lambda:self.desktop.key(code,False) and False)
                before=signature(slot)
                self.ui_call(hotkey)
                if not save_ready(slot,before,28):
                    raise ValueError("No new checkpoint. Game left open.")
            if not current(d):
                raise ValueError("Player changed. Game left open.")
            command("QUIT")
            try:
                try:
                    code=proc.wait(timeout=.45)
                except subprocess.TimeoutExpired:
                    # RetroArch may require a second quit press. Keep the user's
                    # setting and send it only to this verified session's pipe.
                    if proc.poll() is None and current(d) and self.sessions.get(d["game"]) is s:
                        try:
                            command("QUIT")
                        except BrokenPipeError:
                            pass  # The first request may have closed the pipe.
                    code=proc.wait(timeout=8)
                if code!=0:
                    raise ValueError("Exit could not be verified. A recovery copy was kept.")
            except subprocess.TimeoutExpired:
                raise ValueError("Checkpoint saved. Quit in game to finish switching.")
            return True
        finally:
            def finish():
                s["busy"]=False
                self.monitor()
                self.show("hub")
            self.ui_call(finish)

    def monitor(self):
        pid,xid,_=self.desktop.active()
        time_ms=now()
        for key,s in list(self.sessions.items()):
            info=s["info"]
            proc=s["proc"]
            if s.get("busy"):
                continue
            if not proc and pid and xid:
                try:
                    root=Path(self.service.lib.games[key]["path"]).resolve()
                    exe=Path("/proc",str(pid),"exe").resolve(strict=True)
                    if root.is_dir() and exe.is_relative_to(root):
                        s["tracked"]=pid
                        info["detached"]=False
                except (OSError,KeyError):
                    pass
            watched=s.get("tracked")
            end=proc.poll() is not None if proc else not Path("/proc",str(watched)).exists() if watched else time_ms-info["begin"]>90000
            if xid and ((proc and pid==proc.pid) or watched==pid and watched):
                s["xid"]=xid
                s["parked"]=False
                if s["capture"] and time_ms-s["frame"]>8000:
                    s["frame"]=time_ms
                    self.capture(s)
            active=not s["parked"] and not end and bool(pid and (proc and pid==proc.pid or watched==pid))
            if active:
                s["played"]+=min(1500,time_ms-s["updated"])
                info.update(last=time_ms,seconds=s["played"]//1000)
            s["updated"]=time_ms
            if end or time_ms-s["sent"]>4000:
                self.views["hub"].send(session=info,end=end)
                s["sent"]=time_ms
            if end:
                self.sessions.pop(key)
                if proc and proc.returncode==0 and s.get("backup"):
                    self.views["hub"].send(backupGame=info["id"],backupOwner=info["owner"],backupPending=True)
                    threading.Thread(target=self.auto_backup,args=(s["backup"],info["id"],info["owner"]),daemon=True).start()
                if not self.sessions and (proc or watched):
                    self.show("hub")
        return True

    def capture(self,s):
        if WAYLAND or not s["xid"] or not s["capture"] or not s["proc"]:
            return
        try:
            from gi.repository import GdkX11, GdkPixbuf
            if self.desktop.active()[:2]!=(s["proc"].pid,s["xid"]):
                return
            window=GdkX11.X11Window.foreign_new_for_display(Gdk.Display.get_default(),s["xid"])
            w,h=window.get_width(),window.get_height()
            if w<100 or h<100 or w*h>18000000:
                return
            pix=Gdk.pixbuf_get_from_window(window,0,0,w,h)
            if pix and self.desktop.active()[:2]==(s["proc"].pid,s["xid"]):
                slot=self.service.slot(s["info"]["owner"],s["info"]["id"])
                slot.mkdir(parents=True,exist_ok=True)
                tmp=slot/"latest.tmp"
                pix.scale_simple(600,max(1,int(600*h/w)),2).savev(str(tmp),"jpeg",["quality"],["85"])
                if tmp.stat().st_size and GdkPixbuf.Pixbuf.get_file_info(str(tmp))[0]:
                    tmp.replace(slot/"preview.jpg")
                for old in sorted(slot.parent.glob("*/preview.jpg"),key=lambda p:p.stat().st_mtime,reverse=True)[4:]:
                    old.unlink(missing_ok=True)
        except Exception:
            traceback.print_exc()

    def tap(self,key,*modifiers):
        symbols=[Gdk.keyval_from_name(m) for m in modifiers]
        sym=Gdk.unicode_to_keyval(ord(key)) if len(key)==1 else Gdk.keyval_from_name(key)
        for mod in symbols:
            self.desktop.key(mod,True)
        self.desktop.key(sym,True)
        self.desktop.key(sym,False)
        for mod in reversed(symbols):
            self.desktop.key(mod,False)

    def focused(self,event,*args):
        if not event.detail1:
            if event.source==self.last_focus:
                self.last_focus=None
            return
        self.last_focus=event.source
        self.last_focus_at=time.monotonic()

    def after_click(self,when):
        if self.click_at!=when or self.paused or self.board.window.is_visible() or not self.pad_on:
            return False
        self.click_at=0
        pad=self.views.get("pad")
        if pad and pad.window.is_active():
            pad.js("checkEditor()")
            return False
        try:
            focus=self.last_focus
            if focus and self.last_focus_at>=when-.03:
                state=focus.get_state_set()
                if state.contains(self.atspi.StateType.EDITABLE) and state.contains(self.atspi.StateType.FOCUSED):
                    self.open_board(None)
        except Exception:
            pass
        return False

    def open_board(self,editor):
        self.click_at=0
        self.release()
        self.editor=editor
        self.rearm=True
        self.board.set_family(self.pad.status(self.settings.get("family"))["family"])
        self.board.show(self.settings.get("size",100))

    def board_closed(self):
        # A held face button must not turn into a click when returning to the desktop.
        self.click_at=0
        self.rearm=True
        self.editor=None

    def type_key(self,key):
        if self.editor:
            self.editor.js("vibeType("+json.dumps(key)+")")
            return
        if key in ("Space","Backspace","Enter"):
            self.tap({"Space":"space","Backspace":"BackSpace","Enter":"Return"}[key])
            return
        shifted="!@#$%^&*()?_"
        if key.isupper() or key in shifted:
            char=key.lower() if key.isupper() else "1234567890/-"[shifted.index(key)]
            self.tap(char,"Shift_L")
        else:
            self.tap(key)

    def release(self):
        for b in self.buttons:
            self.desktop.mouse(b,False)
        self.buttons.clear()

    def tick(self):
        try:
            self.input()
        except Exception:
            traceback.print_exc()
            self.paused=True
        return True

    def input(self):
        t=time.monotonic()
        dt=min(.04,t-self.last_tick)
        self.last_tick=t
        mask,edge,nav,(x,y,rx,ry)=self.pad.read()
        status=self.pad.status(self.settings.get("family","auto"))
        changed=status!=self.last_pad_status
        self.last_pad_status=status
        if self.pad.changed:
            if self.buttons:
                self.rearm=True
            self.release()
            self.board.erase_at=0
            self.speed_x=self.speed_y=self.wheel=self.combo=self.click_at=0
            self.sticks=False
            self.suppressed=0
        if changed:
            self.board.set_family(status["family"])
        hub=self.views.get("hub")
        pad=self.views.get("pad")
        in_hub=hub and hub.window.is_active() and hub.window.get_visible() and not self.dialog
        if changed or t>=self.last_status:
            self.last_status=t+(.09 if pad and pad.window.get_visible() else 1.5)
            self.active=self.desktop.active()
            if hub:
                hub.send(status=True,desktop=self.desktop.ready and self.pad_on and not self.paused,charge="",pc=-1,
                         network=Gio.NetworkMonitor.get_default().get_network_available(),**status)
        pid,_,fullscreen=self.active
        playing=any(not s["parked"] and (not pid or not s["proc"] or pid==s["proc"].pid) for s in self.sessions.values())
        if pid and pid!=os.getpid() and not playing:
            try:
                current=Path("/proc",str(pid),"comm").read_text().strip().lower()
                playing=any(current.startswith(p.lower()) for p in CAT["gameProcesses"])
            except OSError:
                pass
        game=bool((playing and self.settings.get("guard",True)) or
                  (fullscreen and self.settings.get("fullscreen",True) and pid!=os.getpid()))
        if pad and pad.window.get_visible() and (changed or t>=self.focus_time):
            self.focus_time=t+.09
            pad.send(status=True,paused=self.paused,game=game,typing=self.board.window.is_visible(),
                     battery="" if self.desktop.ready else "Connect desktop for global controls",x=x,y=-y,rx=rx,ry=-ry,**status)
        if not status["connected"]:
            if self.pad.changed and self.board.window.is_visible():
                self.board.hide()
            self.rearm=True
            self.click_at=0
            self.release()
            return
        if getattr(self,"rearm",False):
            self.rearm=bool(mask or nav)
            self.release()
            return
        if mask&192==192:
            if not self.sticks:
                self.release()
                self.board.hide()
                for s in self.sessions.values():
                    if not s["parked"] and (not pid or s["proc"] and s["proc"].pid==pid or s.get("tracked")==pid):
                        self.capture(s)
                        s["parked"]=True
                        if pid and not s["info"].get("detached"):
                            s["info"]["last"]=now()
                        hub.send(session=s["info"],parked=True)
                self.show("hub")
            self.sticks=True
            self.rearm=True
            return
        self.sticks=False
        if mask&48==48:
            if not self.combo:
                self.combo=t
            if self.combo>0 and t-self.combo>.62:
                self.paused=not self.paused
                self.combo=-1
                self.rearm=True
                self.release()
            return
        self.combo=0
        if self.board.window.is_visible():
            self.release()
            self.board.input(edge,mask,t)
            return
        if in_hub:
            self.release()
            for bit,key in NAMES.items():
                if edge&bit:
                    hub.send(key=key)
            return
        if self.dialog and (not self.desktop.ready or self.paused or not self.pad_on):
            if edge&8192:
                self.dialog.response(Gtk.ResponseType.CANCEL)
            elif edge&16 and isinstance(self.dialog,Gtk.FileChooserDialog):
                self.dialog.response(Gtk.ResponseType.OK)
            else:
                for bit,key in [(1,"Up"),(2,"Down"),(4,"Left"),(8,"Right"),(4096,"Return"),(512,"Tab"),(256,"ISO_Left_Tab")]:
                    if edge&bit:
                        ev=Gdk.Event.new(Gdk.EventType.KEY_PRESS)
                        ev.keyval=Gdk.keyval_from_name(key)
                        ev.window=self.dialog.get_window()
                        ev.state=Gdk.ModifierType.SHIFT_MASK if bit==256 else Gdk.ModifierType(0)
                        self.dialog.propagate_key_event(ev)
            return
        if pad and pad.window.is_active() and isinstance(self.desktop,Portal) and not self.desktop.ready and edge&4096:
            self.desktop.connect(self.alert)
            return
        if not self.pad_on or self.paused or game or not self.desktop.ready:
            self.click_at=0
            self.suppressed=mask
            self.release()
            return
        if getattr(self,"suppressed",0)&mask:
            self.release()
            return
        self.suppressed=0
        if edge&16384:
            self.open_board(pad if pad and pad.window.is_active() else None)
            return
        dead=min(.85,max(.05,self.settings.get("dead",21)*.01))
        def axis(value):
            return (1 if value>=0 else -1)*max(0,(abs(value)-dead)/(1-dead))**1.65
        speed=self.settings.get("speed",1150)*dt*(.26 if mask&65536 else 1)
        self.speed_x+=axis(x)*speed
        self.speed_y+=axis(y)*speed
        dx,dy=int(self.speed_x),int(self.speed_y)
        self.speed_x-=dx
        self.speed_y-=dy
        if dx or dy:
            self.desktop.move(dx,dy)
        self.wheel+=axis(ry)*dt*self.settings.get("scroll",14)
        if abs(self.wheel)>=1:
            direction=1 if self.wheel>0 else -1
            self.desktop.scroll(direction)
            self.wheel-=direction
        for b,bit in ((1,4096|131072),(3,8192)):
            down=bool(mask&bit)
            if down!=(b in self.buttons):
                self.desktop.mouse(b,down)
                if down:
                    self.buttons.add(b)
                    if b==1 and self.settings.get("auto",True):
                        self.click_at=t
                        GLib.timeout_add(240,self.after_click,t)
                else:
                    self.buttons.discard(b)
        for bit,key in [(1,"Up"),(2,"Down"),(4,"Left"),(8,"Right"),(16,"Return"),(32,"Tab"),
                        (256,"Tab"),(512,"Tab"),(32768,"Super_L")]:
            if edge&bit and (bit>8 or mask&bit):
                self.tap(key,*(["Shift_L"] if bit==256 else ["Alt_L"] if bit==32 else []))


if __name__=="__main__":
    os.umask(0o077)
    raise SystemExit(Vibe().run(sys.argv))
