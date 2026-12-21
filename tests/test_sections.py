"""Build the Release CLI first. No OpenGL context is needed for these tests."""
import json
from pathlib import Path
import shutil
import subprocess
import unittest
import uuid

from PIL import Image, ImageChops

ROOT = Path(__file__).resolve().parents[1]
CLI = ROOT / 'src/TotalFractal.Cli/bin/Release/net8.0-windows/tfractal.exe'
RECIPES = ROOT / 'examples/sections'


class Sections(unittest.TestCase):
    def setUp(self):
        self.work = ROOT / 'runs' / ('section-test-' + uuid.uuid4().hex)
        self.work.mkdir(parents=True)
        self.addCleanup(shutil.rmtree, self.work)

    def cli(self, *args, status=0):
        proc = subprocess.run([CLI, 'section', *args], cwd=self.work, text=True,
                              capture_output=True, timeout=60)
        log = proc.stdout + proc.stderr
        self.assertEqual(proc.returncode, status, log)
        return log

    def image(self, name):
        with Image.open(self.work/name) as image:
            rgb = image.convert('RGB')
            self.assertIsNotNone(rgb.getbbox())
            return rgb

    def test_examples(self):
        files = list(RECIPES.rglob('*.section.json'))
        self.assertTrue(files)
        for file in files:
            with self.subTest(file=file):
                self.cli(file, '--check')
        self.assertFalse(list(self.work.iterdir()))

    def test_evolution_catalogue(self):
        sweeps = {p.name: json.loads(p.read_text(encoding='utf-8'))
                  for p in (RECIPES/'evolution').glob('*.section.json')}
        self.assertEqual(set(sweeps), {p.name for p in RECIPES.glob('*.section.json')})
        long_takes = {'Glass Orrery', 'Dragonfly', 'Silk Curtain', 'Moon Gates'}
        for filename, r in sweeps.items():
            with self.subTest(file=filename):
                self.assertEqual(r['motion'], 'linear')
                self.assertEqual(r.get('rock', 0), 0)
                self.assertTrue(any(k in r['to'] and r['to'][k] != r.get(k, 0)
                                    for k in ('jacobi','mu','third','launchPitch','launchYaw')))
                self.assertFalse({'level','heading','maxSpeed'} & r['to'].keys())
                if r['axes'].count(',') == 2:
                    self.assertTrue(any(k in r['to'] and r['to'][k] != r.get(k, 0)
                                        for k in ('pitch','yaw')))
                self.assertEqual(r['frames']/r['fps'], 14 if r['name'] in long_takes else 6)

    def test_validation(self):
        for args in (['--jacobi', '3.2'], ['--event', 'z'], ['--frames', '0'],
                     ['--axes', 'x,nope'], ['--to-heading', '30'], ['--guard', '0'],
                     ['--view', '1,0,0,1'], ['--event', 'x-max', '--heading', '90'],
                     ['--system', 'square', '--mu', '.2'], ['--to-jacobi', '2'],
                     ['--typo'], ['--axes','x,dx','--to-yaw','90'], ['--window','2'],
                     ['--fan','1'], ['--to-launch-pitch','2'], ['--launch-pitch','4'],
                     ['--window','-1'], ['--fan','361','--orbits','3']):
            self.cli(*args, '--check', status=2)
        (self.work/'bad.json').write_text('{"badKey":0}')
        self.cli('bad.json', '--check', status=2)

    def test_cache_and_roundtrip(self):
        args = ['--width','300','--height','180','--time','500','--cache','cache']
        log = self.cli(*args, '--save-recipe','a.json','--out','a.png')
        self.assertIn('peak |dC|', log)
        self.assertEqual(self.image('a.png').size, (300,180))
        self.assertIn('reused', self.cli('a.json','--cache','cache','--out','b.png'))
        self.assertIsNone(ImageChops.difference(self.image('a.png'),self.image('b.png')).getbbox())
        self.assertIn('reused',self.cli(*args,'--palette','rose','--out','c.png'))
        self.assertNotIn('reused',self.cli(*args,'--level','.01','--out','d.png'))
        self.assertEqual(len(list((self.work/'cache').glob('*.hits'))),2)
        self.assertEqual(json.loads((self.work/'a.json').read_text())['time'],500)

    def test_successive_returns_never_join_flights(self):
        args = ['--width','260','--height','160','--event','y','--direction','up',
                '--time','250','--orbits','4','--view','-1.3,1.3,-1.3,1.3']
        def render(axes):
            log=self.cli(*args,'--axes',axes,'--out','hit.png')
            return int(log.split(' plotted points')[0].split()[-1])
        self.assertEqual(render('x,x')-render('x,next.x'),4)
        self.assertEqual(render('x,x')-render('x,next2.x'),8)

    def test_window_reuses_physical_samples_and_keeps_absolute_time(self):
        args = ['--width','280','--height','160','--frames','11','--time','90',
                '--to-launch-yaw','26','--window','2','--cache','cache']
        self.cli(*args, '--workers','4','--out','seq')
        self.assertEqual(len(list((self.work/'cache').glob('*.hits'))), 11)
        log = self.cli(*args, '--workers','1','--start','3','--end','10','--every','3','--out','fragment')
        self.assertIn('reused', log)
        for i in [3,6,9]:
            frame = f'frame_{i:05}.png'
            self.assertIsNone(ImageChops.difference(self.image('seq/'+frame),
                              self.image('fragment/'+frame)).getbbox())
        self.cli(*args,'--frame','9','--out','single.png')
        self.assertIsNone(ImageChops.difference(self.image('seq/frame_00009.png'),
                          self.image('single.png')).getbbox())
        self.assertIsNotNone(ImageChops.difference(self.image('seq/frame_00000.png'),
                             self.image('seq/frame_00010.png')).getbbox())

    def test_launch_angles_and_fan(self):
        args = ['--width','280','--height','160','--time','130','--dimensions','3',
                '--initial','.5,0,.03,1,1,.25','--orbits','8','--fan','10',
                '--launch-pitch','-6','--to-launch-pitch','6','--frames','5']
        self.cli(*args, '--frame','4','--out','last.png')
        self.cli(*args[:-4], '--frames','1','--out','first.png')
        self.cli(*args[:-6], '--launch-pitch','6','--out','target.png')
        self.assertIsNone(ImageChops.difference(self.image('target.png'),self.image('last.png')).getbbox())
        self.assertIsNotNone(ImageChops.difference(self.image('first.png'),self.image('last.png')).getbbox())

    def test_quarter_turn_fans(self):
        args = ['--system','square','--jacobi','3.345','--dimensions','3','--event','speed-min',
                '--axes','x,y','--color','t','--palette','white','--view','-1,1,-1,1',
                '--width','256','--height','256','--time','6','--initial','.25,.25,.02,1,0,.2',
                '--launch','corners','--fan','360']
        self.cli(*args,'--orbits','9','--check',status=2)
        self.cli(*args,'--orbits','32','--out','four.png')
        cloud = self.image('four.png').convert('L')
        for box in [(0,0,128,128),(128,0,256,128),(0,128,128,256),(128,128,256,256)]:
            self.assertIsNotNone(cloud.crop(box).getbbox())

    def test_sweep_matches_separate_still(self):
        for event, axes, change, view in [('x','dx,dy','--to-level','-8,8,-4,6'),
                ('x-max','along,next.along,next2.along','--to-heading','-1.5,1.5,-1.5,1.5')]:
            args=['--width','240','--height','160','--time','600','--event',event,
                  '--axes',axes,'--frames','5',change,'.2','--view',view]
            self.cli(*args,'--out',event)
            self.cli(*args,'--frame','3','--out','single.png')
            self.assertIsNone(ImageChops.difference(self.image('single.png'),
                              self.image(event+'/frame_00003.png')).getbbox())
            self.assertIsNotNone(ImageChops.difference(self.image('single.png'),
                                 self.image(event+'/frame_00000.png')).getbbox())

    @unittest.skipUnless(shutil.which('ffmpeg'), 'FFmpeg needed for video')
    def test_energy_sweep_poster(self):
        args = ['--width','320','--height','180','--time','80','--orbits','8',
                '--frames','5','--to-jacobi','3.26','--poster-frame','3','--cache','cache']
        self.cli(*args, '--video','sweep.mp4','--poster','poster.png')
        self.assertGreater((self.work/'sweep.mp4').stat().st_size, 0)
        self.cli(*args, '--frame','3','--out','still.png')
        self.assertIsNone(ImageChops.difference(self.image('poster.png'), self.image('still.png')).getbbox())
        self.cli(*args, '--frame','0','--out','initial.png')
        self.assertIsNotNone(ImageChops.difference(self.image('poster.png'), self.image('initial.png')).getbbox())
        self.assertFalse(list((self.work/'cache').glob('*.hits')))

    def test_spatial_models(self):
        for model in ('triangle','square'):
            args=['--system',model,'--dimensions','3','--event','z','--direction','up',
                  '--axes','x,y,dz','--color','dz','--jacobi','3.37','--orbits','12',
                  '--view','-1.2,1.2,-1.2,1.2','--width','240','--height','180',
                  '--seed','1','--time','40']
            self.cli(*args,'--workers','1','--out','one.png')
            self.cli(*args,'--workers','3','--out','many.png')
            self.assertIsNone(ImageChops.difference(self.image('one.png'),self.image('many.png')).getbbox())

    def test_guard_does_not_publish_partial_flight(self):
        log=self.cli('--time','1200','--guard','.4','--out','rejected.png',status=2)
        self.assertIn('No complete orbit',log)
        self.assertFalse((self.work/'rejected.png').exists())


if __name__ == '__main__':
    unittest.main()
