#!/usr/bin/python3
import gi
gi.require_version('Gtk','3.0')
gi.require_version('Gdk','3.0')
from gi.repository import Gdk,Gio,GLib,Gtk,Pango
import sys, json, shutil, subprocess, time, math
from pathlib import Path
from core import search,seconds,phases,palette,link

BASE = Path(__file__).resolve().parent
HOME = Path(GLib.get_user_config_dir())
DIR = HOME/'raybear'
FILE = DIR/'settings.json'
AUTO = HOME/'autostart'/'raybear.desktop'
DEFAULT = dict(prefix='.', theme='Sage', sounds=False, ranking=False, usage={},
               links={},compact=False,media=False)
OPTIONS = {'sounds':'Sounds','ranking':'Remember frequently used apps',
           'compact':'Compact rows','media':'Media controls'}
STYLE = """
window, box, list, row, entry, label, image {background:transparent;color:@text;}
window {background:@background;border:1px solid @border;}
entry {font-size:17px;padding:12px 15px;border:none;box-shadow:none;caret-color:@accent;}
row {padding:PADpx 13px;margin:1px 7px;border-radius:8px;}
row:selected, row:hover {background:@selection;}
label {font-size:14px;}
#meta {color:@muted;font-size:12px;}
#foot {color:@muted;border-top:1px solid @border;padding:10px 16px;font-size:12px;}
#badge {color:@accent;font-weight:bold;}
#toast {padding:14px 18px;}
* {font-family:"FONT",monospace;}
"""

def save(data):
    tmp = FILE.with_suffix('.new')
    tmp.write_text(json.dumps(data,indent=2,ensure_ascii=False))
    tmp.replace(FILE)

def config():
    DIR.mkdir(mode=0o700,parents=True,exist_ok=True)
    (DIR/'themes').mkdir(exist_ok=True)
    if not FILE.exists():
        save(DEFAULT)
    d = {**DEFAULT,**json.loads(FILE.read_text())}
    if not isinstance(d['prefix'],str) or not d['prefix'].strip() or any(
            c.isspace() for c in d['prefix']):
        raise ValueError('Choose a prefix without spaces')
    if not isinstance(d['theme'],str) or not isinstance(d['links'],dict):
        raise ValueError('Check theme and links in settings.json')
    if not all(isinstance(k,str) and isinstance(v,str) for k,v in d['links'].items()):
        raise ValueError('Use link names and addresses in quotes')
    if not isinstance(d['usage'],dict) or not all(type(i)==int for i in d['usage'].values()):
        raise ValueError('Invalid usage counts')
    return d

def apps():
    result = {}
    for a in Gio.AppInfo.get_all():
        if a.should_show() and a.get_id():
            n = a.get_display_name()
            result.setdefault(n.casefold(), (n, a.get_executable() or '', a))
    return list(result.values())

def themes():
    return {f.stem:f for p in (BASE/'samples',DIR/'themes') for f in p.glob('*.css')}

def style(d):
    base = (BASE/'samples/Sage.css').read_text()
    path = themes().get(d['theme'])
    colors,font = palette(base+'\n'+(path.read_text() if path else ''))
    css = STYLE.replace('PAD','5' if d['compact'] else '9').replace('FONT',font)
    for key,value in colors.items():
        css = css.replace('@'+key,value)
    return css.encode()

def monitor():
    display = Gdk.Display.get_default()
    pointer = display.get_default_seat().get_pointer()
    _,x,y = pointer.get_position()
    return display.get_monitor_at_point(x,y).get_workarea()

def label(text,name=None):
    w = Gtk.Label(label=text,xalign=0)
    w.set_ellipsize(Pango.EllipsizeMode.END)
    if name:
        w.set_name(name)
    return w

class Launcher(Gtk.Application):
    def __init__(self):
        super().__init__(application_id='blog.jeffnet.Raybear',flags=Gio.ApplicationFlags.HANDLES_COMMAND_LINE)
        self.timers = {}
        self.queue = []
        self.pomo = None
        self.mode = ''
        self.cfg = DEFAULT.copy()
        self.error = ''
        self.popup = None
        for option in ('background','quit'):
            self.add_main_option(option,0,GLib.OptionFlags.NONE,GLib.OptionArg.NONE,option,None)

    def do_startup(self):
        Gtk.Application.do_startup(self)
        self.hold()
        self.reload()
        self.win = Gtk.ApplicationWindow(application=self,title='Raybear',decorated=False,
                                         resizable=False,skip_taskbar_hint=True)
        self.win.set_keep_above(True)
        self.win.set_position(Gtk.WindowPosition.NONE)
        self.win.set_icon_from_file(str(BASE/'raybear.png'))
        box = Gtk.Box(orientation=Gtk.Orientation.VERTICAL)
        self.win.add(box)
        self.entry = Gtk.Entry(placeholder_text='Search apps',has_frame=False)
        self.entry.set_icon_from_icon_name(Gtk.EntryIconPosition.PRIMARY,'system-search-symbolic')
        self.rows = Gtk.ListBox()
        self.rows.set_selection_mode(Gtk.SelectionMode.SINGLE)
        self.foot = label('','foot')
        for w in (self.entry,self.rows,self.foot):
            box.pack_start(w,False,False,0)
        self.entry.connect('key-press-event',self.key)
        self.entry.connect('changed',lambda *_:self.draw())
        self.entry.connect('activate',lambda *_:self.run_row(self.rows.get_selected_row()))
        self.rows.connect('row-activated',lambda _,r:self.run_row(r))
        self.rows.set_can_focus(False)
        self.win.connect('delete-event',self.hide)
        self.win.connect('focus-out-event',self.hide)
        self.catalog = apps()
        self.monitor = Gio.AppInfoMonitor.get()
        self.monitor.connect('changed',self.refresh)

    def refresh(self,*_):
        self.catalog = apps()
        if self.win.get_visible():
            self.draw()

    def reload(self):
        try:
            d = config()
            provider = Gtk.CssProvider()
            provider.load_from_data(style(d))
            screen = Gdk.Screen.get_default()
            if hasattr(self,'provider'):
                Gtk.StyleContext.remove_provider_for_screen(screen,self.provider)
            Gtk.StyleContext.add_provider_for_screen(screen,provider,800)
            self.provider = provider
            self.cfg = d
            self.error = ''
        except Exception as exc:
            self.error = 'Fix settings.json or CSS · '+str(exc)

    def do_command_line(self,cmd):
        args = cmd.get_arguments()[1:]
        opts = cmd.get_options_dict()
        if '--quit' in args or opts.contains('quit'):
            self.quit()
        elif '--background' not in args and not opts.contains('background'):
            if self.win.get_visible():
                self.hide()
            else:
                self.reload()
                self.mode = ''
                self.entry.set_text('')
                self.draw()
                area = monitor()
                width = max(270,min(720,area.width-48))
                self.win.set_size_request(width,-1)
                self.win.move(area.x+(area.width-width)//2,area.y+max(8,area.height//6))
                self.win.show_all()
                self.win.present()
                self.entry.grab_focus()
        return 0

    def hide(self,*_):
        self.win.hide()
        return True

    def key(self,w,event):
        k = event.keyval
        if k == Gdk.KEY_Escape:
            if self.mode:
                self.switch('')
            else:
                self.hide()
        elif k in (Gdk.KEY_Down,Gdk.KEY_Up):
            r = self.rows.get_selected_row()
            if r:
                i = (r.get_index()+(1 if k==Gdk.KEY_Down else -1)) % len(self.rows.get_children())
                self.rows.select_row(self.rows.get_row_at_index(i))
        else:
            return False
        return True

    def switch(self,mode):
        self.mode = mode
        self.entry.set_text('')
        self.draw()
        self.entry.grab_focus()

    def add(self,title,meta,action,icon='go-next-symbolic'):
        row = Gtk.ListBoxRow()
        row.set_can_focus(False)
        row.action = action
        box = Gtk.Box(spacing=13)
        image = Gtk.Image.new_from_icon_name(icon,Gtk.IconSize.LARGE_TOOLBAR) if isinstance(icon,str) else Gtk.Image.new_from_gicon(icon,Gtk.IconSize.LARGE_TOOLBAR)
        image.set_pixel_size(21)
        box.pack_start(image,False,False,0)
        box.pack_start(label(title),True,True,0)
        tag = label(meta,'meta')
        tag.set_max_width_chars(22)
        box.pack_end(tag,False,False,0)
        row.add(box)
        self.rows.add(row)

    def run_row(self,row):
        if row is None:
            return
        try:
            row.action()
        except Exception as exc:
            self.foot.set_text(str(exc))
        self.entry.grab_focus()

    def launch(self,app):
        app.launch([],None)
        if self.cfg['ranking'] and not self.error:
            counts = self.cfg['usage']
            counts[app.get_id()] = counts.get(app.get_id(),0)+1
            save(self.cfg)
        self.hide()

    def url(self,url):
        Gio.AppInfo.launch_default_for_uri(url,None)
        self.hide()

    def sound(self,name):
        if self.cfg['sounds'] and shutil.which('paplay'):
            subprocess.Popen(['paplay',str(BASE/(name+'.wav'))])

    def setting(self,key,val):
        if self.error:
            raise ValueError(self.error)
        if key=='startup':
            if val:
                AUTO.parent.mkdir(exist_ok=True,parents=True)
                AUTO.write_text('[Desktop Entry]\nType=Application\nName=Raybear\nExec=/usr/bin/raybear --background\n')
            else:
                AUTO.unlink(missing_ok=True)
        else:
            self.cfg[key] = val
            if key=='ranking' and not val:
                self.cfg['usage'] = {}
            save(self.cfg)
        self.reload()
        self.sound('toggle-on' if val else 'toggle-off')
        self.draw()

    def draw(self):
        for row in self.rows.get_children():
            row.destroy()
        q = self.entry.get_text().strip()
        def fill_prefix():
            self.entry.set_text(self.cfg['prefix'])
            self.entry.set_position(-1)
        d = self.cfg
        p = d['prefix']
        self.entry.set_placeholder_text(self.mode or 'Search apps')
        self.foot.set_text(self.error or ('Esc  Back' if self.mode else f'{p}  Commands      ↑ ↓  Select      Enter  Open      Esc  Hide'))
        if self.mode=='Timers':
            if self.pomo:
                self.add(self.status(),'Manage',lambda:self.manage())
            for tid,(due,body) in sorted(self.timers.items(),key=lambda item:item[1][0])[:7]:
                self.add(body,f'{max(0,math.ceil(due-time.monotonic()))}s · Cancel',lambda t=tid:self.cancel(t))
            self.foot.set_text('Esc  Back     Countdown at time of opening' if self.timers or self.pomo else 'No active timers · Esc  Back')
        elif self.mode=='Quit':
            self.add('Keep timers running','Back',lambda:self.switch(''))
            self.add('Cancel all timers and quit','Quit',self.quit)
        elif self.mode=='Settings':
            for k,name in {**OPTIONS,'startup':'Launch at sign-in'}.items():
                v = AUTO.exists() if k=='startup' else d[k]
                if q.casefold() in name.casefold():
                    self.add(name,'On' if v else 'Off',lambda a=k,b=v:self.setting(a,not b),'preferences-system-symbolic')
            for title,meta,fn in [('Themes',d['theme'],lambda:self.switch('Themes')),
                                  ('Edit settings.json','Prefix & links',lambda:self.url(FILE.as_uri())),
                                  ('About Raybear','Website',lambda:self.url('https://notes.jeffnet.blog/raybear'))]:
                if q.casefold() in title.casefold():
                    self.add(title,meta,fn)
        elif self.mode=='Themes':
            for name in sorted(n for n in themes() if q.casefold() in n.casefold())[:7]:
                self.add(name,'Selected' if d['theme']==name else 'Theme',lambda n=name:self.setting('theme',n))
            self.add('Open themes folder','CSS',lambda:self.url((DIR/'themes').as_uri()))
        elif q.startswith(p):
            self.commands(q[len(p):].lstrip())
        else:
            if q and 'settings'.startswith(q.casefold()):
                self.add('Raybear settings','Settings',lambda:self.switch('Settings'),'preferences-system-symbolic')
            if q and 'keybinds'.startswith(q.casefold()):
                self.add('Keybinds','Commands',lambda:fill_prefix())
            for _,_,n,a in search(self.catalog,q,d['usage'] if d['ranking'] else {}):
                self.add(n,'App',lambda app=a:self.launch(app),a.get_icon() or 'application-x-executable')
        self.rows.show_all()
        first = self.rows.get_row_at_index(0)
        if first:
            self.rows.select_row(first)
        elif not self.error:
            self.foot.set_text('No results')
        self.win.queue_resize()

    def commands(self,text):
        p = self.cfg['prefix']
        name,_,arg = text.partition(' ')
        arg = arg.strip()
        def fill(s):
            self.entry.set_text(p+s+' ')
            self.entry.set_position(-1)
        actions = {
          'settings':('Preferences',lambda:self.switch('Settings')),
          'remind':('15m Stretch',lambda:self.remind(arg) if arg else fill('remind')),
          'pomo':('25m focus · 5m break',lambda:self.pomodoro(arg)),
          'pomo auto':('4 rounds · long break',lambda:self.pomodoro('auto')),
          'timers':('Active timers',lambda:self.switch('Timers')),
          'quit':('Stop timers and exit',self.confirm)}
        if self.cfg['media']:
            for act in ['play-pause','next','previous']:
                actions[act] = ('Media',lambda a=act:self.media(a))
        for key,url in self.cfg['links'].items():
            if key and ' ' not in key and key not in actions:
                actions[key] = ('Quick link',lambda t=url,k=key:self.url(link(t,arg)) if arg or '{query}' not in t else fill(k))
        if name=='pomo' and (arg or self.pomo):
            self.foot.set_text('auto   ·   status   ·   pause   ·   resume   ·   stop')
        if arg and name in actions:
            self.add(p+text,actions[name][0],actions[name][1])
            return
        matches = [k for k in actions if k.startswith(text)]
        for key in matches[:8]:
            hint,fn = actions[key]
            self.add(p+key,hint,fn)
        if len(matches)>8:
            self.foot.set_text('Keep typing to narrow commands')

    def media(self,action):
        if not shutil.which('playerctl'):
            raise ValueError('Install playerctl to control music')
        subprocess.Popen(['playerctl',action])
        self.hide()

    def manage(self):
        self.switch("")
        self.entry.set_text(self.cfg["prefix"]+"pomo ")
        self.entry.set_position(-1)

    def confirm(self):
        if self.timers or self.pomo:
            self.switch('Quit')
        else:
            self.quit()

    def toast(self,title,body,sound=None):
        if self.popup and title=='Reminder' and self.last_title!='Reminder':
            GLib.source_remove(self.hide_id)
            self.popup.destroy()
            self.popup = None
        self.queue.append((title,body,sound))
        if self.popup is None:
            self.next_popup()

    def next_popup(self):
        if self.popup:
            self.popup.destroy()
            self.popup = None
        if self.queue:
            title,body,sound = self.queue.pop(0)
            self.last_title = title
            pop = self.popup = Gtk.Window(type=Gtk.WindowType.POPUP)
            pop.set_accept_focus(False)
            pop.set_keep_above(True)
            b = Gtk.Box(spacing=14)
            b.set_name('toast')
            b.pack_start(label(title,'badge'),False,False,0)
            b.pack_start(label(body),True,True,0)
            pop.add(b)
            area = monitor()
            w = min(440,area.width-20)
            pop.set_size_request(w,-1)
            pop.move(area.x+(area.width-w)//2,area.y+14)
            pop.show_all()
            if sound:
                self.sound(sound)
            self.hide_id = GLib.timeout_add(5000,self.next_popup)
        return False

    def remind(self,arg):
        duration,_,text = arg.partition(' ')
        interval = seconds(duration)
        body = text.strip() or duration+' timer finished'
        def finish():
            self.timers.pop(tid,None)
            self.toast('Reminder',body,'reminder')
            if self.mode=='Timers':
                self.draw()
            return False
        tid = GLib.timeout_add(interval*1000,finish)
        self.timers[tid] = (time.monotonic()+interval,body)
        self.hide()
        self.toast('Reminder set',arg)

    def cancel(self,tid):
        GLib.source_remove(tid)
        self.timers.pop(tid)
        self.draw()

    def remaining(self):
        return self.left if self.paused else max(0,math.ceil(self.until-time.monotonic()))

    def pomodoro(self,arg):
        if arg in ('stop','pause','resume','status'):
            if not self.pomo:
                raise ValueError('No active Pomodoro')
            if arg=='stop':
                if not self.paused:
                    GLib.source_remove(self.pid)
                self.pomo = None
                self.toast('Pomodoro','Stopped')
            elif arg=='pause' and not self.paused:
                self.left = self.remaining()
                GLib.source_remove(self.pid)
                self.paused = True
                self.toast('Paused',self.pomo[0][0])
            elif arg=='resume' and self.paused:
                self.schedule(self.left)
            else:
                self.foot.set_text(self.status())
                return
        else:
            if self.pomo:
                raise ValueError(self.status()+' · use pomo stop to reset')
            self.pomo = phases(arg.split())
            self.schedule(self.pomo[0][1])
        self.hide()

    def status(self):
        m,s = divmod(self.remaining(),60)
        return f'{self.pomo[0][0]} · {m:02}:{s:02}'+(' · Paused' if self.paused else '')

    def schedule(self,interval):
        self.paused = False
        self.until = time.monotonic()+interval
        self.pid = GLib.timeout_add(max(1,interval*1000),self.advance)
        name = self.pomo[0][0]
        self.toast('Pomodoro',self.status(),'pomodoro-start' if name.startswith('Focus') else 'pomodoro-end')

    def advance(self):
        self.pomo.pop(0)
        if self.pomo:
            self.schedule(self.pomo[0][1])
        else:
            self.pomo = None
            self.toast('Pomodoro','Session complete','pomodoro-end')
        if self.mode=='Timers':
            self.draw()
        return False

if __name__=='__main__':
    sys.exit(Launcher().run(sys.argv))
