from PIL import Image, ImageDraw
import sys
N = 1024
grad = Image.new('RGB', (N, N))
for y in range(N):
    t = y / N; ImageDraw.Draw(grad).line([(0, y), (N, y)], fill=tuple(int(a + (b - a) * t) for a, b in zip((52, 211, 153), (5, 122, 105))))
mask = Image.new('L', (N, N), 0); ImageDraw.Draw(mask).rounded_rectangle((40, 40, N - 40, N - 40), 230, fill=255)
im = Image.new('RGBA', (N, N)); im.paste(grad, (0, 0), mask); d = ImageDraw.Draw(im)
def stroke(p, w, c):
    d.line(p, fill=c, width=w, joint='curve')
    for x, y in (p[0], p[-1]): d.ellipse((x - w / 2, y - w / 2, x + w / 2, y + w / 2), fill=c)
stroke([(285, 470), (450, 635), (750, 290)], 118, (255, 255, 255, 255))
import math
stroke([(270 + i * 4.84, 805 + 26 * math.sin(i / 100 * 6 * math.pi)) for i in range(101)], 44, (255, 255, 255, 170))
im.resize((256, 256), Image.LANCZOS).save(sys.argv[1] + '/logo.png')
im.resize((256, 256), Image.LANCZOS).save(sys.argv[1] + '/dorost.ico', sizes=[(s, s) for s in (16, 20, 24, 32, 48, 64, 256)])
