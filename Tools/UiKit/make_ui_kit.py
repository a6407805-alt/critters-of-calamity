"""Draws the ruin UI kit: slabs, parchment plates, card frames, chips, bands, meter parts and small icons.
Output: Assets/Resources/UIToolkit/Textures/kit_*.png (with .meta files: uncompressed, no mipmaps, clamp).
Run: python3 Tools/UiKit/make_ui_kit.py"""
import math, os, random, uuid, sys
import cairocffi as cairo
from PIL import Image, ImageFilter
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
OUT = os.path.join(ROOT, 'Assets', 'Resources', 'UIToolkit', 'Textures')

def hexc(h, a=1.0):
    h = h.lstrip('#'); return (int(h[0:2], 16) / 255, int(h[2:4], 16) / 255, int(h[4:6], 16) / 255, a)

def surface(w, h):
    s = cairo.ImageSurface(cairo.FORMAT_ARGB32, w, h); return s, cairo.Context(s)

def rrect(c, x, y, w, h, r):
    c.new_sub_path()
    c.arc(x + w - r, y + r, r, -math.pi / 2, 0); c.arc(x + w - r, y + h - r, r, 0, math.pi / 2)
    c.arc(x + r, y + h - r, r, math.pi / 2, math.pi); c.arc(x + r, y + r, r, math.pi, 1.5 * math.pi); c.close_path()

def to_pil(s):
    w, h = s.get_width(), s.get_height()
    a = np.frombuffer(s.get_data(), np.uint8).reshape(h, w, 4).copy()
    b, g, r, al = a[..., 0].astype(np.float32), a[..., 1].astype(np.float32), a[..., 2].astype(np.float32), a[..., 3].astype(np.float32)
    nz = al > 0
    for ch in (r, g, b): ch[nz] = np.clip(ch[nz] * 255.0 / al[nz], 0, 255)
    return Image.fromarray(np.dstack([r, g, b, al]).astype(np.uint8), 'RGBA')

def grain(img, amount, seed=1, scale=1.0):
    rng = np.random.default_rng(seed)
    a = np.array(img).astype(np.float32)
    n = rng.normal(0, 1, a.shape[:2]).astype(np.float32)
    if scale > 1:
        n = np.array(Image.fromarray(((n * 40) + 128).clip(0, 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(scale))).astype(np.float32)
        n = (n - 128) / 40
    for k in range(3): a[..., k] = np.clip(a[..., k] + n * amount, 0, 255)
    return Image.fromarray(a.astype(np.uint8), 'RGBA')

META = """fileFormatVersion: 2
guid: {guid}
TextureImporter:
  internalIDToNameTable: []
  externalObjects: {{}}
  serializedVersion: 13
  mipmaps:
    mipMapMode: 0
    enableMipMap: 0
    sRGBTexture: 1
    linearTexture: 0
    fadeOut: 0
    borderMipMap: 0
    mipMapsPreserveCoverage: 0
    alphaTestReferenceValue: 0.5
    mipMapFadeDistanceStart: 1
    mipMapFadeDistanceEnd: 3
  bumpmap:
    convertToNormalMap: 0
    externalNormalMap: 0
    heightScale: 0.25
    normalMapFilter: 0
    flipGreenChannel: 0
  isReadable: 0
  streamingMipmaps: 0
  streamingMipmapsPriority: 0
  vTOnly: 0
  ignoreMipmapLimit: 0
  grayScaleToAlpha: 0
  generateCubemap: 6
  cubemapConvolution: 0
  seamlessCubemap: 0
  textureFormat: 1
  maxTextureSize: 2048
  textureSettings:
    serializedVersion: 2
    filterMode: 1
    aniso: 1
    mipBias: 0
    wrapU: 1
    wrapV: 1
    wrapW: 1
  nPOTScale: 0
  lightmap: 0
  compressionQuality: 50
  spriteMode: 0
  spriteExtrude: 1
  spriteMeshType: 1
  alignment: 0
  spritePivot: {{x: 0.5, y: 0.5}}
  spritePixelsToUnits: 100
  spriteBorder: {{x: 0, y: 0, z: 0, w: 0}}
  spriteGenerateFallbackPhysicsShape: 1
  alphaUsage: 1
  alphaIsTransparency: 1
  spriteTessellationDetail: -1
  textureType: 0
  textureShape: 1
  singleChannelComponent: 0
  flipbookRows: 1
  flipbookColumns: 1
  maxTextureSizeSet: 0
  compressionQualitySet: 0
  textureFormatSet: 0
  ignorePngGamma: 0
  applyGammaDecoding: 0
  swizzle: 50462976
  cookieLightType: 0
  platformSettings:
  - serializedVersion: 4
    buildTarget: DefaultTexturePlatform
    maxTextureSize: 2048
    resizeAlgorithm: 0
    textureFormat: -1
    textureCompression: 0
    compressionQuality: 50
    crunchedCompression: 0
    allowsAlphaSplitting: 0
    overridden: 0
    ignorePlatformSupport: 0
    androidETC2FallbackOverride: 0
    forceMaximumCompressionQuality_BC6H_BC7: 0
  spriteSheet:
    serializedVersion: 2
    sprites: []
    outline: []
    customData: 
    physicsShape: []
    bones: []
    spriteID: 
    internalID: 0
    vertices: []
    indices: 
    edges: []
    weights: []
    secondaryTextures: []
    spriteCustomMetadata:
      entries: []
    nameFileIdTable: {{}}
  mipmapLimitGroupName: 
  pSDRemoveMatte: 0
  userData: 
  assetBundleName: 
  assetBundleVariant: 
"""

def save(img, name):
    p = os.path.join(OUT, name + '.png')
    img.save(p)
    mp = p + '.meta'
    if not os.path.exists(mp):
        open(mp, 'w').write(META.format(guid=uuid.uuid5(uuid.NAMESPACE_URL, 'critters-kit-' + name).hex))
    print('wrote', name, img.size)

# ---------------- slab: a recessed dark stone panel ----------------
def slab():
    W = H = 128; s, c = surface(W, H)
    rrect(c, 1, 1, W - 2, H - 2, 18)
    g = cairo.LinearGradient(0, 0, 0, H); g.add_color_stop_rgba(0, *hexc('#243020')); g.add_color_stop_rgba(1, *hexc('#141A10'))
    c.set_source(g); c.fill_preserve()
    c.set_line_width(2.5); c.set_source_rgba(*hexc('#9C7C4C', 0.95)); c.stroke()
    rrect(c, 5, 5, W - 10, H - 10, 14); c.set_line_width(1.2); c.set_source_rgba(*hexc('#E2C27E', 0.18)); c.stroke()
    # inner shadow along the top
    rrect(c, 4, 4, W - 8, H - 8, 15); c.clip()
    g2 = cairo.LinearGradient(0, 4, 0, 26); g2.add_color_stop_rgba(0, 0, 0, 0, 0.45); g2.add_color_stop_rgba(1, 0, 0, 0, 0)
    c.set_source(g2); c.paint()
    save(to_pil(s), 'kit_slab')   # no grain: a sliced panel stretches it into blotches

# ---------------- plate: a parchment reading plate ----------------
def plate():
    W = H = 128; s, c = surface(W, H)
    rrect(c, 1.5, 1.5, W - 3, H - 3, 12)
    g = cairo.LinearGradient(0, 0, 0, H); g.add_color_stop_rgba(0, *hexc('#EEE3C6')); g.add_color_stop_rgba(1, *hexc('#DCCBA2'))
    c.set_source(g); c.fill_preserve()
    c.set_line_width(3); c.set_source_rgba(*hexc('#7A5A32')); c.stroke()
    rrect(c, 6, 6, W - 12, H - 12, 8); c.set_line_width(1); c.set_source_rgba(*hexc('#9C7C4C', 0.55)); c.stroke()
    save(to_pil(s), 'kit_plate')

# ---------------- card: a carved wood frame around a dark window ----------------
def card():
    W = H = 160; s, c = surface(W, H)
    rrect(c, 1, 1, W - 2, H - 2, 16)
    g = cairo.LinearGradient(0, 0, W, H); g.add_color_stop_rgba(0, *hexc('#7A5634')); g.add_color_stop_rgba(1, *hexc('#4E341E'))
    c.set_source(g); c.fill_preserve(); c.set_line_width(2); c.set_source_rgba(*hexc('#2A1A0C')); c.stroke()
    # wood grain streaks
    rnd = random.Random(4)
    rrect(c, 1, 1, W - 2, H - 2, 16); c.save(); c.clip()
    for i in range(46):
        y = rnd.uniform(0, H); c.set_source_rgba(0.18, 0.11, 0.05, rnd.uniform(0.05, 0.16)); c.set_line_width(rnd.uniform(0.6, 1.8))
        c.move_to(0, y)
        for x in range(0, W + 20, 20): c.line_to(x, y + math.sin(x * 0.05 + i) * 2.0)
        c.stroke()
    c.restore()
    # inner window
    rrect(c, 12, 12, W - 24, H - 24, 9); c.set_source_rgba(*hexc('#1C2316')); c.fill_preserve()
    c.set_line_width(2); c.set_source_rgba(*hexc('#D9B46A', 0.9)); c.stroke()
    rrect(c, 15, 15, W - 30, H - 30, 7); c.set_line_width(1); c.set_source_rgba(0, 0, 0, 0.5); c.stroke()
    # corner studs
    for (x, y) in ((8, 8), (W - 8, 8), (8, H - 8), (W - 8, H - 8)):
        c.arc(x, y, 3.2, 0, 2 * math.pi); c.set_source_rgba(*hexc('#E2C27E')); c.fill()
        c.arc(x - 0.8, y - 0.8, 1.2, 0, 2 * math.pi); c.set_source_rgba(1, 1, 1, 0.5); c.fill()
    save(to_pil(s), 'kit_card')

# ---------------- band: the teal title band of a card ----------------
def band():
    W, H = 128, 40; s, c = surface(W, H)
    rrect(c, 1, 1, W - 2, H - 2, 6)
    g = cairo.LinearGradient(0, 0, 0, H); g.add_color_stop_rgba(0, *hexc('#3C6E6C')); g.add_color_stop_rgba(1, *hexc('#244846'))
    c.set_source(g); c.fill_preserve(); c.set_line_width(2); c.set_source_rgba(*hexc('#D9B46A')); c.stroke()
    c.move_to(6, 5); c.line_to(W - 6, 5); c.set_line_width(1); c.set_source_rgba(1, 1, 1, 0.15); c.stroke()
    save(to_pil(s), 'kit_band')

# ---------------- chip: a small pill, tinted in code ----------------
def chip():
    W, H = 64, 40; s, c = surface(W, H)
    rrect(c, 1, 1, W - 2, H - 2, 12)
    g = cairo.LinearGradient(0, 0, 0, H); g.add_color_stop_rgba(0, 1, 1, 1, 1); g.add_color_stop_rgba(1, 0.78, 0.78, 0.78, 1)
    c.set_source(g); c.fill_preserve(); c.set_line_width(2); c.set_source_rgba(0.1, 0.08, 0.05, 0.85); c.stroke()
    c.move_to(10, 6); c.line_to(W - 10, 6); c.set_line_width(1.5); c.set_source_rgba(1, 1, 1, 0.6); c.stroke()
    save(to_pil(s), 'kit_chip')

# ---------------- meter parts ----------------
def meter():
    W, H = 96, 32; s, c = surface(W, H)
    rrect(c, 1, 1, W - 2, H - 2, 12); c.set_source_rgba(*hexc('#0E120B')); c.fill_preserve()
    c.set_line_width(2); c.set_source_rgba(*hexc('#9C7C4C')); c.stroke()
    rrect(c, 3, 3, W - 6, H - 6, 10); c.clip()
    g = cairo.LinearGradient(0, 3, 0, 14); g.add_color_stop_rgba(0, 0, 0, 0, 0.6); g.add_color_stop_rgba(1, 0, 0, 0, 0); c.set_source(g); c.paint()
    save(to_pil(s), 'kit_meter_track')
    s, c = surface(W, H)
    rrect(c, 1, 1, W - 2, H - 2, 11)
    g = cairo.LinearGradient(0, 0, 0, H); g.add_color_stop_rgba(0, 1, 1, 1, 1); g.add_color_stop_rgba(0.55, 0.86, 0.86, 0.86, 1); g.add_color_stop_rgba(1, 0.62, 0.62, 0.62, 1)
    c.set_source(g); c.fill()
    c.move_to(10, 7); c.line_to(W - 10, 7); c.set_line_width(2.5); c.set_source_rgba(1, 1, 1, 0.7); c.stroke()
    save(to_pil(s), 'kit_meter_fill')
    # pips: a faceted gem (full) and an empty socket
    S = 64
    s, c = surface(S, S); cx = cy = S / 2
    pts = [(cx + math.cos(a) * 26, cy + math.sin(a) * 26) for a in [math.pi / 2 + k * math.pi / 3 for k in range(6)]]
    c.move_to(*pts[0]); [c.line_to(*p) for p in pts[1:]]; c.close_path()
    g = cairo.RadialGradient(cx - 8, cy - 10, 2, cx, cy, 30); g.add_color_stop_rgba(0, 1, 1, 1, 1); g.add_color_stop_rgba(1, 0.6, 0.6, 0.6, 1)
    c.set_source(g); c.fill_preserve(); c.set_line_width(3); c.set_source_rgba(0.08, 0.06, 0.04, 0.9); c.stroke()
    for p in pts: c.move_to(cx, cy); c.line_to(*p)
    c.set_line_width(1); c.set_source_rgba(0, 0, 0, 0.18); c.stroke()
    c.arc(cx - 7, cy - 9, 4, 0, 2 * math.pi); c.set_source_rgba(1, 1, 1, 0.8); c.fill()
    save(to_pil(s), 'kit_pip_full')
    s, c = surface(S, S)
    c.move_to(*pts[0]); [c.line_to(*p) for p in pts[1:]]; c.close_path()
    c.set_source_rgba(*hexc('#0E120B', 0.85)); c.fill_preserve(); c.set_line_width(3); c.set_source_rgba(*hexc('#9C7C4C')); c.stroke()
    save(to_pil(s), 'kit_pip_empty')

# ---------------- divider rule ----------------
def rule():
    W, H = 256, 16; s, c = surface(W, H)
    g = cairo.LinearGradient(0, 0, W, 0)
    g.add_color_stop_rgba(0, *hexc('#E2C27E', 0)); g.add_color_stop_rgba(0.5, *hexc('#E2C27E', 0.9)); g.add_color_stop_rgba(1, *hexc('#E2C27E', 0))
    c.set_source(g); c.rectangle(0, 7, W, 1.6); c.fill()
    c.move_to(W / 2, 2); c.line_to(W / 2 + 6, 8); c.line_to(W / 2, 14); c.line_to(W / 2 - 6, 8); c.close_path(); c.set_source_rgba(*hexc('#E2C27E')); c.fill()
    save(to_pil(s), 'kit_rule')

# ---------------- icons (white, tinted in code) ----------------
def icon(name, draw):
    S = 64; s, c = surface(S, S)
    c.set_source_rgba(1, 1, 1, 1); draw(c, S)
    img = to_pil(s)
    # a dark outline so the icon reads on any chip
    a = np.array(img); al = Image.fromarray(a[..., 3]).filter(ImageFilter.MaxFilter(5))
    base = Image.new('RGBA', img.size, (20, 14, 8, 0)); base.putalpha(al)
    base.alpha_composite(img); save(base, 'kit_icon_' + name)

def sword(c, S):
    c.save(); c.translate(S / 2, S / 2); c.rotate(-math.pi / 4)
    c.move_to(-4, -24); c.line_to(0, -29); c.line_to(4, -24); c.line_to(4, 10); c.line_to(-4, 10); c.close_path(); c.fill()
    c.rectangle(-12, 10, 24, 5); c.fill(); c.rectangle(-3, 15, 6, 10); c.fill(); c.arc(0, 27, 4, 0, 2 * math.pi); c.fill(); c.restore()

def shield(c, S):
    c.move_to(S / 2, 6); c.curve_to(S / 2 + 14, 12, S / 2 + 22, 10, S / 2 + 22, 10); c.line_to(S / 2 + 22, 28)
    c.curve_to(S / 2 + 22, 44, S / 2 + 10, 52, S / 2, 58); c.curve_to(S / 2 - 10, 52, S / 2 - 22, 44, S / 2 - 22, 28)
    c.line_to(S / 2 - 22, 10); c.curve_to(S / 2 - 22, 10, S / 2 - 14, 12, S / 2, 6); c.close_path(); c.fill()

def heart(c, S):
    c.move_to(S / 2, 56); c.curve_to(10, 34, 4, 22, 14, 13); c.curve_to(22, 6, 30, 10, S / 2, 18)
    c.curve_to(34, 10, 42, 6, 50, 13); c.curve_to(60, 22, 54, 34, S / 2, 56); c.close_path(); c.fill()

def boot(c, S):
    c.move_to(20, 6); c.line_to(36, 6); c.line_to(36, 36); c.line_to(54, 44); c.curve_to(58, 46, 58, 56, 52, 56)
    c.line_to(18, 56); c.line_to(18, 30); c.close_path(); c.fill()

def hourglass(c, S):
    c.rectangle(14, 6, 36, 5); c.fill(); c.rectangle(14, 53, 36, 5); c.fill()
    c.move_to(18, 11); c.line_to(46, 11); c.line_to(34, 32); c.line_to(46, 53); c.line_to(18, 53); c.line_to(30, 32); c.close_path(); c.fill()

def coin(c, S):
    c.arc(S / 2, S / 2, 24, 0, 2 * math.pi); c.fill()
    c.set_operator(cairo.OPERATOR_CLEAR); c.arc(S / 2, S / 2, 16, 0, 2 * math.pi); c.set_line_width(3); c.stroke()
    c.set_operator(cairo.OPERATOR_OVER)

def bolt(c, S):
    c.move_to(36, 4); c.line_to(14, 36); c.line_to(30, 36); c.line_to(24, 60); c.line_to(50, 26); c.line_to(34, 26); c.line_to(42, 4); c.close_path(); c.fill()

if __name__ == '__main__':
    slab(); plate(); card(); band(); chip(); meter(); rule()
    for n, f in (('sword', sword), ('shield', shield), ('heart', heart), ('boot', boot), ('hourglass', hourglass), ('coin', coin), ('bolt', bolt)):
        icon(n, f)

# ---------------- window backdrop: dark ruin stone, faint masonry, moss mottling, vignette ----------------
def window_bg():
    """calm: a smooth dark olive, a touch lighter toward the top, darker at the edges (no mottling)"""
    W = H = 512
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float32)
    top = np.array([36, 44, 30], np.float32); bot = np.array([24, 30, 20], np.float32)
    t = (yy / H)[..., None]
    col = top * (1 - t) + bot * t
    d = ((xx - W / 2) / (W / 2)) ** 2 + ((yy - H / 2) / (H / 2)) ** 2
    col *= (1 - 0.22 * np.clip(d - 0.35, 0, 1))[..., None]
    col += np.random.default_rng(9).normal(0, 0.6, (H, W, 1))   # just enough to stop banding
    img = Image.fromarray(np.clip(col, 0, 255).astype(np.uint8), 'RGB').convert('RGBA')
    save(img, 'kit_window_bg')

if __name__ == '__main__':
    window_bg()
