"""Make the 2042 menu backgrounds and posters from the in-game shots.

Input : Assets/_Project/Art/Menu/Shots/shot_*.png   (Unity: Subject 22 > Capture Menu Shots, 1920 x 1080)
Output: Assets/_Project/Resources/Menu/Backgrounds/bg_*.png  graded shots for the rotating start-menu background
        Assets/_Project/Resources/Menu/Posters/poster_*.png  title card (shown after the intro video) and key-art posters

Needs Python 3 with Pillow (pip install pillow). Run from the repo root:  python Tools/make_posters.py
Fonts are the project's Barlow fonts (SIL OFL, Assets/_Project/Resources/Fonts).
"""
import math
import os
import random

from PIL import Image, ImageChops, ImageDraw, ImageEnhance, ImageFilter, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MENU = os.path.join(ROOT, "Assets", "_Project", "Art", "Menu")
SHOTS = os.path.join(MENU, "Shots")
RES = os.path.join(ROOT, "Assets", "_Project", "Resources", "Menu")   # loaded by the start menu at runtime
BG = os.path.join(RES, "Backgrounds")
POSTERS = os.path.join(RES, "Posters")
FONTS = os.path.join(ROOT, "Assets", "_Project", "Resources", "Fonts")

W, H = 1920, 1080
GOLD = (232, 178, 74)
CREAM = (240, 232, 214)
DIM = (176, 168, 152)


def font(name, size):
    return ImageFont.truetype(os.path.join(FONTS, name), size)


# ---------------------------------------------------------------- grading

def curve(lo, hi, gamma=1.0):
    """A 256-entry tone curve: black point lo, white point hi, then gamma."""
    out = []
    for i in range(256):
        t = min(1.0, max(0.0, (i - lo) / float(hi - lo)))
        t = t ** gamma
        t = t * t * (3 - 2 * t) * 0.35 + t * 0.65   # gentle S for contrast
        out.append(int(round(t * 255)))
    return out


def grade(im, warm=1.0, night=0.0, lift=1.0):
    """Cinematic grade: lift contrast, cool shadows / warm highlights, a little desaturation, vignette, grain."""
    im = im.convert("RGB")
    if lift != 1.0:
        im = ImageEnhance.Brightness(im).enhance(lift)
    im = im.point(curve(18, 238, 1.06) * 3)
    lum = im.convert("L")
    # Split tone: shadows toward teal, highlights toward amber.
    shadow = Image.new("RGB", im.size, (18, 38, 48))
    high = Image.new("RGB", im.size, (255, 196, 120))
    inv = lum.point(lambda v: int(max(0, 150 - v) * 0.55))
    hi = lum.point(lambda v: int(max(0, v - 120) * 0.30 * warm))
    im = Image.composite(shadow, im, inv)
    im = Image.composite(ImageChops.multiply(im, high), im, hi)
    im = ImageEnhance.Color(im).enhance(0.86 - 0.25 * night)
    if night > 0:
        im = Image.blend(im, ImageChops.multiply(im, Image.new("RGB", im.size, (120, 150, 200))), night)
    im = vignette(im, 0.55)
    im = grain(im, 7)
    return im


def vignette(im, strength):
    g = Image.radial_gradient("L").resize(im.size, Image.BICUBIC)       # 0 centre -> 255 corners
    g = g.point(lambda v: int(min(255, max(0, (v - 90) * 1.6)) * strength))
    return Image.composite(Image.new("RGB", im.size, (0, 0, 0)), im, g)


def grain(im, amount):
    n = Image.effect_noise(im.size, 40).convert("RGB")
    n = n.point(lambda v: 128 + (v - 128) * amount // 40)
    return ImageChops.overlay(im, n)   # overlay with mid-grey noise: fine film grain


def darken(im, a):
    return Image.blend(im, Image.new("RGB", im.size, (0, 0, 0)), a)


def gradient(size, top_alpha, bottom_alpha, colour=(0, 0, 0), horizontal=False):
    w, h = size
    n = w if horizontal else h
    col = Image.new("L", (n, 1))
    col.putdata([int(top_alpha + (bottom_alpha - top_alpha) * (i / max(1, n - 1)) ** 1.6) for i in range(n)])
    mask = col.resize((w, h)) if horizontal else col.rotate(-90, expand=True).resize((w, h))
    layer = Image.new("RGBA", size, colour + (0,))
    layer.putalpha(mask)
    return layer


# ---------------------------------------------------------------- type

def spaced(draw, xy, text, fnt, fill, spacing, anchor="mm"):
    """Draw text with extra letter spacing, centred on xy (anchor mm) or left (lm)."""
    widths = [draw.textlength(c, font=fnt) for c in text]
    total = sum(widths) + spacing * (len(text) - 1)
    x = xy[0] - total / 2 if anchor == "mm" else xy[0]
    for c, w in zip(text, widths):
        draw.text((x, xy[1]), c, font=fnt, fill=fill, anchor="lm")
        x += w + spacing
    return total


def shadowed(base, draw_fn, blur=10, offset=(0, 4), opacity=200):
    """Run draw_fn on a shadow layer and a top layer, composite both onto base (RGBA)."""
    sh = Image.new("RGBA", base.size, (0, 0, 0, 0))
    draw_fn(ImageDraw.Draw(sh), True)
    a = sh.getchannel("A").point(lambda v: v * opacity // 255).filter(ImageFilter.GaussianBlur(blur))
    shadow = Image.new("RGBA", base.size, (0, 0, 0, 0))
    shadow.putalpha(a)
    shadow = ImageChops.offset(shadow, *offset)
    base.alpha_composite(shadow)
    top = Image.new("RGBA", base.size, (0, 0, 0, 0))
    draw_fn(ImageDraw.Draw(top), False)
    base.alpha_composite(top)


def brush(draw, cx, cy, half, thick, fill, seed):
    """A rough horizontal brush streak that tapers at both ends (like the act banner)."""
    rnd = random.Random(seed)
    for i in range(int(thick * 3)):
        y = cy + rnd.uniform(-thick / 2, thick / 2)
        a = half * rnd.uniform(0.55, 1.0)
        x0 = cx - a + rnd.uniform(-20, 20)
        x1 = cx + a + rnd.uniform(-20, 20)
        alpha = int(fill[3] * rnd.uniform(0.35, 0.9)) if len(fill) == 4 else 200
        draw.line([(x0, y), (x1, y)], fill=fill[:3] + (alpha,), width=1)


def burst(size, centre, r0, r1, rays, colour, alpha, seed=7, rot=0.0, grow=1.0):
    """A thin blast sunburst: a ring plus rays of uneven length (the 2032 bomb, as a motif).
    rot turns it (radians, clockwise on screen); grow 0..1 draws the rays out from the ring (for the animation)."""
    layer = Image.new("RGBA", size, (0, 0, 0, 0))
    if alpha <= 0:
        return layer
    d = ImageDraw.Draw(layer)
    rnd = random.Random(seed)
    cx, cy = centre
    for i in range(rays):
        a = 2 * math.pi * i / rays + rnd.uniform(-0.01, 0.01) + rot
        ra = r0 * 1.12
        rb = r0 + (r1 - r0) * rnd.uniform(0.35, 1.0)
        rb = ra + (rb - ra) * grow
        w = 2 if i % 3 else 3
        d.line([(cx + math.cos(a) * ra, cy + math.sin(a) * ra), (cx + math.cos(a) * rb, cy + math.sin(a) * rb)],
               fill=colour + (int(alpha * rnd.uniform(0.45, 1.0)),), width=w)
    d.ellipse([cx - r0, cy - r0, cx + r0, cy + r0], outline=colour + (int(alpha),), width=3)
    return layer


# ---------------------------------------------------------------- posters

LOGO = os.path.join(RES, "Logo", "logo_2042.png")
_logo = None


def logo_image():
    """The 2042 logotype (white on transparent), or None to set it in Barlow instead."""
    global _logo
    if _logo is None and os.path.exists(LOGO):
        _logo = Image.open(LOGO).convert("RGBA")
    return _logo


def title_block(base, cx, cy, scale=1.0, tagline=None, burst_on=True,
                rot=0.0, burst_a=1.0, burst_grow=1.0, name_a=1.0, name_zoom=1.0, streak=1.0, tag_a=1.0):
    """2042 logotype: blast burst behind, the year, gold streaks, and an optional tagline under it.
    The keyword arguments after burst_on are the animation controls (all 1 = the still poster)."""
    size = int(300 * scale)
    if burst_on and burst_a > 0:
        b = burst(base.size, (cx, cy - int(8 * scale)), int(150 * scale), int(330 * scale), 64, GOLD,
                  int(120 * burst_a), rot=rot, grow=burst_grow)
        base.alpha_composite(b.filter(ImageFilter.GaussianBlur(0.6)))

    logo = logo_image()
    y1 = cy - size * 0.58
    y2 = cy + size * 0.6

    def draw(d, is_shadow):
        gold = (0, 0, 0, 255) if is_shadow else GOLD + (230,)
        if streak > 0:
            brush(d, cx, y1, 300 * scale * streak, 7 * scale, gold, 1)
            brush(d, cx, y2, 300 * scale * streak, 7 * scale, gold, 2)
        if tagline and tag_a > 0:
            t = font("Barlow-SemiBold.ttf", int(30 * scale))
            spaced(d, (cx, y2 + 52 * scale), tagline, t,
                   (0, 0, 0, int(255 * tag_a)) if is_shadow else CREAM + (int(235 * tag_a),), int(9 * scale))
        if logo is None and name_a > 0:
            year = font("BarlowCondensed-Bold.ttf", int(size * name_zoom))
            spaced(d, (cx, cy), "2042", year, (0, 0, 0, int(255 * name_a)) if is_shadow else CREAM + (int(255 * name_a),),
                   int(26 * scale * name_zoom))
    shadowed(base, draw, blur=int(14 * scale), offset=(0, int(5 * scale)))

    if logo is not None and name_a > 0:
        h = int(size * 1.05 * name_zoom)
        w = int(logo.width * h / logo.height)
        lg = logo.resize((w, h), Image.LANCZOS)
        a = lg.getchannel("A").point(lambda v: int(v * name_a))
        pos = (cx - w // 2, int(cy - h * 0.52))
        sh = Image.new("RGBA", lg.size, (0, 0, 0, 0))
        sh.putalpha(a.point(lambda v: v * 200 // 255))
        layer = Image.new("RGBA", base.size, (0, 0, 0, 0))
        layer.paste(sh, (pos[0], pos[1] + int(5 * scale)))
        base.alpha_composite(layer.filter(ImageFilter.GaussianBlur(int(12 * scale))))
        cream = Image.new("RGBA", lg.size, CREAM + (0,))
        cream.putalpha(a)
        base.alpha_composite(cream, pos)


def corner_mark(base):
    """Small 2042 mark, bottom-right, for the key-art posters."""
    d = ImageDraw.Draw(base)
    logo = logo_image()
    if logo is not None:
        h = 78
        w = int(logo.width * h / logo.height)
        lg = logo.resize((w, h), Image.LANCZOS)
        cream = Image.new("RGBA", lg.size, CREAM + (0,))
        cream.putalpha(lg.getchannel("A"))
        base.alpha_composite(cream, (W - 60 - w, H - 64 - h))
        d.line([(W - 60 - w, H - 52), (W - 60, H - 52)], fill=GOLD + (220,), width=3)
        return
    f = font("BarlowCondensed-Bold.ttf", 64)
    spaced(d, (W - 230, H - 86), "2042", f, CREAM + (240,), 7, anchor="lm")
    d.line([(W - 232, H - 52), (W - 60, H - 52)], fill=GOLD + (220,), width=3)


def headline(base, lines, sub, x=150, y=760):
    big = font("BarlowCondensed-Bold.ttf", 104)
    small = font("Barlow-Medium.ttf", 30)

    def draw(d, s):
        yy = y
        for i, ln in enumerate(lines):
            c = (0, 0, 0, 255) if s else ((GOLD if i == len(lines) - 1 else CREAM) + (255,))
            spaced(d, (x, yy), ln, big, c, 4, anchor="lm")
            yy += 100
        d.line([(x + 4, yy - 34), (x + 120, yy - 34)], fill=(0, 0, 0, 255) if s else GOLD + (230,), width=4)
        spaced(d, (x + 2, yy + 4), sub, small, (0, 0, 0, 255) if s else DIM + (255,), 3, anchor="lm")
    shadowed(base, draw, blur=12)


def load(name):
    return Image.open(os.path.join(SHOTS, name + ".png")).convert("RGB").resize((W, H), Image.LANCZOS)


def save(im, folder, name):
    os.makedirs(folder, exist_ok=True)
    im.convert("RGB").save(os.path.join(folder, name + ".png"), optimize=True)
    print("wrote", os.path.relpath(os.path.join(folder, name + ".png"), ROOT))


def main():
    random.seed(2042)
    shots = {f[5:-4]: f[:-4] for f in os.listdir(SHOTS) if f.startswith("shot_") and f.endswith(".png")}
    tone = {"pond": dict(warm=0.8, night=0.1, lift=1.3), "bunker": dict(warm=1.1), "church": dict(warm=1.3),
            "cliff": dict(warm=1.2), "island": dict(warm=1.2)}

    graded = {}
    for key, name in sorted(shots.items()):
        graded[key] = grade(load(name), **tone.get(key, {}))
        save(graded[key], BG, "bg_" + key)

    # 1. Title card, shown after the intro video and behind the start menu's first frame.
    base = darken(graded["island"], 0.18).convert("RGBA")
    base.alpha_composite(gradient((W, H), 120, 0))
    base.alpha_composite(gradient((W, H), 0, 170))
    title_block(base, W // 2, H // 2 - 20, 1.0, "TEN YEARS UNDERGROUND.  ONE WAY OFF.")
    save(base, POSTERS, "poster_title")

    # 2. Key art: the cliff and the sea of clouds.
    base = graded["cliff"].convert("RGBA")
    base.alpha_composite(gradient((W, H), 0, 210))
    headline(base, ["THE WORLD ENDED", "IN 2032."], "The island didn't.")
    corner_mark(base)
    save(base, POSTERS, "poster_cliff")

    # 3. Key art: the glowing pond in front of the cave, at dusk.
    base = graded["pond"].convert("RGBA")
    base.alpha_composite(gradient((W, H), 0, 220))
    headline(base, ["SOMEONE ELSE", "IS ALIVE."], "Follow the voice on the radio.")
    corner_mark(base)
    save(base, POSTERS, "poster_pond")

    # 4. Key art: the summit church at sunset.
    base = graded["church"].convert("RGBA")
    base.alpha_composite(gradient((W, H), 0, 210))
    headline(base, ["FIND A WAY", "OFF THE ISLAND."], "Survive. Scavenge. Climb.")
    corner_mark(base)
    save(base, POSTERS, "poster_church")

    # 5. Portrait key art (1080 x 1350) for sharing: island, title in the middle.
    pw, ph = 1080, 1350
    src = graded["island"]
    s = ph / H
    port = src.resize((int(W * s), ph), Image.LANCZOS)
    left = (port.width - pw) // 2 + 40
    port = darken(port.crop((left, 0, left + pw, ph)), 0.3).convert("RGBA")
    port.alpha_composite(gradient((pw, ph), 140, 0))
    port.alpha_composite(gradient((pw, ph), 0, 200))
    title_block(port, pw // 2, ph // 2 - 30, 0.85, "TEN YEARS UNDERGROUND.  ONE WAY OFF.")
    save(port, POSTERS, "poster_portrait")


if __name__ == "__main__":
    main()
