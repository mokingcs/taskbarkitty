"""Draws src/TaskbarKitty/Cat/props.png: the special-day hats, the treat, the toys, the bed, the box, the open mouths, her finds and the hats from the shop.
Needs Pillow and numpy. Usage: python tools/art/props.py [preview.png]"""
import sys
from pathlib import Path
import numpy as np
from PIL import Image, ImageDraw, ImageFont

Q = 8               # drawn this much larger, then shrunk
rng = np.random.default_rng(5)
sheet = Image.new("RGBA", (460, 1136))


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
fish_shape, fish_marks = fish, marks        # the golden one at the end has the same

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
    try:
        font = ImageFont.truetype("ARLRDBD.TTF", 62 * Q)
    except OSError:         # the same letters under the Mac's name for them
        font = ImageFont.truetype("Arial Rounded Bold.ttf", 62 * Q)
    ImageDraw.Draw(img).text((113 * Q, 50 * Q), "Meow", ink, font, "mm")
    small = img.resize((w, h), Image.BOX)
    sheet.paste(small, (x, y))


bubble(0, 342, True)
bubble(230, 342, False)

# --- cardboard box: the back goes behind her, the front in front of her. 340 x 96 and 340 x 104
def card(light):
    return lambda x, y: tint(.76, .57, .37, light + .04 * np.sin(x * .9) - .0008 * np.abs(x - 150))


w, h = 340, 96
back = mask(w, h, lambda d: d.polygon(S([(34, 22), (306, 22), (306, 95), (34, 95)]), fill=255))
flap = mask(w, h, lambda d: d.polygon(S([(34, 24), (306, 24), (326, 4), (14, 4)]), fill=255))
place(0, 480, w, h, [layer(w, h, back, lambda x, y: tint(.50, .35, .22, .95 - .004 * y), .05), layer(w, h, flap, card(1.12), .05)], (70, 44, 26))
w, h = 340, 104
front = mask(w, h, lambda d: d.polygon(S([(30, 4), (310, 4), (306, 102), (34, 102)]), fill=255))
sides = mask(w, h, lambda d: (d.polygon(S([(30, 4), (2, 34), (12, 42), (36, 18)]), fill=255), d.polygon(S([(310, 4), (338, 34), (328, 42), (304, 18)]), fill=255)))
tape = mask(w, h, lambda d: d.rectangle([152 * Q, 4 * Q, 188 * Q, 46 * Q], fill=255))
fish = mask(w, h, lambda d: (d.ellipse([228 * Q, 56 * Q, 266 * Q, 78 * Q], outline=255, width=4 * Q), d.polygon(S([(264, 67), (282, 56), (282, 78)]), fill=255), d.ellipse([236 * Q, 62 * Q, 241 * Q, 67 * Q], fill=255)))
place(0, 578, w, h, [
    layer(w, h, front, card(1), .05), layer(w, h, sides, card(1.16), .05),
    layer(w, h, tape, lambda x, y: tint(.88, .76, .56, 1.05 + 0 * x), .03),
    layer(w, h, fish, lambda x, y: tint(.42, .27, .17, 1 + 0 * x), .03),
], (70, 44, 26))

# --- wind-up mouse, 96 x 52, facing right
w, h = 96, 52
tail = mask(w, h, lambda d: d.line(S(smooth([(26, 40), (14, 42), (5, 34), (7, 24), (5, 34), (14, 43)], 8)), fill=255, width=3 * Q, joint="curve"))
body = mask(w, h, lambda d: d.polygon(S(smooth([(20, 42), (22, 26), (38, 16), (58, 17), (76, 28), (90, 40), (78, 47), (48, 48), (28, 48)])), fill=255))
ear = mask(w, h, lambda d: d.ellipse([54 * Q, 8 * Q, 74 * Q, 29 * Q], fill=255))
inner = mask(w, h, lambda d: d.ellipse([58 * Q, 12 * Q, 71 * Q, 26 * Q], fill=255))
face = mask(w, h, lambda d: (d.ellipse([75 * Q, 30 * Q, 80 * Q, 35 * Q], fill=255), d.ellipse([86 * Q, 37 * Q, 92 * Q, 43 * Q], fill=255)))
key = mask(w, h, lambda d: (d.rectangle([37 * Q, 8 * Q, 41 * Q, 20 * Q], fill=255), d.ellipse([27 * Q, 1 * Q, 39 * Q, 11 * Q], outline=255, width=3 * Q), d.ellipse([39 * Q, 1 * Q, 51 * Q, 11 * Q], outline=255, width=3 * Q)))
place(342, 480, w, h, [
    layer(w, h, tail, lambda x, y: tint(.80, .50, .50, 1 + 0 * x), .03),
    layer(w, h, key, lambda x, y: tint(.92, .74, .32, 1.1 - .01 * y), .04),
    layer(w, h, body, lambda x, y: tint(.58, .60, .66, 1.3 - .014 * y), .09),
    layer(w, h, ear, lambda x, y: tint(.52, .54, .60, 1.2 - .01 * y), .06),
    layer(w, h, inner, lambda x, y: tint(.90, .62, .62, 1 + 0 * x), .03),
    layer(w, h, face, lambda x, y: tint(.16, .12, .14, 1 + 0 * x), 0),
])

# --- small keyboard, 116 x 24
w, h = 116, 24
base = mask(w, h, lambda d: d.rounded_rectangle([1 * Q, 4 * Q, 115 * Q, 23 * Q], 4 * Q, fill=255))
keys = mask(w, h, lambda d: [d.rectangle([(7 + k * 10 + r * 2) * Q, (7 + r * 7) * Q, (13 + k * 10 + r * 2) * Q, (11 + r * 7) * Q], fill=255) for r in range(2) for k in range(10)])
place(342, 534, w, h, [
    layer(w, h, base, lambda x, y: tint(.36, .39, .47, 1.15 - .015 * y), .04),
    layer(w, h, keys, lambda x, y: tint(.88, .89, .92, 1 + 0 * x), .03),
])

# --- scarf, 140 x 104: around her neck, one end hanging down
w, h = 140, 104
loop = mask(w, h, lambda d: d.polygon(S(smooth([(6, 12), (30, 24), (70, 30), (110, 24), (134, 12), (137, 28), (112, 47), (70, 54), (28, 47), (3, 28)])), fill=255))
end = mask(w, h, lambda d: (d.polygon(S([(82, 40), (110, 36), (120, 88), (92, 93)]), fill=255), *[d.line(S([(94 + k * 6, 90), (95 + k * 6.4, 102)]), fill=255, width=3 * Q) for k in range(5)]))
knot = mask(w, h, lambda d: d.rounded_rectangle([78 * Q, 26 * Q, 112 * Q, 56 * Q], 10 * Q, fill=255))


def knit(along):
    def f(x, y):
        band = (np.floor(along(x, y) / 13) % 3 == 0)
        light = 1.1 + .12 * np.sin(x * 1.1 + y * .5) - .003 * np.abs(x - 60)
        return tuple(np.where(band, a, b) * light for a, b in ((.95, .22), (.90, .47), (.80, .60)))
    return f


place(0, 684, w, h, [
    layer(w, h, end, knit(lambda x, y: y), .06), layer(w, h, loop, knit(lambda x, y: x), .06), layer(w, h, knot, lambda x, y: tint(.22, .47, .60, 1.12 - .006 * y), .08),
], (22, 40, 52))

# --- bow, 104 x 64, and crown, 100 x 72: for friends
w, h = 104, 64
wings = mask(w, h, lambda d: (d.polygon(S(smooth([(52, 32), (30, 12), (8, 6), (4, 32), (9, 57), (30, 50)])), fill=255), d.polygon(S(smooth([(52, 32), (74, 12), (96, 6), (100, 32), (95, 57), (74, 50)])), fill=255)))
folds = mask(w, h, lambda d: [d.line(S([(52, 32), (x, y)]), fill=255, width=3 * Q) for x, y in ((22, 24), (22, 41), (82, 24), (82, 41))])
middle = mask(w, h, lambda d: d.rounded_rectangle([40 * Q, 20 * Q, 64 * Q, 45 * Q], 8 * Q, fill=255))
place(150, 684, w, h, [
    layer(w, h, wings, lambda x, y: tint(.88, .36, .48, 1.2 - .009 * y), .06),
    layer(w, h, folds, lambda x, y: tint(.62, .20, .32, 1 + 0 * x), .03),
    layer(w, h, middle, lambda x, y: tint(.94, .46, .56, 1.2 - .01 * y), .05),
], (84, 26, 42))
w, h = 100, 72
gold = mask(w, h, lambda d: (d.polygon(S([(12, 66), (4, 20), (28, 42), (50, 8), (72, 42), (96, 20), (88, 66)]), fill=255), *[d.ellipse([(x - 6) * Q, (y - 6) * Q, (x + 6) * Q, (y + 6) * Q], fill=255) for x, y in ((7, 18), (50, 8), (93, 18))]))
rim = mask(w, h, lambda d: d.polygon(S([(11, 54), (89, 54), (87, 68), (13, 68)]), fill=255))
gems = mask(w, h, lambda d: [d.ellipse([(x - 5) * Q, 56 * Q, (x + 5) * Q, 66 * Q], fill=255) for x in (28, 50, 72)])
place(260, 684, w, h, [
    layer(w, h, gold, lambda x, y: tint(.96, .76, .28, 1.2 - .5 * np.abs(x - 40) / 60), .06),
    layer(w, h, rim, lambda x, y: tint(.86, .62, .20, 1.15 - .4 * np.abs(x - 40) / 60), .05),
    layer(w, h, gems, lambda x, y: tint(.80, .20, .30, 1.2 - .02 * (y - 56)), .03),
], (92, 58, 16))

# --- golden fish, 64 x 40, and her finds, 60 x 60 each: rows of six from x = 66, the last two rows for the seasons
place(0, 792, 64, 40, [
    layer(64, 40, fish_shape, lambda x, y: tint(1.0, .80, .25, 1.22 - .016 * y), .05),
    layer(64, 40, fish_marks, lambda x, y: tint(.78, .50, .10, 1 + 0 * x), .03),
], (112, 70, 12))
F = 60


def find(n, layers, edge=(38, 26, 30)):
    place(66 + n % 6 * 62, 792 + n // 6 * 62, F, F, layers, edge)


def poly(points, n=10, curve=True):
    return mask(F, F, lambda d: d.polygon(S(smooth(points, n) if curve else points), fill=255))


def lines(paths, width):
    return mask(F, F, lambda d: [d.line(S(p), fill=255, width=int(width * Q), joint="curve") for p in paths])


def disc(cx, cy, r, ry=None):
    return mask(F, F, lambda d: d.ellipse([(cx - r) * Q, (cy - (ry or r)) * Q, (cx + r) * Q, (cy + (ry or r)) * Q], fill=255))


def flat(r, g, b):
    return lambda x, y: tint(r, g, b, 1 + 0 * x)


def lit(r, g, b, cx=22, cy=28, far=34):
    return lambda x, y: tint(r, g, b, 1.28 - .75 * np.clip(np.hypot(x - cx, y - cy) / far, 0, 1))


# button
holes = mask(F, F, lambda d: [d.ellipse([(x - 3) * Q, (y - 3) * Q, (x + 3) * Q, (y + 3) * Q], fill=255) for x in (24, 36) for y in (30, 42)])
find(0, [layer(F, F, disc(30, 36, 21), lit(.80, .28, .30), .05), layer(F, F, disc(30, 36, 14), lit(.90, .40, .40), .05), layer(F, F, holes, flat(.24, .08, .10), 0)], (70, 18, 24))
# pebble
find(1, [layer(F, F, poly([(6, 46), (12, 30), (30, 24), (50, 32), (55, 47), (42, 57), (16, 57)]), lit(.60, .64, .68, 24, 32), .1),
         layer(F, F, lines([[(14, 44), (30, 38), (50, 42)]], 3), flat(.86, .88, .90), .05)])
# leaf
find(2, [layer(F, F, poly([(8, 54), (9, 32), (24, 13), (52, 7), (50, 32), (34, 50)]), lit(.86, .46, .16, 26, 24), .08),
         layer(F, F, lines([[(4, 58), (24, 38), (46, 13)], [(24, 38), (22, 24)], [(24, 38), (38, 38)], [(34, 27), (33, 16)], [(34, 27), (45, 26)]], 2.4), flat(.55, .22, .08), .03)], (84, 34, 14))
# acorn
find(3, [layer(F, F, poly([(14, 28), (46, 28), (43, 46), (30, 58), (17, 46)]), lit(.78, .52, .26, 24, 36), .05),
         layer(F, F, lines([[(30, 14), (33, 4)]], 5), flat(.42, .28, .16), .05),
         layer(F, F, poly([(9, 29), (14, 16), (30, 10), (46, 16), (51, 29), (30, 34)]), lambda x, y: tint(.50, .34, .20, 1.05 + .25 * np.sin(x * .9) * np.sin(y * .9)), .08)], (56, 34, 18))
# bottle cap
teeth = [(30 + (23 if k % 2 else 19.5) * np.cos(k * np.pi / 18), 35 + (23 if k % 2 else 19.5) * np.sin(k * np.pi / 18)) for k in range(36)]
find(4, [layer(F, F, poly(teeth, curve=False), lit(.70, .74, .78), .04), layer(F, F, disc(30, 35, 15), lit(.22, .50, .62), .04),
         layer(F, F, poly([(20, 35), (28, 29), (36, 32), (41, 28), (41, 42), (36, 38), (28, 41)], curve=False), flat(.94, .93, .88), .03)])
# feather
find(5, [layer(F, F, poly([(12, 50), (12, 32), (26, 14), (52, 5), (49, 26), (34, 42), (20, 50)]), lambda x, y: tint(.36, .58, .78, 1.1 + .16 * np.sin((x * .4 + y) * .9)), .05),
         layer(F, F, lines([[(5, 58), (24, 36), (47, 11)]], 2.6), flat(.93, .93, .90), .02)], (22, 40, 62))
# seashell
fan = [(30, 57), (22, 53), (6, 36), (8, 22), (18, 13), (30, 10), (42, 13), (52, 22), (54, 36), (38, 53)]
find(6, [layer(F, F, poly(fan), lit(.96, .74, .66, 28, 26, 44), .04), layer(F, F, lines([[(30, 54), (x, y)] for x, y in ((12, 25), (21, 16), (30, 13), (39, 16), (48, 25))], 2.2), flat(.78, .46, .42), .03)], (110, 54, 52))
# marble
find(7, [layer(F, F, disc(30, 38, 19), lit(.30, .66, .60, 23, 30, 32), .02), layer(F, F, poly([(16, 44), (26, 32), (44, 30), (36, 40), (24, 50)]), flat(.95, .82, .36), .03),
         layer(F, F, disc(23, 29, 4), flat(1, 1, 1), 0)], (14, 52, 50))
# old key
ring = mask(F, F, lambda d: (d.ellipse([5 * Q, 28 * Q, 29 * Q, 52 * Q], fill=255), d.ellipse([11 * Q, 34 * Q, 23 * Q, 46 * Q], fill=0)))
find(8, [layer(F, F, mask(F, F, lambda d: (d.rectangle([27 * Q, 37 * Q, 56 * Q, 43 * Q], fill=255), d.rectangle([41 * Q, 42 * Q, 46 * Q, 54 * Q], fill=255), d.rectangle([50 * Q, 42 * Q, 55 * Q, 57 * Q], fill=255))), lit(.70, .52, .28, 36, 32), .08),
         layer(F, F, ring, lit(.76, .57, .30, 14, 28, 28), .08)], (62, 40, 18))
# coin, with a paw on it
paw = mask(F, F, lambda d: (d.ellipse([22 * Q, 36 * Q, 38 * Q, 49 * Q], fill=255), *[d.ellipse([(x - 3.6) * Q, (y - 4.2) * Q, (x + 3.6) * Q, (y + 4.2) * Q], fill=255) for x, y in ((18, 34), (26, 27), (35, 27), (42, 34))]))
find(9, [layer(F, F, disc(30, 36, 22), lit(.90, .70, .26), .04), layer(F, F, disc(30, 36, 18), lit(.97, .80, .36), .04), layer(F, F, paw, flat(.62, .42, .12), .03)], (96, 62, 16))
# golden bell
find(10, [layer(F, F, disc(30, 52, 5.5), flat(.60, .40, .14), .03), layer(F, F, lines([[(30, 14), (30, 6)]], 7), flat(.80, .24, .28), .03),
          layer(F, F, poly([(8, 50), (15, 40), (17, 22), (30, 11), (43, 22), (45, 40), (52, 50), (30, 53)]), lit(1.0, .80, .26, 23, 24, 42), .03),
          layer(F, F, lines([[(13, 44), (30, 47), (47, 44)]], 2.6), flat(.74, .50, .12), .02)], (104, 64, 10))
# fallen star
star = [(30 + (27 if k % 2 == 0 else 12.5) * np.sin(k * np.pi / 5), 36 - (27 if k % 2 == 0 else 12.5) * np.cos(k * np.pi / 5)) for k in range(10)]
find(11, [layer(F, F, poly(star, curve=False), lit(1.0, .90, .46, 27, 28, 46), .03), layer(F, F, lines([[(24, 33), (24, 38)], [(36, 33), (36, 38)]], 3.4), flat(.40, .24, .10), 0),
          layer(F, F, lines([[(26, 43), (30, 46), (34, 43)]], 2.4), flat(.40, .24, .10), 0)], (120, 78, 20))

# --- three for each season, from winter on
def turned(points, n, cx=30, cy=34):
    """The same points, n times around the middle."""
    return [[(cx + x * np.cos(a) - y * np.sin(a), cy + x * np.sin(a) + y * np.cos(a)) for x, y in points] for a in (k * 2 * np.pi / n for k in range(n))]


# snowflake
find(12, [layer(F, F, lines([p for q in ([(0, 0), (0, -25)], [(-8, -21), (0, -13), (8, -21)]) for p in turned(q, 6)], 4.6), lit(.72, .90, 1.0, 24, 26, 60), .03),
          layer(F, F, disc(30, 34, 5), flat(.95, .99, 1), 0)], (44, 92, 132))
# pine cone
find(13, [layer(F, F, lines([[(30, 12), (32, 4)]], 5), flat(.36, .24, .14), .05),
          layer(F, F, poly([(30, 9), (44, 20), (49, 36), (42, 52), (30, 58), (18, 52), (11, 36), (16, 20)]), lambda x, y: tint(.60, .40, .24, .82 + .5 * (((y + 3.4 * np.abs(np.sin(x * .42 + (np.floor(y / 8) % 2) * 1.57))) / 8) % 1)), .07)], (50, 30, 16))
# candy cane
hook = [(24, 57), (24, 30), (25, 19), (31, 11), (40, 11), (46, 18), (46, 27)]
find(14, [layer(F, F, lines([hook], 10), lambda x, y: tuple(np.where(((x + y) / 8).astype(int) % 2 == 0, a, b) * (1.08 - .006 * np.abs(x - 24)) for a, b in ((.86, .97), (.20, .95), (.24, .93))), .03)], (96, 22, 30))
# tulip
find(15, [layer(F, F, lines([[(30, 58), (30, 28)]], 4.4), flat(.34, .60, .28), .05), layer(F, F, poly([(30, 57), (16, 48), (11, 33), (22, 40)]), lit(.42, .70, .34, 14, 36), .05), layer(F, F, poly([(30, 57), (44, 50), (49, 36), (38, 43)]), lit(.36, .62, .30, 42, 38), .05),
          layer(F, F, poly([(30, 34), (18, 29), (16, 8), (24, 15), (30, 5), (36, 15), (44, 8), (42, 29)]), lit(.96, .46, .58, 25, 14, 34), .04)], (70, 30, 42))
# painted egg
find(16, [layer(F, F, poly([(30, 6), (43, 18), (49, 37), (42, 53), (30, 58), (18, 53), (11, 37), (17, 18)]), lambda x, y: tuple(np.choose(np.floor((y + 2.6 * np.abs(((x / 6) % 2) - 1)) / 9).astype(int) % 4, c) * (1.12 - .011 * np.hypot(x - 23, y - 24)) for c in ((.98, .55, .98, .95), (.86, .78, .93, .62), (.50, .82, .86, .68))), .03)], (92, 66, 62))
# ladybird
find(17, [layer(F, F, lines([[(24, 18), (18, 10)], [(36, 18), (42, 10)]], 2.6), flat(.16, .13, .15), 0), layer(F, F, disc(30, 22, 11, 9), flat(.20, .16, .18), .05), layer(F, F, disc(30, 40, 20, 18), lit(.88, .22, .20, 23, 32), .03),
          layer(F, F, lines([[(30, 23), (30, 58)]], 2.4), flat(.18, .12, .13), 0), layer(F, F, mask(F, F, lambda d: [d.ellipse([(x - 4) * Q, (y - 4) * Q, (x + 4) * Q, (y + 4) * Q], fill=255) for x, y in ((20, 34), (40, 34), (18, 46), (42, 46), (25, 53), (35, 53))]), flat(.16, .11, .13), 0)], (44, 18, 20))
# strawberry
find(18, [layer(F, F, poly([(30, 58), (17, 46), (10, 28), (18, 18), (30, 20), (42, 18), (50, 28), (43, 46)]), lit(.92, .24, .24, 22, 28, 40), .03),
          layer(F, F, mask(F, F, lambda d: [d.ellipse([(x - 1.6) * Q, (y - 2) * Q, (x + 1.6) * Q, (y + 2) * Q], fill=255) for x, y in ((20, 31), (30, 33), (40, 31), (25, 41), (35, 41), (30, 50))]), flat(1, .86, .48), 0),
          layer(F, F, poly([(30, 5), (33, 14), (45, 12), (39, 21), (30, 26), (21, 21), (15, 12), (27, 14)], curve=False), flat(.38, .64, .28), .06)], (84, 20, 26))
# starfish
find(19, [layer(F, F, mask(F, F, lambda d: [d.polygon(S(smooth([(30 + r * np.sin(k * np.pi / 5 + t), 35 - r * np.cos(k * np.pi / 5 + t)) for k in range(10) for t, r in ((0, 26 if k % 2 == 0 else 11),)], 8)), fill=255)]), lit(.98, .60, .34, 26, 28, 44), .06),
          layer(F, F, mask(F, F, lambda d: [d.ellipse([(x - 1.7) * Q, (y - 1.7) * Q, (x + 1.7) * Q, (y + 1.7) * Q], fill=255) for r in (6, 13) for q in turned([(0, -r)], 5, 30, 35) for x, y in q]), flat(1, .86, .62), 0)], (112, 52, 24))
# sunflower
find(20, [layer(F, F, mask(F, F, lambda d: [d.polygon(S(smooth(q, 8)), fill=255) for q in turned([(-4, -10), (0, -27), (4, -10)], 12, 30, 32)]), lit(1.0, .80, .22, 24, 24, 50), .04), layer(F, F, disc(30, 32, 12), lambda x, y: tint(.46, .28, .16, 1.05 + .3 * np.sin(x * 1.6) * np.sin(y * 1.6)), .08)], (110, 68, 14))
# chestnut
find(21, [layer(F, F, poly([(30, 9), (44, 20), (53, 36), (46, 52), (30, 57), (14, 52), (7, 36), (16, 20)]), lit(.58, .28, .16, 22, 28, 40), .04), layer(F, F, poly([(12, 46), (30, 41), (48, 46), (42, 55), (30, 57), (18, 55)]), lit(.86, .70, .50, 26, 46), .05)], (48, 22, 12))
# toadstool
find(22, [layer(F, F, poly([(22, 30), (38, 30), (41, 56), (30, 59), (19, 56)]), lit(.95, .90, .80, 26, 40), .04), layer(F, F, poly([(4, 33), (10, 17), (30, 7), (50, 17), (56, 33), (30, 38)]), lit(.86, .22, .20, 22, 16, 44), .03),
          layer(F, F, mask(F, F, lambda d: [d.ellipse([(x - r) * Q, (y - r * .8) * Q, (x + r) * Q, (y + r * .8) * Q], fill=255) for x, y, r in ((18, 23, 4.5), (33, 16, 4), (43, 27, 4), (29, 30, 3))]), flat(.98, .95, .90), 0)], (74, 24, 24))
# little pumpkin
find(23, [layer(F, F, lines([[(30, 20), (31, 11), (37, 6)]], 5.4), flat(.40, .50, .22), .05), layer(F, F, poly([(30, 17), (46, 18), (56, 32), (52, 50), (38, 57), (22, 57), (8, 50), (4, 32), (14, 18)]), lambda x, y: tint(.94, .54, .16, 1.12 - .26 * np.abs(np.sin((x - 30) * .16)) ** 3 - .009 * np.hypot(x - 22, y - 28)), .04),
          layer(F, F, lines([[(30, 20), (30, 55)], [(20, 21), (16, 37), (21, 54)], [(40, 21), (44, 37), (39, 54)]], 2), flat(.72, .34, .08), 0)], (100, 48, 12))

# --- from the shop: a wreath of flowers, 124 x 56, and a graduate's cap, 150 x 90
w, h = 124, 56
leaves = mask(w, h, lambda d: [d.ellipse([(x - 11) * Q, (y - 6) * Q, (x + 11) * Q, (y + 6) * Q], fill=255) for x, y in ((14, 30), (38, 39), (62, 42), (86, 39), (110, 30))])
at = [(12, 22), (36, 32), (62, 35), (88, 32), (112, 22)]
petals = [mask(w, h, lambda d: [d.ellipse([(cx + 7 * np.cos(k * 1.257) - 5.4) * Q, (cy + 7 * np.sin(k * 1.257) - 5.4) * Q, (cx + 7 * np.cos(k * 1.257) + 5.4) * Q, (cy + 7 * np.sin(k * 1.257) + 5.4) * Q], fill=255) for i, (cx, cy) in enumerate(at) if i % 2 == odd for k in range(5)]) for odd in (0, 1)]
hearts = mask(w, h, lambda d: [d.ellipse([(x - 4) * Q, (y - 4) * Q, (x + 4) * Q, (y + 4) * Q], fill=255) for x, y in at])
place(0, 1042, w, h, [layer(w, h, leaves, lambda x, y: tint(.40, .66, .34, 1.1 - .006 * y), .08), layer(w, h, petals[0], lambda x, y: tint(.97, .62, .72, 1.12 - .006 * y), .04), layer(w, h, petals[1], lambda x, y: tint(.97, .95, .90, 1.05 - .004 * y), .04), layer(w, h, hearts, flat(.96, .76, .26), .03)], (74, 52, 48))
w, h = 150, 90
skull = mask(w, h, lambda d: d.polygon(S(smooth([(36, 40), (75, 50), (114, 40), (114, 72), (75, 84), (36, 72)])), fill=255))
board = mask(w, h, lambda d: d.polygon(S([(75, 6), (146, 32), (75, 58), (4, 32)]), fill=255))
tassel = mask(w, h, lambda d: (d.line(S([(75, 31), (124, 40), (126, 62)]), fill=255, width=3 * Q, joint="curve"), d.polygon(S([(122, 60), (130, 60), (133, 82), (119, 82)]), fill=255), d.ellipse([70 * Q, 28 * Q, 80 * Q, 35 * Q], fill=255)))
place(150, 1042, w, h, [layer(w, h, skull, lambda x, y: tint(.20, .22, .33, 1.2 - .5 * np.abs(x - 62) / 60), .06), layer(w, h, board, lambda x, y: tint(.27, .30, .44, 1.25 - .012 * y), .05), layer(w, h, tassel, lambda x, y: tint(.96, .76, .28, 1.12 - .004 * y), .05)], (18, 18, 30))

root = Path(__file__).resolve().parents[2]
sheet.save(root / "src/TaskbarKitty/Cat/props.png", optimize=True)
if len(sys.argv) > 1:
    under = Image.new("RGBA", sheet.size, (127, 178, 224, 255))
    under.alpha_composite(sheet)
    under.resize((920, 2272), Image.NEAREST).save(sys.argv[1])
