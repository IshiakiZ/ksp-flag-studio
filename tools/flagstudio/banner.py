"""Flag Studio's SpaceDock banner: "Orbit", the sample flag that sample.py draws, drawn again wide for the banner across
the top of the mod's SpaceDock page.

    python tools/flagstudio/banner.py OUT.jpg            (1920 x 400)

SpaceDock shows a mod's banner 400 px high, scaled to cover the page's width and pinned to the page's left edge (its
style: `background-size: cover`, `background-position: 0 <offset>`), and makes from it the picture a link to the page
shows (`og:image`, `thumb_...jpg`, 640 x 390): the banner's middle, 656 x 400 of it. So the world and its moon stand in
the middle: whole in that picture, in the middle on a 1920-wide screen, right of it but whole on a 1366-wide one. The
same drawing, colours and stars as sample.py's, the moon where its frame 27 has it (high on the left), at 1.6 times the
flag's size; drawn four times bigger first and then made smaller, so that its edges are smooth. Our own drawing:
nothing of anyone else's in it.
"""
import math
import random
import sys
from PIL import Image, ImageDraw, ImageFilter

BW, BH, K = 1920, 400, 4                  # the banner, and how much bigger it is drawn first
S = 1.6                                   # the banner's pixels to one of the flag's (sample.py's 512 x 320)
FRAMES, I = 40, 27                        # sample.py's 40 frames; the moon and the stars as in its frame 27
NAVY, ORBIT = (14, 27, 56), (90, 110, 160)
WORLD, LAND, MOON = (40, 120, 200), (70, 170, 90), (200, 200, 205)
NIGHT = (6, 12, 30)

cx, cy = 960.0, 200.0                     # the world's middle: the banner's middle
rw, rm = 62 * S, 17 * S                   # the world and the moon
ax, ay, tilt = 178 * S, 58 * S, math.radians(-14)   # the moon's orbit: its half sizes and how it leans

random.seed(7)
# (as many stars to the area as the flag has: 46 on its 512 x 320)
n = round(46 * BW * BH / (512 * 320 * S * S))
stars = [(random.uniform(0, BW), random.uniform(0, BH), random.uniform(0.6, 1.6) * S, random.uniform(0, 2 * math.pi))
         for _ in range(n)]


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


def banner():
    im = Image.new("RGB", (BW * K, BH * K), NAVY)
    d = ImageDraw.Draw(im)
    for (x, y, r, phase) in stars:
        glow = 0.55 + 0.45 * math.sin(phase + I * 2 * math.pi / FRAMES * 2)
        c = tuple(int(200 * glow + 40) for _ in range(3))
        d.ellipse(box(x, y, r), fill=c)
    # (the orbit's far half, then the world over it, then its near half over the world)
    pts = [orbit_point(2 * math.pi * k / 720) for k in range(721)]
    far = [(x * K, y * K) if depth < 0 else None for x, y, depth in pts]
    near = [(x * K, y * K) if depth >= 0 else None for x, y, depth in pts]
    mx, my, depth = orbit_point(2 * math.pi * I / FRAMES)

    def line(points):
        run = []
        for p in points + [None]:
            if p is None:
                if len(run) > 1:
                    d.line(run, fill=ORBIT, width=round(2 * S * K), joint="curve")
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
        d.ellipse(box(cx + lx * S, cy + ly * S, lr * S), fill=LAND)     # (each well inside the world's edge)
    shaded(im, cx, cy, rw)
    line(near)
    if depth >= 0:
        moon()
    return im.resize((BW, BH), Image.LANCZOS)


if __name__ == "__main__":
    out = sys.argv[1]
    banner().save(out, quality=95, subsampling=0)
    print(out, BW, "x", BH, n, "stars")
