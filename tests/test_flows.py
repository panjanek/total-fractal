"""End-to-end tests for the Release CLI. Run with python tests/test_flows.py -v."""
import json
import math
from pathlib import Path
import shutil
import subprocess
import unittest
import uuid

from PIL import Image

ROOT = Path(__file__).resolve().parents[1]
CLI = ROOT / "src/TotalFractal.Cli/bin/Release/net8.0-windows/tfractal.exe"
EXAMPLES = ROOT / "examples/flows"


class CliTest(unittest.TestCase):
    def setUp(self):
        # Native processes need the same write access as the Python test runner.
        self.work = ROOT / "runs" / f"flow-test-{uuid.uuid4().hex}"
        self.work.mkdir(parents=True)
        self.assertEqual(self.work.resolve().parent, ROOT / "runs")
        self.addCleanup(shutil.rmtree, self.work)

    def cli(self, *args, status=0):
        result = subprocess.run([CLI, *args], cwd=self.work, capture_output=True,
                                text=True, timeout=60)
        message = result.stdout + result.stderr
        self.assertEqual(result.returncode, status, f"{args}\n{message}")
        return message

    def image(self, name):
        with Image.open(self.work / name) as im:
            self.assertEqual(im.format, "PNG")
            return im.convert("RGB")


class Recipes(CliTest):
    """These checks run without creating an OpenGL context."""

    def test_examples(self):
        recipes = sorted(EXAMPLES.glob("*.flow.json"))
        self.assertTrue(recipes)
        for recipe in recipes:
            with self.subTest(recipe=recipe.name):
                self.cli("flow", recipe, "--check")
        self.assertFalse(list(self.work.iterdir()))

    def test_roundtrip(self):
        self.cli("flow", "binary", "--axes", "vx,vy", "--mu", ".35", "--to-vy", "-.1",
                 "--duration", "1.5", "--fps", "24", "--loop", "--save-recipe", "saved.json")
        data = json.loads((self.work / "saved.json").read_text())
        self.assertEqual(data["system"], "three-body")
        self.assertEqual(data["parameters"]["mu"], .35)
        self.assertEqual(data["to"], {"vy": -.1})
        self.assertEqual(data["motion"], "loop")
        self.assertIn("36 frame(s)", self.cli("flow", "saved.json", "--frame", "35", "--check"))
        self.cli("flow", "saved.json", "--frame", "36", "--check", status=2)
        self.cli("flow", "saved.json", "--frames", "4", "--mu", ".4", "--save-recipe", "new.json")
        updated = json.loads((self.work / "new.json").read_text())
        self.assertNotIn("duration", updated)
        self.assertEqual(updated["parameters"]["mu"], .4)

    def test_scattering_recipe(self):
        self.cli("flow", "gravitational-scattering", "--plot", "delay", "--axes", "angle,speed",
                 "--impact", "-.25", "--to-impact", ".5", "--frames", "3", "--save-recipe", "scan.json")
        data = json.loads((self.work / "scan.json").read_text())
        self.assertEqual(data["system"], "scattering")
        self.assertEqual(data["axes"], "angle,speed")
        self.assertNotIn("speed", data["parameters"])
        self.assertEqual(data["to"], {"impact": .5})
        self.cli("flow", "scan.json", "--check")
        self.cli("flow", "scan.json", "--to-impact", "4", "--check", status=2)
        data["parameters"]["speed"] = 1
        (self.work / "bad.json").write_text(json.dumps(data))
        self.cli("flow", "bad.json", "--check", status=2)

    def test_scattering_overrides(self):
        self.cli("flow", EXAMPLES / "scattering.flow.json", "--axes", "angle,speed", "--impact", ".45",
                 "--save-recipe", "speed.json")
        scan = json.loads((self.work / "speed.json").read_text())
        self.assertNotIn("speed", scan["parameters"])
        self.assertNotIn("speed", scan["to"])
        self.assertEqual(scan["parameters"]["impact"], .45)
        self.assertEqual(scan["colormap"], "cyclic")
        self.cli("flow", "speed.json", "--plot", "delay", "--save-recipe", "delay.json")
        delay = json.loads((self.work / "delay.json").read_text())
        self.assertEqual((delay["colormap"], delay["secondary"]), ("ember", "ice"))
        self.cli("flow", "delay.json", "--plot", "deflection", "--colormap", "classic", "--check")

    def test_black_hole_recipe(self):
        self.cli("flow", "holes", "--layout", "cube", "--to-yaw", "360", "--cycle", "--frames", "8",
                 "--save-recipe", "cube.json")
        data = json.loads((self.work / "cube.json").read_text())
        self.assertEqual((data["system"], data["plot"], data["layout"], data["holes"], data["sky"]),
                         ("black-holes", "capture", "cube", 8, "camera"))
        self.assertEqual(data["to"], {"yaw": 360})
        # A new layout replaces the number of holes, and the lens plot drops the second palette.
        self.cli("flow", "cube.json", "--layout", "line", "--plot", "lens", "--save-recipe", "line.json")
        line = json.loads((self.work / "line.json").read_text())
        self.assertEqual((line["layout"], line["holes"]), ("line", 5))
        self.assertNotIn("secondary", line)

    def test_chain_recipe(self):
        self.cli("flow", "chain", "--plot", "stretch", "--atoms", "7", "--gain", "3", "--to-gain", "5",
                 "--to-mode", "4", "--frames", "4", "--save-recipe", "chain.json")
        data = json.loads((self.work / "chain.json").read_text())
        self.assertEqual((data["atoms"], data["colormap"], data["parameters"]["gain"]), (7, "ice", 3))
        self.assertNotIn("secondary", data)
        # The snap plot has no gain, and its palette stands for the bonds.
        self.cli("flow", "chain.json", "--plot", "snap", "--save-recipe", "snap.json")
        snap = json.loads((self.work / "snap.json").read_text())
        self.assertEqual((snap["atoms"], snap["colormap"], snap["to"]), (7, "cyclic", {"mode": 4}))
        self.assertNotIn("gain", snap["parameters"])

    def test_invalid_recipe(self):
        for bad in [{"version": 2}, {"timee": 2}, {"parameters": {"mu": .4}}, {"view": [1, 2]},
                    {"to": {"period": -1}, "frames": 2}, {"axes": "x,y"}]:
            with self.subTest(fields=bad):
                (self.work / "bad.json").write_text(json.dumps({"system": "gyre", **bad}))
                self.cli("flow", "bad.json", "--check", status=2)

    def test_invalid_arguments(self):
        for options in [
            "gyre --dt NaN", "gyre --time -1", "gyre --to-time 5", "gyre --plot section",
            "gyre --direction up", "gyre --view 1,1,0", "gyre --typo 1", "gyre --mu .35",
            "three-body --axes x,x", "three-body --u 1,1,0,0 --v 2,2,0,0",
            "three-body --mu 1", "three-body --dt .1", "three-body --to-radius .01 --frames 2",
            "scattering --axes x,y", "scattering --speed 0", "scattering --plot contact",
            "scattering --softening .01", "scattering --exit-radius 1", "scattering --dt .05",
            "scattering --axes angle,speed --speed 1", "scattering --to-mu 1 --frames 3",
            "scattering --to-speed -.1 --frames 3", "scattering --secondary ice",
            "duffing --hits 1000", "duffing --dt 10", "duffing --ss 2",
            "duffing --plot stability --discard 1", "duffing --plot stability --warmup 1",
            "black-holes --holes 9", "black-holes --holes 0", "black-holes --layout cube --holes 5",
            "black-holes --layout star", "black-holes --sky dark", "black-holes --mass 0",
            "black-holes --dt .5", "black-holes --distance 100", "black-holes --time 110",
            "black-holes --to-distance 150 --frames 3", "black-holes --plot lens --secondary ice",
            "gyre --layout ring", "gyre --holes 3",
            "chain --atoms 2", "chain --atoms 25", "chain --dt .05", "chain --break-length 1.2",
            "chain --damping -1", "chain --gain 3", "chain --secondary ice", "chain --time 700",
            "chain --plot stretch --gain 0", "gyre --atoms 5",
            "gyre --width 31 --video clip.mp4", "gyre --frames 3 --start 2 --end 1",
        ]:
            with self.subTest(options=options):
                self.assertIn("error:", self.cli("flow", *options.split(), "--check", status=2))


class Gpu(CliTest):
    def still(self, options):
        self.cli("flow", *options.split(), "--out", "still.png")
        return self.image("still.png")

    def test_gyre(self):
        forward = self.still("double-gyre --direction forward --height 48 --ss 1")
        backward = self.still("gyre --direction backward --height 48 --ss 1")
        self.assertEqual(forward.size, (96, 48))
        self.assertNotEqual(forward, backward)
        self.assertIsNone(forward.getcolors(100))  # more than 100 distinct colours
        # With zero velocity the flow derivative is the identity everywhere.
        flat = self.still("gyre --amplitude 0 --height 48")
        self.assertIsNotNone(flat.getcolors(1))
        # At the origin, the steady gyre has diagonal Jacobian (-A*pi^2, A*pi^2).
        # Sample that point exactly and predict the red channel of the monochrome ramp.
        corner = self.still("gyre --excursion 0 --amplitude .02 --direction forward --colormap monochrome "
                            "--view 0,0,.5 --width 33 --height 33 --time .65 --ss 1")
        u = (.02 * math.pi**2 - .025) / (.43 - .025)
        self.assertAlmostEqual(corner.getpixel((16, 16))[0], 255 * u*u*(3 - 2*u), delta=1)

    def test_contact_and_launch_plane(self):
        im = self.still("three-body --view 0,0,.5 --height 51 --width 101 --ss 1 --time .1")
        # At mu=.5 the stationary primaries are at +/-.5. The midpoint is an equilibrium.
        left, centre, right = [im.getpixel((x, 25)) for x in (25, 50, 76)]
        self.assertGreater(left[0], left[2])
        self.assertGreater(right[2], right[0])
        self.assertLess(max(centre), 15)
        base = "three-body --mu .35 --height 48 --ss 1 "
        named = self.still(base + "--axes vx,vy")
        self.assertEqual(named, self.still(base + "--u 0,0,1,0 --v 0,0,0,1"))
        self.assertNotEqual(named, self.still(base + "--axes x,y"))

    def test_scattering_ray(self):
        # An independent inertial-frame integration (double, RK4 step .0005)
        # at heading .42, impact -1.05, speed 1.35 gives these two observables.
        angle, delay = 1.31596733, -.36524389
        base = "scattering --mu .31 --softening .05 --width 41 --height 33 --ss 1 --dt .01 "
        impact = base + "--view .42,-1.05,.5 --speed 1.35 "
        speed = base + "--axes angle,speed --view .42,1.35,.5 --impact -1.05 "
        centre = (20, 16)
        # The red channel of the monochrome ramp is linear in its input.
        direction = self.still(impact + "--plot deflection --colormap monochrome")
        self.assertAlmostEqual(direction.getpixel(centre)[0], 255 * (angle/math.tau + .08), delta=1)
        time = self.still(impact + "--plot delay --secondary monochrome")
        self.assertAlmostEqual(time.getpixel(centre)[0], 255 * (.09 + .9*abs(delay)/(1.1+abs(delay))), delta=1)
        self.assertEqual(self.still(impact).getpixel(centre), self.still(speed).getpixel(centre))

    def test_scattering_preview(self):
        size = ["--height", "48", "--ss", "1"]
        self.cli("flow", EXAMPLES / "scattering.flow.json", "--frame", "105", *size, "--out", "mid.png")
        image = self.image("mid.png")
        self.assertIsNone(image.getcolors(100))
        self.assertEqual(image, self.still("scattering --mu .462 --speed .96 --height 48 --ss 1"))
        # A nonpositive launch speed is outside the domain. Valid slow launches
        # without an exit by the observation horizon have a separate colour.
        mask = self.still("scattering --axes angle,speed --view 0,0,1 --time .01 --height 48 --ss 1")
        self.assertEqual(mask.getpixel((20, 40)), (0, 0, 0))
        self.assertEqual(mask.getpixel((20, 10)), (2, 3, 7))

    def test_single_black_hole(self):
        # An extremal hole captures every ray with impact parameter below 4m. For a static
        # observer at isotropic radius D the shadow edge is at sin(angle) = 4m / (D (1+m/D)^2).
        for mass, distance in [(.32, 14), (1, 20)]:
            with self.subTest(mass=mass):
                im = self.still(f"black-holes --plot lens --holes 1 --mass {mass} --distance {distance} "
                                "--view 0,0,.3 --width 601 --height 601 --ss 1")
                area = sum(n for n, c in im.getcolors(601 * 601) if c == (0, 0, 0))
                edge = math.tan(math.asin(4 * mass / (distance * (1 + mass / distance)**2)))
                self.assertAlmostEqual(math.sqrt(area / math.pi) * .6 / 601, edge, delta=.6 / 601)

    def test_black_hole_rays(self):
        # Five holes, checked against a separate double-precision tracer with steps five times
        # shorter. The red channel of the monochrome ramp is linear in its input.
        im = self.still("black-holes --colormap monochrome --secondary monochrome --width 81 --height 45 --ss 1")
        captured = {(36, 35): 126.7, (30, 21): 88.7, (50, 30): 162.5, (54, 17): 202.3}
        sky = {(2, 10): 138.9, (4, 8): 137.3, (77, 31): 123.7, (76, 33): 126.2}
        for pixel, red in {**captured, **sky}.items():
            self.assertAlmostEqual(im.getpixel(pixel)[0], red, delta=1.5, msg=pixel)
        lens = self.still("black-holes --plot lens --colormap monochrome --width 81 --height 45 --ss 1")
        for pixel in captured:
            self.assertEqual(lens.getpixel(pixel), (0, 0, 0))
        for pixel in sky:
            self.assertEqual(lens.getpixel(pixel), im.getpixel(pixel))

    def test_black_hole_motion(self):
        base = "black-holes --plot lens --height 48 --ss 1 "
        still = self.still(base)
        # One fifth of a turn maps a ring of five equal holes onto itself.
        turned = self.still(base + "--spin 72")
        points = [(x, y) for y in range(still.height) for x in range(still.width)]
        same = sum(still.getpixel(p) == turned.getpixel(p) for p in points)
        self.assertGreater(same, .97 * len(points))
        self.assertNotEqual(still, self.still(base + "--spin 36"))
        self.assertNotEqual(still, self.still(base + "--sky world"))
        self.cli("flow", *base.split(), "--to-yaw", "395", "--cycle", "--frames", "4", "--out", "orbit")
        self.assertEqual(self.image("orbit/frame_00002.png"), self.still(base + "--yaw 215"))

    @staticmethod
    def snap(speed, shake, atoms, mode=3, damping=.1, reach=2.6, h=.005):
        """Follow atom positions with Runge-Kutta in double precision. Return the bond and the stretch."""
        rest, bonds = 2**(1 / 6), atoms - 1
        s = [i * rest for i in range(atoms)] + [shake * math.sin(mode * math.pi * i / bonds) for i in range(atoms)]
        s[atoms], s[-1] = 0, speed

        def rate(s):
            push = []
            for i in range(bonds):
                d = s[i + 1] - s[i]
                push.append(48 / d**13 - 24 / d**7)
            pull = [push[i - 1] - push[i] - damping * s[atoms + i] for i in range(1, bonds)]
            return s[atoms:] + [0, *pull, 0]

        for n in range(1, 100000):
            a = rate(s)
            b = rate([x + h / 2 * k for x, k in zip(s, a)])
            c = rate([x + h / 2 * k for x, k in zip(s, b)])
            d = rate([x + h * k for x, k in zip(s, c)])
            s = [x + h / 6 * (p + 2 * q + 2 * r + t) for x, p, q, r, t in zip(s, a, b, c, d)]
            lengths = [s[i + 1] - s[i] for i in range(bonds)]
            if max(lengths) > reach:
                return lengths.index(max(lengths)), speed * n * h / (rest * bonds)

    def test_chain(self):
        # The monochrome red channel is the ramp input: (bond + .5) / bonds or 1 - exp(-(gain stretch)^2).
        base = "chain --atoms 6 --colormap monochrome --width 81 --height 45 --ss 1 --view -.6,.8,1 "
        snap, stretch = self.still(base), self.still(base + "--plot stretch")
        seen = set()
        for x, y in [(8, 40), (20, 30), (30, 12), (40, 35), (45, 20), (55, 8), (62, 25), (72, 5), (76, 38)]:
            speed = 2**(-.6 + (2 * x + 1 - 81) / 45)
            shake = .8 - (2 * y + 1 - 45) / 45
            bond, amount = self.snap(speed, shake, 6)
            seen.add(bond)
            self.assertAlmostEqual(snap.getpixel((x, y))[0], 255 * (bond + .5) / 5, delta=1, msg=(x, y))
            self.assertAlmostEqual(stretch.getpixel((x, y))[0], 255 * (1 - math.exp(-(4 * amount)**2)),
                                   delta=1.5, msg=(x, y))
        self.assertGreater(len(seen), 2)

    def test_slow_chain(self):
        # A slow pull stretches all bonds alike until their force peaks at (26/7)^(1/6).
        im = self.still("chain --plot stretch --colormap monochrome --gain 5 --view -5,0,.01 "
                        "--time 200 --width 16 --height 16 --ss 1")
        stretch = math.sqrt(-math.log(1 - im.getpixel((8, 8))[0] / 255)) / 5
        limit = (26 / 7)**(1 / 6) / 2**(1 / 6) - 1
        self.assertGreater(stretch, limit)
        self.assertLess(stretch, limit + .02)
        # The horizon ends before anything breaks.
        dark = self.still("chain --view -5,0,.01 --time 20 --width 16 --height 16 --ss 1")
        self.assertEqual(dark.getcolors(), [(256, (2, 3, 7))])
        # Atoms that would pass through each other are an error, not a picture.
        self.assertIn("failed to integrate", self.cli("flow", "chain", "--view", "0,30,1", "--height", "32",
                                                       "--dt", ".04", "--out", "bad.png", status=2))

    def test_duffing(self):
        base = "duffing --height 64 --orbits 4096 --hits 24 "
        section = self.still(base + "--phase 0")
        self.assertEqual(section, self.still(base + "--phase 1"))
        bifurcation = self.still(base + "--plot bifurcation")
        stability = self.still("duffing --height 64 --plot stability --ss 1")
        for im in [section, bifurcation, stability]:
            self.assertIsNone(im.getcolors(80))
        self.assertNotEqual(section, bifurcation)
        self.cli("flow", "duffing", "--dt", ".5", "--orbits", "512", "--amplitude", "1e5",
                 "--out", "bad.png", status=2)
        self.assertFalse((self.work / "bad.png").exists())

    def test_unforced_duffing(self):
        # With positive damping and no drive almost every launch ends at (+/-1,0).
        im = self.still("duffing --amplitude 0 --damping .4 --width 120 --height 60 "
                        "--view 0,0,1.5 --orbits 1024 --warmup 60 --hits 4").convert("L")
        lights = [(x, y) for y in range(im.height) for x in range(im.width) if im.getpixel((x, y)) > 30]
        self.assertEqual({x < 60 for x, _ in lights}, {True, False})
        for x, y in lights:
            self.assertAlmostEqual(abs(x - 59.5), 20, delta=1)
            self.assertAlmostEqual(y, 29.5, delta=1)

    def test_cached_samples_and_cycle(self):
        base = "duffing --height 48 --orbits 2048 --hits 16"
        self.cli("flow", *base.split(), "--frames", "4", "--to-phase", "1", "--cycle", "--out", "cycle")
        self.assertEqual(self.image("cycle/frame_00003.png"), self.still(base + " --phase .75"))
        self.assertNotEqual(self.image("cycle/frame_00000.png"), self.image("cycle/frame_00003.png"))
        self.cli("flow", *base.split(), "--frames", "2", "--to-amplitude", ".35", "--out", "new")
        self.assertEqual(self.image("new/frame_00001.png"), self.still(base + " --amplitude .35"))

    def test_range_loop_resume(self):
        base = "gyre --height 48 --ss 1 --frames 6 --to-phase .25 --loop"
        args = [*base.split(), "--out", "frames", "--start", "1", "--end", "5", "--every", "2"]
        self.cli("flow", *args)
        self.assertEqual(sorted(p.name for p in (self.work / "frames").iterdir()),
                         ["frame_00001.png", "frame_00003.png"])
        self.assertEqual(self.image("frames/frame_00001.png"), self.still(base + " --frame 1"))
        self.assertEqual(self.image("frames/frame_00003.png"), self.still("gyre --height 48 --ss 1 --phase .25"))
        self.assertIn("2 already present", self.cli("flow", *args))
        self.assertIn("2 rendered", self.cli("flow", *args, "--overwrite"))

    @unittest.skipUnless(shutil.which("ffmpeg") and shutil.which("ffprobe"), "requires ffmpeg and ffprobe")
    def test_video_and_png(self):
        self.cli("flow", "gyre", "--height", "48", "--frames", "6", "--fps", "24",
                 "--every", "2", "--to-phase", ".5", "--out", "png", "--video", "clip.mp4")
        clip = subprocess.check_output(["ffprobe", "-v", "error", "-count_frames", "-select_streams", "v",
                                        "-show_entries", "stream=width,height,avg_frame_rate,nb_read_frames",
                                        "-of", "json", "clip.mp4"], cwd=self.work, timeout=30)
        video = json.loads(clip)["streams"][0]
        self.assertEqual((video["width"], video["height"]), (96, 48))
        self.assertEqual(video["avg_frame_rate"], "12/1")
        self.assertEqual(int(video["nb_read_frames"]), 3)
        self.assertEqual(len(list((self.work / "png").glob("*.png"))), 3)

    def test_polynomial_frames(self):
        # The frames and flow commands share their output loop.
        frame = {"coeffs": [0, 0, 0, 1, 0, -1, 0, 0, 0, 0, 2, 0], "view": [0, 0, 1.3]}
        (self.work / "path.json").write_text(json.dumps({"frames": [frame, frame]}))
        size = ["--width", "96", "--height", "54", "--ss", "1"]
        self.cli("frames", "--path", "path.json", "--dissolve", "0", *size, "--out", "frames")
        self.cli("render", "--coeffs", "z2", "--view", "0,0,1.3", *size, "--out", "z2.png")
        self.assertEqual(self.image("frames/frame_00001.png"), self.image("z2.png"))


if __name__ == "__main__":
    unittest.main()
