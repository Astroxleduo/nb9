import bpy
import math
import os
from mathutils import Vector

THICK = 0.006
FRONT_Y = -(THICK / 2.0) - 0.0002
HALF_W, TIP_Z, SOCKET_Z, TOP_Z = 0.0605, 0.026, 0.070, 0.098
HALF_SOCKET, SHOULDER_X = 0.0165, 0.0305


def s2l(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def make_metal(name, rgb_linear, rough):
    m = bpy.data.materials.get(name)
    if m:
        bpy.data.materials.remove(m)
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (*rgb_linear, 1)
    b.inputs["Metallic"].default_value = 0.93
    b.inputs["Roughness"].default_value = rough
    tex = nt.nodes.new("ShaderNodeTexNoise")
    tex.inputs["Scale"].default_value = 850.0
    tex.inputs["Detail"].default_value = 2.0
    tex.inputs["Roughness"].default_value = 0.5
    bump = nt.nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.018
    nt.links.new(tex.outputs["Fac"], bump.inputs["Height"])
    nt.links.new(bump.outputs["Normal"], b.inputs["Normal"])
    return m


MAT_BODY = make_metal("Bronze_A", (0.315, 0.175, 0.045), 0.33)
MAT_REL = make_metal("Bronze_B", (0.395, 0.225, 0.060), 0.40)

body = bpy.data.objects["Body"]
body.data.materials.clear()
body.data.materials.append(MAT_BODY)

# 其余网格件统一换材质
for o in bpy.data.objects:
    if o.type == 'MESH' and o.name != "Body":
        o.data.materials.clear()
        o.data.materials.append(MAT_REL)

# ---------- 重建边框：按边法线均匀内缩 ----------
old = bpy.data.objects.get("Border")
if old:
    bpy.data.objects.remove(old, do_unlink=True)

outline = []
for i in range(0, 13):
    t = i / 12
    x = -HALF_W + (-SHOULDER_X + HALF_W) * t
    z = TIP_Z + (0.066 - TIP_Z) * t
    x += 0.0016 * math.sin(math.pi * t)
    outline.append((x, z))
outline.append((-HALF_SOCKET - 0.0012, SOCKET_Z))
outline.append((-HALF_SOCKET, TOP_Z))
outline.append((HALF_SOCKET, TOP_Z))
outline.append((HALF_SOCKET + 0.0012, SOCKET_Z))
for i in range(1, 13):
    t = i / 12
    x = SHOULDER_X + (HALF_W - SHOULDER_X) * t
    z = 0.066 + (TIP_Z - 0.066) * t
    x -= 0.0016 * math.sin(math.pi * t)
    outline.append((x, z))
for i in range(1, 30):
    t = i / 30
    x = HALF_W - 2 * HALF_W * t
    outline.append((x, TIP_Z * (abs(x) / HALF_W) ** 1.6))

# 逆时针判定后取内法线
area = 0.0
for i in range(len(outline)):
    x1, z1 = outline[i]
    x2, z2 = outline[(i + 1) % len(outline)]
    area += x1 * z2 - x2 * z1
sign = 1.0 if area > 0 else -1.0

INSET = 0.0050
border_pts = []
n = len(outline)
for i in range(n):
    x0, z0 = outline[(i - 1) % n]
    x1, z1 = outline[i]
    x2, z2 = outline[(i + 1) % n]
    e1 = Vector((x1 - x0, z1 - z0))
    e2 = Vector((x2 - x1, z2 - z1))
    if e1.length < 1e-9:
        e1 = e2
    if e2.length < 1e-9:
        e2 = e1
    e1.normalize()
    e2.normalize()
    n1 = Vector((-e1.y, e1.x)) * sign
    n2 = Vector((-e2.y, e2.x)) * sign
    nrm = (n1 + n2)
    if nrm.length < 1e-6:
        nrm = n1
    nrm.normalize()
    border_pts.append((x1 + nrm.x * INSET, z1 + nrm.y * INSET))

cu = bpy.data.curves.new("Border_c", 'CURVE')
cu.dimensions = '3D'
cu.bevel_depth = 0.0009
cu.bevel_resolution = 2
cu.resolution_u = 10
sp = cu.splines.new('POLY')
sp.points.add(len(border_pts) - 1)
for i, p in enumerate(border_pts):
    sp.points[i].co = (p[0], 0.0, p[1], 1.0)
sp.use_cyclic_u = True
bo = bpy.data.objects.new("Border", cu)
bo.location.y = FRONT_Y
bpy.context.scene.collection.objects.link(bo)
bo.data.materials.append(MAT_REL)
bpy.context.view_layer.objects.active = bo
bo.select_set(True)
bpy.ops.object.convert(target='MESH')
bo.select_set(False)

# ---------- 双龙加粗一点 ----------
for nm in ("Dragon_L", "Dragon_R"):
    o = bpy.data.objects.get(nm)
    if o:
        bpy.data.objects.remove(o, do_unlink=True)

dragon_R = [(0.0032, 0.0688), (0.0088, 0.0722), (0.0138, 0.0756),
            (0.0160, 0.0802), (0.0130, 0.0840), (0.0096, 0.0816), (0.0108, 0.0778)]


def mk_curve(name, pts, radius):
    cu = bpy.data.curves.new(name + "_c", 'CURVE')
    cu.dimensions = '3D'
    cu.bevel_depth = radius
    cu.bevel_resolution = 2
    cu.resolution_u = 14
    sp = cu.splines.new('BEZIER')
    sp.bezier_points.add(len(pts) - 1)
    for i, p in enumerate(pts):
        bp = sp.bezier_points[i]
        bp.co = (p[0], 0.0, p[1])
        bp.handle_left_type = 'AUTO'
        bp.handle_right_type = 'AUTO'
    ob = bpy.data.objects.new(name, cu)
    ob.location.y = FRONT_Y
    bpy.context.scene.collection.objects.link(ob)
    ob.data.materials.append(MAT_REL)
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.convert(target='MESH')
    ob.select_set(False)
    return ob


mk_curve("Dragon_R", dragon_R, 0.0013)
mk_curve("Dragon_L", [(-x, z) for (x, z) in dragon_R], 0.0013)

# ---------- 灯光与曝光 ----------
for nm, e in (("Key", 28), ("Fill", 8), ("Rim", 22)):
    o = bpy.data.objects.get(nm)
    if o:
        o.data.energy = e

scene = bpy.context.scene
scene.view_settings.view_transform = 'Standard'
scene.view_settings.exposure = -0.9
scene.world.node_tree.nodes["Background"].inputs[1].default_value = 0.5

cam = bpy.data.objects["Camera"]
cam.data.type = 'ORTHO'
cam.data.ortho_scale = 0.146
cam.location = (0.0, -0.35, 0.052)
cam.rotation_euler = (math.radians(90), 0, 0)

out = r"E:\GitRepositories\MetaCourseDesign\_tools\render"
scene.render.resolution_x = 900
scene.render.resolution_y = 900
scene.render.filepath = os.path.join(out, "yue_06_front.png")
bpy.ops.render.render(write_still=True)

cam.data.type = 'PERSP'
cam.data.lens = 85
cam.location = (-0.115, -0.285, 0.108)
d = Vector((0, 0, 0.050)) - cam.location
cam.rotation_euler = d.to_track_quat('-Z', 'Y').to_euler()
scene.render.filepath = os.path.join(out, "yue_06_persp.png")
bpy.ops.render.render(write_still=True)
print("OK")