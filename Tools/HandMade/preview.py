# Renders the hand-made comet from a few angles: blender -b --factory-startup --python preview.py -- <blend> <out prefix> [atlas] [normal]
import bpy, sys, math
from mathutils import Vector
args = sys.argv[sys.argv.index("--") + 1:]
blend, out = args[0], args[1]
atlas = args[2] if len(args) > 2 else None
normal = args[3] if len(args) > 3 else None
views = args[4].split(",") if len(args) > 4 else ["side", "persp", "front", "top", "back", "head"]
bpy.ops.wm.open_mainfile(filepath=blend)
sc = bpy.context.scene
def make_mat(name, blended):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    if atlas:
        img = nt.nodes.new("ShaderNodeTexImage"); img.image = bpy.data.images.load(atlas, check_existing=True)
        nt.links.new(img.outputs["Color"], bsdf.inputs["Base Color"])
        if blended:
            nt.links.new(img.outputs["Alpha"], bsdf.inputs["Alpha"])
            mat.surface_render_method = 'BLENDED'
            mat.use_backface_culling = True
            # Light through the fin.
            bsdf.inputs["Subsurface Weight"].default_value = 0.3
        if normal:
            ni = nt.nodes.new("ShaderNodeTexImage"); ni.image = bpy.data.images.load(normal, check_existing=True); ni.image.colorspace_settings.name = "Non-Color"
            nm = nt.nodes.new("ShaderNodeNormalMap"); nt.links.new(ni.outputs["Color"], nm.inputs["Color"]); nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
        bsdf.inputs["Roughness"].default_value = 0.32
        bsdf.inputs["Coat Weight"].default_value = 0.15 if not blended else 0.0
    else:
        bsdf.inputs["Base Color"].default_value = (0.9, 0.35, 0.08, 1)
        bsdf.inputs["Roughness"].default_value = 0.45
    return mat
body_mat, fin_mat = make_mat("Body", False), make_mat("Fins", True)
mins = Vector((1e9,) * 3); maxs = Vector((-1e9,) * 3)
for o in sc.objects:
    if o.type != 'MESH': continue
    o.data.materials.clear(); o.data.materials.append(body_mat if o.name.startswith('Body') else fin_mat)
    for v in o.data.vertices:
        w = o.matrix_world @ v.co
        mins = Vector(map(min, mins, w)); maxs = Vector(map(max, maxs, w))
c = (mins + maxs) / 2; size = max(maxs - mins)
sc.render.engine = 'BLENDER_EEVEE'
sc.render.resolution_x, sc.render.resolution_y = 1200, 800
sc.render.film_transparent = False
w = bpy.data.worlds.new("w"); sc.world = w; w.use_nodes = True
w.node_tree.nodes["Background"].inputs[0].default_value = (0.30, 0.38, 0.44, 1)
w.node_tree.nodes["Background"].inputs[1].default_value = 1.0
def add_sun(direction, energy):
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", 'SUN')); sc.collection.objects.link(sun)
    sun.rotation_euler = (-Vector(direction)).to_track_quat('-Z', 'Y').to_euler(); sun.data.energy = energy
    return sun
add_sun((0.3, -0.5, 1.0), 3.0)     # key: from above, on the camera's side
add_sun((0.2, 0.8, 0.3), 1.0)      # fill from the far side
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam")); sc.collection.objects.link(cam); sc.camera = cam
allviews = {"side": (Vector((0, -1, 0)), 1.1, False), "top": (Vector((0, 0, 1)), 1.1, False), "front": (Vector((1, 0, 0)), 0.75, False),
            "back": (Vector((0, 1, 0.0)), 1.1, False), "persp": (Vector((0.55, -0.75, 0.38)).normalized(), 0, True),
            "head": (Vector((0.8, -0.55, 0.15)).normalized(), 0, True), "under": (Vector((0.2, -0.4, -0.9)).normalized(), 0, True)}
for name in views:
    d, scale, persp = allviews[name]
    target = c.copy()
    if name == "head": target = Vector((maxs.x - size * 0.18, c.y, c.z))
    if persp:
        cam.data.type = 'PERSP'; cam.data.lens = 50
        dist = size * (0.75 if name == "head" else 2.0)
    else:
        cam.data.type = 'ORTHO'; cam.data.ortho_scale = size * scale; dist = size * 3
    cam.location = target + d * dist
    cam.rotation_euler = (-d).to_track_quat('-Z', 'Y').to_euler()
    sc.render.filepath = out + "_" + name + ".png"
    bpy.ops.render.render(write_still=True)
