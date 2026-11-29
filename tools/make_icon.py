"""Draw the Thunderstore icon: a badge like the game's icons (white ring, black disc) with a white pause sign.

Usage: python -I tools/make_icon.py thunderstore/icon.png
"""
import sys

from PIL import Image, ImageDraw

SIZE = 256
SCALE = 4  # draw big, then shrink, for smooth edges


def main(dst):
    s = SIZE * SCALE
    img = Image.new("RGBA", (s, s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    pad = 6 * SCALE
    ring = 14 * SCALE
    d.ellipse([pad, pad, s - pad, s - pad], fill=(255, 255, 255, 255))
    d.ellipse([pad + ring, pad + ring, s - pad - ring, s - pad - ring], fill=(12, 12, 14, 255))
    bar_w, bar_h, gap = 30 * SCALE, 110 * SCALE, 26 * SCALE
    top = (s - bar_h) // 2
    for x in ((s - gap) // 2 - bar_w, (s + gap) // 2):
        d.rounded_rectangle([x, top, x + bar_w, top + bar_h], radius=6 * SCALE, fill=(255, 255, 255, 255))
    img.resize((SIZE, SIZE), Image.LANCZOS).save(dst)


if __name__ == "__main__":
    main(sys.argv[1])
