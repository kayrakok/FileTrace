"""Generates the QuickFlow icon (ICO with 16-256 px frames and a 512 px PNG). Run: python3 build/make_icon.py"""
import math, os, sys
from PIL import Image, ImageDraw, ImageFilter

S = 1024  # supersampled canvas
OUT = os.path.join(os.path.dirname(__file__), "..", "src", "QuickFlow.App", "Assets")

def lerp(a, b, t): return tuple(int(a[i] + (b[i] - a[i]) * t) for i in range(3))

def gradient(size, c1, c2):
    g = Image.new("RGB", (size, size))
    px = g.load()
    for y in range(size):
        for x in range(size):
            t = (x * 0.55 + y * 0.45) / size
            px[x, y] = lerp(c1, c2, min(1, max(0, t)))
    return g

def build():
    violet, cyan = (139, 124, 246), (46, 197, 232)
    base = gradient(S, violet, cyan).convert("RGBA")
    mask = Image.new("L", (S, S), 0)
    m = ImageDraw.Draw(mask)
    pad = int(S * 0.06)
    m.rounded_rectangle([pad, pad, S - pad, S - pad], radius=int(S * 0.24), fill=255)
    icon = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    icon.paste(base, (0, 0), mask)

    # Soft inner highlight at the top.
    hl = Image.new("L", (S, S), 0)
    ImageDraw.Draw(hl).ellipse([-S * 0.2, -S * 0.75, S * 1.2, S * 0.45], fill=60)
    hl = hl.filter(ImageFilter.GaussianBlur(S * 0.05))
    white = Image.new("RGBA", (S, S), (255, 255, 255, 0))
    white.putalpha(Image.composite(hl, Image.new("L", (S, S), 0), mask))
    icon = Image.alpha_composite(icon, white)

    # Mark: a "Q" ring whose tail becomes a forward flow stroke.
    mark = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    d = ImageDraw.Draw(mark)
    cx, cy, r, w = S * 0.47, S * 0.47, S * 0.235, int(S * 0.085)
    # Full ring plus a tail leaving it at 45 degrees: a "Q" that also reads as "search".
    d.ellipse([cx - r - w / 2, cy - r - w / 2, cx + r + w / 2, cy + r + w / 2], fill=(255, 255, 255, 255))
    d.ellipse([cx - r + w / 2, cy - r + w / 2, cx + r - w / 2, cy + r - w / 2], fill=(0, 0, 0, 0))
    x0, y0 = cx + r * math.cos(math.radians(45)), cy + r * math.sin(math.radians(45))
    x1, y1 = S * 0.765, S * 0.765
    d.line([x0, y0, x1, y1], fill=(255, 255, 255, 255), width=w)
    d.ellipse([x1 - w / 2, y1 - w / 2, x1 + w / 2, y1 + w / 2], fill=(255, 255, 255, 255))
    # Small spark (speed accent) top-right.
    sx, sy, sr = S * 0.74, S * 0.255, S * 0.055
    d.polygon([(sx, sy - sr), (sx + sr * 0.28, sy - sr * 0.28), (sx + sr, sy), (sx + sr * 0.28, sy + sr * 0.28),
               (sx, sy + sr), (sx - sr * 0.28, sy + sr * 0.28), (sx - sr, sy), (sx - sr * 0.28, sy - sr * 0.28)], fill=(255, 255, 255, 235))

    shadow = Image.new("RGBA", (S, S), (20, 10, 60, 0))
    shadow.putalpha(mark.split()[3].filter(ImageFilter.GaussianBlur(S * 0.02)).point(lambda a: int(a * 0.35)))
    icon = Image.alpha_composite(icon, Image.new("RGBA", (S, S), (0, 0, 0, 0)))
    offset = Image.new("RGBA", (S, S), (0, 0, 0, 0))
    offset.paste(shadow, (0, int(S * 0.012)), shadow)
    icon = Image.alpha_composite(icon, offset)
    icon = Image.alpha_composite(icon, mark)
    return icon

def main():
    os.makedirs(OUT, exist_ok=True)
    icon = build()
    icon.resize((512, 512), Image.LANCZOS).save(os.path.join(OUT, "QuickFlow.png"))
    sizes = [256, 128, 64, 48, 40, 32, 24, 20, 16]
    frames = [icon.resize((s, s), Image.LANCZOS) for s in sizes]
    frames[0].save(os.path.join(OUT, "QuickFlow.ico"), sizes=[(s, s) for s in sizes], append_images=frames[1:])
    print("icon written to", os.path.abspath(OUT))

if __name__ == "__main__":
    main()
