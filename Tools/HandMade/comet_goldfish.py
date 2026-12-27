# The hand-made comet goldfish: models it from scratch (no Meshy), with the parts the game mixes
# for cross-breeding (Body, Dorsal, Ventral, Pectoral, Tail) and its own fin, mouth and gill
# movement baked into the mesh. Texture painting is comet_textures.py.
#
#   blender -b --factory-startup --python comet_goldfish.py -- <out folder> [--preview <png prefix> <atlas png>]
#
# Every vertex carries, besides its texture UV, four extra UV sets the game reads (FishParts):
#   MotionXY, MotionZW: how far it moves at full swing (x, y, z in Blender space) and its motion
#                       code (channel + 0.9 * lag, see FishFinMotion: 1 mouth, 2 pectoral/pelvic
#                       paddle, 3 dorsal/anal ripple, 4 tail flex, 5 gill cover).
#   RestXY, RestZ:      its own position in Blender space, so the game can work out how the FBX
#                       import turned and mirrored the mesh and turn the movement the same way.
import bpy, bmesh, sys, os, math
import numpy as np
from mathutils import Vector, Matrix

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import comet_shape as cs

M = 32          # vertices around the body
SLIT = (8, 24)  # columns of the mouth slit (the flanks of the snout)


def smooth(x):
    x = np.clip(x, 0.0, 1.0)
    return x * x * (3 - 2 * x)


class Piece:
    """A mesh under construction in fish space (a back from the nose, y right, z up)."""

    def __init__(self, name):
        self.name = name
        self.v, self.m, self.code = [], [], []
        self.faces, self.uvs = [], []

    def add(self, p, motion=(0.0, 0.0, 0.0), channel=0, lag=0.0):
        self.v.append(np.asarray(p, float))
        self.m.append(np.asarray(motion, float))
        self.code.append(0.0 if channel == 0 or np.linalg.norm(motion) < 1e-9 else channel + 0.9 * (lag % 1.0))
        return len(self.v) - 1

    def copy(self, i):
        self.v.append(self.v[i].copy())
        self.m.append(self.m[i].copy())
        self.code.append(self.code[i])
        return len(self.v) - 1

    def face(self, ids, uvs):
        self.faces.append(list(ids))
        self.uvs.append([tuple(map(float, uv)) for uv in uvs])

    def merge(self, other):
        base = len(self.v)
        self.v += other.v
        self.m += other.m
        self.code += other.code
        self.faces += [[i + base for i in f] for f in other.faces]
        self.uvs += other.uvs


def to_blender(p):
    """Fish space to Blender: the nose towards +X, the fish's left towards +Y (right-handed), Z up."""
    return Vector((-p[0], -p[1], p[2]))


# ---------------------------------------------------------------- body

def ring_list():
    rings = [0.004, 0.010, 0.018, cs.MOUTH_CORNER, 0.037, 0.047, 0.060, 0.075, 0.090, 0.105, 0.120, 0.135,
             0.150, 0.168, 0.186, 0.204, 0.222, 0.240, 0.256, "edge", "gap", 0.290, 0.310, 0.335]
    rings += list(np.round(np.arange(0.36, 0.95, 0.03), 4)) + [0.965, 0.985, 1.0]
    return rings


def body():
    p = Piece("Body")
    rings = ring_list()
    corner = rings.index(cs.MOUTH_CORNER)
    ids = []         # ids[k][j]: upper (normal) vertex
    lower = {}       # (k, j) -> lower copy along the mouth slit
    ring_a = []      # actual a of each vertex, for the UVs
    ring_v = np.arange(M) / M

    for k, base in enumerate(rings):
        a0 = cs.GILL_EDGE if base == "edge" else cs.GILL_EDGE + 0.008 if base == "gap" else base
        th = cs.arc_thetas(a0, M)
        top, bot, _ = cs.outline(a0)
        y0, z0 = cs.section(a0, th)
        zn = (z0 - 0.5 * (top + bot)) / (0.5 * (top - bot))
        # Rings near the gill cover bow forward at the throat, so one ring is the cover's back edge.
        if base == "edge":
            a = cs.gill_edge(zn)
        elif base == "gap":
            a = cs.gill_edge(zn) + 0.008
        else:
            w = smooth((a0 - 0.15) / (0.268 - 0.15)) * smooth((0.37 - a0) / (0.37 - 0.29)) if 0.15 < a0 < 0.37 else 0.0
            a = a0 + w * (cs.gill_edge(zn) - cs.GILL_EDGE)
        y, z = cs.section(a, th)
        row, row_a = [], []
        for j in range(M):
            pos = np.array([a[j], y[j], z[j]])
            # The gill opening: the cover's edge stands proud, the skin just behind it sinks in.
            strength = float(cs.gill_strength(zn[j]))
            outward = np.array([0.0, y[j], z[j] - 0.5 * (top + bot)])
            outward /= max(1e-6, np.linalg.norm(outward))
            if base == "edge":
                pos += outward * 0.0015 * strength
            elif base == "gap":
                pos -= outward * 0.0038 * strength
            row.append(pos)
            row_a.append(a[j])
        # Eye sockets: the skin just around each eye dips a little, so the eyeball sits in it.
        for j in range(M):
            for side in (-1, 1):
                c = eye_center(side)
                d = np.linalg.norm(row[j] - c)
                r0 = cs.EYE_R * 1.0
                if d < r0 * 1.45:
                    f = smooth((r0 * 1.45 - d) / (r0 * 0.45))
                    row[j] = row[j] + (c - row[j]) / max(d, 1e-6) * 0.0012 * f
        # The mouth: lips part a little at rest (goldfish always gape a bit).
        kid = []
        for j in range(M):
            pos = row[j]
            kid.append(p.add(pos, *mouth_motion(pos, upper=True)))
        ids.append(kid)
        ring_a.append(row_a)
        if k < corner:
            for j in SLIT:
                gape = 0.0022 * (1 - row_a[j] / cs.MOUTH_CORNER)
                pos = row[j] + np.array([0.0, 0.0, -gape])
                p.v[kid[j]] = row[j] + np.array([0.0, 0.0, 0.4 * gape])
                lower[(k, j)] = p.add(pos, *mouth_motion(pos, upper=False))

    def vid(k, j, bottom_face):
        j %= M
        if bottom_face and (k, j) in lower:
            return lower[(k, j)]
        return ids[k][j]

    def uv(k, j):
        jj = j if j < M else M
        return cs.body_uv(ring_a[k][j % M], jj / M)

    gap_k = rings.index("gap")
    edge_k = rings.index("edge")
    for k in range(len(rings) - 1):
        for j in range(M):
            bottom_face = SLIT[0] <= j < SLIT[1]
            quad = [vid(k, j, bottom_face), vid(k, j + 1, bottom_face), vid(k + 1, j + 1, bottom_face), vid(k + 1, j, bottom_face)]
            if k == edge_k and max(cs.gill_strength(_zn(rings, k, jj)) for jj in (j, j + 1)) > 0:
                # The skin between the gill cover's edge and the body: dark red gills show here when the cover flares.
                def g(kk, jj):
                    return gill_uv(float(cs.gill_strength(_zn(rings, kk, jj))), 0.0 if kk == edge_k else 1.0)
                p.face(quad, [g(k, j), g(k, j + 1), g(k + 1, j + 1), g(k + 1, j)])
            else:
                p.face(quad, [uv(k, j), uv(k, j + 1), uv(k + 1, j + 1), uv(k + 1, j)])

    # Nose tip: upper and lower lip meet here.
    tip_z = cs.MOUTH_Z
    tip_up = p.add(np.array([0.0, 0.0, tip_z + 0.0012]), *mouth_motion(np.array([0.0, 0.0, tip_z + 0.0012]), True))
    tip_lo = p.add(np.array([0.0, 0.0, tip_z - 0.0022]), *mouth_motion(np.array([0.0, 0.0, tip_z - 0.0022]), False))
    for j in range(M):
        bottom_face = SLIT[0] <= j < SLIT[1]
        tip = tip_lo if bottom_face else tip_up
        p.face([tip, vid(0, j + 1, bottom_face), vid(0, j, bottom_face)],
               [cs.body_uv(0.0, (j + 0.5) / M), uv(0, j + 1), uv(0, j)])

    # Inside of the mouth: a dark strip on each side between the lips, which stretches open with the jaw.
    for side, j in ((1, SLIT[0]), (-1, SLIT[1])):
        up_chain = [tip_up] + [ids[k][j] for k in range(corner)] + [ids[corner][j]]
        lo_chain = [tip_lo] + [lower[(k, j)] for k in range(corner)] + [ids[corner][j]]
        up = [p.copy(i) for i in up_chain]
        lo = [p.copy(i) for i in lo_chain]
        n = len(up)
        for i in range(n - 1):
            t0, t1 = i / (n - 1), (i + 1) / (n - 1)
            if i < n - 2:
                p.face([up[i], lo[i], lo[i + 1], up[i + 1]],
                       [mouth_uv(t0, 1), mouth_uv(t0, 0), mouth_uv(t1, 0), mouth_uv(t1, 1)])
            else:
                p.face([up[i], lo[i], up[i + 1]], [mouth_uv(t0, 1), mouth_uv(t0, 0), mouth_uv(t1, 0.5)])

    # Tail end of the body: a cap (the tail fin's root sits inside it).
    last = len(rings) - 1
    top, bot, _ = cs.outline(1.0)
    cap = p.add(np.array([1.004, 0.0, 0.5 * (top + bot)]))
    for j in range(M):
        p.face([ids[last][j], ids[last][(j + 1) % M], cap], [uv(last, j), uv(last, j + 1), cs.body_uv(1.0, (j + 0.5) / M)])

    # Gill covers flare: everything on the cover moves out, most at its edge, and the gap ring stays put.
    for i in range(len(p.v)):
        if p.code[i]:
            continue
        pos = p.v[i]
        top, bot, _ = cs.outline(pos[0])
        zn = (pos[2] - 0.5 * (top + bot)) / max(1e-6, 0.5 * (top - bot))
        edge = float(cs.gill_edge(zn))
        if pos[0] > edge + 0.001 or pos[0] < edge - 0.10:
            continue
        ramp = ((pos[0] - (edge - 0.10)) / 0.10) ** 1.6
        strength = float(cs.gill_strength(zn))
        if strength <= 0:
            continue
        side = np.sign(pos[1]) if abs(pos[1]) > 1e-5 else 0.0
        move = np.array([0.004 * ramp, side * 0.011 * ramp, -0.002 * ramp]) * strength
        p.m[i] = move
        p.code[i] = 5.0
    return p


def _zn(rings, k, j):
    base = rings[k]
    a0 = cs.GILL_EDGE if base in ("edge", "gap") else base
    th = cs.arc_thetas(a0, M)[j % M]
    top, bot, _ = cs.outline(a0)
    _, z = cs.section(a0, th)
    return (z - 0.5 * (top + bot)) / (0.5 * (top - bot))


def gill_uv(strength, across):
    return cs.rect_uv("gill", across, strength, 0.1)


def mouth_uv(along, across):
    return cs.rect_uv("mouth", along, across, 0.1)


def mouth_motion(pos, upper):
    """The lower jaw drops around a hinge behind the mouth corners and the lips push forward a little (a goldfish pout)."""
    a, y, z = pos
    if a >= cs.JAW_HINGE:
        return (0.0, 0.0, 0.0), 0
    along = 1.0 - smooth((a - cs.MOUTH_CORNER) / (cs.JAW_HINGE - cs.MOUTH_CORNER))
    if a <= cs.MOUTH_CORNER:
        jaw = 0.0 if upper else 1.0
    else:
        jaw = float(smooth((cs.MOUTH_Z + 0.004 - z) / 0.016))
    hinge = np.array([cs.JAW_HINGE, 0.0, cs.MOUTH_Z + 0.004])
    d = pos - hinge
    def turn(deg):
        r = math.radians(deg)
        # Turning about the lateral axis: the front end (smaller a) goes down for a positive angle.
        return np.array([d[0] * math.cos(r) - d[2] * math.sin(r), d[1], d[0] * math.sin(r) + d[2] * math.cos(r)]) - d
    move = turn(22.0) * jaw * along + turn(-6.0) * (1 - jaw) * along
    pout = max(0.0, 1.0 - a / 0.03)
    move = move + np.array([-0.007 * pout, 0.0, 0.0])
    return tuple(move), 1


def eye_center(side):
    a = cs.EYE_A
    top, bot, _ = cs.outline(a)
    zc, hh = 0.5 * (top + bot), 0.5 * (top - bot)
    z = zc + 0.34 * hh
    th = np.linspace(0, np.pi, 400)
    ys, zs = cs.section(a, th)
    y = float(np.interp(z, zs[::-1], ys[::-1]))
    axis = eye_axis(side)
    surface = np.array([a, side * y, z])
    return surface - axis * cs.EYE_R * 0.70


def eye_axis(side):
    v = np.array([-0.2, side * 1.0, 0.14])
    return v / np.linalg.norm(v)


def eyes():
    p = Piece("Eyes")
    segs, rows = 16, 10
    for side in (-1, 1):
        c, axis = eye_center(side), eye_axis(side)
        e1 = np.cross(axis, [0, 0, 1.0]); e1 /= np.linalg.norm(e1)
        e2 = np.cross(axis, e1)
        grid = []
        for r in range(rows + 1):
            phi = math.pi * r / rows
            line = []
            for s in range(segs if 0 < r < rows else 1):
                psi = 2 * math.pi * s / segs
                d = axis * math.cos(phi) + (e1 * math.cos(psi) + e2 * math.sin(psi)) * math.sin(phi)
                # A slightly flattened lens, as fish eyes are.
                line.append(p.add(c + d * cs.EYE_R * (0.94 if r < rows / 2 else 1.0)))
            grid.append(line)
        def euv(r, s):
            phi = math.pi * r / rows
            psi = 2 * math.pi * s / segs
            rr = 0.5 * phi / math.pi
            return cs.rect_uv("eye", 0.5 + rr * math.cos(psi), 0.5 + rr * math.sin(psi), 0.02)
        for r in range(rows):
            for s in range(segs):
                if r == 0:
                    p.face([grid[0][0], grid[1][(s + 1) % segs], grid[1][s]], [euv(0, s + 0.5), euv(1, s + 1), euv(1, s)])
                elif r == rows - 1:
                    p.face([grid[r][s], grid[r][(s + 1) % segs], grid[rows][0]], [euv(r, s), euv(r, s + 1), euv(rows, s + 0.5)])
                else:
                    p.face([grid[r][s], grid[r][(s + 1) % segs], grid[r + 1][(s + 1) % segs], grid[r + 1][s]],
                           [euv(r, s), euv(r, s + 1), euv(r + 1, s + 1), euv(r + 1, s)])
    return p


# ---------------------------------------------------------------- fins

def fin_sheet(name, rect, base, tip_dir, length, normal, rows, thick_root, thick_tip, pleat, motion, curve=None, notch=0.008):
    """
    A fin from its rays: base[i] (fish space), tip_dir(i, t) -> unit direction, length[i].
    Membrane columns go between the rays (a touch shorter, so the edge is scalloped between ray tips).
    The fin is a thin closed shell (both faces drawn), its rays a little thicker and pleated.
    motion(s, t, pos, d) -> (vector, channel, lag) for a point at ray position s, t from root (0) to edge (1), d its distance from the root.
    """
    p = Piece(name)
    n_rays = len(base)
    cols = 2 * n_rays - 1
    grid_mid, grid_n, grid_th, grid_st, grid_motion = [], [], [], [], []
    for c in range(cols):
        i, half = divmod(c, 2)
        s = c / (cols - 1)
        col_mid, col_n, col_th, col_st, col_motion = [], [], [], [], []
        for r in range(rows):
            t = r / (rows - 1)
            def point(ii):
                if curve is not None:
                    return curve(ii, t)
                return base[ii] + tip_dir(ii, t) * length[ii] * t
            if half == 0:
                pos = point(i)
                ell = length[i]
            else:
                pos = 0.5 * (point(i) + point(i + 1))
                ell = 0.5 * (length[i] + length[i + 1])
                # Notch between ray tips.
                pos = pos - (pos - 0.5 * (base[i] + base[i + 1])) * notch * t ** 4
            nrm = normal(s, t, pos)
            ray = half == 0
            th = (thick_root * (1 - t) + thick_tip * t) * (1.0 if ray else 0.7)
            pl = pleat * t ** 0.8 * (1.0 if ray else -1.0)
            col_mid.append(pos + nrm * pl)
            col_n.append(nrm)
            col_th.append(th)
            col_st.append((s, t))
            col_motion.append(motion(s, t, pos, ell * t))
        grid_mid.append(col_mid); grid_n.append(col_n); grid_th.append(col_th); grid_st.append(col_st); grid_motion.append(col_motion)

    front = [[None] * rows for _ in range(cols)]
    back = [[None] * rows for _ in range(cols)]
    for c in range(cols):
        for r in range(rows):
            vec, ch, lag = grid_motion[c][r]
            front[c][r] = p.add(grid_mid[c][r] + grid_n[c][r] * grid_th[c][r] * 0.5, vec, ch, lag)
            back[c][r] = p.add(grid_mid[c][r] - grid_n[c][r] * grid_th[c][r] * 0.5, vec, ch, lag)

    def uv(c, r):
        s, t = grid_st[c][r]
        return cs.rect_uv(rect, s, t)

    def outward_face(ids, uvs, out):
        # Wind the face so its normal points along `out` (away from the fin's middle): the fins are
        # drawn one-sided, so a face wound the wrong way is invisible from outside.
        pts = [np.asarray(p.v[i], dtype=float) for i in ids]
        n = np.zeros(3)
        for k in range(len(pts)):
            n += np.cross(pts[k], pts[(k + 1) % len(pts)])
        if np.dot(n, out) < 0:
            ids, uvs = ids[::-1], uvs[::-1]
        p.face(ids, uvs)

    for c in range(cols - 1):
        for r in range(rows - 1):
            n = grid_n[c][r] + grid_n[c + 1][r + 1]
            outward_face([front[c][r], front[c + 1][r], front[c + 1][r + 1], front[c][r + 1]], [uv(c, r), uv(c + 1, r), uv(c + 1, r + 1), uv(c, r + 1)], n)
            outward_face([back[c][r], back[c][r + 1], back[c + 1][r + 1], back[c + 1][r]], [uv(c, r), uv(c, r + 1), uv(c + 1, r + 1), uv(c + 1, r)], -n)
    centre = np.mean([m for col in grid_mid for m in col], axis=0)
    # The rim, on its own vertices so the faces' shading stays crisp to the edge.
    loop = [(c, 0) for c in range(cols)] + [(cols - 1, r) for r in range(1, rows)] + \
           [(c, rows - 1) for c in range(cols - 2, -1, -1)] + [(0, r) for r in range(rows - 2, 0, -1)]
    for k in range(len(loop)):
        c0, r0 = loop[k]
        c1, r1 = loop[(k + 1) % len(loop)]
        ids = [p.copy(front[c0][r0]), p.copy(front[c1][r1]), p.copy(back[c1][r1]), p.copy(back[c0][r0])]
        edge = 0.5 * (grid_mid[c0][r0] + grid_mid[c1][r1])
        outward_face(ids, [uv(c0, r0), uv(c1, r1), uv(c1, r1), uv(c0, r0)], edge - centre)
    return p


def rotate_about(points, origin, axis, deg):
    axis = axis / np.linalg.norm(axis)
    r = Matrix.Rotation(math.radians(deg), 3, Vector(axis))
    R = np.array(r)
    return [(R @ (q - origin)) + origin for q in points]


def dorsal():
    s, a, z, length, lean = cs.dorsal_rays()
    base = [np.array([a[i], 0.0, z[i]]) for i in range(len(s))]
    def tip_dir(i, t):
        ang = lean[i] + math.radians(9) * t * t
        return np.array([math.sin(ang), 0.0, math.cos(ang)])
    def motion(ss, t, pos, d):
        amount = 0.034 * (d / 0.31) ** 1.5
        return np.array([0.0, amount, 0.0]), 3, 0.15 + 0.85 * (pos[0] - 0.40) + 0.14 * t
    return fin_sheet("Dorsal", "dorsal", base, tip_dir, length, lambda s, t, q: np.array([0.0, 1.0, 0.0]),
                     7, 0.007, 0.0012, 0.0022, motion)


def anal():
    s, a, z, length, lean = cs.anal_rays()
    base = [np.array([a[i], 0.0, z[i]]) for i in range(len(s))]
    def tip_dir(i, t):
        ang = lean[i] + math.radians(8) * t * t
        return np.array([math.sin(ang), 0.0, -math.cos(ang)])
    def motion(ss, t, pos, d):
        amount = 0.026 * (d / 0.135) ** 1.5
        return np.array([0.0, amount, 0.0]), 3, 0.15 + 0.85 * (pos[0] - 0.40) + 0.14 * t
    return fin_sheet("Anal", "anal", base, tip_dir, length, lambda s, t, q: np.array([0.0, -1.0, 0.0]),
                     6, 0.006, 0.0012, 0.0016, motion)


def paddle(name, rect, root, base_vec, rays, angles, lengths, out, down, rest_deg, flare_deg, lag_fn, rows, thick, pleat):
    """
    A paired fin (pectoral or pelvic) on one side: drawn flat in the plane of `back` and `down`
    from `root` along base_vec, then turned out from the body about its base by rest_deg. It paddles
    (motion channel 2) by turning further out about the same axis, flare_deg at full swing.
    """
    back = np.array([1.0, 0.0, 0.0])
    s_list = np.linspace(0, 1, rays)
    base = [root + base_vec * s for s in s_list]
    tips = [base[i] + (back * math.cos(angles[i]) + down * math.sin(angles[i])) * lengths[i] for i in range(rays)]
    axis = base_vec / np.linalg.norm(base_vec)
    # Turn so the trailing edge goes out from the flank, whichever side it is.
    sign = 1.0 if np.dot(np.cross(axis, back), out) > 0 else -1.0
    rest = Matrix.Rotation(math.radians(rest_deg * sign), 3, Vector(axis))
    flare = Matrix.Rotation(math.radians(flare_deg * sign), 3, Vector(axis))
    R, F = np.array(rest), np.array(flare)
    nrm0 = np.cross(back, down); nrm0 = nrm0 / np.linalg.norm(nrm0)
    nrm = R @ nrm0
    if np.dot(nrm, out) < 0:
        nrm = -nrm

    def curve(i, t):
        # Rays bow a little towards the body's tail end.
        q = base[i] + (tips[i] - base[i]) * t + down * 0.012 * t * t * lengths[i] / max(lengths)
        return R @ (q - root) + root

    def motion(s, t, pos, d):
        rel = pos - root
        return (F @ rel - rel), 2, lag_fn(s, t)

    return fin_sheet(name, rect, base, None, lengths, lambda s, t, q: nrm, rows, thick, 0.0012, pleat, motion, curve)


def pectorals():
    p = Piece("Pectoral")
    a = 0.282
    top, bot, _ = cs.outline(a)
    zc, hh = 0.5 * (top + bot), 0.5 * (top - bot)
    z = zc - 0.52 * hh
    th = np.linspace(0, np.pi, 400)
    ys, zs = cs.section(a, th)
    y = float(np.interp(z, zs[::-1], ys[::-1])) - 0.006
    rays = 9
    s = np.linspace(0, 1, rays)
    angles = np.radians(4 + 50 * s)
    # A rounded paddle: the second and third rays are the longest.
    lengths = 0.10 + 0.085 * np.sin(np.pi * np.clip(0.18 + 0.82 * (1 - s), 0, 1)) ** 0.7 * (1 - 0.4 * s)
    for side in (1, -1):
        root = np.array([a, side * y, z])
        out = np.array([0.0, side, -0.35]); out /= np.linalg.norm(out)
        down = np.array([0.0, side * 1.5, -1.0]); down /= np.linalg.norm(down)
        base_vec = np.array([0.016, side * 0.002, -0.03])
        offset = 0.25 if side > 0 else 0.0
        p.merge(paddle("Pectoral", "pectoral", root, base_vec, rays, angles, lengths, out, down, 12, 42,
                       lambda ss, t, o=offset: o + 0.22 * ss + 0.12 * t, 6, 0.005, 0.0015))
    return p


def pelvics():
    p = Piece("Pelvic")
    a = 0.47
    top, bot, hw = cs.outline(a)
    rays = 7
    s = np.linspace(0, 1, rays)
    angles = np.radians(58 - 34 * s)
    lengths = 0.145 - 0.06 * s
    for side in (1, -1):
        root = np.array([a, side * 0.032, bot + 0.012])
        out = np.array([0.0, side, -0.6]); out /= np.linalg.norm(out)
        down = np.array([0.0, side * 0.9, -1.0]); down /= np.linalg.norm(down)
        base_vec = np.array([0.032, side * 0.004, 0.006])
        offset = 0.25 if side > 0 else 0.0
        p.merge(paddle("Pelvic", "pelvic", root, base_vec, rays, angles, lengths, out, down, 16, 26,
                       lambda ss, t, o=offset: 0.5 + o + 0.1 * ss + 0.1 * t, 6, 0.0045, 0.0012))
    return p


def tail():
    s, x, length, spread = cs.tail_rays()
    top, bot, _ = cs.outline(1.0)
    zc = 0.5 * (top + bot)
    base = [np.array([cs.TAIL_ROOT + 0.010 * x[i], 0.0, zc + 0.058 * (1 - 2 * s[i])]) for i in range(len(s))]
    droop = math.radians(-2.5)
    def tip_dir(i, t):
        # Lobes curve gently back towards the middle at their tips.
        ang = spread[i] * (1 - 0.2 * t * t) + droop
        return np.array([math.cos(ang), 0.0, math.sin(ang)])
    def motion(ss, t, pos, d):
        f = d / cs.TAIL_LENGTH
        amount = 0.17 * f ** 1.7
        lobe = 1 - 2 * ss
        return np.array([0.0, amount, 0.0]), 4, 0.08 + 0.45 * f - 0.05 * lobe
    return fin_sheet("Tail", "tail", base, tip_dir, length, lambda s, t, q: np.array([0.0, 1.0, 0.0]),
                     11, 0.009, 0.0010, 0.0036, motion, notch=0.004)


# ---------------------------------------------------------------- Blender objects

def to_object(piece, name):
    mesh = bpy.data.meshes.new(name)
    verts = [to_blender(v) for v in piece.v]
    mesh.from_pydata(verts, [], piece.faces)
    mesh.update()
    layers = {n: mesh.uv_layers.new(name=n) for n in ("UVMap", "MotionXY", "MotionZW", "RestXY", "RestZ")}
    motion = [to_blender(m) for m in piece.m]
    for poly in mesh.polygons:
        for corner, li in enumerate(poly.loop_indices):
            vi = mesh.loops[li].vertex_index
            layers["UVMap"].data[li].uv = piece.uvs[poly.index][corner]
            mv, rv = motion[vi], verts[vi]
            layers["MotionXY"].data[li].uv = (mv.x, mv.y)
            layers["MotionZW"].data[li].uv = (mv.z, piece.code[vi])
            layers["RestXY"].data[li].uv = (rv.x, rv.y)
            layers["RestZ"].data[li].uv = (rv.z, 0.0)
    mesh.uv_layers.active = layers["UVMap"]
    for poly in mesh.polygons:
        poly.use_smooth = True
    if name == "Body":
        # The body is one closed surface, so its faces can be turned outwards automatically. The fins'
        # two sheets and rim are separate pieces that this would turn the same way (half of them inside
        # out, invisible from one side once back faces are culled), so they keep the winding they were built with.
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(mesh)
        bm.free()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.scene.collection.objects.link(obj)
    return obj


def build():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    body_piece = body()
    body_piece.merge(eyes())
    ventral = anal()
    ventral.merge(pelvics())
    parts = {
        "Body": body_piece,
        "Dorsal": dorsal(),
        "Ventral": ventral,
        "Pectoral": pectorals(),
        "Tail": tail(),
    }
    objs = {}
    for name, piece in parts.items():
        objs[name] = to_object(piece, name)
        print(name, len(piece.v), "verts", sum(len(f) - 2 for f in piece.faces), "tris")
    return objs


def export(objs, path):
    os.makedirs(os.path.dirname(path), exist_ok=True)
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs.values():
        o.data.name = "CometGoldfishHand_" + o.name
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, mesh_smooth_type='FACE', path_mode='STRIP',
                             embed_textures=False, add_leaf_bones=False, bake_anim=False)


if __name__ == "__main__":
    args = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out = args[0] if args else os.path.join(os.path.dirname(__file__), "out")
    objs = build()
    export(objs, os.path.join(out, "CometGoldfishHand.fbx"))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(out, "CometGoldfishHand.blend"))
