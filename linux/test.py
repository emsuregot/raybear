import os,tempfile,unittest
from pathlib import Path
from unittest.mock import Mock
import raybear as r
from core import *

class Checks(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        r.DIR = Path(tmp.name)
        r.FILE = r.DIR/'settings.json'
        self.app = r.Launcher()
        self.app.toast = Mock()
        self.app.hide = Mock()
        self.app.cfg = r.config()

    def test_settings(self):
        self.assertFalse(any(self.app.cfg[k] for k in r.OPTIONS))
        r.save(dict(r.DEFAULT,prefix='!'))
        self.assertEqual(r.config()['prefix'],'!')
        r.save(dict(r.DEFAULT,prefix=''))
        self.assertRaises(ValueError,r.config)

    def test_themes(self):
        self.assertEqual(len(r.themes()),7)
        for n in r.themes():
            r.Gtk.CssProvider().load_from_data(r.style(dict(r.DEFAULT,theme=n)))

    def test_search(self):
        self.assertLess(score('firefx','Firefox'),10)
        self.assertEqual(score('firefox','Firefox'),0)
        a,b=Mock(),Mock()
        a.get_id.return_value='a'
        b.get_id.return_value='b'
        data=[('Firefox','',a),('Discord','',b)]
        self.assertEqual(search(data,'',{'a':2})[0][2],'Firefox')
        self.assertEqual(search(data,'dis',{'a':2})[0][2],'Discord')

    def test_catalog(self):
        names=[a.casefold() for a,b,c in r.apps()]
        self.assertEqual(len(names),len(set(names)))

    def test_durations(self):
        self.assertEqual(seconds('15m'),900)
        for t in ['0m','-1s','900h','1','bad']:
            self.assertRaises(ValueError,seconds,t)
        self.assertEqual(phases(['auto'])[-1],('Long break',900))
        self.assertEqual(len(phases(['auto'])),8)
        self.assertEqual(phases(['50m','10m'])[1],('Break',600))

    def test_commands(self):
        a=self.app
        a.add=Mock()
        a.foot=Mock()
        a.commands('pomo auto')
        self.assertEqual(a.add.call_args.args[0],'.pomo auto')
        a.add.call_args.args[2]()
        self.assertEqual(len(a.pomo),8)
        a.pomodoro('stop')

    def test_timers(self):
        a=self.app
        a.pomodoro('auto 1s 1s 1s')
        a.pomodoro('pause')
        self.assertTrue(a.paused)
        a.pomodoro('resume')
        a.remind('1s Water')
        a.remind('10s Other')
        a.draw=Mock()
        a.cancel(max(a.timers))
        loop=r.GLib.MainLoop()
        r.GLib.timeout_add(1300,lambda:loop.quit())
        loop.run()
        self.assertFalse(a.timers)
        a.toast.assert_any_call('Reminder','Water','reminder')
        self.assertEqual(a.pomo[0][0],'Short break')
        a.pomodoro('stop')
        self.assertIsNone(a.pomo)

    def test_links(self):
        self.assertEqual(link('https://example.org/?q={query}','a & b'),'https://example.org/?q=a+%26+b')
        self.assertRaises(ValueError,link,'file:///home','')

if __name__=='__main__':
    unittest.main()
