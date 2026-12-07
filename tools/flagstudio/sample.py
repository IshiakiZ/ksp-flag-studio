"""Flag Studio's sample flag: "Orbit", a moon going round a world, as a GIF that moves and a PNG of its first frame.

    python tools/flagstudio/sample.py            (writes src/FlagStudio/Flags/Orbit.gif and Orbit.png)

Drawn here, at four times the size and then made smaller, so that its edges are smooth; 40 frames of 60 ms. The moon passes
behind the world on the far side of its orbit. Our own drawing: nothing of anyone else's in it.
"""
import math
import os
import random
from PIL import Image, ImageDraw, ImageFilter

W, H, K = 512, 320, 4                     # the flag, and how much bigger it is drawn first
FRAMES, MS = 40, 60
NAVY, ORBIT = (14, 27, 56), (90, 110, 160)
WORLD, LAND, MOON = (40, 120, 200), (70, 170, 90), (200, 200, 205)
NIGHT = (6, 12, 30)
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "..", "src", "FlagStudio", "Flags")

random.seed(7)
stars = [(random.uniform(0, W), random.uniform(0, H), random.uniform(0.6, 1.6), random.uniform(0, 2 * math.pi)) for _ in range(46)]
cx, cy, rw = W * 0.5, H * 0.5, 62                   # the world
ax, ay, tilt = 178, 58, math.radians(-14)          # the moon's orbit: its half sizes and how it leans
rm = 17


def orbit_point(t):
    x, y = ax * math.cos(t), ay * math.sin(t)
    return cx + x * math.cos(tilt) - y * math.sin(tilt), cy + x * math.sin(tilt) + y * math.cos(tilt), math.sin(t)


def box(x, y, r):
    return [(x - r) * K, (y - r) * K, (x + r) * K, (y + r) * K]


def shaded(im, x, y, r):
    """The side of a round body away from the sun (up and to the left) darkened, with a soft edge: the night side."""
    body = Image.new("L", im.size, 0)
    ImageDraw.Draw(body).ellipse(box(x, y, r), fill=255)
    lit = Image.new("L", im.size, 0)
    ImageDraw.Draw(lit).ellipse(box(x - r * 0.42, y - r * 0.30, r * 1.22), fill=255)
    lit = lit.filter(ImageFilter.GaussianBlur(r * K * 0.10))
    night = Image.eval(lit, lambda v: 255 - v)
    shade = Image.composite(night, Image.new("L", im.size, 0), body)
    shade = Image.eval(shade, lambda v: int(v * 0.62))
    im.paste(NIGHT, (0, 0), shade)


def frame(i):
    im = Image.new("RGB", (W * K, H * K), NAVY)
    d = ImageDraw.Draw(im)
    for (x, y, r, phase) in stars:
        glow = 0.55 + 0.45 * math.sin(phase + i * 2 * math.pi / FRAMES * 2)
        c = tuple(int(200 * glow + 40) for _ in range(3))
        d.ellipse(box(x, y, r), fill=c)
    # (the orbit's far half, then the world over it, then its near half over the world)
    pts = [orbit_point(2 * math.pi * k / 360) for k in range(361)]
    far = [(x * K, y * K) if depth < 0 else None for x, y, depth in pts]
    near = [(x * K, y * K) if depth >= 0 else None for x, y, depth in pts]
    mx, my, depth = orbit_point(2 * math.pi * i / FRAMES)

    def line(points):
        run = []
        for p in points + [None]:
            if p is None:
                if len(run) > 1:
                    d.line(run, fill=ORBIT, width=2 * K, joint="curve")
                run = []
            else:
                run.append(p)

    def moon():
        d.ellipse(box(mx, my, rm), fill=MOON)
        d.ellipse([(mx - rm * 0.35) * K, (my - rm * 0.5) * K, (mx + rm * 0.05) * K, (my - rm * 0.1) * K], fill=(178, 178, 186))
        d.ellipse([(mx + rm * 0.15) * K, (my + rm * 0.15) * K, (mx + rm * 0.45) * K, (my + rm * 0.45) * K], fill=(182, 182, 190))
        shaded(im, mx, my, rm)

    line(far)
    if depth < 0:
        moon()                                 # (behind the world)
    d.ellipse(box(cx, cy, rw), fill=WORLD)
    for (lx, ly, lr) in [(-18, -14, 26), (20, 18, 22), (-4, 30, 14), (-34, 10, 12), (30, -26, 10)]:
        d.ellipse(box(cx + lx, cy + ly, lr), fill=LAND)     # (each well inside the world's edge)
    shaded(im, cx, cy, rw)
    line(near)
    if depth >= 0:
        moon()
    return im.resize((W, H), Image.LANCZOS)


frames = [frame(i) for i in range(FRAMES)]
pal = frames[0].quantize(colors=96, method=Image.MEDIANCUT)
qs = [f.quantize(palette=pal, dither=Image.NONE) for f in frames]
os.makedirs(OUT, exist_ok=True)
qs[0].save(os.path.join(OUT, "Orbit.gif"), save_all=True, append_images=qs[1:], duration=MS, loop=0, optimize=False, disposal=1)
frames[0].save(os.path.join(OUT, "Orbit.png"), optimize=True)
print("Orbit.gif", os.path.getsize(os.path.join(OUT, "Orbit.gif")), "bytes;", "Orbit.png", os.path.getsize(os.path.join(OUT, "Orbit.png")), "bytes")
