import bpy
import bmesh
import math
from mathutils import Vector

scene = bpy.context.scene
MAT = bpy.data.materials["Silver_Pagoda"]
MAT_REC = bpy.data.materials["Silver_Recess"]

TIERS = [
    (1, 0.0345, 0.0320, 0.050, 0.013),
    (2, 0.0318, 0.0295, 0.045, 0.063),
    (3, 0.0293, 0.0272, 0.040, 0.108),
    (4, 0.0270, 0.0250, 0.035, 0.148),
    (5, 0.0248, 0.0230, 0.030, 0.183),
    (6, 0.0228, 0.0212, 0.026, 0.213),
    (7, 0.0210, 0.0196, 0.022, 0.239),
]


def flat(o):
    for p in o.data.polygons:
        p.use_smooth = False


# ---------- 1. 檐口收窄变薄 ----------
for (i, rb, rt, h, z0) in TIERS:
    e = bpy.data.objects.get("ST_Tier%d_Eave" % i)
    if e:
        e.scale = (0.94, 0.94, 0.72)
    r = bpy.data.objects.get("ST_Tier%d_EaveRim" % i)
    if r:
        r.scale = (0.94, 0.94, 0.8)
    # 斗拱带：塔身顶部一圈外凸薄环
    nm = "ST_Tier%d_Bracket" % i
    old = bpy.data.objects.get(nm)
    if old:
        bpy.data.objects.remove(old, do_unlink=True)
    bpy.ops.mesh.primitive_cylinder_add(vertices=6, radius=rt * 1.045, depth=0.0024,
                                        location=(0, 0, z0 + h - 0.0030))
    br = bpy.context.active_object
    br.name = nm
    br.data.materials.append(MAT)
    flat(br)
    for c in list(br.users_collection):
        c.objects.unlink(br)
    bpy.data.collections["Tier_%d" % i].objects.link(br)
    br.parent = bpy.data.objects["Tier_%d" % i]
    br.matrix_parent_inverse.identity()

# ---------- 2. 平座收窄、望柱缩短、扶手细化 ----------
for i in range(1, 8):
    r = bpy.data.objects.get("ST_Tier%d_Railing" % i)
    if r:
        r.scale = (0.92, 0.92, 0.72)
    for k in range(1, 7):
        o = bpy.data.objects.get("ST_Tier%d_Baluster%d" % (i, k))
        if o:
            o.scale = (1.0, 1.0, 0.48)
            o.location.z -= 0.0030
    rt = bpy.data.objects.get("ST_Tier%d_RailTop" % i)
    if rt:
        rt.scale = (0.92, 0.92, 0.62)
        rt.location.z -= 0.0060

# ---------- 3. 每层塔身开壁龛（每层一个合并网格） ----------
for (i, rb, rt, h, z0) in TIERS:
    nm = "ST_Tier%d_Niches" % i
    old = bpy.data.objects.get(nm)
    if old:
        bpy.data.objects.remove(old, do_unlink=True)
    bm = bmesh.new()
    face_r_bottom = rb * math.cos(math.radians(30))
    face_r_top = rt * math.cos(math.radians(30))
    for k in range(6):
        ang = math.radians(30 + 60 * k)
        n = Vector((math.cos(ang), math.sin(ang), 0))
        u = Vector((-math.sin(ang), math.cos(ang), 0))
        zc = z0 + h * 0.46
        t = 0.46
        r_face = face_r_bottom + (face_r_top - face_r_bottom) * t
        r_face -= 0.0007
        w = min(r_face * math.tan(math.radians(30)) * 0.52, 0.009)
        hh = min(h * 0.34, 0.011)
        c = n * r_face
        v1 = bm.verts.new(c - u * w + Vector((0, 0, -hh)))
        v2 = bm.verts.new(c + u * w + Vector((0, 0, -hh)))
        v3 = bm.verts.new(c + u * w + Vector((0, 0, hh)))
        v4 = bm.verts.new(c - u * w + Vector((0, 0, hh)))
        bm.faces.new((v1, v2, v3, v4))
    bm.normal_update()
    me = bpy.data.meshes.new(nm + "_mesh")
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(nm, me)
    bpy.data.collections["Tier_%d" % i].objects.link(o)
    o.data.materials.append(MAT_REC)
    o.parent = bpy.data.objects["Tier_%d" % i]
    o.matrix_parent_inverse.identity()

# ---------- 4. 链条加粗 ----------
for o in bpy.data.objects:
    if o.name.startswith("ST_Chain_") and o.type == 'MESH':
        o.scale = (2.0, 2.0, 2.0)

# ---------- 5. 环境渐变 + 地面微反射 ----------
world = scene.world
nt = world.node_tree
for n in list(nt.nodes):
    if n.type in {'TEX_GRADIENT', 'MAPPING', 'TEX_COORD', 'VALTORGB'}:
        nt.nodes.remove(n)
bg = nt.nodes["Background"]
tc = nt.nodes.new("ShaderNodeTexCoord")
sep = nt.nodes.new("ShaderNodeSeparateXYZ")
ramp = nt.nodes.new("ShaderNodeValToRGB")
ramp.color_ramp.elements[0].position = 0.15
ramp.color_ramp.elements[0].color = (0.05, 0.052, 0.058, 1)
ramp.color_ramp.elements[1].position = 0.95
ramp.color_ramp.elements[1].color = (0.55, 0.56, 0.58, 1)
nt.links.new(tc.outputs["Generated"], sep.inputs["Vector"])
nt.links.new(sep.outputs["Z"], ramp.inputs["Fac"])
nt.links.new(ramp.outputs["Color"], bg.inputs["Color"])
bg.inputs["Strength"].default_value = 1.0

g = bpy.data.materials.get("Studio_Ground")
if g:
    gb = g.node_tree.nodes["Principled BSDF"]
    gb.inputs["Base Color"].default_value = (0.20, 0.205, 0.215, 1)
    gb.inputs["Roughness"].default_value = 0.30
    gb.inputs["Metallic"].default_value = 0.25
print("GEOM_OK")