import bpy
import math
import os
from mathutils import Vector

# ============ 参数（米） ============
HALF_W = 0.0605
TIP_Z = 0.026
SOCKET_Z = 0.070
TOP_Z = 0.098
HALF_SOCKET = 0.0165
SHOULDER_X = 0.0305
THICK = 0.006
FRONT_Y = -(THICK / 2.0) - 0.0002

KEEP = {"Camera", "Key", "Fill", "Rim"}
for o in list(bpy.data.objects):
    if o.name not in KEEP:
        bpy.data.objects.remove(o, do_unlink=True)


def s2l(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def mat_metal(name, hexcol, rough, metal=0.95):
    mat = bpy.data.materials.get(name)
    if mat:
        bpy.data.materials.remove(mat)
    h = hexcol.lstrip('#')
    rgba = tuple(s2l(int(h[i:i + 2], 16) / 255.0) for i in (0, 2, 4)) + (1.0,)
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = rgba
    b.inputs["Metallic"].default_value = metal
    b.inputs["Roughness"].default_value = rough
    return m


# ============ 钺身轮廓（两侧内凹） ============
outline = []
# 左下尖 → 左肩（内凹）
for i in range(0, 13):
    t = i / 12
    x = -HALF_W + (SHOULDER_X - HALF_W) * 0 - (HALF_W - (-SHOULDER_X)) * 0
    # 从 (-HALF_W, TIP_Z) 到 (-SHOULDER_X, 0.066)
    x = -HALF_W + (-SHOULDER_X - (-HALF_W)) * t
    z = TIP_Z + (0.066 - TIP_Z) * t
    x += 0.0016 * math.sin(math.pi * t)   # 向内收
    outline.append((x, z))
# 左肩 → 銎底
outline.append((-HALF_SOCKET - 0.0012, SOCKET_Z))
# 銎两侧
outline.append((-HALF_SOCKET, TOP_Z))
outline.append((HALF_SOCKET, TOP_Z))
outline.append((HALF_SOCKET + 0.0012, SOCKET_Z))
# 右肩 → 右下尖
for i in range(1, 13):
    t = i / 12
    x = SHOULDER_X + (HALF_W - SHOULDER_X) * t
    z = 0.066 + (TIP_Z - 0.066) * t
    x -= 0.0016 * math.sin(math.pi * t)
    outline.append((x, z))
# 刃口弧线：右尖 → 左尖
for i in range(1, 30):
    t = i / 30
    x = HALF_W - 2 * HALF_W * t
    outline.append((x, TIP_Z * (abs(x) / HALF_W) ** 1.6))

me = bpy.data.meshes.new("Body_m")
me.from_pydata([(x, 0.0, z) for (x, z) in outline], [], [list(range(len(outline)))])
me.validate()
me.update()
body = bpy.data.objects.new("Body", me)
bpy.context.scene.collection.objects.link(body)
body.data.materials.append(bpy.data.materials.get("Bronze_Gold") or bpy.data.materials.new("Bronze_Gold"))

bpy.context.view_layer.objects.active = body
body.select_set(True)
sol = body.modifiers.new("Solidify", 'SOLIDIFY')
sol.thickness = THICK
sol.offset = 0.0
bev = body.modifiers.new("Bevel", 'BEVEL')
bev.width = 0.0009
bev.segments = 2
bev.limit_method = 'ANGLE'
bev.angle_limit = math.radians(28)
bpy.ops.object.modifier_apply(modifier="Solidify")
bpy.ops.object.modifier_apply(modifier="Bevel")
body.select_set(False)

# ============ 材质 ============
MAT_BODY = mat_metal("Bronze_Gold", "A9791F", rough=0.34)
MAT_RELIEF = mat_metal("Bronze_Relief", "BE8A2E", rough=0.40)
body.data.materials.clear()
body.data.materials.append(MAT_BODY)

for mname, dark, light, bump_strength, scale in (
        ("Bronze_Gold", (0.16, 0.09, 0.02), (0.42, 0.26, 0.07), 0.05, 55.0),
        ("Bronze_Relief", (0.20, 0.12, 0.03), (0.50, 0.32, 0.09), 0.05, 55.0)):
    m = bpy.data.materials[mname]
    nt = m.node_tree
    bsdf = nt.nodes["Principled BSDF"]
    tex = nt.nodes.new("ShaderNodeTexNoise")
    tex.inputs["Scale"].default_value = scale
    tex.inputs["Detail"].default_value = 3.0
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    ramp.color_ramp.elements[0].color = (*dark, 1)
    ramp.color_ramp.elements[1].color = (*light, 1)
    nt.links.new(tex.outputs["Fac"], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], bsdf.inputs["Base Color"])
    bump = nt.nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = bump_strength
    nt.links.new(tex.outputs["Fac"], bump.inputs["Height"])
    nt.links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])


# ============ 纹饰工具 ============
def poly_obj(name, pts, mat, thickness=0.0007, y=FRONT_Y):
    m = bpy.data.meshes.new(name + "_m")
    m.from_pydata([(p[0], 0.0, p[1]) for p in pts], [], [list(range(len(pts)))])
    m.validate()
    m.update()
    ob = bpy.data.objects.new(name, m)
    ob.location.y = y
    bpy.context.scene.collection.objects.link(ob)
    ob.data.materials.append(mat)
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    s = ob.modifiers.new("S", 'SOLIDIFY')
    s.thickness = thickness
    s.offset = 1.0
    bpy.ops.object.modifier_apply(modifier="S")
    ob.select_set(False)
    return ob


def curve_obj(name, pts, radius, mat, cyclic=False, smooth=True, y=FRONT_Y):
    cu = bpy.data.curves.new(name + "_c", 'CURVE')
    cu.dimensions = '3D'
    cu.bevel_depth = radius
    cu.bevel_resolution = 2
    cu.resolution_u = 14
    if smooth and len(pts) > 2:
        sp = cu.splines.new('BEZIER')
        sp.bezier_points.add(len(pts) - 1)
        for i, p in enumerate(pts):
            bp = sp.bezier_points[i]
            bp.co = (p[0], 0.0, p[1])
            bp.handle_left_type = 'AUTO'
            bp.handle_right_type = 'AUTO'
        sp.use_cyclic_u = cyclic
    else:
        sp = cu.splines.new('POLY')
        sp.points.add(len(pts) - 1)
        for i, p in enumerate(pts):
            sp.points[i].co = (p[0], 0.0, p[1], 1.0)
        sp.use_cyclic_u = cyclic
    ob = bpy.data.objects.new(name, cu)
    ob.location.y = y
    bpy.context.scene.collection.objects.link(ob)
    ob.data.materials.append(mat)
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.convert(target='MESH')
    ob.select_set(False)
    return ob


# ============ 凤字形边框：沿真实轮廓内缩 ============
cx = sum(p[0] for p in outline) / len(outline)
cz = sum(p[1] for p in outline) / len(outline)
INSET = 0.0052
border_pts = []
for (x, z) in outline:
    d = Vector((cx - x, cz - z))
    if d.length < 1e-6:
        border_pts.append((x, z))
        continue
    d.normalize()
    border_pts.append((x + d.x * INSET, z + d.y * INSET))
curve_obj("Border", border_pts, 0.0009, MAT_RELIEF, cyclic=True)

# ============ 双龙 ============
dragon_R = [(0.0032, 0.0688), (0.0088, 0.0722), (0.0138, 0.0756),
            (0.0160, 0.0802), (0.0130, 0.0840), (0.0096, 0.0816), (0.0108, 0.0778)]
curve_obj("Dragon_R", dragon_R, 0.0011, MAT_RELIEF)
curve_obj("Dragon_L", [(-x, z) for (x, z) in dragon_R], 0.0011, MAT_RELIEF)
for sx in (1, -1):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=14, ring_count=10, radius=0.0014,
                                         location=(sx * 0.0094, FRONT_Y, 0.0834))
    ob = bpy.context.active_object
    ob.name = "Dragon_Head_%s" % ("R" if sx > 0 else "L")
    ob.data.materials.append(MAT_RELIEF)

# ============ 舟（收在刃口内） ============
BOAT_HALF = 0.0225
top_pts, bot_pts = [], []
for i in range(31):
    t = i / 30
    x = -BOAT_HALF + 2 * BOAT_HALF * t
    k = abs(x) / BOAT_HALF
    top_pts.append((x, 0.0142 - 0.0018 * k ** 3))
    bot_pts.append((x, 0.0106 - 0.0012 * k ** 3))
poly_obj("Boat", top_pts + list(reversed(bot_pts)), MAT_RELIEF, thickness=0.0008)

# ============ 四羽人（放大、前倾、持桨） ============
for i in range(4):
    x = -0.0150 + i * 0.0100
    z = 0.0138
    # 躯干
    bpy.ops.mesh.primitive_cylinder_add(vertices=14, radius=0.0022, depth=0.0072,
                                        location=(x + 0.0008, FRONT_Y, z + 0.0036))
    ob = bpy.context.active_object
    ob.name = "Rower_%d_Body" % (i + 1)
    ob.rotation_euler = (0, math.radians(-12), 0)
    ob.data.materials.append(MAT_RELIEF)
    # 肩部球体过渡
    bpy.ops.mesh.primitive_uv_sphere_add(segments=12, ring_count=8, radius=0.0021,
                                         location=(x + 0.0016, FRONT_Y, z + 0.0070))
    ob = bpy.context.active_object
    ob.name = "Rower_%d_Shoulder" % (i + 1)
    ob.data.materials.append(MAT_RELIEF)
    # 头
    bpy.ops.mesh.primitive_uv_sphere_add(segments=14, ring_count=10, radius=0.0016,
                                         location=(x + 0.0022, FRONT_Y, z + 0.0094))
    ob = bpy.context.active_object
    ob.name = "Rower_%d_Head" % (i + 1)
    ob.data.materials.append(MAT_RELIEF)
    # 羽冠：三片后掠羽
    for j, (dx, ang) in enumerate(((-0.0004, 26), (0.0002, 34), (0.0008, 42))):
        bpy.ops.mesh.primitive_cone_add(vertices=6, radius1=0.0008, radius2=0.0, depth=0.0046,
                                        location=(x + 0.0022 + dx * 0.3, FRONT_Y, z + 0.0122))
        ob = bpy.context.active_object
        ob.name = "Rower_%d_Crest_%d" % (i + 1, j + 1)
        ob.rotation_euler = (0, math.radians(ang), 0)
        ob.data.materials.append(MAT_RELIEF)
    # 桨
    p1 = Vector((x - 0.0006, 0.0, z + 0.0026))
    p2 = Vector((x - 0.0088, 0.0, z - 0.0036))
    d = p2 - p1
    bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=0.0004, depth=d.length,
                                        location=((p1.x + p2.x) / 2, FRONT_Y - 0.0004, (p1.z + p2.z) / 2))
    ob = bpy.context.active_object
    ob.name = "Rower_%d_Oar" % (i + 1)
    ob.rotation_euler = d.to_track_quat('Z', 'Y').to_euler()
    ob.data.materials.append(MAT_RELIEF)

# ============ 色彩管理 + 渲染 ============
scene = bpy.context.scene
scene.view_settings.view_transform = 'Standard'
scene.view_settings.look = 'None'
scene.view_settings.exposure = -0.3

cam = bpy.data.objects["Camera"]
cam.data.type = 'ORTHO'
cam.data.ortho_scale = 0.146
cam.location = (0.0, -0.35, 0.052)
cam.rotation_euler = (math.radians(90), 0, 0)
scene.world.node_tree.nodes["Background"].inputs[1].default_value = 0.9

out = r"E:\GitRepositories\MetaCourseDesign\_tools\render"
os.makedirs(out, exist_ok=True)
scene.render.resolution_x = 900
scene.render.resolution_y = 900
scene.render.filepath = os.path.join(out, "yue_05_front.png")
bpy.ops.render.render(write_still=True)

cam.data.type = 'PERSP'
cam.data.lens = 85
cam.location = (-0.115, -0.285, 0.108)
direction = Vector((0, 0, 0.050)) - cam.location
cam.rotation_euler = direction.to_track_quat('-Z', 'Y').to_euler()
scene.render.filepath = os.path.join(out, "yue_05_persp.png")
bpy.ops.render.render(write_still=True)

print("TRIS:", sum(len(o.data.polygons) for o in bpy.data.objects if o.type == 'MESH'))
print("OK")