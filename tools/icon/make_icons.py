"""Dev tool: draws the app's icon set from scratch (docs/name-and-icon.md) and writes it.

A cyanotype sheet: a rounded square of Prussian blue with a faint grid, and on it a white drawing of a machine
(a square with a smaller square inside) fed by a belt (two lines with a chevron), as a blueprint would show one.
Each size is drawn on its own at 8x and scaled down, with strokes kept at least a pixel wide, so 16 px stays
readable. Writes Cyanotype.ico (16 to 256) next to the app's project, and PNGs of each size to the folder given.

    python make_icons.py OUT_DIR
Needs Pillow (dev only; the app ships only the .ico it writes).
"""
import os
import sys
from PIL import Image, ImageDraw

SIZES = [16, 20, 24, 32, 40, 48, 64, 96, 128, 256]
DEEP = (14, 42, 71)        # Cyanotype WindowBackgroundBrush #0E2A47
SHEET = (27, 79, 138)      # a brighter Prussian blue for the sheet's centre
GRID = (127, 212, 255)     # AccentBrush #7FD4FF
INK = (232, 238, 244)      # TextBrush #E8EEF4


def draw(size):
    k = 8
    n = size * k
    img = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    u = n / 16.0                       # one unit: the icon is laid out on a 16 x 16 grid
    px = k                             # one output pixel, in drawing pixels
    def w(units):                      # a stroke width: so many units, never under a pixel
        return max(px, round(units * u))
    radius = round(2.5 * u) if size >= 24 else round(1.5 * u)
    # the sheet: deep blue edge, brighter centre
    d.rounded_rectangle([0, 0, n - 1, n - 1], radius=radius, fill=DEEP)
    inset = max(px, round(0.75 * u))
    d.rounded_rectangle([inset, inset, n - 1 - inset, n - 1 - inset], radius=max(0, radius - inset), fill=SHEET)
    # the grid: every 2 units at 48 px and up, every 4 below; faint
    step = 2 if size >= 48 else 4
    grid = GRID + (70 if size >= 48 else 55,)
    layer = Image.new("RGBA", (n, n), (0, 0, 0, 0))
    g = ImageDraw.Draw(layer)
    for i in range(step, 16, step):
        p = round(i * u)
        g.line([(p, inset), (p, n - inset)], fill=grid, width=px)
        g.line([(inset, p), (n - inset, p)], fill=grid, width=px)
    img = Image.alpha_composite(img, layer)
    d = ImageDraw.Draw(img)
    # the machine: a square at units 3..9, a smaller one inside
    s = w(1.0 if size >= 32 else 1.2)
    d.rectangle([round(3 * u), round(5 * u), round(9.5 * u), round(11.5 * u)], outline=INK, width=s)
    if size >= 24:
        d.rectangle([round(5 * u), round(7 * u), round(7.5 * u), round(9.5 * u)], outline=INK, width=w(0.7))
    # the belt: two lines from the machine to the right edge, a chevron between them
    y1, y2 = round(7 * u), round(9.5 * u)
    x0, x1 = round(9.5 * u), round(14 * u)
    bw = w(0.7 if size >= 32 else 1.0)
    d.line([(x0, y1), (x1, y1)], fill=INK, width=bw)
    d.line([(x0, y2), (x1, y2)], fill=INK, width=bw)
    if size >= 32:
        cx, cy = round(11.4 * u), (y1 + y2) // 2
        h = round(0.8 * u)
        d.line([(cx, cy - h), (cx + h, cy), (cx, cy + h)], fill=INK, width=w(0.6), joint="curve")
    return img.resize((size, size), Image.LANCZOS)


def main():
    out = sys.argv[1] if len(sys.argv) > 1 else "."
    os.makedirs(out, exist_ok=True)
    images = [draw(s) for s in SIZES]
    for s, im in zip(SIZES, images):
        im.save(os.path.join(out, f"cyanotype-{s}.png"))
    here = os.path.dirname(os.path.abspath(__file__))
    ico = os.path.join(here, "..", "..", "src", "Blueprint.App", "Cyanotype.ico")
    images[-1].save(ico, sizes=[(s, s) for s in SIZES], append_images=images[:-1])
    # a preview sheet: every size on the dark and the light taskbar
    sheet = Image.new("RGBA", (sum(SIZES) + 12 * len(SIZES) + 12, 2 * 256 + 36), (32, 32, 32, 255))
    ImageDraw.Draw(sheet).rectangle([0, 256 + 18, sheet.width, sheet.height], fill=(243, 243, 243, 255))
    x = 12
    for s, im in zip(SIZES, images):
        sheet.alpha_composite(im, (x, 12 + 256 - s))
        sheet.alpha_composite(im, (x, 256 + 24 + 256 - s))
        x += s + 12
    sheet.save(os.path.join(out, "cyanotype-sheet.png"))
    print("wrote", os.path.normpath(ico))


if __name__ == "__main__":
    main()
