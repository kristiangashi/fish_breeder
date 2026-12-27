# Paints the hand-made comet goldfish's textures (no AI, no photos): python comet_textures.py <out folder>
#   CometGoldfishHand_Albedo.png      colour, alpha = how see-through the fins are (the body is opaque)
#   CometGoldfishHand_Normal.png      scales, lateral line pores, fin rays (OpenGL style, +Y up)
#   CometGoldfishHand_Smoothness.png  glossy scale centres, softer skin and fins, wet eyes
# The atlas layout and the body shape come from comet_shape.py, so the paint lines up with the model.
import os, sys
import numpy as np
from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import comet_shape as cs

SIZE = 2048
N_AROUND = 28           # rows of scales around the body (about 12 down each flank)
rng = np.random.default_rng(7)


def srgb(*c):
    return np.array(c, float)


def lerp(a, b, t):
    t = np.asarray(t, float)[..., None] if np.ndim(a) else t
    return a + (b - a) * t


def smoothstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def value_noise(shape, cells, seed, wrap_y=False):
    """Smooth random field (bicubic-ish interpolation of a random grid), 0..1."""
    r = np.random.default_rng(seed)
    gy, gx = cells
    grid = r.random((gy + 3, gx + 3))
    if wrap_y:
        grid[gy:gy + 3] = grid[0:3]
    h, w = shape
    y = np.linspace(0, gy, h, endpoint=wrap_y is False)[:, None] + 1
    x = np.linspace(0, gx, w)[None, :] + 1
    y0, x0 = np.floor(y).astype(int), np.floor(x).astype(int)
    fy, fx = y - y0, x - x0
    fy, fx = fy * fy * (3 - 2 * fy), fx * fx * (3 - 2 * fx)
    g = lambda yy, xx: grid[np.clip(yy, 0, gy + 2), np.clip(xx, 0, gx + 2)]
    top = g(y0, x0) * (1 - fx) + g(y0, x0 + 1) * fx
    bot = g(y0 + 1, x0) * (1 - fx) + g(y0 + 1, x0 + 1) * fx
    return top * (1 - fy) + bot * fy


def fbm(shape, base_cells, seed, octaves=4, wrap_y=False):
    out = np.zeros(shape)
    amp, total = 1.0, 0.0
    for o in range(octaves):
        cells = (base_cells[0] * 2 ** o, base_cells[1] * 2 ** o)
        out += amp * value_noise(shape, cells, seed + o, wrap_y)
        total += amp
        amp *= 0.5
    return out / total


# ---------------------------------------------------------------- colours

BACK = srgb(0.74, 0.17, 0.04)
UPPER = srgb(0.93, 0.34, 0.05)
FLANK = srgb(0.98, 0.48, 0.09)
LOWER = srgb(0.99, 0.63, 0.20)
BELLY = srgb(1.00, 0.80, 0.50)
SNOUT = srgb(0.86, 0.26, 0.06)
LIPS = srgb(0.98, 0.60, 0.32)
CHEEK = srgb(0.99, 0.56, 0.20)


def skin(a, zn):
    """Base colour at a (SL from the nose) and normalised height zn (-1 belly .. 1 back)."""
    zn = np.asarray(zn, float)
    a = np.asarray(a, float)
    stops = [(-1.0, BELLY), (-0.62, LOWER), (-0.15, FLANK), (0.3, UPPER), (0.75, BACK), (1.0, BACK * 0.92)]
    col = np.zeros(zn.shape + (3,))
    for (z0, c0), (z1, c1) in zip(stops[:-1], stops[1:]):
        t = np.clip((zn - z0) / (z1 - z0), 0, 1)[..., None]
        inside = ((zn >= z0) & (zn <= z1))[..., None]
        col = np.where(inside, c0 + (c1 - c0) * t, col)
    # Head: a redder snout and forehead, golden cheeks and gill covers, paler lips and throat.
    head = smoothstep(0.30, 0.16, a)[..., None]
    cheek = (smoothstep(0.5, -0.1, zn) * smoothstep(-0.95, -0.4, zn))[..., None] * head
    col = col * (1 - cheek * 0.55) + CHEEK * cheek * 0.55
    snout = (smoothstep(0.09, 0.0, a) * smoothstep(-0.3, 0.4, zn))[..., None]
    col = col * (1 - snout * 0.5) + SNOUT * snout * 0.5
    lips = smoothstep(0.03, 0.006, a)[..., None]
    col = col * (1 - lips * 0.35) + LIPS * lips * 0.35
    # The tail root is a deeper red, as is the ridge of the back.
    root = smoothstep(0.78, 1.0, a)[..., None] * 0.35
    col = col * (1 - root) + BACK * 1.05 * root
    return np.clip(col, 0, 1)


# ---------------------------------------------------------------- body

def body_maps():
    u0, v0, u1, v1 = cs.ATLAS["body"]
    c0, c1 = int(round(u0 * SIZE)), int(round(u1 * SIZE))
    r0, r1 = int(round((1 - v1) * SIZE)), int(round((1 - v0) * SIZE))
    w, h = c1 - c0, r1 - r0
    cols = (np.arange(w) + 0.5) / w
    a_cols = np.clip((cols - cs.BODY_U0) / (cs.BODY_U1 - cs.BODY_U0), 0.003, 1)
    v_rows = 1.0 - (np.arange(h) + 0.5) / h     # 0 top .. 1 (bottom row of the rect is v = 0)

    zn = np.zeros((h, w))
    circ = np.zeros(w)
    for i, a in enumerate(a_cols):
        th = cs.theta_of_arc(a, v_rows)
        top, bot, _ = cs.outline(a)
        _, z = cs.section(a, th)
        zn[:, i] = (z - 0.5 * (top + bot)) / max(1e-6, 0.5 * (top - bot))
        tt = np.linspace(0, 2 * np.pi, 361)
        yy, z2 = cs.section(a, tt)
        circ[i] = np.sum(np.hypot(np.diff(yy), np.diff(z2)))
    A = np.repeat(a_cols[None, :], h, 0)
    V = np.repeat(v_rows[:, None], w, 1)

    # Scale lattice: rows around the body stay the same in number from head to tail (scales get
    # smaller towards the tail root), so the spacing along follows the local girth.
    spacing = 0.78 * np.maximum(circ, 0.05) / N_AROUND
    sigma = np.concatenate([[0.0], np.cumsum(np.diff(a_cols) / (0.5 * (spacing[1:] + spacing[:-1])))])
    P = np.repeat(sigma[None, :], h, 0)
    Q = V * N_AROUND
    best_p = np.full((h, w), np.inf)
    sd = np.zeros((h, w)); sq = np.zeros((h, w)); sid = np.zeros((h, w))
    R = 0.78
    qi = np.floor(Q + 0.5).astype(int)
    for di in (-1, 0, 1):
        row = qi + di
        off = 0.5 * (np.mod(row, 2))
        pj = np.floor(P - off + 0.5).astype(int)
        for dj in (-1, 0, 1):
            col = pj + dj
            cp, cq = col + off, row
            dp, dq = P - cp, Q - cq
            d = np.hypot(dp * 1.0, dq * 1.05)
            cover = (d < R) & (cp < best_p)
            best_p = np.where(cover, cp, best_p)
            sd = np.where(cover, d, sd)
            sq = np.where(cover, dp, sq)
            sid = np.where(cover, (np.mod(row, N_AROUND) * 7919 + col * 104729) % 1000003, sid)
    found = np.isfinite(best_p)
    # Height: each scale rises towards its free back edge, then steps down onto the one behind.
    height = np.where(found, 0.55 + 0.45 * np.clip(sq / R, -1, 1) - 0.25 * (sd / R) ** 2, 0.0)
    rim = np.where(found, smoothstep(0.62, 0.78, sd) * (sq > 0), 0.0)
    jitter = (np.sin(sid * 12.9898) * 43758.5453) % 1.0

    # Where the scales are: behind the gill cover, faded in over a short stretch.
    edge = cs.gill_edge(zn)
    scaled = smoothstep(edge + 0.004, edge + 0.03, A)

    # Colour.
    col = skin(A, zn)
    mottle = fbm((h, w), (3, 12), 11, 4, wrap_y=True)
    col *= (0.93 + 0.14 * mottle)[..., None]
    sheen = scaled * (1 - sd / R) * found
    col = col * (1 + (0.10 * sheen + 0.07 * (jitter - 0.5) * scaled))[..., None]
    col = col * (1 - 0.12 * rim * scaled)[..., None]
    # Lateral line: a dark pore in the middle of each scale along the line.
    ll = cs.lateral_line_zn(A)
    near_ll = smoothstep(0.06, 0.0, np.abs(zn - ll)) * smoothstep(0.30, 0.36, A) * smoothstep(0.99, 0.94, A)
    pore = near_ll * smoothstep(0.32, 0.12, sd) * found
    col = col * (1 - 0.45 * pore)[..., None]
    # Gill cover edge: a soft darker line just in front of it; nostrils in front of the eyes.
    cover_line = smoothstep(0.010, 0.0, np.abs(A - (edge - 0.004))) * cs.gill_strength(zn)
    col = col * (1 - 0.10 * cover_line)[..., None]
    nost = smoothstep(0.008, 0.003, np.hypot((A - 0.056) * 1.0, (zn - 0.50) * 0.09))
    col = col * (1 - 0.35 * nost)[..., None]
    col = np.clip(col, 0, 1)

    # Height for the normal map, in SL units.
    relief = 0.0016 * height * scaled - 0.0012 * pore - 0.0004 * nost
    relief += 0.00012 * (fbm((h, w), (8, 40), 21, 3, wrap_y=True) - 0.5)
    texel_u = 1.0 / ((cs.BODY_U1 - cs.BODY_U0) * w)       # SL per texel along
    texel_v = circ[None, :] / h                             # SL per texel around
    gx = (np.roll(relief, -1, 1) - np.roll(relief, 1, 1)) / (2 * texel_u)
    gy = -(np.roll(relief, -1, 0) - np.roll(relief, 1, 0)) / (2 * texel_v)   # +v is up the image
    gx[:, 0] = gx[:, -1] = 0
    n = np.dstack([-gx, -gy, np.ones_like(gx)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)

    smooth = 0.52 + 0.08 * smoothstep(0.3, 0.0, A) + scaled * (0.22 * (1 - sd / R) * found - 0.12 * rim)
    return (r0, r1, c0, c1), col, n, np.clip(smooth, 0, 1)


# ---------------------------------------------------------------- fins

FIN_ROOT = srgb(0.90, 0.30, 0.06)
FIN_MID = srgb(0.98, 0.48, 0.12)
FIN_EDGE = srgb(1.00, 0.64, 0.30)
RAY = srgb(0.86, 0.28, 0.05)


def fin_maps(name, rays, tint=1.0, edge_pale=1.0):
    """A fin painted in its own (s across, t root to edge) space: branching rays, clearer membrane, paler edge."""
    u0, v0, u1, v1 = cs.ATLAS[name]
    c0, c1 = int(round(u0 * SIZE)), int(round(u1 * SIZE))
    r0, r1 = int(round((1 - v1) * SIZE)), int(round((1 - v0) * SIZE))
    w, h = c1 - c0, r1 - r0
    margin = 0.04
    s = ((np.arange(w) + 0.5) / w - margin) / (1 - 2 * margin)
    t = (1.0 - (np.arange(h) + 0.5) / h - margin) / (1 - 2 * margin)
    S, T = np.meshgrid(np.clip(s, 0, 1), np.clip(t, 0, 1))
    spacing = 1.0 / (rays - 1)
    k = np.round(S / spacing)
    d = np.abs(S - k * spacing) / spacing           # 0 on a ray .. 0.5 halfway to the next
    # Rays fork in two over the outer part of the fin.
    split = np.clip((T - 0.5) / 0.5, 0, 1) * 0.10
    d_fork = np.minimum(np.abs(d - split), np.abs(d + split))
    d = np.where(T > 0.5, d_fork, d)
    width = 0.07 * (1 - 0.5 * T)
    ray = smoothstep(width * 1.6, width * 0.5, d)
    # Segments: rays are jointed, faint lighter bands along them.
    joints = 0.5 + 0.5 * np.cos(T * 2 * np.pi * (9 + 4 * T))
    noise = fbm((h, w), (4, 6), hash(name) % 1000, 3)
    col = lerp(FIN_ROOT, FIN_MID, smoothstep(0.0, 0.35, T))
    col = lerp(col, FIN_EDGE, smoothstep(0.45, 1.0, T) * edge_pale)
    col = col * (0.92 + 0.16 * noise)[..., None]
    col = lerp(col, RAY * (0.95 + 0.1 * joints)[..., None], ray * 0.75)
    col = np.clip(col * tint, 0, 1)
    alpha = 0.62 - 0.22 * T + 0.25 * ray + 0.10 * (noise - 0.5)
    # Opaque where the fin grows out of the body, clearing over its first sixth.
    alpha = np.maximum(alpha, 1.0 - smoothstep(0.0, 0.16, T) * 0.6)
    alpha = np.clip(alpha, 0.12, 1.0)
    # Ridged rays for the normal map (fin space: s across, t along).
    relief = 0.0012 * ray * (1 - 0.6 * T)
    gx = np.gradient(relief, axis=1) * w
    gy = -np.gradient(relief, axis=0) * h
    n = np.dstack([-gx * 0.6, -gy * 0.6, np.ones_like(gx)])
    n /= np.linalg.norm(n, axis=2, keepdims=True)
    smooth = 0.55 + 0.15 * ray
    return (r0, r1, c0, c1), col, alpha, n, smooth


def eye_maps():
    u0, v0, u1, v1 = cs.ATLAS["eye"]
    c0, c1 = int(round(u0 * SIZE)), int(round(u1 * SIZE))
    r0, r1 = int(round((1 - v1) * SIZE)), int(round((1 - v0) * SIZE))
    w, h = c1 - c0, r1 - r0
    margin = 0.02
    x = ((np.arange(w) + 0.5) / w - margin) / (1 - 2 * margin) - 0.5
    y = (1 - (np.arange(h) + 0.5) / h - margin) / (1 - 2 * margin) - 0.5
    X, Y = np.meshgrid(x, y)
    r = np.hypot(X, Y) / 0.5                        # = angle from the eye's axis / pi
    ang = np.arctan2(Y, X)
    pupil, iris, ring = 0.112, 0.205, 0.255
    streak = 0.5 + 0.5 * np.sin(ang * 46 + 3 * np.sin(ang * 7)) * (0.6 + 0.4 * np.sin(ang * 13))
    gold = srgb(0.86, 0.60, 0.20)
    col = lerp(gold * 0.62, srgb(0.97, 0.80, 0.42), smoothstep(pupil, iris, r) * (0.55 + 0.45 * streak))
    col = lerp(col, srgb(0.36, 0.20, 0.06), smoothstep(pupil + 0.03, pupil, r) * 0.8)   # dark rim round the pupil
    col = lerp(col, srgb(0.90, 0.50, 0.14), smoothstep(iris, ring, r))
    col = lerp(col, srgb(0.94, 0.42, 0.10), smoothstep(ring - 0.01, ring + 0.04, r))
    col = lerp(col, srgb(0.02, 0.02, 0.03), smoothstep(pupil + 0.006, pupil - 0.006, r))
    n = np.dstack([np.zeros_like(r), np.zeros_like(r), np.ones_like(r)])
    smooth = np.where(r < ring, 0.97, 0.7)
    return (r0, r1, c0, c1), np.clip(col, 0, 1), n, smooth


def flat_rect(name, painter):
    u0, v0, u1, v1 = cs.ATLAS[name]
    c0, c1 = int(round(u0 * SIZE)), int(round(u1 * SIZE))
    r0, r1 = int(round((1 - v1) * SIZE)), int(round((1 - v0) * SIZE))
    w, h = c1 - c0, r1 - r0
    margin = 0.1
    s = np.clip(((np.arange(w) + 0.5) / w - margin) / (1 - 2 * margin), 0, 1)
    t = np.clip((1 - (np.arange(h) + 0.5) / h - margin) / (1 - 2 * margin), 0, 1)
    S, T = np.meshgrid(s, t)
    return (r0, r1, c0, c1), painter(S, T)


def main(out):
    albedo = np.zeros((SIZE, SIZE, 4))
    albedo[..., :3] = FLANK
    albedo[..., 3] = 1.0
    normal = np.zeros((SIZE, SIZE, 3)); normal[..., 2] = 1.0
    smooth = np.full((SIZE, SIZE), 0.6)

    (r0, r1, c0, c1), col, n, sm = body_maps()
    albedo[r0:r1, c0:c1, :3] = col
    normal[r0:r1, c0:c1] = n
    smooth[r0:r1, c0:c1] = sm

    for name, rays, tint, pale in (("tail", 17, 1.0, 1.0), ("dorsal", 12, 0.97, 0.8), ("anal", 7, 1.0, 0.9),
                                    ("pectoral", 9, 1.0, 0.7), ("pelvic", 7, 1.0, 0.8)):
        (r0, r1, c0, c1), col, alpha, n, sm = fin_maps(name, rays, tint, pale)
        albedo[r0:r1, c0:c1, :3] = col
        albedo[r0:r1, c0:c1, 3] = alpha
        normal[r0:r1, c0:c1] = n
        smooth[r0:r1, c0:c1] = sm

    (r0, r1, c0, c1), col, n, sm = eye_maps()
    albedo[r0:r1, c0:c1, :3] = col
    normal[r0:r1, c0:c1] = n
    smooth[r0:r1, c0:c1] = sm

    # Inside of the mouth: dark, with the lip colour at its two edges.
    (r0, r1, c0, c1), col = flat_rect("mouth", lambda S, T: lerp(srgb(0.16, 0.04, 0.04), LIPS * 0.8, smoothstep(0.35, 0.0, np.minimum(T, 1 - T))))
    albedo[r0:r1, c0:c1, :3] = col
    smooth[r0:r1, c0:c1] = 0.8
    # Gills under the cover: skin where there is no opening, deep red inside it.
    behind = skin(np.array([cs.GILL_EDGE]), np.array([0.45]))[0]
    def gill(S, T):
        inner = lerp(srgb(0.30, 0.03, 0.04), srgb(0.72, 0.10, 0.10), smoothstep(0.0, 1.0, S))
        return lerp(np.broadcast_to(behind, S.shape + (3,)), inner, smoothstep(0.0, 0.5, T))
    (r0, r1, c0, c1), col = flat_rect("gill", gill)
    albedo[r0:r1, c0:c1, :3] = col
    smooth[r0:r1, c0:c1] = 0.7

    os.makedirs(out, exist_ok=True)
    Image.fromarray((np.clip(albedo, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(os.path.join(out, "CometGoldfishHand_Albedo.png"), optimize=True)
    Image.fromarray(((normal * 0.5 + 0.5) * 255 + 0.5).astype(np.uint8), "RGB").save(os.path.join(out, "CometGoldfishHand_Normal.png"), optimize=True)
    Image.fromarray((np.clip(smooth, 0, 1) * 255 + 0.5).astype(np.uint8), "L").resize((1024, 1024), Image.LANCZOS).save(os.path.join(out, "CometGoldfishHand_Smoothness.png"), optimize=True)


if __name__ == "__main__":
    main(sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "out"))
