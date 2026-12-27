# Films the hand-made comet swimming, outside Unity, with the game's own motion rules: the spine wave and trail
# following of SwimSpine.cs, the bend limits of KeepShape, and the mouth, gill and fin channels of FishSwimCore.cginc
# read from the model's MotionXY/MotionZW UV sets. Cruise, a turn towards the camera, then a hover.
#   blender -b --factory-startup --python swim_clip.py -- <blend> <albedo> <normal> <out.mp4> [seconds] [width height]
import bpy, sys, math
import numpy as np
from mathutils import Vector

args = sys.argv[sys.argv.index("--") + 1:]
blend, albedo, normal, out = args[:4]
seconds = float(args[4]) if len(args) > 4 else 11.0
W, H = (int(args[5]), int(args[6])) if len(args) > 6 else (1280, 720)
FPS = 30
STROKE_STRENGTH = 1.25     # the comet's strokeStrength in FishModelLibrary

bpy.ops.wm.open_mainfile(filepath=blend)
sc = bpy.context.scene

# ------------------------------------------------------------------ materials (as preview.py)
def make_mat(name, blended):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    img = nt.nodes.new("ShaderNodeTexImage"); img.image = bpy.data.images.load(albedo, check_existing=True)
    nt.links.new(img.outputs["Color"], bsdf.inputs["Base Color"])
    if blended:
        nt.links.new(img.outputs["Alpha"], bsdf.inputs["Alpha"])
        mat.surface_render_method = 'BLENDED'
        bsdf.inputs["Subsurface Weight"].default_value = 0.3
    ni = nt.nodes.new("ShaderNodeTexImage"); ni.image = bpy.data.images.load(normal, check_existing=True)
    ni.image.colorspace_settings.name = "Non-Color"
    nm = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(ni.outputs["Color"], nm.inputs["Color"]); nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    bsdf.inputs["Roughness"].default_value = 0.32
    bsdf.inputs["Coat Weight"].default_value = 0.0 if blended else 0.15
    return mat

body_mat, fin_mat = make_mat("Body", False), make_mat("Fins", True)

# ------------------------------------------------------------------ the fish's rest data
parts = []
minx, maxx = 1e9, -1e9
for o in [o for o in sc.objects if o.type == 'MESH']:
    me = o.data
    me.materials.clear(); me.materials.append(body_mat if o.name.startswith("Body") else fin_mat)
    n = len(me.vertices)
    rest = np.zeros(n * 3); me.vertices.foreach_get("co", rest); rest = rest.reshape(n, 3)
    nl = len(me.loops)
    lv = np.zeros(nl, dtype=np.int64); me.loops.foreach_get("vertex_index", lv)
    xy = np.zeros(nl * 2); me.uv_layers["MotionXY"].data.foreach_get("uv", xy); xy = xy.reshape(nl, 2)
    zw = np.zeros(nl * 2); me.uv_layers["MotionZW"].data.foreach_get("uv", zw); zw = zw.reshape(nl, 2)
    motion = np.zeros((n, 3)); code = np.zeros(n)
    motion[lv, 0], motion[lv, 1], motion[lv, 2], code[lv] = xy[:, 0], xy[:, 1], zw[:, 0], zw[:, 1]
    parts.append(dict(obj=o, rest=rest, motion=motion, code=code))
    minx, maxx = min(minx, rest[:, 0].min()), max(maxx, rest[:, 0].max())
L = maxx - minx
print("fish length", L)

# ------------------------------------------------------------------ SwimSpine port (world space, Z up, nose +X at rest)
N = 16
UP = np.array([0.0, 0.0, 1.0])

def norm(v):
    d = np.linalg.norm(v)
    return v / d if d > 1e-12 else v

def smoothstep(e0, e1, x):
    t = min(max((x - e0) / (e1 - e0), 0.0), 1.0) if e1 != e0 else (1.0 if x >= e0 else 0.0)
    return t * t * (3 - 2 * t)

def envelope(s): return 0.02 - 0.0825 * s + 0.1625 * s * s
def bend_mask(s, start): return smoothstep(start, min(1.0, start + 0.3), s)

def soft_clamp(v, limit):
    if limit <= 0: return 0.0
    knee = 0.6 * limit
    a = abs(v)
    if a <= knee: return v
    return math.copysign(knee + (limit - knee) * math.tanh((a - knee) / (limit - knee)), v)

def right_of(forward, up):
    # Unity's Cross(up, forward) in its left-handed space is the fish's right; here that is forward x up.
    return norm(np.cross(forward, up))

class Spine:
    stiffness, bend_start, waves, twist = 0.75, 0.2, 0.9, 7.0
    max_bend, max_pitch, sharpest, front_bend, bank_twist = 70.0, 8.0, 24.0, 0.15, 0.1

    def __init__(self):
        self.trail = []

    def reset(self, nose, fwd):
        self.trail = [nose - fwd * L * 1.5]

    def record(self, nose, fwd):
        if not self.trail:
            self.reset(nose, fwd); return
        if np.linalg.norm(nose - self.trail[0]) >= L / 24:
            self.trail.insert(0, nose.copy())
        total = np.linalg.norm(nose - self.trail[0])
        for i in range(1, len(self.trail)):
            total += np.linalg.norm(self.trail[i] - self.trail[i - 1])
            if total > L * 1.5 and i + 1 < len(self.trail):
                del self.trail[i + 1:]; break

    def relax(self, nose, fwd, amount):
        amount = min(max(amount, 0.0), 1.0)
        if amount <= 0: return
        dist, prev = 0.0, nose
        for i in range(len(self.trail)):
            dist += np.linalg.norm(self.trail[i] - prev); prev = self.trail[i]
            self.trail[i] = self.trail[i] + (nose - fwd * dist - self.trail[i]) * amount

    def sample_trail(self, fwd, distance):
        walked, prev = 0.0, self.nose
        for p in self.trail:
            seg = np.linalg.norm(p - prev)
            if seg >= distance - walked and seg > 1e-6:
                return prev + (p - prev) * ((distance - walked) / seg)
            walked += seg; prev = p
        back = norm(self.trail[-1] - self.trail[-2]) if len(self.trail) >= 2 else -fwd
        return prev + back * (distance - walked)

    def evaluate(self, nose, fwd, phase, amp, bank, follow, curl, stiffen):
        self.nose = nose
        stiff = min(max(self.stiffness * stiffen, 0), 1)
        pts = []
        for i in range(N):
            d = i / (N - 1) * L
            straight = nose - fwd * d
            pts.append(straight + (self.sample_trail(fwd, d) - straight) * follow if follow > 0 else straight)
        pts = np.array(pts)
        k = self.waves * 2 * math.pi
        mid = np.zeros_like(pts)
        for i in range(N):
            s = i / (N - 1)
            tangent = norm(pts[max(0, i - 1)] - pts[min(N - 1, i + 1)])
            side = right_of(tangent, UP)
            behind = min(max((s - self.bend_start) / (1 - self.bend_start), 0), 1)
            curl_shape = behind ** (2 + 1.5 * stiff)
            sway = envelope(s) * L * amp * bend_mask(s, self.bend_start) * math.sin(k * s - phase) + curl * L * curl_shape
            mid[i] = pts[i] + side * sway
        mid = self.keep_shape(mid, fwd)
        P, S, U = mid, np.zeros_like(mid), np.zeros_like(mid)
        for i in range(N):
            s = i / (N - 1)
            f = norm(mid[max(0, i - 1)] - mid[min(N - 1, i + 1)])
            side = right_of(f, UP)
            u = norm(np.cross(side, f))
            tail_mask = smoothstep(0.55, 1.0, s)
            roll = math.radians(bank * (1 - self.bank_twist * s) + self.twist * amp * tail_mask * math.cos(k * s - phase))
            c, sn = math.cos(roll), math.sin(roll)
            S[i], U[i] = side * c + u * sn, u * c - side * sn
        return P, S, U

    def keep_shape(self, mid, fwd):
        back = -fwd
        side = right_of(fwd, UP)
        up = norm(np.cross(side, fwd))
        seg = N - 1
        step = L / seg
        yaws, pitches = [], []
        for j in range(seg):
            d = mid[j + 1] - mid[j]
            b, x, y = d @ back, d @ side, d @ up
            yaws.append(math.degrees(math.atan2(x, b)))
            pitches.append(math.degrees(math.atan2(y, math.hypot(b, x))))
        per_joint = max(0, self.sharpest) * 10 / seg
        want_yaw = want_pitch = last_yaw = last_pitch = 0.0
        point = mid[0].copy()
        out = [point.copy()]
        for j in range(seg):
            s = j / seg
            joint = per_joint * (self.front_bend + (1 - self.front_bend) * bend_mask(s, self.bend_start))
            dy = (yaws[j] - last_yaw + 180) % 360 - 180
            want_yaw += soft_clamp(dy, joint)
            want_pitch += soft_clamp(pitches[j] - last_pitch, joint)
            last_yaw, last_pitch = yaws[j], pitches[j]
            yaw, pitch = math.radians(soft_clamp(want_yaw, self.max_bend)), math.radians(soft_clamp(want_pitch, self.max_pitch))
            point = point + (back * (math.cos(yaw) * math.cos(pitch)) + side * (math.sin(yaw) * math.cos(pitch)) + up * math.sin(pitch)) * step
            out.append(point.copy())
        return np.array(out)

# ------------------------------------------------------------------ the swim: cruise, turn towards the camera, hover
TOTAL = int(seconds * FPS)
CRUISE, TURN = 4.2, 3.0           # seconds; the rest is the hover
TURN_DEG = -150.0                  # to the fish's right, which is towards the camera

def plan(t):
    """Speed in body lengths per second, thrust and turn rate in degrees per second at time t."""
    if t < CRUISE:
        return 0.75, 0.3, 0.0
    if t < CRUISE + TURN:
        u = (t - CRUISE) / TURN
        w = math.sin(math.pi * u)
        return 0.75 - 0.25 * u, 0.3 + 0.4 * w, TURN_DEG / TURN * 2 * w * w * (2 / 2)  # integrates to about TURN_DEG
    u = min((t - CRUISE - TURN) / 1.2, 1.0)
    return 0.5 * (1 - u) ** 2, 0.0, 0.0

spine = Spine()
state = dict(heading=0.0, pos=np.array([0.0, 0.0, 0.0]), stroke=0.12, swim=0.0, breath=0.7, pect=0.0, t=0.0)
frames = []
dt = 1 / FPS
spine.reset(state["pos"] + np.array([L / 2, 0, 0]), np.array([1.0, 0, 0]))
for f in range(TOTAL + 1):
    t = f * dt
    speed, thrust, turn_rate = plan(t)
    state["heading"] += math.radians(turn_rate) * dt
    fwd = np.array([math.cos(state["heading"]), math.sin(state["heading"]), 0.0])
    state["pos"] = state["pos"] + fwd * speed * L * dt
    effort = min(max(speed, 0), 2)
    turning = min(abs(turn_rate) / 90, 1)
    moving = min(effort / 0.6, 1)
    stiff = Spine.stiffness
    startle = 1 - moving
    idle = 0.12
    kick = (0.6 * thrust + 0.3 * turning) * (1 + (0.55 - 1) * stiff * startle)
    target = min(max(idle + 0.45 * effort + kick, 0.02), 1.3)
    state["stroke"] += max(-dt * 1.2, min(dt * 1.2, target - state["stroke"]))
    beats = 2.8 * (0.35 + 1.05 * min(max(0.5 * effort + 0.6 * thrust, 0), 1))
    state["swim"] = (state["swim"] + dt * 2 * math.pi * beats) % (2 * math.pi)
    follow = 0.85 * moving * (1 + (0.6 - 1) * stiff * startle)
    curl = min(max(turn_rate / 90, -1), 1) * (0.12 + (0.08 - 0.12) * stiff) * startle
    stiffen = 0.35 + 0.65 * startle
    bank = -turn_rate * 0.12    # lean into the turn, a few degrees
    nose = state["pos"] + fwd * L * 0.5
    spine.record(nose, fwd)
    spine.relax(nose, fwd, dt * (1.5 + 2.5 * stiff) * startle * startle)
    P, S, U = spine.evaluate(nose, fwd, state["swim"], state["stroke"] * STROKE_STRENGTH, bank, follow, curl, stiffen)

    # FishVisual.AnimateMouthAndFins
    exertion = min(max(0.5 * effort + 0.6 * thrust, 0), 1)
    state["breath"] = (state["breath"] + dt * 2 * math.pi * (0.6 + 0.8 * exertion)) % (2 * math.pi)
    gulp = 0.5 - 0.5 * math.cos(state["breath"])
    mouth = gulp * gulp * (0.5 + 0.5 * exertion)
    hover = 1 - moving
    scull = max(hover, turning)
    state["pect"] = (state["pect"] + dt * 2 * math.pi * (0.9 + 0.8 * scull)) % (2 * math.pi)
    pectorals = min(max(0.3 + 0.6 * hover + 0.5 * turning, 0), 1) * (1 + (0.35 - 1) * min(max(effort - 0.8, 0), 1))
    flare = 0.5 - 0.5 * math.cos(state["breath"] - math.pi * 0.85)
    gills = flare * flare * (0.55 + 0.45 * exertion)
    fins = 0.35 + 0.65 * min(max(state["stroke"], 0), 1)
    flex = max(min(max(state["stroke"], 0), 1), 0.3)
    a = (mouth, state["pect"], pectorals, state["swim"])
    b = (max(fins, flex), flex, gills)
    frames.append((P, S, U, a, b))

def apply(frame_index):
    P, S, U, a, b = frames[min(frame_index, len(frames) - 1)]
    for part in parts:
        rest, motion, code = part["rest"], part["motion"], part["code"]
        ch = np.floor(code)
        lag = (code - ch) / 0.9 * 2 * math.pi
        k = np.select([ch < 0.5, ch < 1.5, ch < 2.5, ch < 3.5, ch < 4.5],
                      [0.0, a[0], a[2] * (0.5 + 0.5 * np.sin(a[1] - lag)), b[0] * np.sin(a[3] - lag), b[1] * np.sin(a[3] - lag)], b[2])
        v = rest + motion * k[:, None]
        t = np.clip((maxx - v[:, 0]) / L, 0, 1)
        fi = t * (N - 1)
        i0 = np.minimum(np.floor(fi), N - 2).astype(int)
        w = (fi - i0)[:, None]
        lerp = lambda A: A[i0] * (1 - w) + A[i0 + 1] * w
        Pv, Sv, Uv = lerp(P), lerp(S), lerp(U)
        Sv /= np.linalg.norm(Sv, axis=1, keepdims=True); Uv /= np.linalg.norm(Uv, axis=1, keepdims=True)
        across_side = -v[:, 1]            # rest right is -Y
        new = Pv + Sv * across_side[:, None] + Uv * v[:, 2][:, None]
        me = part["obj"].data
        me.vertices.foreach_set("co", new.ravel())
        me.update()

# ------------------------------------------------------------------ the set: blue water, sand, drifting motes
path = np.array([fr[0][N // 3] for fr in frames])
centre_lo, centre_hi = path.min(axis=0), path.max(axis=0)
floor_z = -0.85 * L
w = bpy.data.worlds.new("water"); sc.world = w; w.use_nodes = True
bg = w.node_tree.nodes["Background"]
bg.inputs[0].default_value = (0.05, 0.16, 0.22, 1); bg.inputs[1].default_value = 1.0
sc.eevee.use_volumetric_shadows = False
bpy.ops.mesh.primitive_plane_add(size=40 * L, location=(0, 0, floor_z))
floor = bpy.context.active_object
fm = bpy.data.materials.new("Sand"); fm.use_nodes = True
fnt = fm.node_tree; fb = fnt.nodes["Principled BSDF"]
noise = fnt.nodes.new("ShaderNodeTexNoise"); noise.inputs["Scale"].default_value = 30.0
ramp = fnt.nodes.new("ShaderNodeValToRGB")
ramp.color_ramp.elements[0].color = (0.33, 0.29, 0.21, 1); ramp.color_ramp.elements[1].color = (0.56, 0.50, 0.38, 1)
fnt.links.new(noise.outputs["Fac"], ramp.inputs["Fac"]); fnt.links.new(ramp.outputs["Color"], fb.inputs["Base Color"])
bump = fnt.nodes.new("ShaderNodeBump"); bump.inputs["Strength"].default_value = 0.25
fnt.links.new(noise.outputs["Fac"], bump.inputs["Height"]); fnt.links.new(bump.outputs["Normal"], fb.inputs["Normal"])
fb.inputs["Roughness"].default_value = 0.9
# The sand fades into the water colour with distance from the camera.
cdata = fnt.nodes.new("ShaderNodeCameraData")
fade = fnt.nodes.new("ShaderNodeMapRange"); fade.inputs["From Min"].default_value = 1.5 * L; fade.inputs["From Max"].default_value = 7 * L
fnt.links.new(cdata.outputs["View Distance"], fade.inputs["Value"])
emit = fnt.nodes.new("ShaderNodeEmission"); emit.inputs["Color"].default_value = (0.05, 0.16, 0.22, 1)
mix = fnt.nodes.new("ShaderNodeMixShader")
fnt.links.new(fade.outputs["Result"], mix.inputs["Fac"]); fnt.links.new(fb.outputs["BSDF"], mix.inputs[1]); fnt.links.new(emit.outputs["Emission"], mix.inputs[2])
fnt.links.new(mix.outputs["Shader"], fnt.nodes["Material Output"].inputs["Surface"])
floor.data.materials.append(fm)
# Mist towards the water colour so the sand fades into the distance.
sc.view_layers[0].use_pass_mist = False
rng = np.random.default_rng(3)
mm = bpy.data.materials.new("Mote"); mm.use_nodes = True
mm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = (0.75, 0.85, 0.85, 1)
mm.node_tree.nodes["Principled BSDF"].inputs["Emission Color"].default_value = (0.4, 0.55, 0.6, 1)
mm.node_tree.nodes["Principled BSDF"].inputs["Emission Strength"].default_value = 0.6
bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=0.004 * L)
proto = bpy.context.active_object; proto.data.materials.append(mm)
for i in range(90):
    o = proto if i == 0 else proto.copy()
    if i: sc.collection.objects.link(o)
    o.location = (rng.uniform(centre_lo[0] - 2 * L, centre_hi[0] + 2 * L), rng.uniform(centre_lo[1] - 2 * L, centre_hi[1] + 3 * L),
                  rng.uniform(floor_z, 1.2 * L))
    r = float(rng.uniform(0.6, 1.6)); o.scale = (r, r, r)

def add_sun(direction, energy, colour=(1, 1, 1)):
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", 'SUN')); sc.collection.objects.link(sun)
    sun.rotation_euler = (-Vector(direction)).to_track_quat('-Z', 'Y').to_euler(); sun.data.energy = energy
    sun.data.color = colour
    return sun
add_sun((0.25, -0.45, 1.0), 3.2, (1.0, 0.97, 0.9))
add_sun((-0.3, 0.8, 0.25), 1.1, (0.6, 0.8, 1.0))
add_sun((-0.9, 0.2, 0.3), 1.4, (0.8, 0.95, 1.0))    # rim from behind, shows the fins through

cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
cam.data.lens = 50
cam.data.dof.use_dof = True
cam.data.dof.aperture_fstop = 2.8

# The camera keeps the fish in frame: it eases after the fish's middle from the side it starts on.
look = path[0].copy()
cam_points = []
for f in range(len(frames)):
    look = look + (path[f] - look) * 0.08
    cam_points.append(look.copy())

import os
def camera_offset(t):
    """Where the camera sits from the fish: low at the side, rising to look down on the body wave
    mid-cruise, back down for the turn towards it, then close in on the face for the hover."""
    if os.environ.get("CAMVIEW") == "top":
        return Vector((0.0, -0.05, 1.0)).normalized() * 2.0 * L
    keys = [(0.0, (0.3, -1.0, 0.13), 2.2), (1.2, (0.3, -1.0, 0.13), 2.2), (2.6, (-0.15, -0.55, 0.85), 2.1),
            (3.8, (-0.15, -0.55, 0.85), 2.1), (5.0, (0.25, -1.0, 0.12), 2.2), (8.0, (0.25, -1.0, 0.12), 2.0),
            (9.3, (-0.25, -1.0, 0.1), 1.45), (99.0, (-0.25, -1.0, 0.1), 1.45)]
    for (t0, d0, r0), (t1, d1, r1) in zip(keys, keys[1:]):
        if t <= t1:
            u = smoothstep(t0, t1, t)
            d = Vector(d0).normalized().lerp(Vector(d1).normalized(), u).normalized()
            return d * (r0 + (r1 - r0) * u) * L
    return Vector(keys[-1][1]).normalized() * keys[-1][2] * L

def frame_change(scene, depsgraph=None):
    f = scene.frame_current
    apply(f)
    target = Vector(cam_points[min(f, len(cam_points) - 1)])
    offset = camera_offset(f / FPS)
    cam.location = target + offset
    cam.rotation_euler = (target - cam.location).to_track_quat('-Z', 'Y').to_euler()
    cam.data.dof.focus_distance = (target - cam.location).length

bpy.app.handlers.frame_change_pre.append(frame_change)
sc.frame_start, sc.frame_end = 0, TOTAL
sc.render.fps = FPS
sc.render.engine = 'BLENDER_EEVEE'
sc.render.resolution_x, sc.render.resolution_y = W, H
sc.render.resolution_percentage = 100
sc.view_settings.view_transform = 'AgX'
sc.view_settings.look = 'AgX - Medium High Contrast'
if out.lower().endswith(".mp4"):
    if hasattr(sc.render.image_settings, 'media_type'):
        sc.render.image_settings.media_type = 'VIDEO'
    sc.render.image_settings.file_format = 'FFMPEG'
    sc.render.ffmpeg.format = 'MPEG4'
    sc.render.ffmpeg.codec = 'H264'
    sc.render.ffmpeg.constant_rate_factor = 'HIGH'
    sc.render.ffmpeg.ffmpeg_preset = 'GOOD'
    sc.render.filepath = out
    bpy.ops.render.render(animation=True)
else:
    # A folder of stills: out is a prefix; frames given as a comma list in the env FRAMES, or every 15th.
    import os
    picks = [int(x) for x in os.environ.get("FRAMES", "").split(",") if x] or list(range(0, TOTAL + 1, 15))
    for f in picks:
        sc.frame_set(f)
        sc.render.filepath = "%s_%03d.png" % (out, f)
        bpy.ops.render.render(write_still=True)
