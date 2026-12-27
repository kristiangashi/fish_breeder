# Shape of the hand-made comet goldfish, shared by the Blender model script (comet_goldfish.py)
# and the texture painter (comet_textures.py). Pure numpy, no Blender.
#
# Fish space: a = distance back from the nose in standard lengths (SL: nose 0, end of the body
# at the tail root 1), y = to the fish's right, z = up. The tail fin carries on past a = 1.
#
# Proportions are a real comet's: body depth about 35% of SL, width 60% of the depth, a small
# terminal mouth, eyes a third of the head's depth, the gill cover ending at 27% of SL, a long
# based dorsal fin from 40% to 76%, and a deeply forked tail about two thirds of SL long.
import numpy as np

# ---------------------------------------------------------------- body outline

MOUTH_Z = -0.012          # height of the mouth slit at the nose
MOUTH_CORNER = 0.027      # how far back the mouth corners are
JAW_HINGE = 0.078         # where the lower jaw hinges
EYE_A, EYE_R = 0.112, 0.037
GILL_EDGE = 0.272         # back edge of the gill cover at mid height
TAIL_ROOT = 0.975         # the tail fin's rays start just inside the end of the body

_A = [0.0, 0.03, 0.06, 0.105, 0.15, 0.20, 0.30, 0.40, 0.50, 0.60, 0.70, 0.80, 0.90, 1.00]
_TOP = [MOUTH_Z + 0.026, 0.040, 0.068, 0.098, 0.122, 0.142, 0.167, 0.179, 0.176, 0.160, 0.134, 0.106, 0.086, 0.076]
_BOT = [MOUTH_Z - 0.026, -0.046, -0.073, -0.097, -0.112, -0.126, -0.149, -0.162, -0.162, -0.150, -0.124, -0.096, -0.077, -0.068]
_HW = [0.028, 0.046, 0.064, 0.080, 0.090, 0.097, 0.103, 0.102, 0.096, 0.084, 0.064, 0.045, 0.031, 0.023]
NOSE_ROUND = 0.032        # the very tip of the snout is rounded off over this length


def pchip(xs, ys):
    """Monotone cubic through the points (no overshoot, so outlines stay smooth and plump)."""
    xs = np.asarray(xs, float)
    ys = np.asarray(ys, float)
    h = np.diff(xs)
    d = np.diff(ys) / h
    m = np.zeros_like(ys)
    for k in range(1, len(xs) - 1):
        if d[k - 1] * d[k] > 0:
            w1, w2 = 2 * h[k] + h[k - 1], h[k] + 2 * h[k - 1]
            m[k] = (w1 + w2) / (w1 / d[k - 1] + w2 / d[k])
    m[0], m[-1] = d[0], d[-1]

    def f(x):
        x = np.asarray(x, float)
        k = np.clip(np.searchsorted(xs, x) - 1, 0, len(xs) - 2)
        t = np.clip((x - xs[k]) / h[k], 0.0, 1.0)
        t2, t3 = t * t, t * t * t
        return ((2 * t3 - 3 * t2 + 1) * ys[k] + (t3 - 2 * t2 + t) * h[k] * m[k]
                + (-2 * t3 + 3 * t2) * ys[k + 1] + (t3 - t2) * h[k] * m[k + 1])
    return f


_top, _bot, _hw = pchip(_A, _TOP), pchip(_A, _BOT), pchip(_A, _HW)


def outline(a):
    """Top, bottom and half width of the body at a (arrays welcome)."""
    a = np.asarray(a, float)
    top, bot, hw = _top(a), _bot(a), _hw(a)
    mid, half = 0.5 * (top + bot), 0.5 * (top - bot)
    # Round off the tip of the snout (an elliptic end), leaving the head's taper alone.
    c = np.clip(a / NOSE_ROUND, 0.0, 1.0)
    r = np.sqrt(np.maximum(0.0, 1.0 - (1.0 - c) ** 2))
    return mid + half * r, mid - half * r, hw * r


def section(a, theta):
    """Point on the body surface at a, angle theta (0 on top, pi/2 on the right flank, pi at the belly)."""
    top, bot, hw = outline(a)
    zc, hh = 0.5 * (top + bot), 0.5 * (top - bot)
    s, c = np.sin(theta), np.cos(theta)
    # A keel along the back (pointier superellipse above), a full round belly below,
    # and the widest point a little under the middle.
    n = np.where(c > 0, 1.85, 2.25)
    y = hw * np.sign(s) * np.abs(s) ** (2.0 / n)
    z = zc + hh * np.sign(c) * np.abs(c) ** (2.0 / n) - 0.10 * hh * s * s
    return y, z


def arc_thetas(a, count, fine=720):
    """Angles that split the cross-section at a into `count` pieces of equal length."""
    th = np.linspace(0.0, 2 * np.pi, fine + 1)
    y, z = section(a, th)
    seg = np.hypot(np.diff(y), np.diff(z))
    cum = np.concatenate([[0.0], np.cumsum(seg)])
    cum /= cum[-1]
    return np.interp(np.arange(count) / count, cum, th)


def theta_of_arc(a, v, fine=720):
    """Inverse of the arc fraction v (0 top, 0.25 right flank, 0.5 belly) at one a."""
    th = np.linspace(0.0, 2 * np.pi, fine + 1)
    y, z = section(a, th)
    cum = np.concatenate([[0.0], np.cumsum(np.hypot(np.diff(y), np.diff(z)))])
    cum /= cum[-1]
    return np.interp(v, cum, th)


def gill_edge(zn):
    """Back edge of the gill cover at normalised height zn (-1 belly .. 1 back): it curves forward at the throat."""
    zn = np.asarray(zn, float)
    return GILL_EDGE - np.where(zn > 0, 0.06, 0.05) * zn * zn


def gill_strength(zn):
    """The gill opening runs from the throat up to just above the pectoral fins, not over the top of the head."""
    zn = np.asarray(zn, float)
    return np.clip((0.55 - zn) / 0.25, 0.0, 1.0) * np.clip((zn + 0.92) / 0.2, 0.0, 1.0)


def lateral_line_zn(a):
    """The lateral line: high behind the gill cover, dipping a little and running to the middle of the tail root."""
    a = np.asarray(a, float)
    return 0.30 - 0.32 * np.clip((a - 0.28) / 0.45, 0, 1) ** 0.8 + 0.02 * np.clip((a - 0.75) / 0.25, 0, 1)


# ---------------------------------------------------------------- texture atlas (UV rects: u0, v0, u1, v1)

ATLAS = {
    "body": (0.0, 0.375, 1.0, 1.0),
    "tail": (0.0, 0.0, 0.5, 0.365),
    "dorsal": (0.505, 0.185, 0.745, 0.365),
    "anal": (0.75, 0.185, 0.87, 0.365),
    "pectoral": (0.505, 0.0, 0.685, 0.18),
    "pelvic": (0.69, 0.0, 0.83, 0.18),
    "eye": (0.875, 0.0, 0.995, 0.12),
    "mouth": (0.875, 0.13, 0.995, 0.17),
    "gill": (0.875, 0.19, 0.995, 0.25),
}

BODY_U0, BODY_U1 = 0.004, 0.996   # a = 0 .. 1 across the body rect, a little margin each side


def body_uv(a, v):
    u0, v0, u1, v1 = ATLAS["body"]
    return (u0 + (BODY_U0 + np.asarray(a) * (BODY_U1 - BODY_U0)) * (u1 - u0),
            v0 + np.asarray(v) * (v1 - v0))


def rect_uv(name, s, t, margin=0.04):
    """A fin's (s across its rays, t from root to edge) in its rect."""
    u0, v0, u1, v1 = ATLAS[name]
    mu, mv = (u1 - u0) * margin, (v1 - v0) * margin
    return (u0 + mu + np.asarray(s) * (u1 - u0 - 2 * mu), v0 + mv + np.asarray(t) * (v1 - v0 - 2 * mv))


# ---------------------------------------------------------------- fins (rays in fish space)

def dorsal_rays(count=12):
    """Base points, directions and lengths of the dorsal fin rays: a tall front, a long base, a gently concave back edge."""
    s = np.linspace(0, 1, count)
    a = 0.39 + 0.36 * s
    top, _, _ = outline(a)
    length = 0.07 + 0.205 * (1 - s) ** 1.25
    length[0] *= 0.82          # the short stiff leading spine
    lean = np.radians(34 + 34 * s)    # leaning back more towards the rear
    return s, a, top - 0.008, length, lean


def anal_rays(count=7):
    s = np.linspace(0, 1, count)
    a = 0.735 + 0.095 * s
    _, bot, _ = outline(a)
    length = 0.06 + 0.075 * (1 - s) ** 1.1
    length[0] *= 0.85
    lean = np.radians(32 + 26 * s)
    return s, a, bot + 0.008, length, lean


def tail_rays(count=17):
    """Caudal rays from top (s = 0) to bottom (s = 1): long pointed lobes, a deep fork in the middle."""
    s = np.linspace(0, 1, count)
    x = np.abs(2 * s - 1)
    length = 0.19 + 0.41 * x ** 1.45
    length *= 1.0 - 0.06 * np.clip((x - 0.9) / 0.1, 0, 1)   # the outermost ray a touch shorter: a pointed lobe
    spread = np.radians(27.0) * (1 - 2 * s)                    # the upper lobe up and back, the lower down and back
    return s, x, length, spread


TAIL_LENGTH = 0.60        # the longest caudal ray
