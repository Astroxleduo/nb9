import bpy
import math
import os
from mathutils import Vector

for o in list(bpy.data.objects):
    if o.name.startswith("ST_") or o.name.startswith("Softbox"):
        bpy.data.objects.remove(o, do_unlink=True)
for c in list(bpy.data.collections):
    if c.name == "ST_SilverPagoda":
        bpy.data.collections.remove(c)


def s2l(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def make_silver(name, rough):
    m = bpy.data.materials.get(name)
    if m:
        bpy.data.materials.remove(m)
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (0.52, 0.54, 0.57, 1)
    b.inputs["Metallic"].default_value = 1.0
    b.inputs["Roughness"].default_value = rough
    tex = nt.nodes.new("ShaderNodeTexNoise")
    tex.inputs["Scale"].default_value = 90.0
    tex.inputs["Detail"].default_value = 8.0
    bump = nt.nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.06
    nt.links.new(tex.outputs["Fac"], bump.inputs["Height"])
    nt.links.new(bump.outputs["Normal"], b.inputs["Normal"])
    return m


MAT = make_silver("Silver_Pagoda", 0.26)

BASE_H1, BASE_R1 = 0.007, 0.050
BASE_H2, BASE_R2 = 0.006, 0.045
TIERS = [
    (0.050, 0.0345, 0.0320),
    (0.045, 0.0318, 0.0295),
    (0.040, 0.0293, 0.0272),
    (0.035, 0.0270, 0.0250),
    (0.030, 0.0248, 0.0230),
    (0.026, 0.0228, 0.0212),
    (0.022, 0.0210, 0.0196),
]
PLATFORM_H = 0.0030
EAVE_DROP = 0.0035
EAVE_H = 0.0050

objs = []


def add_hex(name, r1, r2, h, z0, verts=6):
    bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r1, radius2=r2, depth=h,
                                    location=(0, 0, z0 + h / 2))
    o = bpy.context.active_object
    o.name = name
    o.data.materials.append(MAT)
    objs.append(o)
    return o


def add_tip(name, loc, direction, radius=0.0022, depth=0.0065):
    bpy.ops.mesh.primitive_cone_add(vertices=6, radius1=radius, radius2=0.0, depth=depth,
                                    location=loc)
    o = bpy.context.active_object
    o.name = name
    o.rotation_euler = Vector(direction).to_track_quat('Z', 'Y').to_euler()
    o.data.materials.append(MAT)
    objs.append(o)
    return o


add_hex("ST_Base_01", BASE_R1, BASE_R1 * 0.97, BASE_H1, 0.0)
add_hex("ST_Base_02", BASE_R2, BASE_R2 * 0.96, BASE_H2, BASE_H1)

z = BASE_H1 + BASE_H2
last_corners = []
last_eave_r = 0.0

for i, (h, rb, rt) in enumerate(TIERS, start=1):
    add_hex("ST_Tier%d_Railing" % i, rb * 1.16, rb * 1.16, PLATFORM_H, z - PLATFORM_H * 0.2)
    z_body = z
    add_hex("ST_Tier%d_Body" % i, rb, rt, h, z_body)

    # 六根角柱
    for k in range(6):
        ang = math.radians(60 * k + 30)
        px = math.cos(ang) * rb * 0.96
        py = math.sin(ang) * rb * 0.96
        bpy.ops.mesh.primitive_cylinder_add(vertices=6, radius=0.0015, depth=h,
                                            location=(px, py, z_body + h / 2))
        o = bpy.context.active_object
        o.name = "ST_Tier%d_Post%d" % (i, k + 1)
        o.data.materials.append(MAT)
        objs.append(o)

    eave_r = rt * 1.06 + 0.0105
    eave_z = z_body + h - EAVE_DROP
    add_hex("ST_Tier%d_Eave" % i, eave_r, eave_r * 0.90, EAVE_H, eave_z)

    # 檐角起翘
    for k in range(6):
        ang = math.radians(60 * k + 30)
        loc = (math.cos(ang) * eave_r * 0.96, math.sin(ang) * eave_r * 0.96,
               eave_z + EAVE_H * 0.5)
        direction = (math.cos(ang) * math.sin(math.radians(52)),
                     math.sin(ang) * math.sin(math.radians(52)),
                     math.cos(math.radians(52)))
        add_tip("ST_Tier%d_Tip%d" % (i, k + 1), loc, direction, radius=0.0022, depth=0.0060)

    z = z_body + h
    if i == len(TIERS):
        last_corners = [Vector((math.cos(math.radians(60 * k + 30)) * eave_r,
                                math.sin(math.radians(60 * k + 30)) * eave_r,
                                eave_z + EAVE_H)) for k in range(6)]
        last_eave_r = eave_r

# 塔刹
add_hex("ST_Finial_Base", 0.0085, 0.0055, 0.0045, z)
zf = z + 0.0045
for i in range(5):
    r_major = 0.0052 - i * 0.0004
    bpy.ops.mesh.primitive_torus_add(major_radius=r_major, minor_radius=0.0006,
                                     major_segments=18, minor_segments=8,
                                     location=(0, 0, zf + 0.0014 + i * 0.0020))
    o = bpy.context.active_object
    o.name = "ST_Finial_Ring%02d" % (i + 1)
    o.data.materials.append(MAT)
    objs.append(o)

bead_z = zf + 0.0014 + 5 * 0.0020 + 0.0018
bpy.ops.mesh.primitive_uv_sphere_add(segments=18, ring_count=12, radius=0.0034,
                                     location=(0, 0, bead_z))
o = bpy.context.active_object
o.name = "ST_Finial_Bead"
o.data.materials.append(MAT)
objs.append(o)

bpy.ops.mesh.primitive_cone_add(vertices=12, radius1=0.0017, radius2=0.0, depth=0.007,
                                location=(0, 0, bead_z + 0.0052))
o = bpy.context.active_object
o.name = "ST_Finial_Spike"
o.data.materials.append(MAT)
objs.append(o)
TOP_Z = bead_z + 0.0087

# 垂链
for k in range(6):
    p1 = last_corners[k]
    ang = math.atan2(p1.y, p1.x)
    p2 = Vector((math.cos(ang) * 0.0048, math.sin(ang) * 0.0048, zf + 0.0008))
    d = p2 - p1
    bpy.ops.mesh.primitive_cylinder_add(vertices=6, radius=0.00045, depth=d.length,
                                        location=((p1 + p2) / 2))
    o = bpy.context.active_object
    o.name = "ST_Chain_%02d" % (k + 1)
    o.rotation_euler = d.to_track_quat('Z', 'Y').to_euler()
    o.data.materials.append(MAT)
    objs.append(o)

coll = bpy.data.collections.new("ST_SilverPagoda")
bpy.context.scene.collection.children.link(coll)
for o in objs:
    for c in list(o.users_collection):
        c.objects.unlink(o)
    coll.objects.link(o)
    for p in o.data.polygons:
        p.use_smooth = False

# ============ 软光箱（金属反光用） ============
soft_mat = bpy.data.materials.new("SoftboxEmit")
soft_mat.use_nodes = True
nt = soft_mat.node_tree
nt.nodes.remove(nt.nodes["Principled BSDF"])
emit = nt.nodes.new("ShaderNodeEmission")
emit.inputs["Color"].default_value = (1, 1, 1, 1)
emit.inputs["Strength"].default_value = 6.0
nt.links.new(emit.outputs["Emission"], nt.nodes["Material Output"].inputs["Surface"])


def softbox(name, loc, rot, size_x, size_y):
    bpy.ops.mesh.primitive_plane_add(size=1, location=loc, rotation=rot)
    o = bpy.context.active_object
    o.name = name
    o.scale = (size_x, size_y, 1)
    o.data.materials.append(soft_mat)
    o.visible_camera = False
    return o


softbox("Softbox_L", (-0.55, -0.55, 0.32), (math.radians(60), 0, math.radians(-40)), 0.5, 0.5)
softbox("Softbox_R", (0.55, -0.55, 0.32), (math.radians(60), 0, math.radians(40)), 0.5, 0.5)
softbox("Softbox_T", (0.0, 0.0, 0.85), (0, 0, 0), 0.7, 0.7)

# ============ 渲染 ============
scene = bpy.context.scene
scene.view_settings.view_transform = 'Standard'
scene.view_settings.exposure = -0.2
scene.render.resolution_x = 900
scene.render.resolution_y = 1200

world = scene.world
world.node_tree.nodes["Background"].inputs[0].default_value = (0.16, 0.17, 0.19, 1)
world.node_tree.nodes["Background"].inputs[1].default_value = 0.5

for nm, e, size in (("Key", 40, 0.4), ("Fill", 12, 0.6), ("Rim", 25, 0.3)):
    o = bpy.data.objects.get(nm)
    if o:
        o.data.energy = e
        o.data.size = size

cam = bpy.data.objects["Camera"]
cam.animation_data_clear()
cam.parent = None
cam.matrix_parent_inverse.identity()
cam.data.type = 'PERSP'
cam.data.lens = 85
cam.data.clip_start = 0.01

fov_v = 2 * math.atan(18.0 / 85.0)      # 竖构图按 36mm 长边算
need = TOP_Z * 1.28
dist = (need / 2) / math.tan(fov_v / 2) * 1.0
center = Vector((0, 0, TOP_Z * 0.5))
cam.location = center + Vector((dist * 0.38, -dist * 0.92, TOP_Z * 0.08))
cam.rotation_euler = (center - cam.location).to_track_quat('-Z', 'Y').to_euler()

out = r"E:\GitRepositories\MetaCourseDesign\_tools\render"
scene.render.filepath = os.path.join(out, "st_04.png")
bpy.ops.render.render(write_still=True)
print("TOP_MM", round(TOP_Z * 1000, 1), "DIST", round(dist, 3), "OBJS", len(objs))
print("TRIS", sum(len(o.data.polygons) for o in objs))