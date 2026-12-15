import bpy
import bmesh
import math
import os
from mathutils import Vector

scene = bpy.context.scene
colls = {i: bpy.data.collections["Tier_%d" % i] for i in range(1, 8)}

TIERS = [
    (1, 0.0345, 0.0320, 0.050, 0.013),
    (2, 0.0318, 0.0295, 0.045, 0.063),
    (3, 0.0293, 0.0272, 0.040, 0.108),
    (4, 0.0270, 0.0250, 0.035, 0.148),
    (5, 0.0248, 0.0230, 0.030, 0.183),
    (6, 0.0228, 0.0212, 0.026, 0.213),
    (7, 0.0210, 0.0196, 0.022, 0.239),
]

MAT = bpy.data.materials["Silver_Pagoda"]
MAT_REC = bpy.data.materials["Silver_Recess"]
MAT_PANEL = bpy.data.materials["Silver_Panel"]


def link(o, c):
    for cc in list(o.users_collection):
        cc.objects.unlink(o)
    c.objects.link(o)
    return o


def assign(o, m):
    o.data.materials.clear()
    o.data.materials.append(m)
    return o


def flat(o):
    for p in o.data.polygons:
        p.use_smooth = False
    return o


# ---------------- 1. 塔身重做：非线性收分 + 微鼓（卷杀） ----------------
def hex_body(name, rb, rt, h, z0, segs=14):
    bm = bmesh.new()
    rings = []
    for i in range(segs + 1):
        t = i / segs
        r = rb + (rt - rb) * (t ** 1.35) + 0.00045 * math.sin(math.pi * t)
        z = z0 + h * t
        rings.append([bm.verts.new((math.cos(math.radians(60 * k)) * r,
                                    math.sin(math.radians(60 * k)) * r, z))
                      for k in range(6)])
    for i in range(segs):
        for k in range(6):
            bm.faces.new((rings[i][k], rings[i][(k + 1) % 6],
                          rings[i + 1][(k + 1) % 6], rings[i + 1][k]))
    bm.faces.new(list(reversed(rings[0])))
    bm.faces.new(rings[-1])
    bm.normal_update()
    me = bpy.data.meshes.new(name + "_mesh")
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    return ob


for (i, rb, rt, h, z0) in TIERS:
    old = bpy.data.objects.get("ST_Tier%d_Body" % i)
    old_par = old.parent if old else None
    if old:
        bpy.data.objects.remove(old, do_unlink=True)
    nb = hex_body("ST_Tier%d_Body" % i, rb, rt, h, z0)
    link(nb, colls[i])
    assign(nb, MAT)
    flat(nb)
    nb.parent = old_par
    nb.matrix_parent_inverse = old_par.matrix_world.inverted() if old_par else nb.matrix_parent_inverse

# 首层壶门重新开（塔身已重建）
body1 = bpy.data.objects["ST_Tier1_Body"]
r_face = 0.0345 * math.cos(math.radians(30))
for idx, ang_deg in enumerate((30, 210), start=1):
    ang = math.radians(ang_deg)
    bpy.ops.mesh.primitive_cube_add(size=1, location=(math.cos(ang) * r_face,
                                                       math.sin(ang) * r_face,
                                                       0.013 + 0.019))
    cutter = bpy.context.active_object
    cutter.scale = (0.0068, 0.010, 0.0125)
    cutter.rotation_euler = (0, 0, ang)
    bpy.context.view_layer.objects.active = body1
    md = body1.modifiers.new("Arch%d" % idx, 'BOOLEAN')
    md.operation = 'DIFFERENCE'
    md.object = cutter
    md.solver = 'EXACT'
    bpy.ops.object.modifier_apply(modifier=md.name)
    bpy.data.objects.remove(cutter, do_unlink=True)

# ---------------- 2. 角柱移到六角顶点 ----------------
for (i, rb, rt, h, z0) in TIERS:
    for k in range(6):
        old = bpy.data.objects.get("ST_Tier%d_Post%d" % (i, k + 1))
        if old:
            bpy.data.objects.remove(old, do_unlink=True)
    for k in range(6):
        ang = math.radians(60 * k)
        bpy.ops.mesh.primitive_cylinder_add(vertices=6, radius=0.0014, depth=h,
                                            location=(math.cos(ang) * rb * 0.985,
                                                      math.sin(ang) * rb * 0.985,
                                                      z0 + h / 2))
        o = bpy.context.active_object
        o.name = "ST_Tier%d_Post%d" % (i, k + 1)
        assign(o, MAT)
        flat(o)
        c = colls[i]
        link(o, c)
        o.parent = bpy.data.objects["Tier_%d" % i]
        o.matrix_parent_inverse = o.parent.matrix_world.inverted()

# ---------------- 3. 檐口压边 + 檐下椽头 ----------------
for (i, rb, rt, h, z0) in TIERS:
    eave = bpy.data.objects.get("ST_Tier%d_Eave" % i)
    if eave is None:
        continue
    eave_r = rt * 1.06 + 0.0105
    eave_z = z0 + h - 0.0035
    old = bpy.data.objects.get("ST_Tier%d_EaveRim" % i)
    if old:
        bpy.data.objects.remove(old, do_unlink=True)
    bpy.ops.mesh.primitive_cylinder_add(vertices=6, radius=eave_r * 0.905, depth=0.0009,
                                        location=(0, 0, eave_z + 0.0050))
    rim = bpy.context.active_object
    rim.name = "ST_Tier%d_EaveRim" % i
    assign(rim, MAT)
    flat(rim)
    link(rim, colls[i])
    rim.parent = bpy.data.objects["Tier_%d" % i]
    rim.matrix_parent_inverse = rim.parent.matrix_world.inverted()

    for k in range(6):
        nm = "ST_Tier%d_Rafter%d" % (i, k + 1)
        o = bpy.data.objects.get(nm)
        if o:
            bpy.data.objects.remove(o, do_unlink=True)
        ang = math.radians(30 + 60 * k)
        bpy.ops.mesh.primitive_cube_add(size=1, location=(math.cos(ang) * rt * 0.99,
                                                          math.sin(ang) * rt * 0.99,
                                                          eave_z - 0.0012))
        o = bpy.context.active_object
        o.name = nm
        o.scale = (0.0042, 0.0013, 0.0016)
        o.rotation_euler = (0, 0, ang)
        assign(o, MAT)
        link(o, colls[i])
        o.parent = bpy.data.objects["Tier_%d" % i]
        o.matrix_parent_inverse = o.parent.matrix_world.inverted()

# ---------------- 4. 首层四面：64 字格刻文（4 列 × 16 行） ----------------
for idx, ang_deg in enumerate((0, 120, 180, 300), start=1):
    old = bpy.data.objects.get("ST_Tier1_InsPanel%d_Grooves" % idx)
    if old:
        bpy.data.objects.remove(old, do_unlink=True)
    for g in range(1, 4):
        og = bpy.data.objects.get("ST_Tier1_InsPanel%d_Groove%d" % (idx, g))
        if og:
            bpy.data.objects.remove(og, do_unlink=True)

    ang = math.radians(ang_deg)
    n = Vector((math.cos(ang), math.sin(ang), 0))
    u = Vector((-math.sin(ang), math.cos(ang), 0))
    face_r = 0.0345 * math.cos(math.radians(30))
    zc = 0.013 + 0.050 * 0.52
    panel_w = face_r * 0.92
    panel_h = 0.050 * 0.58

    cols, rows = 4, 16
    col_w = panel_w * 0.86 / cols
    row_h = panel_h * 0.82 / rows
    bm = bmesh.new()
    for c in range(cols):
        for r_ in range(rows):
            cu = -panel_w * 0.43 + (c + 0.5) * col_w
            cz = zc + panel_h * 0.41 - (r_ + 0.5) * row_h
            center = n * (face_r + 0.0009) + u * cu
            w, hh = col_w * 0.52, row_h * 0.46
            v1 = bm.verts.new(center - u * w + Vector((0, 0, -hh)))
            v2 = bm.verts.new(center + u * w + Vector((0, 0, -hh)))
            v3 = bm.verts.new(center + u * w + Vector((0, 0, hh)))
            v4 = bm.verts.new(center - u * w + Vector((0, 0, hh)))
            bm.faces.new((v1, v2, v3, v4))
    bm.normal_update()
    me = bpy.data.meshes.new("ST_Tier1_InsPanel%d_Grooves_mesh" % idx)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new("ST_Tier1_InsPanel%d_Grooves" % idx, me)
    link(o, colls[1])
    assign(o, MAT_REC)
    o.parent = bpy.data.objects["Tier_1"]
    o.matrix_parent_inverse = o.parent.matrix_world.inverted()

# ---------------- 5. 链条：14 节、更细 ----------------
for o in list(bpy.data.objects):
    if o.name.startswith("ST_Chain_"):
        bpy.data.objects.remove(o, do_unlink=True)

tier7 = bpy.data.objects["Tier_7"]
eave_r7 = 0.0196 * 1.06 + 0.0105
N_RING = 14
zf = 0.2610
for k in range(6):
    ang = math.radians(30 + 60 * k)
    p1 = Vector((math.cos(ang) * eave_r7 * 0.96, math.sin(ang) * eave_r7 * 0.96, 0.2600))
    p2 = Vector((math.cos(ang) * 0.0046, math.sin(ang) * 0.0046, zf + 0.0008))
    axis = (p2 - p1).normalized()
    for j in range(N_RING):
        t = (j + 0.5) / N_RING
        pos = p1.lerp(p2, t)
        bpy.ops.mesh.primitive_torus_add(major_radius=0.00095, minor_radius=0.00030,
                                          major_segments=12, minor_segments=6,
                                          location=pos)
        ring = bpy.context.active_object
        ring.name = "ST_Chain_%02d_Ring%02d" % (k + 1, j + 1)
        q = axis.to_track_quat('Z', 'Y')
        ring.rotation_euler = q.to_euler()
        if j % 2 == 1:
            ring.rotation_euler.rotate_axis('Z', math.radians(90))
        assign(ring, MAT)
        link(ring, bpy.data.collections["Chains"])
        ring.parent = tier7
        ring.matrix_parent_inverse = tier7.matrix_world.inverted()

meshes = [o for o in bpy.data.objects if o.type == 'MESH' and o.name.startswith("ST_")]
print("MESHES", len(meshes), "TRIS", sum(len(o.data.polygons) for o in meshes))