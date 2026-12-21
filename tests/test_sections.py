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
        files = list(RECIPES.glob('*.section.json'))
        self.assertTrue(files)
        for file in files:
            with self.subTest(file=file):
                self.cli(file, '--check')
        self.assertFalse(list(self.work.iterdir()))

    def test_validation(self):
        for args in (['--jacobi', '3.2'], ['--event', 'z'], ['--frames', '0'],
                     ['--axes', 'x,nope'], ['--to-heading', '30'], ['--guard', '0'],
                     ['--view', '1,0,0,1'], ['--event', 'x-max', '--heading', '90'],
                     ['--system', 'square', '--mu', '.2'], ['--to-jacobi', '2'],
                     ['--typo'], ['--axes','x,dx','--to-yaw','90']):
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
