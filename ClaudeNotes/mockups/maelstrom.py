# Shard Maelstrom mockup (amulet special, 2026-12-28): lens light (caustics + beams) on a darkened room, the amulet raised,
# a ring of big tumbling shards spiralling out to the walls and back. Rough: shards ignore walls, no enemies reacting.
import numpy as np, math
from PIL import Image, ImageDraw
BASE = Image.open('maelstrom_base.png').convert('RGB').resize((720, 405), Image.NEAREST)
W, H = BASE.size; LW, LH = (W + 1) // 2, (H + 1) // 2            # effects at half resolution, in whole game-ish pixels
base = np.asarray(BASE).astype(np.float32)
TEAL = np.array([40, 200, 170], np.float32); PALE = np.array([190, 255, 236], np.float32); DEEP = np.array([12, 70, 66], np.float32)
FPS, T = 15, 4.0
AM = (150, 240, 300, 405)                              # the amulet's box in the base frame
amulet = BASE.crop(AM)
yy, xx = np.mgrid[0:LH, 0:LW].astype(np.float32)
BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]], np.float32) / 16
bay = np.tile(BAYER, (LH // 4 + 1, LW // 4 + 1))[:LH, :LW]
def smooth(a, b, x): x = min(1, max(0, (x - a) / (b - a))); return x * x * (3 - 2 * x)
def project(p, pitch=-0.14):
    x, y, z = p; c, s = math.cos(pitch), math.sin(pitch)
    y2, z2 = y * c - z * s, y * s + z * c
    if z2 < 0.25: return None
    f = H / 2 / math.tan(math.radians(30))
    return W / 2 + x / z2 * f, H / 2 - y2 / z2 * f, z2
def sliver(d, cx, cy, ang, length, alpha):
    dx, dy = math.cos(ang), math.sin(ang); n = max(3, int(length))
    for i in range(n):
        k = i / (n - 1)
        col = tuple(int(v) for v in (DEEP * (1 - k) * 0 + TEAL * (1 - k) + PALE * k))
        w = max(1, int(length * 0.18 * (1 - abs(k - 0.6))))
        x, y = cx + dx * (k - 0.5) * length, cy + dy * (k - 0.5) * length
        d.rectangle((x - w, y - w, x + w, y + w), fill=col)
def frame(t):
    dark = smooth(0.0, 0.6, t) * (1 - smooth(3.5, 4.0, t))
    lens = smooth(0.3, 0.9, t) * (1 - smooth(3.4, 3.9, t))
    raise_ = smooth(0.0, 0.5, t) * (1 - smooth(3.6, 4.0, t))
    img = base * (1 - 0.7 * dark)
    # caustics: sharp bright lines where three waves cancel, turning with the amulet; dithered to two levels
    a = t * 0.9
    u = xx * math.cos(a) - yy * math.sin(a); v = xx * math.sin(a) + yy * math.cos(a)
    w = np.sin(u * 0.11 + t * 1.7) + np.sin(v * 0.13 - t * 1.3) + np.sin((u + v) * 0.08 + t * 2.1)
    c = np.clip(1 - np.abs(w) / 0.9, 0, 1) ** 3
    lum = base[::2, ::2].mean(axis=2)[:LH, :LW] / 255
    level = c * lens * (0.35 + 0.65 * lum)
    on = (level > bay * 0.9).astype(np.float32) * np.clip(level * 1.6, 0, 1)
    # beams from the amulet: three wedges turning
    ox, oy = (AM[0] + 75) / 2, (AM[1] + 40 - 90 * raise_) / 2
    ang = np.arctan2(yy - oy, xx - ox)
    beam = np.zeros_like(xx)
    for k in range(3):
        da = np.angle(np.exp(1j * (ang - (t * 1.4 + k * 2.094))))
        beam = np.maximum(beam, np.clip(1 - np.abs(da) / 0.05, 0, 1))
    beam *= lens * 0.6 * (bay < 0.5)
    glow = np.clip(on * 0.9 + beam, 0, 1)[..., None]
    glow = np.repeat(np.repeat(glow, 2, 0), 2, 1)[:H, :W]
    img = img * (1 - glow * 0.6) + TEAL * glow * 0.6 + PALE * (glow > 0.85) * 0.25
    out = Image.fromarray(np.clip(img, 0, 255).astype(np.uint8))
    d = ImageDraw.Draw(out)
    # the shards: out from 0.6 m to 9 m (spiralling), then back
    if 0.8 <= t <= 3.5:
        if t < 2.2: r = 0.6 + 8.4 * smooth(0.8, 2.2, t)
        else: r = 9 - 8.4 * smooth(2.2, 3.5, t)
        spin = t * 2.4
        pts = []
        for i in range(16):
            a = i * math.tau / 16 + spin
            p = project((math.sin(a) * r, -0.35 + 0.15 * math.sin(a * 3 + t * 4), math.cos(a) * r))
            if p: pts.append((p, a))
        for (sx, sy, z), a in sorted(pts, key=lambda q: -q[0][2]):
            L = min(55, (H / 2 / math.tan(math.radians(30))) / z * 0.55)
            hr = L * 0.6
            for yy2 in range(int(sy - hr), int(sy + hr), 2):          # dithered teal halo
                for xx2 in range(int(sx - hr), int(sx + hr), 2):
                    q = math.hypot(xx2 - sx, (yy2 - sy)) / hr
                    if q < 1 and ((xx2 // 2 + yy2 // 2) % 2 == 0 or q < 0.5) and 0 <= xx2 < W and 0 <= yy2 < H:
                        d.rectangle((xx2, yy2, xx2 + 1, yy2 + 1), fill=(24, 110, 96) if q > 0.5 else (34, 160, 136))
            sliver(d, sx, sy, a * 3 + t * 9, L, 1)
    # the amulet, raised (its old spot cleared to the dark floor)
    if raise_ > 0: d.rectangle(AM, fill=(int(base[400, 160, 0] * 0.3), 0, 0))
    out.paste(amulet, (AM[0] + int(40 * raise_), AM[1] - int(90 * raise_)), Image.fromarray(((np.asarray(amulet).sum(axis=2) > 30) * 255).astype(np.uint8)))
    if 3.5 <= t < 3.7:   # the shards home in: a flash on the amulet
        cx, cy = AM[0] + 75 + int(40 * raise_), AM[1] + 100 - int(90 * raise_)
        for rr, col in ((46, (40, 200, 170)), (30, (190, 255, 236))):
            d.ellipse((cx - rr, cy - rr, cx + rr, cy + rr), outline=col, width=3)
    return out
frames = [frame(i / FPS) for i in range(int(T * FPS))]
frames[0].save('maelstrom.gif', save_all=True, append_images=frames[1:], duration=int(1000 / FPS), loop=0)
sheet = Image.new('RGB', (W * 2, H * 2))
for j, t in enumerate([0.7, 1.3, 2.0, 3.0]): sheet.paste(frame(t), ((j % 2) * W, (j // 2) * H))
sheet.save('maelstrom.png'); print('ok')
