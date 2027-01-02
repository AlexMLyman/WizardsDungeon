# Rogues and animals sheets, labelled, for picking enemies (2027-01-01).
from PIL import Image, ImageDraw
def sheet(name, title):
    T = Image.open('../../../Assets/Sprites/32_rogues/%s.png' % name).convert('RGBA')
    names = []
    for line in open('../../../Assets/Sprites/32_rogues/%s.txt' % name):
        line = line.strip()
        if len(line) > 4 and line[0].isdigit() and '. ' in line:
            k, n = line.split(' ', 1); names.append((k.rstrip('.'), n))
    S = 3; C = 32 * S + 24; cols = 8
    rows = (len(names) + cols - 1) // cols
    out = Image.new('RGBA', (20 + cols * C, 30 + rows * (32 * S + 34)), (18, 18, 22, 255)); d = ImageDraw.Draw(out)
    d.text((20, 8), title, fill=(255, 210, 120))
    for i, (k, n) in enumerate(names):
        r, c = k.split('.'); r = int(r); c = ord(c) - 97
        t = T.crop((c * 32, (r - 1) * 32, c * 32 + 32, r * 32)).resize((32 * S, 32 * S), Image.NEAREST)
        x, y = 20 + (i % cols) * C, 30 + (i // cols) * (32 * S + 34)
        out.paste(t, (x, y), t)
        d.text((x, y + 32 * S + 2), k, fill=(170, 170, 170)); d.text((x + 28, y + 32 * S + 2), n[:16], fill=(235, 235, 235))
    out.save(name + '_sheet.png'); print(name, T.size, len(names))
sheet('rogues', '32 Rogues rogues (3x)')
sheet('animals', '32 Rogues animals (3x)')
