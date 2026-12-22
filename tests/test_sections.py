"""Build the Release CLI first. No OpenGL context is needed for these tests."""
import json
import math
from pathlib import Path
import shutil
import subprocess
import sys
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
                     ['--window','-1'], ['--fan','361','--orbits','3'], ['--blend','unknown'],
                     ['--samples','4'], ['--interlace'], ['--retries','65'],
                     ['--retries','1','--initial','.5,0,0,1,1,0'],
                     ['--retries','20','--orbits','1000','--seed','2147480000'],
                     ['--frames','4','--window','1','--to-launch-yaw','3','--samples','1']):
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

    def test_blending_and_cache(self):
        args = ['--width','280','--height','160','--time','320','--event','y',
                '--axes','x,dx','--view','-1.3,1.3,-4,4','--cache','cache']
        self.cli(*args,'--out','default.png')
        self.cli(*args,'--blend','additive','--out','legacy.png')
        self.assertEqual(self.image('default.png').tobytes(), self.image('legacy.png').tobytes())
        log = self.cli(*args,'--blend','density','--out','density.png','--profile')
        self.assertIn('reused', log)
        self.assertIn('points/frame', log)
        self.assertNotEqual(self.image('density.png').tobytes(), self.image('legacy.png').tobytes())
        # A heat map uses every event even if the unused color would need future events.
        for color in ('x','next2.dt'):
            log = self.cli(*args,'--blend','heat','--palette','ember','--color',color,'--out',color+'.png')
            self.assertIn('reused', log)
        self.assertEqual(self.image('x.png').tobytes(), self.image('next2.dt.png').tobytes())
        self.assertNotEqual(self.image('density.png').tobytes(), self.image('x.png').tobytes())

    def test_coincident_splats_add_weight_before_tone_mapping(self):
        # This fan is narrower than one ulp of the heading. All directions coincide.
        args = ['--width','320','--height','180','--initial','.5,0,0,1,1,0',
                '--time','40','--fan','1e-20','--palette','white','--axes','x,y',
                '--event','speed-min','--view','-1,1,-1,1']
        for blend in ('density','heat'):
            def draw(orbits, gain):
                self.cli(*args,'--blend',blend,'--orbits',str(orbits),'--gain',str(gain),'--out','p.png')
                return self.image('p.png').convert('L')
            dim = draw(2, 1)
            bright = draw(4, 1)
            self.assertGreater(sum(bright.tobytes()), sum(dim.tobytes()))
            # Floating-point addition versus multiplication may round by one code.
            self.assertLessEqual(ImageChops.difference(bright,draw(2, 2)).getextrema()[1], 1)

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

    def test_sweep_sample_grid_and_fractional_frames(self):
        args = ['--width','280','--height','160','--time','85','--window','2',
                '--to-launch-yaw','20','--blend','density','--cache','cache',
                '--orbits','6','--fan','10','--interlace','--retries','2']
        self.cli(*args,'--frames','5','--out','regular')
        log = self.cli(*args,'--frames','13','--samples','5','--out','slow')
        self.assertEqual(log.count('reused'),5)
        self.assertEqual(len(list((self.work/'cache').glob('*.hits'))),5)
        for i in range(5):
            self.assertEqual(self.image(f'regular/frame_{i:05}.png').tobytes(),
                             self.image(f'slow/frame_{3*i:05}.png').tobytes())
        self.cli(*args,'--frames','13','--samples','5','--workers','1','--frame','7','--out','still.png')
        still = self.image('still.png').tobytes()
        self.assertEqual(still, self.image('slow/frame_00007.png').tobytes())
        self.assertNotEqual(still, self.image('slow/frame_00006.png').tobytes())
        self.assertNotEqual(still, self.image('slow/frame_00008.png').tobytes())

    def test_interlaced_seeds_use_different_launch_ids(self):
        args = ['--width','280','--height','160','--time','60','--window','1','--frames','4',
                '--orbits','6','--to-launch-yaw','0','--cache','cache']
        self.cli(*args,'--interlace','--out','interlaced')
        self.assertEqual(len(list((self.work/'cache').glob('*.hits'))),4)
        self.assertNotEqual(self.image('interlaced/frame_00000.png').tobytes(),
                            self.image('interlaced/frame_00003.png').tobytes())

    def test_fit_axes_before_rotation(self):
        # After a quarter turn only depth contributes to screen x, regardless
        # of how the original horizontal coordinate was scaled.
        args = ['--width','300','--height','180','--time','120','--axes','x,dx,dy',
                '--yaw','90','--fit-axes','--blend','density','--cache','cache']
        self.cli(*args,'--view','-1,1,-2,2','--out','one.png')
        self.cli(*args,'--view','-10,10,-2,2','--out','two.png')
        self.assertEqual(self.image('one.png').tobytes(), self.image('two.png').tobytes())

    def test_retries_replace_unsafe_volume_starts(self):
        args = [RECIPES/'extended'/'15-breathing-trinity.section.json',
                '--time','165','--frames','4','--samples','4','--window','1',
                '--guard','.001','--width','256','--height','144']
        log = self.cli(*args,'--out','retried','--workers','1')
        self.assertIn('retries', log)
        self.assertEqual(log.count('completed 6/6'),4)
        self.cli(*args,'--out','parallel','--workers','6')
        for i in range(4):
            self.assertEqual(self.image(f'retried/frame_{i:05}.png').tobytes(),
                             self.image(f'parallel/frame_{i:05}.png').tobytes())

    def test_extended_films(self):
        files = sorted((RECIPES/'extended').glob('*.section.json'))
        self.assertEqual([int(f.name[:2]) for f in files],
                         [1,3,4,5,9,10,11,14,15,17,20,23,24,25,27,30,31,33,34,38,39,40,41,42,43,44])
        for f in files:
            with self.subTest(file=f.name):
                r = json.loads(f.read_text(encoding='utf-8'))
                prev = json.loads((RECIPES/'evolution'/f.name).read_text(encoding='utf-8'))
                self.assertEqual((r['width'],r['height'],r['frames'],r['fps']), (1920,1080,900,30))
                self.assertIn(r['blend'], ('density','heat'))
                self.assertEqual(r['motion'],'linear')
                self.assertEqual(r['orbits'], 6 * (prev['orbits'] if r.get('launch')=='corners' else 1))
                for key in ('jacobi','mu','third','launchPitch','launchYaw'):
                    if key in prev['to']:
                        self.assertGreater(abs(r['to'][key]-r[key]), abs(prev['to'][key]-prev[key]))
                if r['axes'].count(',') == 2:
                    self.assertTrue(r['fitAxes'])
                    self.assertNotEqual(r['yaw'],r['to']['yaw'])
                    self.assertNotEqual(r['zoom'],r['to']['zoom'])
                    self.assertNotIn('pitch',r['to'])

    def test_flight_catalogue(self):
        files = sorted((RECIPES/'flights').glob('*.section.json'))
        self.assertEqual([int(f.name[:2]) for f in files],
                         [1,3,10,11,14,17,23,24,30,31,33,34,38,39,40,42,43,44])
        for file in files:
            with self.subTest(file=file.name):
                r = json.loads(file.read_text(encoding='utf-8'))
                extended = json.loads((RECIPES/'extended'/file.name).read_text(encoding='utf-8'))
                self.assertEqual((r['width'],r['height'],r['frames'],r['fps']), (1920,1080,1200,30))
                self.assertEqual(len(r['axes'].split(',')), 3)
                self.assertEqual(r['axes'].split(',')[:2], extended['axes'].split(',')[:2])
                self.assertEqual(r['event'], extended['event'])
                self.assertEqual(r['motion'], 'linear')
                self.assertNotEqual(r['yaw'], r['to']['yaw'])
                self.assertNotIn('zoom', r['to'])
                camera = r['flight']
                self.assertGreater(camera['from'][2], camera['to'][2])
                self.assertGreater(camera['fade'], 0)
                self.assertGreaterEqual(r['poster'], camera['arrive']*(r['frames']-1))
                self.assertLess(r['poster'], r['frames'])

    def test_flight_gallery_chapters(self):
        recipes = sorted((RECIPES/'flights').glob('*.section.json'))
        for path in recipes:
            for ext in ('.png','.mp4'):
                (self.work/(path.name.split('.')[0]+ext)).touch()
        subprocess.run([sys.executable, RECIPES/'render.py', '--flights', '--index', '--out', self.work],
                       check=True, timeout=30)
        html = (self.work/'index.html').read_text(encoding='utf-8')
        self.assertNotIn('@@', html)
        cards = html.split('<article ')[1:]
        self.assertEqual(len(cards), len(recipes))
        for path, card in zip(recipes, cards):
            with self.subTest(file=path.name):
                r = json.loads(path.read_text(encoding='utf-8'))
                slug = path.name.split('.')[0]
                arrival = math.ceil((r['frames']-1) * r['flight']['arrive']) / r['fps']
                self.assertIn(f'poster="{slug}.png" src="{slug}.mp4"', card)
                self.assertIn('data-seek="0"', card)
                self.assertIn(f'data-seek="{arrival}"', card)

    def test_flight_stop_and_absolute_time(self):
        args = ['--width','320','--height','180','--axes','dx,dy,y','--time','240',
                '--frames','9','--flight','--eye','0,0,1.1','--stop-at','.03,-.01,.5',
                '--fov','79','--arrive','.5','--fade','.7','--blend','density','--cache','cache']
        self.cli(*args,'--out','seq','--save-recipe','flight.json')
        self.assertEqual(json.loads((self.work/'flight.json').read_text())['flight']['to'], [.03,-.01,.5])
        def image(i):
            return self.image(f'seq/frame_{i:05}.png').tobytes()
        self.assertNotEqual(image(0), image(2))
        self.assertNotEqual(image(3), image(4))
        for i in range(5,9):
            self.assertEqual(image(4), image(i))
        for i in (2,7):
            log = self.cli('flight.json','--frame',str(i),'--cache','cache','--out','still.png')
            self.assertIn('reused', log)
            self.assertEqual(image(i), self.image('still.png').tobytes())
        self.cli('flight.json','--to-yaw','135','--start','4','--out','turn')
        self.assertNotEqual(self.image('turn/frame_00004.png').tobytes(),
                            self.image('turn/frame_00008.png').tobytes())

    def test_flight_path(self):
        keys = [
            dict(at=0, eye=[0,0,1.3], yaw=0, pitch=0, roll=0),
            dict(at=.25, eye=[-.1,.04,.68], yaw=36, pitch=-16, roll=11),
            dict(at=1, eye=[.15,.02,.4], yaw=110, pitch=20, roll=4),
        ]
        def save(path):
            recipe = dict(width=320, height=180, time=240, frames=9,
                          axes='dx,dy,y', flight=dict(path=path))
            (self.work/'path.json').write_text(json.dumps(recipe))
        save(keys)
        self.cli('path.json','--out','seq','--cache','cache')
        def frame(i):
            return self.image(f'seq/frame_{i:05}.png').tobytes()
        # A saved key must match a standalone static camera at the same pose.
        for i,k in zip([0,2,8],keys):
            self.cli('--axes','dx,dy,y','--time','240','--width','320','--height','180',
                     '--eye',','.join(map(str,k['eye'])),'--yaw',str(k['yaw']),
                     '--pitch',str(k['pitch']),'--roll',str(k['roll']),'--out','key.png')
            self.assertEqual(frame(i),self.image('key.png').tobytes())
        self.cli('path.json','--frame','5','--cache','cache','--out','mid.png')
        self.assertEqual(frame(5),self.image('mid.png').tobytes())
        self.assertEqual(len({frame(i) for i in range(9)}),9)
        for invalid in [[], keys[:1], keys[1:], keys[:2], [keys[0],None,keys[2]],
                        [keys[0],keys[0],keys[2]], [keys[0],dict(at=.6,eye=[0,0]),keys[2]]]:
            save(invalid)
            self.cli('path.json','--check',status=2)

    def test_perspective_scale_fade_and_clipping(self):
        # All events lie on x=0. At half a view height a 90° lens frames exactly one view height.
        args = ['--width','320','--height','180','--axes','dx,dy,x','--event','x',
                '--fit-axes','--palette','white','--time','240','--cache','cache']
        def draw(*camera):
            self.cli(*args,*camera,'--out','still.png')
            return self.image('still.png').tobytes()
        lens = ['--eye','0,0,.5','--fov','90']
        self.assertEqual(draw(), draw(*lens))
        self.assertEqual(draw('--zoom','2'), draw(*lens,'--depth-center','-2.15'))
        for blend in ('density','heat','additive'):
            bright = draw(*lens,'--blend',blend)
            dark = draw(*lens,'--blend',blend,'--fade','.5')
            self.assertGreater(sum(bright), sum(dark))
        for z in ('0','-1'):
            log = self.cli(*args,'--eye','0,0,'+z,'--out','behind.png',status=2)
            self.assertIn('No visible points', log)
            self.assertFalse((self.work/'behind.png').exists())

    def test_flight_validation(self):
        self.cli('--flight','--check',status=2)
        for option, value in [('eye','0,1'), ('stop-at','0,0,0,0'), ('fov','180'),
                              ('fov','0'), ('fade','-1'), ('arrive','0'), ('arrive','1.1')]:
            self.cli('--axes','dx,dy,y','--'+option,value,'--check',status=2)
        for flight in ({'from':None}, {'to':[0]}, {'unknown':0}):
            (self.work/'bad.json').write_text(json.dumps({'axes':'dx,dy,y','flight':flight}))
            self.cli('bad.json','--check',status=2)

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

    def test_moving_initial_position(self):
        args = ['--system','triangle','--dimensions','3','--jacobi','3.405',
                '--time','125','--event','speed-min','--axes','z,dx','--color','y',
                '--width','260','--height','160','--view','-.25,.25,-1,1']
        sweep = ['--initial','-.54,0,.02,.31,.38,-.86','--frames','3',
                 '--to-initial-x','-.53','--to-initial-y','.002','--to-initial-z','.03']
        self.cli(*args,*sweep,'--save-recipe','move.json','--out','frames')
        self.cli('move.json','--samples','3','--window','1','--cache','cache','--out','smooth')
        self.assertEqual(len(list((self.work/'cache').glob('*.hits'))),3)
        for i in range(3):
            u = i/2
            initial = f'{-.54+.01*u},{.002*u},{.02+.01*u},.31,.38,-.86'
            self.cli(*args,'--initial',initial,'--out','still.png')
            self.assertEqual(self.image(f'frames/frame_{i:05}.png').tobytes(),
                             self.image('still.png').tobytes())
        # Fixed launch speed implies different Jacobi constants along the segment.
        log = self.cli(*args,*sweep,'--initial-speed','.8','--out','fixed')
        actual = [float(s.split()[0]) for s in log.split('C=')[1:]]
        self.assertEqual(len(actual), 3)
        # Equilateral triangle of unit side with three equal masses.
        h = math.sqrt(3) / 6
        primaries = [(-.5,-h,0),(.5,-h,0),(0,2*h,0)]
        for i, c in enumerate(actual):
            u = i/2
            q = (-.54+.01*u, .002*u, .02+.01*u)
            potential = q[0]**2 + q[1]**2 + sum((2/3)/math.dist(q,p) for p in primaries)
            self.assertAlmostEqual(c, potential - .8**2, delta=1e-8)
        for invalid in (['--to-initial-x','.1'], ['--initial-speed','.3'],
                        ['--initial','-.54,0,0,.31,.38,0','--to-initial-z','.01'],
                        ['--initial','-.54,0,0,.31,.38,0','--to-initial-y','1.2'],
                        ['--initial','-.54,0,0,.31,.38,0','--initial-speed','-1'],
                        ['--initial','-.54,0,0,.31,.38,0','--initial-speed','.5','--to-jacobi','4']):
            self.cli(*invalid,'--check',status=2)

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
