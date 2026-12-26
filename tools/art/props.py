"""Draws src/TaskbarKitty/Cat/props.png: the special-day hats, the treat, the bed and the open mouths.
Needs Pillow and numpy. Usage: python tools/art/props.py [preview.png]"""
import sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont

Q = 8               # drawn this much larger, then shrunk
rng = np.random.default_rng(5)
sheet = Image.new("RGBA", (460, 480))


def mask(w, h, draw):
    m = Image.new("L", (w * Q, h * Q))
    draw(ImageDraw.Draw(m))
    return m


def S(points):
    return [(x * Q, y * Q) for x, y in points]


def smooth(points, n=12):
    """A closed curve through the points."""
    p, out = np.array(points, float), []
    for i in range(len(p)):
        a, b, c, d = p[i - 1], p[i], p[(i + 1) % len(p)], p[(i + 2) % len(p)]
        for t in np.linspace(0, 1, n, endpoint=False):
            out.append(tuple(.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3)))
    return out


def layer(w, h, m, colour, noise=.07):
    """Fills a mask with colour(x, y) -> (r, g, b) in 0..1, with a little grain."""
    y, x = np.mgrid[0:h * Q, 0:w * Q] / Q
    rgb = np.stack(np.broadcast_arrays(*colour(x, y)), -1).astype(float)
    grain = rng.normal(0, 1, (h // 2 + 1, w // 2 + 1)).repeat(2 * Q, 0).repeat(2 * Q, 1)[:h * Q, :w * Q, None]
    rgb = np.clip(rgb * (1 + noise * grain), 0, 1) * 255
    return Image.merge("RGBA", [*Image.fromarray(rgb.astype(np.uint8)).split(), m])


def place(x, y, w, h, layers, edge=(38, 26, 30), open_top=False):
    """Stacks the layers, gives them the dark edge the cat has, and puts them on the sheet in chunky pixels."""
    img = Image.new("RGBA", (w * Q, h * Q))
    for l in layers:
        img.alpha_composite(l)
    small = img.resize((w // 2, h // 2), Image.BOX)
    a = np.array(small).astype(float)
    solid = a[..., 3] > 110
    pad = np.pad(solid, 1)
    inner = (pad[:-2, 1:-1] | open_top) & pad[2:, 1:-1] & pad[1:-1, :-2] & pad[1:-1, 2:]
    rim = solid & ~inner
    a[rim, :3] = a[rim, :3] * .35 + np.array(edge) * .65
    a[..., 3] = np.where(solid, 255, 0)
    big = Image.fromarray(a.astype(np.uint8)).resize((w // 2 * 2, h // 2 * 2), Image.NEAREST)
    sheet.paste(big, (x, y))


def tint(r, g, b, light):
    return r * light, g * light, b * light


# --- witch hat, 150 x 128
w, h = 150, 128
brim = mask(w, h, lambda d: d.ellipse([3 * Q, 88 * Q, 147 * Q, 124 * Q], fill=255))
cone_shape = smooth([(36, 104), (48, 70), (58, 42), (72, 20), (96, 7), (117, 14), (100, 24), (97, 44), (106, 74), (114, 104), (75, 113)])
cone = mask(w, h, lambda d: d.polygon(S(cone_shape), fill=255))
band_all = mask(w, h, lambda d: d.polygon(S([(20, 82), (75, 93), (130, 82), (130, 102), (75, 113), (20, 102)]), fill=255))
band = Image.composite(band_all, Image.new("L", band_all.size), cone)
buckle = mask(w, h, lambda d: (d.rectangle([65 * Q, 88 * Q, 89 * Q, 113 * Q], fill=255), d.rectangle([71 * Q, 94 * Q, 83 * Q, 107 * Q], fill=0)))
place(0, 0, w, h, [
    layer(w, h, brim, lambda x, y: tint(.27, .20, .36, 1.25 - .55 * ((y - 88) / 36) - .3 * np.abs(x - 62) / 80)),
    layer(w, h, cone, lambda x, y: tint(.30, .22, .40, 1.45 - .9 * np.clip(np.abs(x - 66 - (100 - y) * .2) / 44, 0, 1) + .12 * np.sin(y * .33 + x * .06))),
    layer(w, h, band, lambda x, y: tint(.86, .46, .13, 1.15 - .6 * np.abs(x - 66) / 45)),
    layer(w, h, buckle, lambda x, y: tint(.93, .76, .32, 1.15 - .012 * (y - 88)), .03),
])

# --- party hat, 96 x 128
w, h = 96, 128
cone = mask(w, h, lambda d: d.polygon(S([(48, 16), (88, 112), (70, 120), (48, 123), (26, 120), (8, 112)]), fill=255))
colours = np.array([(.86, .27, .30), (.97, .80, .32), (.24, .60, .72), (.95, .93, .88)])


def stripes(x, y):
    i = np.floor((y + (x - 48) * .55 + .004 * (x - 48) ** 2) / 15).astype(int) % 4
    light = 1.12 - .5 * np.clip(np.abs(x - 40) / (4 + (y - 10) * .42), 0, 1) ** 2
    return tuple(colours[i][..., k] * light for k in range(3))


def pompom(d):
    for k in range(22):
        a = k * 2 * np.pi / 22
        d.line([48 * Q, 16 * Q, (48 + 14.5 * np.cos(a)) * Q, (16 + 14.5 * np.sin(a)) * Q], fill=255, width=4 * Q)
    d.ellipse([37 * Q, 5 * Q, 59 * Q, 27 * Q], fill=255)


place(152, 0, w, h, [
    layer(w, h, cone, stripes, .035),
    layer(w, h, mask(w, h, pompom), lambda x, y: tint(.98, .82, .36, 1.1 - .025 * np.hypot(x - 44, y - 12)), .12),
])

# --- fish biscuit, 64 x 40
w, h = 64, 40
fish = mask(w, h, lambda d: (d.polygon(S(smooth([(3, 20), (12, 9), (27, 5), (42, 13), (47, 20), (42, 27), (27, 35), (12, 31)])), fill=255),
                             d.polygon(S(smooth([(42, 20), (51, 9), (61, 5), (57, 20), (61, 35), (51, 31)], 8)), fill=255)))
marks = mask(w, h, lambda d: (d.ellipse([12 * Q, 13 * Q, 17 * Q, 18 * Q], fill=255),
                              *[d.arc([(18 + k * 8) * Q, 11 * Q, (28 + k * 8) * Q, 29 * Q], -60, 60, fill=255, width=2 * Q) for k in range(3)]))
place(250, 0, w, h, [
    layer(w, h, fish, lambda x, y: tint(.86, .60, .31, 1.2 - .018 * y), .08),
    layer(w, h, marks, lambda x, y: tint(.50, .29, .13, 1 + 0 * x), .03),
], (84, 46, 22))

# --- bed: the back goes behind her, the front in front of her. 392 x 84 and 392 x 76
def wicker(top):
    def f(x, y):
        u = (x - 196) / 196
        row = np.floor((y - top + 16 * u * u) / 7)
        over = np.sin(x / 392 * 88 + (row % 2) * np.pi)
        across = ((y - top + 16 * u * u) / 7) % 1
        light = (.86 + .24 * over) * (1.05 - .45 * np.abs(across - .45) * 1.3) * (1.1 - .45 * np.abs(u + .15))
        return tint(.70, .47, .27, light)
    return f


def cloth(cx, cy):
    return lambda x, y: tint(.83, .30, .29, 1.14 - .008 * np.abs(x - cx) * .4 - .012 * np.abs(y - cy))


w, h = 392, 84
back = mask(w, h, lambda d: d.polygon(S(smooth([(5, 60), (22, 22), (90, 9), (196, 5), (302, 9), (370, 22), (387, 60), (360, 82), (196, 84), (32, 82)])), fill=255))
inside = mask(w, h, lambda d: d.polygon(S(smooth([(26, 62), (42, 34), (110, 23), (196, 20), (282, 23), (350, 34), (366, 62), (340, 83), (196, 84), (52, 83)])), fill=255))
place(0, 130, w, h, [layer(w, h, back, wicker(8), .05), layer(w, h, inside, lambda x, y: tint(.83, .30, .29, .52 + .006 * y), .05)])
w, h = 392, 76
front = mask(w, h, lambda d: d.polygon(S(smooth([(4, 6), (60, 25), (196, 33), (332, 25), (388, 6), (380, 50), (350, 70), (196, 75), (42, 70), (12, 50)])), fill=255))
pillow = mask(w, h, lambda d: d.polygon(S(smooth([(22, 8), (80, 14), (196, 20), (312, 14), (370, 8), (366, 26), (320, 38), (196, 45), (72, 38), (26, 26)])), fill=255))
place(0, 216, w, h, [layer(w, h, front, wicker(30), .05), layer(w, h, pillow, cloth(196, 18), .06)], open_top=True)

# --- a yawn and a panting tongue, 40 x 44 and 24 x 26
w, h = 40, 44
yawn = mask(w, h, lambda d: d.polygon(S(smooth([(20, 4), (31, 9), (34, 23), (29, 37), (20, 41), (11, 37), (6, 23), (9, 9)])), fill=255))
tongue = mask(w, h, lambda d: d.ellipse([12 * Q, 22 * Q, 28 * Q, 39 * Q], fill=255))
teeth = mask(w, h, lambda d: (d.polygon(S([(11, 9), (16, 7), (14, 17)]), fill=255), d.polygon(S([(29, 9), (24, 7), (26, 17)]), fill=255)))
place(0, 294, w, h, [
    layer(w, h, yawn, lambda x, y: tint(.42, .13, .14, 1.1 - .01 * y), .03),
    layer(w, h, tongue, lambda x, y: tint(.89, .50, .50, 1.15 - .25 * np.abs(x - 20) / 8), .03),
    layer(w, h, teeth, lambda x, y: tint(.97, .95, .88, 1 + 0 * x), 0),
], (70, 38, 34))
w, h = 24, 26
place(42, 294, w, h, [
    layer(w, h, mask(w, h, lambda d: d.ellipse([3 * Q, 1 * Q, 21 * Q, 12 * Q], fill=255)), lambda x, y: tint(.40, .13, .14, 1 + 0 * x), 0),
    layer(w, h, mask(w, h, lambda d: d.rounded_rectangle([6 * Q, 5 * Q, 18 * Q, 24 * Q], 6 * Q, fill=255)), lambda x, y: tint(.91, .49, .50, 1.1 - .3 * (np.abs(x - 12) < 1)), .03),
], (110, 50, 50))

# --- speech bubbles, 226 x 134, the tail towards her head on the left or on the right. Smooth, so that the word stays sharp
def bubble(x, y, tail_left):
    w, h = 226, 134
    def shape(d, grow):
        g = int(grow * Q)
        d.rounded_rectangle([5 * Q - g, 5 * Q - g, 221 * Q + g, 98 * Q + g], 44 * Q + g, fill=255)
        tail = [(40, 84), (34, 108), (14, 127), (50, 118), (84, 92)]
        d.polygon(S(tail), fill=255)
        if grow:
            d.line(S(tail), fill=255, width=2 * g, joint="curve")
            for a, b in tail[1:4]:
                d.ellipse([a * Q - g, b * Q - g, a * Q + g, b * Q + g], fill=255)
    img = Image.new("RGBA", (w * Q, h * Q))
    ink, paper = (52, 44, 52, 255), (255, 253, 248, 255)
    img.paste(ink, mask=mask(w, h, lambda d: shape(d, 4.5)))
    img.paste(paper, mask=mask(w, h, lambda d: shape(d, 0)))
    if not tail_left:
        img = img.transpose(Image.FLIP_LEFT_RIGHT)
    font = ImageFont.truetype("ARLRDBD.TTF", 62 * Q)
    ImageDraw.Draw(img).text((113 * Q, 50 * Q), "Meow", ink, font, "mm")
    small = img.resize((w, h), Image.BOX)
    sheet.paste(small, (x, y))


bubble(0, 342, True)
bubble(230, 342, False)

root = Path(__file__).resolve().parents[2]
sheet.save(root / "src/TaskbarKitty/Cat/props.png", optimize=True)
if len(sys.argv) > 1:
    under = Image.new("RGBA", sheet.size, (127, 178, 224, 255))
    under.alpha_composite(sheet)
    under.resize((920, 960), Image.NEAREST).save(sys.argv[1])
