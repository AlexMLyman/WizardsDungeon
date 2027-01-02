# Candidate sprites for the special items (2027-01-01): 32 Rogues pendants, rings, scrolls and books, labelled.
from PIL import Image, ImageDraw
T = Image.open('../../../Assets/Sprites/32_rogues/items.png').convert('RGBA')
names = {}
for line in open('../../../Assets/Sprites/32_rogues/items.txt'):
    line = line.strip()
    if len(line) > 4 and line[0].isdigit() and '.' in line:
        k, n = line.split(' ', 1); names[k.rstrip('.')] = n
rows = [17, 18, 19, 22]
out = Image.new('RGBA', (20 + 8 * 130, 30 + len(rows) * 150), (18, 18, 22, 255)); d = ImageDraw.Draw(out)
d.text((20, 8), '32 Rogues items: pendants (17), rings (18-19), scrolls and books (22)', fill=(255, 210, 120))
for ri, r in enumerate(rows):
    for ci in range(8):
        key = f'{r}.{chr(97 + ci)}'
        if key not in names: continue
        t = T.crop((ci * 32, (r - 1) * 32, ci * 32 + 32, r * 32)).resize((96, 96), Image.NEAREST)
        x, y = 20 + ci * 130, 30 + ri * 150
        out.paste(t, (x, y), t)
        d.text((x, y + 100), key, fill=(200, 200, 200)); d.text((x, y + 114), names[key][:18], fill=(230, 230, 230))
out.save('candidates.png')
