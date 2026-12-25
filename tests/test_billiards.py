"""Build the Release CLI first. No OpenGL context is required."""
import json
from pathlib import Path
import subprocess
import shutil
import uuid
import unittest

from PIL import Image, ImageChops

ROOT = Path(__file__).resolve().parents[1]
CLI = ROOT / 'src/TotalFractal.Cli/bin/Release/net8.0-windows/tfractal.exe'
RECIPES = ROOT / 'examples/billiards'


class Billiards(unittest.TestCase):
    def setUp(self):
        self.work = ROOT / 'runs' / ('billiards-test-' + uuid.uuid4().hex)
        self.work.mkdir(parents=True)
        self.addCleanup(shutil.rmtree, self.work)

    def cli(self, name, *args, status=0):
        path = RECIPES / (name + '.billiard.json')
        if not path.exists():
            path = self.work / name
        proc = subprocess.run([CLI, 'billiard', path, *args], cwd=self.work,
                              capture_output=True, text=True, timeout=60)
        self.assertEqual(proc.returncode, status, proc.stdout + proc.stderr)

    def test_examples(self):
        for path in RECIPES.glob('*.billiard.json'):
            self.cli(path.name.split('.')[0], '--check')
        self.assertFalse(list(self.work.iterdir()))

    def test_catalogue(self):
        names = ('lantern three-flights staircase nautilus doublet orchid square-orchid '
                 'square-nautilus crossing archipelago pinwheel four-corners kite').split()
        for name in names:
            with self.subTest(study=name):
                data = json.loads((RECIPES / (name + '.billiard.json')).read_text())
                budget = ['--ss', '1'] if data['plot']['type'] == 'map' else ['--points', '45000']
                self.cli(name, '--width', '128', '--height', '72', '--frames', '3',
                         '--frame', '1', '--out', 'poster.png', *budget)
                with Image.open(self.work/'poster.png') as im:
                    self.assertGreater(len(im.convert('RGB').getcolors(10000)), 10)

    @unittest.skipUnless(shutil.which('ffmpeg') and shutil.which('ffprobe'), 'needs FFmpeg')
    def test_video(self):
        self.cli('lantern', '--width', '160', '--height', '90', '--points', '7000',
                 '--duration', '.2', '--fps', '60', '--every', '2', '--poster-frame', '4',
                 '--poster', 'frame.png', '--video', 'movie.mp4')
        stream = json.loads(subprocess.check_output([
            'ffprobe', '-v', 'error', '-show_streams', '-of', 'json',
            self.work/'movie.mp4']))['streams'][0]
        self.assertEqual(int(stream['nb_frames']), 6)
        self.assertEqual(stream['r_frame_rate'], '30/1')
        self.assertTrue((self.work/'frame.png').exists())

    def test_errors(self):
        for args in [('--bad-flag',), ('--frames', '0'), ('--fps', 'NaN'),
                     ('--width', '11', '--video', 'x.mp4'), ('--points', '-1')]:
            self.cli('lantern', '--check', *args, status=2)
        for obj in [{'weird': 1}, {'table': {'radius': -1}}, {'camera': None}]:
            self.invalid(obj)

    def invalid(self, fields, name='lantern'):
        data = json.loads((RECIPES / (name + '.billiard.json')).read_text())
        data.update(fields)
        (self.work / 'bad.json').write_text(json.dumps(data))
        self.cli('bad.json', '--check', status=2)

    def test_geometry(self):
        self.invalid({'table': {'shape': 'rectangle', 'obstacles': [{'radius': 1.1}]}})
        self.invalid({'table': {'obstacles': [{'radius': .4}, {'radius': .3}]}})
        self.invalid({'sampling': {'boundary': 'obstacle'}})
        self.invalid({'to': {'table': {'obstacles': [{'radius': .4}]}}})

    def test_map_charts(self):
        for axes, study in [('s-p', 'position'), ('xy', 'timed-position'),
                            ('y-angle', 'sensitivity'), ('xy', 'length')]:
            data = dict(table=dict(halfLength=.65), width=96, height=54,
                        plot=dict(type='map', study=study, palette='dusk'),
                        map=dict(axes=axes, x=0, width=123 if axes == 'y-angle' else 1,
                                 height=1.6, collisions=12, time=1.5))
            (self.work / 'custom.json').write_text(json.dumps(data))
            self.cli('custom.json', '--out', 'map.png')
            with Image.open(self.work/'map.png') as im:
                self.assertGreater(len(im.convert('RGB').getcolors(10000)), 10)
        self.invalid({'map': {'axes': 'xy'}}, 'four-corners')
        self.invalid({'map': {'ss': 0}}, 'pinwheel')

    def test_known_exit(self):
        # A narrow patch on the right, facing left, must escape in one hit.
        gate = dict(wall='left', center=0, halfWidth=.15)
        data = dict(width=24, height=12, plot=dict(type='map', study='exit'),
                    map=dict(x=0, width=.001, height=.001, collisions=1, openings=[gate]))
        for side, expected in [('left', True), ('right', False)]:
            gate['wall'] = side
            (self.work / 'gate.json').write_text(json.dumps(data))
            self.cli('gate.json', '--out', 'gate.png')
            with Image.open(self.work/'gate.png') as im:
                self.assertEqual(bool(im.convert('RGB').getbbox()), expected)

    def test_portrait_range(self):
        opts = ['--frames', '9', '--points', '85000', '--width', '240', '--height', '136']
        self.cli('archipelago', *opts, '--out', 'frames', '--start', '1', '--end', '8', '--every', '2')
        files = sorted((self.work/'frames').glob('*.png'))
        self.assertEqual(len(files), 4)
        self.cli('archipelago', *opts, '--frame', '5', '--out', 'still.png', '--workers', '1')
        with Image.open(files[2]) as a, Image.open(self.work/'still.png') as b:
            self.assertEqual(a.tobytes(), b.tobytes())
        self.invalid({'portrait': {'ringStarts': 126}}, 'archipelago')

    def test_density_palettes(self):
        images = []
        for palette in ('opal', 'copper', 'prism', 'sunrise', 'laguna'):
            self.cli('orchid', '--width', '240', '--height', '136', '--points', '80000',
                     '--frame', '127', '--palette', palette, '--out', 'cloud.png')
            with Image.open(self.work/'cloud.png') as im:
                rgb = im.convert('RGB')
                self.assertGreater(len(rgb.getcolors(32768)), 100)
                images.append(rgb.tobytes())
        self.assertEqual(len(set(images)), 5)

    def test_launch_patterns(self):
        recipe = json.loads((RECIPES / "doublet.billiard.json").read_text())
        spec = self.work / 'sample.json'
        common = ['--width', '161', '--height', '91', '--frame', '127', '--points', '50021']
        def render(pattern, seed, workers):
            recipe['sampling'].update(pattern=pattern, seed=seed)
            spec.write_text(json.dumps(recipe))
            self.cli('sample.json', *common, '--workers', str(workers), '--out', 'cloud.png')
            with Image.open(self.work / 'cloud.png') as im:
                return im.convert('RGB').tobytes()

        results = set()
        for pattern in ('r2', 'random', 'stratified'):
            a = render(pattern, 11, 1)
            self.assertEqual(a, render(pattern, 11, 4))
            self.assertNotEqual(a, render(pattern, 12, 4))
            results.add(a)
        self.assertEqual(len(results), 3)
        self.invalid({'sampling': {'pattern': 'bogus'}}, 'doublet')
        self.invalid({'sampling': {'pattern': 'stratified'}}, 'pinwheel')

    def test_gaussian_splats(self):
        recipe = json.loads((RECIPES / "three-flights.billiard.json").read_text())
        spec = self.work / 'splats.json'
        recipe['plot']['splatSigma'] = 1.2
        spec.write_text(json.dumps(recipe))
        args = ['--width', '160', '--height', '90', '--frame', '0', '--points', '45000']
        images = []
        for source, workers in [('three-flights', 1), ('splats.json', 1), ('splats.json', 4)]:
            self.cli(source, *args, '--workers', str(workers), '--out', 'cloud.png')
            with Image.open(self.work / 'cloud.png') as im:
                images.append(im.convert('RGB').tobytes())
        self.assertNotEqual(images[0], images[1])
        self.assertEqual(images[1], images[2])
        for sigma in (0, 3.01):
            self.invalid({'plot': dict(recipe['plot'], splatSigma=sigma)}, 'three-flights')
        self.invalid({'plot': {'type': 'map', 'study': 'timed-position', 'splatSigma': 1}}, 'pinwheel')

    def test_surface(self):
        args = ['--width', '240', '--height', '136', '--points', '50173', '--frames', '3']
        self.cli('lantern', *args, '--save-recipe', 'take.json')
        self.cli('take.json', '--workers', '1', '--frame', '2', '--out', 'a.png')
        self.cli('take.json', '--workers', '3', '--frame', '2', '--out', 'b.png')
        self.cli('take.json', '--frame', '0', '--out', 'c.png')
        with Image.open(self.work/'a.png') as a, Image.open(self.work/'b.png') as b, Image.open(self.work/'c.png') as c:
            self.assertEqual(a.size, (240, 136))
            self.assertEqual(a.tobytes(), b.tobytes())
            self.assertTrue(ImageChops.difference(a.convert('RGB'), c.convert('RGB')).getbbox())


if __name__ == '__main__':
    unittest.main()
