# Amulet readiness mockups (2026-12-28). Fire at t=0, cooldown 0.75 s, then rest. Three looks side by side.
from PIL import Image, ImageDraw
import math
CR = Image.open('../../Assets/Sprites/weapons/amulet_crystal.png').convert('RGBA')
bb = CR.getbbox(); CR = CR.crop(bb); W, H = CR.size
TEAL = (40, 200, 170); DEEP = (12, 56, 58); PALE = (236, 255, 246)
CD, LOOP, FPS = 0.75, 1.6, 30
BG = (14, 12, 18)
P = 3            # canvas pixels per crystal pixel; halo steps are half pixels (1 canvas px)
C = 100          # canvas half-res size
def halo(img, cx, cy, radius, strength):
    radius *= 1.5
    if radius <= 0 or strength <= 0: return
    px = img.load()
    for y in range(img.height):
        for x in range(img.width):
            d = math.hypot(x + .5 - cx, y + .5 - cy) / radius
            if d >= 1: continue
            a = (1 - d) ** 2 * strength
            a = round(a * 4) / 4 * 0.55          # stepped levels like the in-game halo
            r, g, b = px[x, y][:3]
            px[x, y] = tuple(int(c + (t - c) * a) for c, t in zip((r, g, b), TEAL))
def crystal(img, ox, oy, tint=0.0, fill=None, glint=None):
    for y in range(H):
        for x in range(W):
            r, g, b, a = CR.getpixel((x, y))
            if a < 128: continue
            c = (r, g, b)
            if fill is not None and (H - y) / H > fill: tint_here = 0.7
            else: tint_here = tint
            if tint_here: c = tuple(int(v + (d - v) * tint_here) for v, d in zip(c, DEEP))
            if glint is not None and abs((x + y) - glint) < 1.5: c = PALE
            for dy in range(P):
                for dx in range(P):
                    img.putpixel((ox + x * P + dx, oy + y * P + dy), c)
def ease(t): return t
def frame(t):
    out = Image.new('RGB', (C * 3 + 40, C + 20), BG)
    ready = t >= CD; p = min(1, t / CD); since = t - CD
    pop = max(0, 1 - since / 0.25) if ready else 0
    for i in range(3):
        img = Image.new('RGB', (C, C), BG)
        cx = cy = C / 2
        ox, oy = int(cx - W * P / 2), int(cy - H * P / 2)
        if i == 0:   # A: the halo shrinks to nothing on the shot and grows back; a ring pops when ready
            halo(img, cx, cy, 6 + 22 * p + 8 * pop, 0.35 + 0.65 * p + 0.6 * pop)
            crystal(img, ox, oy, tint=0.5 * (1 - p) if not ready else 0, glint=(since / 0.25) * (W + H) if 0 <= since < 0.25 else None)
            if 0 < pop:
                d = ImageDraw.Draw(img); r = 38 + (1 - pop) * 4
                d.ellipse((cx - r, cy - r, cx + r, cy + r), outline=tuple(int(v * pop + b * (1 - pop)) for v, b in zip(TEAL, BG)))
        elif i == 1: # B: the crystal goes dark and refills from the bottom; glint when full
            halo(img, cx, cy, 28, 0.3 + 0.7 * (1 if ready else 0.3) + 0.6 * pop)
            crystal(img, ox, oy, fill=None if ready else p, glint=(since / 0.25) * (W + H) if 0 <= since < 0.25 else None)
        else:        # C: motes spiral in from the halo's edge, the halo builds; they meet at ready with a flash
            halo(img, cx, cy, 10 + 18 * p + 8 * pop, 0.3 + 0.7 * p + 0.6 * pop)
            crystal(img, ox, oy, tint=0.5 * (1 - p) if not ready else 0, glint=(since / 0.25) * (W + H) if 0 <= since < 0.25 else None)
            if not ready:
                for k in range(5):
                    a = k / 5 * 6.283 + p * 4
                    rr = 26 * (1 - p) + 3
                    img.putpixel((int(cx + rr * math.cos(a)), int(cy + rr * math.sin(a))), PALE)
        out.paste(img, (10 + i * (C + 10), 10))
    return out.resize((out.width * 4, out.height * 4), 0)
frames = [frame(i / FPS) for i in range(int(LOOP * FPS))]
frames[0].save('amulet_ready.gif', save_all=True, append_images=frames[1:], duration=int(1000 / FPS), loop=0)
sheet = Image.new('RGB', (frames[0].width, frames[0].height * 5))
for j, t in enumerate([0.05, 0.3, 0.6, 0.78, 1.2]): sheet.paste(frame(t), (0, j * frames[0].height))
sheet.save('amulet_ready.png'); print('ok', CR.size)
