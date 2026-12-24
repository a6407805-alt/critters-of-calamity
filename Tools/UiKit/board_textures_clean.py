"""Clean stylized board textures (replaces the busy painted set): calm colour fields with soft, low-frequency
shading and only a few accents, so the 3D props carry the detail. Writes Assets/Resources/Board/*.png.
Run: python3 Tools/UiKit/board_textures_clean.py"""
import math, os, random, sys
import numpy as np
from PIL import Image, ImageFilter
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from board_textures import pnoise, periodic_voronoi, save, N

yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)

def soft(seed, big=180, mid=70):
    return np.clip(pnoise(N, big, seed) * 0.7 + pnoise(N, mid, seed + 1) * 0.3, -2, 2)

def mix(a, b, t):
    t = np.clip(t, 0, 1)[..., None]
    return np.array(a, np.float32) * (1 - t) + np.array(b, np.float32) * t

def dots(seed, count, rad, n=N):
    """soft round accents (periodic)"""
    r = random.Random(seed); m = np.zeros((n, n), np.float32)
    for _ in range(count):
        cx, cy, rr = r.uniform(0, n), r.uniform(0, n), r.uniform(rad * 0.6, rad * 1.3)
        dx = np.abs(xx - cx); dx = np.minimum(dx, n - dx); dy = np.abs(yy - cy); dy = np.minimum(dy, n - dy)
        m = np.maximum(m, np.clip(1 - np.sqrt(dx * dx + dy * dy) / rr, 0, 1))
    return m

def jungle():
    v = soft(101)
    col = mix((70, 112, 52), (92, 138, 62), v * 0.5 + 0.5)
    col = col * (1 - 0.05 * np.clip(pnoise(N, 40, 103), 0, 1))[..., None]          # gentle clumps
    clover = np.clip(dots(104, 70, 18) * 1.6, 0, 1) ** 1.5                            # a few soft clover patches
    col = col * (1 - clover[..., None] * 0.12) + np.array([104, 150, 70]) * clover[..., None] * 0.12
    fl = dots(105, 26, 3.2) > 0.35                                                     # very few tiny flowers
    col[fl] = col[fl] * 0.3 + np.array([236, 226, 190]) * 0.7
    save(col, 'tile_jungle')

def ruin():
    # big worn pavers on an offset grid, soft joints with a little moss
    s = N / 4
    row = np.floor(yy / s); off = (row % 2) * s * 0.5
    gx = ((xx + off) % s) / s; gy = (yy % s) / s
    edge = np.minimum(np.minimum(gx, 1 - gx), np.minimum(gy, 1 - gy)) * s
    cell = (np.floor((xx + off) / s) + row * 7) % 5
    tone = np.array([0, 8, -6, 4, -10], np.float32)[cell.astype(int)]
    col = mix((176, 164, 136), (196, 184, 154), soft(111) * 0.5 + 0.5) + tone[..., None]
    col *= (0.86 + 0.14 * np.clip(edge / 18, 0, 1))[..., None]
    joint = np.clip(1 - edge / 5, 0, 1)
    col = col * (1 - joint[..., None]) + np.array([92, 112, 66]) * joint[..., None]
    moss = np.clip((pnoise(N, 40, 113) - 0.7) * 1.5, 0, 1) * np.clip(1 - edge / 40, 0, 1)
    col = col * (1 - moss[..., None] * 0.6) + np.array([104, 138, 70]) * moss[..., None] * 0.6
    save(col, 'tile_ruin')

def stream():
    v = soft(121, 220, 90)
    col = mix((58, 140, 160), (44, 118, 146), v * 0.5 + 0.5)
    # long soft ripple bands, drifting
    rip = np.sin((yy / N) * 2 * math.pi * 7 + pnoise(N, 60, 122) * 1.6) * 0.5 + 0.5
    col += (rip ** 6)[..., None] * np.array([40, 52, 50]) * 0.55
    gl = np.clip((pnoise(N, 6, 123) - 2.6) * 2, 0, 1)
    col += gl[..., None] * 30
    save(col, 'tile_stream')

def deep():
    v = soft(131, 260, 110)
    col = mix((40, 96, 132), (30, 76, 116), v * 0.5 + 0.5)
    rip = np.sin((xx + yy) / N * 2 * math.pi * 6 + pnoise(N, 80, 132) * 2.0) * 0.5 + 0.5
    col += (rip ** 8)[..., None] * np.array([34, 50, 56]) * 0.6
    gl = np.clip((pnoise(N, 6, 133) - 2.6) * 2, 0, 1)
    col += gl[..., None] * 25
    save(col, 'water_deep')

def fire():
    v = soft(141)
    col = mix((52, 42, 36), (78, 64, 54), v * 0.5 + 0.5)
    ash = np.clip(pnoise(N, 50, 142) * 0.6, 0, 1)
    col = col * (1 - ash[..., None] * 0.35) + np.array([128, 120, 112]) * ash[..., None] * 0.35
    d1, d2, _ = periodic_voronoi(14, 143)
    crack = np.clip(1 - (d2 - d1) / 3.5, 0, 1)
    glow = np.array(Image.fromarray((crack * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(10))).astype(np.float32) / 255
    col += glow[..., None] * np.array([190, 80, 20]) * 0.8
    col = col * (1 - crack[..., None]) + np.array([255, 178, 70]) * crack[..., None]
    save(col, 'tile_fire')

def miasma():
    v = soft(151, 120, 50)
    col = mix((82, 68, 96), (104, 132, 70), v * 0.5 + 0.5)
    b = dots(152, 22, 9)
    ring = np.clip(1 - np.abs(b - 0.35) * 6, 0, 1)
    col += ring[..., None] * np.array([60, 70, 40]) * 0.6
    save(col, 'tile_miasma')

def glacier():
    v = soft(161)
    col = mix((196, 226, 240), (220, 238, 246), v * 0.5 + 0.5)
    d1, d2, _ = periodic_voronoi(10, 162)
    crack = np.clip(1 - (d2 - d1) / 2.5, 0, 1)
    col = col * (1 - crack[..., None] * 0.35) + np.array([120, 170, 200]) * crack[..., None] * 0.35
    snow = np.clip((pnoise(N, 60, 163) - 0.2) * 1.8, 0, 1)
    col = col * (1 - snow[..., None] * 0.8) + np.array([248, 250, 252]) * snow[..., None] * 0.8
    save(col, 'tile_glacier')

def leaves():
    v = soft(171)
    col = mix((150, 88, 40), (196, 132, 56), v * 0.5 + 0.5)
    spots = dots(172, 120, 20)
    col = col * (1 - spots[..., None] * 0.18) + np.array([214, 160, 70]) * spots[..., None] * 0.18
    dark = dots(173, 90, 16)
    col *= (1 - dark * 0.15)[..., None]
    save(col, 'tile_leaves')

def path():
    v = soft(181)
    col = mix((146, 116, 82), (168, 136, 98), v * 0.5 + 0.5)
    for cx in (N * 0.32, N * 0.68):
        d = np.abs(xx - cx)
        col *= (1 - 0.16 * np.clip(1 - d / 40, 0, 1))[..., None]
    save(col, 'tile_path')

def side():
    t = yy / N
    col = mix((112, 84, 56), (82, 60, 40), t)
    col = col * (1 + 0.05 * np.sin(t * 2 * math.pi * 5 + pnoise(N, 80, 191) * 0.8))[..., None]
    top = np.clip(1 - t / 0.14, 0, 1)
    col = col * (1 - top[..., None]) + np.array([84, 122, 56]) * top[..., None]
    save(col, 'tile_side')

def terrace():
    # large ashlar blocks, smooth, faint joints, a little moss in them
    s = N / 3
    row = np.floor(yy / s); off = (row % 2) * s * 0.5
    gx = ((xx + off) % s) / s; gy = (yy % s) / s
    edge = np.minimum(np.minimum(gx, 1 - gx), np.minimum(gy, 1 - gy)) * s
    v = soft(201, 260, 100)
    col = mix((150, 140, 118), (168, 158, 134), v * 0.5 + 0.5)
    col *= (0.92 + 0.08 * np.clip(edge / 14, 0, 1))[..., None]
    joint = np.clip(1 - edge / 3.5, 0, 1)
    col = col * (1 - joint[..., None] * 0.8) + np.array([88, 96, 66]) * joint[..., None] * 0.8
    save(col, 'terrace_stone')

def floor():
    v = soft(211, 260, 110)
    col = mix((52, 78, 40), (68, 98, 50), v * 0.5 + 0.5)
    patch = np.clip(pnoise(N, 70, 212) * 0.6, 0, 1)
    col = col * (1 - patch[..., None] * 0.25) + np.array([84, 70, 48]) * patch[..., None] * 0.25
    save(col, 'ground_floor')

if __name__ == '__main__':
    for f in (jungle, ruin, stream, deep, fire, miasma, glacier, leaves, path, side, terrace, floor): f()
