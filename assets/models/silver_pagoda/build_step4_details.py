import bpy
import math
import os
from mathutils import Vector

scene = bpy.context.scene
coll = bpy.data.collections["ST_SilverPagoda"]

# ---------------- 材质：银基色 + 局部氧化黑 ----------------
def s2l(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def hex_rgb(h):
    h = h.lstrip('#')
    return tuple(s2l(int(h[i:i + 2], 16) / 255.0) for i in (0, 2, 4))


m = bpy.data.materials.get("Silver_Pagoda")
if m:
    bpy.data.materials.remove(m)
m = bpy.data.materials.new("Silver_Pagoda")
m.use_nodes = True
nt = m.node_tree
nt.nodes.clear()
out = nt.nodes.new("ShaderNodeOutputMaterial")
bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
bsdf.inputs["Metallic"].default_value = 1.0
bsdf.inputs["Roughness"].default_value = 0.25

noise = nt.nodes.new("ShaderNodeTexNoise")
noise.inputs["Scale"].default_value = 4.5
noise.inputs["Detail"].default_value = 3.0
noise.inputs["Roughness"].default_value = 0.7
ramp = nt.nodes.new("ShaderNodeValToRGB")
ramp.color_ramp.elements[0].position = 0.30
ramp.color_ramp.elements[0].color = (*hex_rgb("7A7F84"), 1)
ramp.color_ramp.elements[1].position = 0.72
ramp.color_ramp.elements[1].color = (*hex_rgb("CDD0D4"), 1)
nt.links.new(noise.outputs["Fac"], ramp.inputs["Fac"])
nt.links.new(ramp.outputs["Color"], bsdf.inputs["Base Color"])

micro = nt.nodes.new("ShaderNodeTexNoise")
micro.inputs["Scale"].default_value = 220.0
micro.inputs["Detail"].default_value = 2.0
bump = nt.nodes.new("ShaderNodeBump")
bump.inputs["Strength"].default_value = 0.03
nt.links.new(micro.outputs["Fac"], bump.inputs["Height"])
nt.links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

m_rec = bpy.data.materials.get("Silver_Recess")
if m_rec:
    bpy.data.materials.remove(m_rec)
m_rec = bpy.data.materials.new("Silver_Recess")
m_rec.use_nodes = True
rb = m_rec.node_tree.nodes["Principled BSDF"]
rb.inputs["Base Color"].default_value = (*hex_rgb("7A7F84"), 1)
rb.inputs["Metallic"].default_value = 1.0
rb.inputs["Roughness"].default_value = 0.45

# 清掉第一层上的空材质槽
body1 = bpy.data.objects["ST_Tier1_Body"]
body1.data.materials.clear()
body1.data.materials.append(m)

TIERS = [
    (1, 0.0345, 0.050, 0.013),
    (2, 0.0318, 0.045, 0.063),
    (3, 0.0293, 0.040, 0.108),
    (4, 0.0270, 0.035, 0.148),
    (5, 0.0248, 0.030, 0.183),
    (6, 0.0228, 0.026, 0.213),
    (7, 0.0210, 0.022, 0.239),
]


def link(o):
    for c in list(o.users_collection):
        c.objects.unlink(o)
    coll.objects.link(o)
    return o


def assign(o, mat=m):
    o.data.materials.clear()
    o.data.materials.append(mat)
    return o


# ---------------- 每层栏杆：六根望柱 + 扶手环 ----------------
for i, rb, h, z0 in TIERS:
    rail = bpy.data.objects.get("ST_Tier%d_Railing" % i)
    top_z = rail.location.z + rail.dimensions.z / 2
    r = rb * 1.10
    post_h = 0.0070
    for k in range(6):
        ang = math.radians(30 + 60 * k)
        x, y = math.cos(ang) * r, math.sin(ang) * r
        bpy.ops.mesh.primitive_cylinder_add(vertices=6, radius=0.0008, depth=post_h,
                                            location=(x, y, top_z + post_h / 2))
        o = bpy.context.active_object
        o.name = "ST_Tier%d_Baluster%d" % (i, k + 1)
        assign(o)
        link(o)
    # 扶手环
    bpy.ops.mesh.primitive_cylinder_add(vertices=6, radius=r, depth=0.0016,
                                        location=(0, 0, top_z + post_h))
    o = bpy.context.active_object
    o.name = "ST_Tier%d_RailTop" % i
    assign(o)
    link(o)

# ---------------- 首层四面刻文面板（无字形，仅浅槽线） ----------------
_, rb1, h1, z01 = TIERS[0]
face_r = rb1 * math.cos(math.radians(30))
panel_h = h1 * 0.58
panel_w = face_r * 0.92
for idx, ang_deg in enumerate((0, 120, 180, 300), start=1):
    ang = math.radians(ang_deg)
    x, y = math.cos(ang) * (face_r + 0.0004), math.sin(ang) * (face_r + 0.0004)
    zc = z01 + h1 * 0.52
    bpy.ops.mesh.primitive_cube_add(size=1, location=(x, y, zc))
    panel = bpy.context.active_object
    panel.name = "ST_Tier1_InsPanel%d" % idx
    panel.scale = (panel_w, 0.0012, panel_h)
    panel.rotation_euler = (0, 0, ang - math.pi / 2)
    assign(panel)
    link(panel)
    # 三条浅槽线
    for g in range(3):
        gz = zc - panel_h * 0.25 + g * panel_h * 0.25
        bpy.ops.mesh.primitive_cube_add(size=1, location=(
            math.cos(ang) * (face_r + 0.0011),
            math.sin(ang) * (face_r + 0.0011), gz))
        groove = bpy.context.active_object
        groove.name = "ST_Tier1_InsPanel%d_Groove%d" % (idx, g + 1)
        groove.scale = (panel_w * 0.82, 0.0004, 0.0009)
        groove.rotation_euler = (0, 0, ang - math.pi / 2)
        assign(groove, m_rec)
        link(groove)

# ---------------- 链条：环环相扣 ----------------
zf = 0.2610
eave_r = 0.0313
eave_top = 0.2600
N_RING = 11
for k in range(6):
    old = bpy.data.objects.get("ST_Chain_%02d" % (k + 1))
    ang = math.radians(30 + 60 * k)
    p1 = Vector((math.cos(ang) * eave_r, math.sin(ang) * eave_r, eave_top))
    p2 = Vector((math.cos(ang) * 0.0048, math.sin(ang) * 0.0048, zf + 0.0008))
    if old:
        bpy.data.objects.remove(old, do_unlink=True)
    axis = (p2 - p1).normalized()
    length = (p2 - p1).length
    for j in range(N_RING):
        t = (j + 0.5) / N_RING
        pos = p1.lerp(p2, t)
        bpy.ops.mesh.primitive_torus_add(major_radius=0.0011, minor_radius=0.00035,
                                          major_segments=10, minor_segments=5,
                                          location=pos)
        ring = bpy.context.active_object
        ring.name = "ST_Chain_%02d_Ring%02d" % (k + 1, j + 1)
        q = axis.to_track_quat('Z', 'Y')
        ring.rotation_euler = q.to_euler()
        if j % 2 == 1:
            ring.rotation_euler.rotate_axis('Z', math.radians(90))
        assign(ring)
        link(ring)

# 统计
meshes = [o for o in coll.objects if o.type == 'MESH']
tris = sum(len(o.data.polygons) for o in meshes)
print("MESHES", len(meshes), "TRIS", tris)