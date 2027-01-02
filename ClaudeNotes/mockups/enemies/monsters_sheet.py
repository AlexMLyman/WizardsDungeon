# The whole 32 Rogues monster sheet, labelled, for picking the roster (2027-01-01).
from PIL import Image, ImageDraw
T = Image.open('../../../Assets/Sprites/32_rogues/monsters.png').convert('RGBA')
names = []
for line in open('../../../Assets/Sprites/32_rogues/monsters.txt'):
    line = line.strip()
    if len(line) > 4 and line[0].isdigit() and '. ' in line:
        k, n = line.split(' ', 1); names.append((k.rstrip('.'), n))
S = 3; C = 32 * S + 24
cols = 8
rows = (len(names) + cols - 1) // cols
out = Image.new('RGBA', (20 + cols * C, 30 + rows * (32 * S + 34)), (18, 18, 22, 255)); d = ImageDraw.Draw(out)
d.text((20, 8), '32 Rogues monsters (3x)', fill=(255, 210, 120))
for i, (k, n) in enumerate(names):
    r, c = k.split('.'); r = int(r); c = ord(c) - 97
    t = T.crop((c * 32, (r - 1) * 32, c * 32 + 32, r * 32)).resize((32 * S, 32 * S), Image.NEAREST)
    x, y = 20 + (i % cols) * C, 30 + (i // cols) * (32 * S + 34)
    out.paste(t, (x, y), t)
    d.text((x, y + 32 * S + 2), k, fill=(170, 170, 170)); d.text((x + 28, y + 32 * S + 2), n[:16], fill=(235, 235, 235))
out.save('monsters_sheet.png'); print(T.size, len(names))
