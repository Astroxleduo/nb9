# -*- coding: utf-8 -*-
"""河姆渡文化骨耜 · hemudu_bone_si — reproducible Blender 5.3 builder.

Run inside Blender 5.3 (MCP execute_code or --python):
  exec(compile(open(script).read(), script, "exec"), {"__name__": "__main__", "__file__": script})

Deliverables (same folder):
  hemudu_bone_si.blend                 (local source, gitignored)
  hemudu_bone_si.glb                   bare bone artifact (core exhibit)
  hemudu_bone_si_hafted.glb            interpretive hafting with rattan lashing + wooden stub
  hemudu_bone_si_hafted_explode.glb    3-part exploded-view assembly (rigid parts)
  hemudu_bone_si_hafted_explode_meta.json
References & design rationale: references/SOURCES.md and README.md.

Conventions: metres, Z up, origin at bottom centre, display face (+two holes) toward +Y.
No original museum asset is modified; this is a new teaching-interpretation model.
"""
from __future__ import annotations

import json
import math
import os
import random

import bpy
import bmesh
from mathutils import Vector, noise

HERE = os.path.dirname(os.path.abspath(__file__)) if "__file__" in globals() else r"E:\GitRepositories\MetaCourseDesign\nb9\assets\models\hemudu_bone_si"
TEX = os.path.join(HERE, "textures")
BLEND_PATH = os.path.join(HERE, "hemudu_bone_si.blend")
GLB_BARE = os.path.join(HERE, "hemudu_bone_si.glb")
GLB_HAFTED = os.path.join(HERE, "hemudu_bone_si_hafted.glb")
GLB_EXPLODE = os.path.join(HERE, "hemudu_bone_si_hafted_explode.glb")
META_PATH = os.path.join(HERE, "hemudu_bone_si_hafted_explode_meta.json")

# ---------------------------------------------------------------------------
# shape parameters (metres) — 河姆渡 B 型骨耜，参考国博 17.3×9.1 cm / 16×10 cm 与
# 余姚河姆渡遗址博物馆带藤条骨耜；本模型取通高 0.205 m、最大刃宽约 0.112 m。
H = 0.205
XB = -0.066
XE = 0.066
ZB = 0.0
ZE = 0.212

HOLE_L = dict(cx=-0.0165, cz=0.0600, rx=0.0066, rz=0.0152, rot=-7.0, exp=2.15)
HOLE_R = dict(cx=0.0112, cz=0.0585, rx=0.0052, rz=0.0134, rot=3.0, exp=2.65)
CHIP_C = (-0.0625, 0.0075)

# silhouette width tables (u=0 bottom, u=1 top); straight fan edges, narrow neck, broad blade
U_KNOTS = [0.00, 0.12, 0.30, 0.50, 0.68, 0.80, 0.90, 0.96, 1.00]
XL_KNOTS = [-0.0590, -0.0545, -0.0460, -0.0340, -0.0220, -0.0140, -0.0110, -0.0120, -0.0145]
XR_KNOTS = [0.0440, 0.0475, 0.0480, 0.0450, 0.0370, 0.0270, 0.0210, 0.0220, 0.0230]
# top edge heights (u=1) at s=-1..1 -> rounded knob shoulders
TOP_DROP = 0.0090


def _interp(x, xs, ys):
    if x <= xs[0]:
        return ys[0]
    if x >= xs[-1]:
        return ys[-1]
    for k in range(len(xs) - 1):
        if xs[k] <= x <= xs[k + 1]:
            t = (x - xs[k]) / (xs[k + 1] - xs[k])
            return ys[k] * (1 - t) + ys[k + 1] * t
    return ys[-1]


def xl_at(u):
    return _interp(u, U_KNOTS, XL_KNOTS)


def xr_at(u):
    return _interp(u, U_KNOTS, XR_KNOTS)


def smoothstep(e0, e1, x):
    if e0 == e1:
        return 1.0 if x >= e1 else 0.0
    t = max(0.0, min(1.0, (x - e0) / (e1 - e0)))
    return t * t * (3 - 2 * t)


def z_bottom(s):
    # two rounded lobes + central concave notch (left lobe slightly lower, like the reference)
    notch = 0.0215 * math.exp(-((s + 0.035) / 0.165) ** 2)
    lobe_l = -0.0020 * math.exp(-((s + 0.52) / 0.30) ** 2)
    lobe_r = -0.0012 * math.exp(-((s - 0.58) / 0.27) ** 2)
    tilt = 0.0032 * s
    # worn/broken outer corner on the left lobe: lift the extreme boundary smoothly
    corner = 0.0058 * smoothstep(-0.74, -1.02, s)
    return 0.0040 + notch + lobe_l + lobe_r + tilt + corner


def z_top(s):
    # rounded knob shoulders with a shallow saddle dip over the glenoid socket
    return H - TOP_DROP * (abs(s) ** 2.4) - 0.0010 * math.sin(s * 5.0 + 0.4) - 0.0020 * math.exp(-((s - 0.10) / 0.36) ** 2)


def xz_at(s, u):
    xl, xr = xl_at(u), xr_at(u)
    # irregular crumbly serrated vertebral border along the right edge (pre-mirror +X)
    win = smoothstep(0.12, 0.18, u) * (1 - smoothstep(0.80, 0.88, u))
    if win > 0:
        serr = (0.00022 * math.sin(2 * math.pi * (u * 67.0) + 1.3 * math.sin(u * 29.0)) +
                0.00014 * math.sin(2 * math.pi * (u * 131.0) + 2.1 + 0.8 * math.sin(u * 47.0)) +
                0.00009 * math.sin(2 * math.pi * (u * 193.0) + 0.4))
        xr += serr * win
    xc, hw = 0.5 * (xl + xr), 0.5 * (xr - xl)
    x = xc + s * hw
    zb = z_bottom(s)
    zt = z_top(s)
    z = zb + u * (zt - zb)
    return x, z


def thickness_at(s, u):
    bulk = max(0.0, 1.0 - min(1.0, abs(s)) ** 2.3) ** 0.58
    blade = 0.0106 * bulk
    neck = 0.0124 * bulk * math.exp(-((u - 0.79) / 0.22) ** 2)
    top_knob = 0.0042 * bulk * smoothstep(0.80, 0.95, u)
    return 0.0032 + blade + neck + top_knob


def center_arch(s, u):
    # transverse arch: blade edges curl back (-Y), central axis stays forward
    return -0.0125 * (abs(s) ** 2.1) * (0.38 + 0.62 * (1.0 - u)) + 0.0020 * math.sin(u * math.pi) * s


def keel_x(u):
    return 0.0045 + 0.0042 * (u - 0.5) + 0.0012 * math.sin(u * 8.0)


def bone_surface(s, u, front=True):
    x, z = xz_at(s, u)
    ht = 0.5 * thickness_at(s, u)
    arch = center_arch(s, u)
    n1 = noise.noise(Vector((x * 46.0, z * 46.0, 1.7 if front else 4.1)))
    n2 = noise.noise(Vector((x * 110.0, z * 110.0, 8.2 if front else 9.4)))
    n3 = noise.noise(Vector((x * 240.0, z * 240.0, 12.3)))
    edge_fade = (1.0 - min(1.0, abs(s)) ** 4) * smoothstep(0.0, 0.055, u) * (1.0 - smoothstep(0.955, 1.0, u))
    micro = (0.00034 * n1 + 0.00016 * n2 + 0.00005 * n3) * edge_fade

    if front:
        # gentle convex belly
        belly = 0.0020 * (1.0 - s * s) * smoothstep(0.02, 0.25, u) * (1.0 - smoothstep(0.55, 0.72, u))
        # rounded keel / scapular ridge from neck between holes to lower blade tongue
        kx = keel_x(u)
        keel_win = smoothstep(0.155, 0.275, u) * (1.0 - smoothstep(0.925, 1.0, u))
        keel_w = 0.0080 + 0.0028 * smoothstep(0.20, 0.34, 0.5 - u)  # slightly narrower at tongue
        ridge = 0.0072 * math.exp(-((x - kx) / keel_w) ** 2) * keel_win
        # very shallow channel beside keel (reference polish / shallow groove)
        groove = -0.0018 * math.exp(-((x - kx - 0.0095) / 0.0048) ** 2) * smoothstep(0.28, 0.40, u) * (1 - smoothstep(0.88, 0.97, u))
        # glenoid socket hollow with a slightly raised lip at the top front
        gd2 = ((x - 0.0025) / 0.0105) ** 2 + ((z - 0.1935) / 0.0042) ** 2
        glen = -0.0050 * math.exp(-gd2) + 0.0014 * math.exp(-((gd2 - 1.65) / 0.55) ** 2)
        # rough serrated vertebral border along right edge
        strip_x = xr_at(u) - 0.0030
        teeth = 0.5 + 0.5 * math.sin(2.0 * math.pi * (u * 84.0) + 1.7 * math.sin(u * 37.0))
        flange = 0.00075 * math.exp(-((x - strip_x) / 0.0028) ** 2) * (0.45 + 0.55 * teeth) * \
            smoothstep(0.04, 0.10, u) * (1 - smoothstep(0.88, 0.96, u))
        # small irregular edge undulation on left
        edge_w = 0.00025 * math.sin(u * 47.0 + 0.8) * (max(0.0, -s) ** 8)
        return arch + ht + belly + ridge + groove + glen + flange + micro + edge_w
    else:
        # dorsal face: broad shallow concavity + subtle scapular spine remnant
        conc = -0.0018 * (1.0 - s * s) * smoothstep(0.25, 0.55, u) * (1 - smoothstep(0.80, 0.95, u))
        spine = -0.0022 * math.exp(-((x - keel_x(u)) / 0.015) ** 2) * smoothstep(0.30, 0.55, u) * (1 - smoothstep(0.88, 0.98, u))
        return arch - ht + conc + spine - micro * 0.75


# ---------------------------------------------------------------------------
# helpers
def clear_scene():
    if bpy.context.object and bpy.context.object.mode != "OBJECT":
        bpy.ops.object.mode_set(mode="OBJECT")
    for ob in list(bpy.data.objects):
        bpy.data.objects.remove(ob, do_unlink=True)
    for coll in list(bpy.data.collections):
        bpy.data.collections.remove(coll)
    for block in (bpy.data.meshes, bpy.data.materials, bpy.data.images, bpy.data.curves, bpy.data.lights,
                  bpy.data.cameras, bpy.data.node_groups):
        for b in list(block):
            if b.users == 0:
                block.remove(b)


def new_collection(name):
    c = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(c)
    return c


def link_obj(obj, coll):
    for c in list(obj.users_collection):
        c.objects.unlink(obj)
    coll.objects.link(obj)


def make_mesh_object(name, verts, faces, coll):
    me = bpy.data.meshes.new(name + "_Mesh")
    me.from_pydata(verts, [], faces)
    me.update(calc_edges=True)
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    coll.objects.link(ob)
    return ob


def tri_count(obj):
    me = obj.data
    me.calc_loop_triangles()
    return len(me.loop_triangles)


def load_image(fname, colorspace="sRGB"):
    img = bpy.data.images.load(os.path.join(TEX, fname), check_existing=True)
    img.colorspace_settings.name = colorspace
    return img


def setup_node_images(mat, albedo=None, rough=None, normal=None, normal_strength=1.0, dark_mul=None, rough_add=0.0):
    mat.use_nodes = True
    nt = mat.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    out.location = (520, 0)
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (180, 0)
    nt.links.new(bsdf.outputs[0], out.inputs[0])
    # safe Principled defaults
    bsdf.inputs["Metallic"].default_value = 0.0
    if "Specular IOR Level" in bsdf.inputs:
        bsdf.inputs["Specular IOR Level"].default_value = 0.5
    if albedo:
        ta = nt.nodes.new("ShaderNodeTexImage")
        ta.image = load_image(albedo, "sRGB")
        ta.location = (-520, 160)
        col_out = ta.outputs["Color"]
        if dark_mul is not None:
            mix = nt.nodes.new("ShaderNodeMixRGB")
            mix.blend_type = "MULTIPLY"
            mix.inputs[0].default_value = 0.78
            mix.inputs[2].default_value = (*dark_mul, 1.0)
            nt.links.new(col_out, mix.inputs[1])
            col_out = mix.outputs[0]
            mix.location = (-160, 180)
        nt.links.new(col_out, bsdf.inputs["Base Color"])
    if rough:
        tr = nt.nodes.new("ShaderNodeTexImage")
        tr.image = load_image(rough, "Non-Color")
        tr.location = (-520, -120)
        if rough_add:
            addn = nt.nodes.new("ShaderNodeMath")
            addn.operation = "ADD"
            addn.inputs[1].default_value = rough_add
            addn.use_clamp = True
            nt.links.new(tr.outputs["Color"], addn.inputs[0])
            nt.links.new(addn.outputs[0], bsdf.inputs["Roughness"])
            addn.location = (-160, -100)
        else:
            nt.links.new(tr.outputs["Color"], bsdf.inputs["Roughness"])
    if normal:
        tn = nt.nodes.new("ShaderNodeTexImage")
        tn.image = load_image(normal, "Non-Color")
        tn.location = (-520, -380)
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nm.inputs["Strength"].default_value = normal_strength
        nm.location = (-160, -360)
        nt.links.new(tn.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs[0], bsdf.inputs["Normal"])
    return mat


def build_materials():
    mats = {}
    m = bpy.data.materials.new("M_Bone_Si")
    setup_node_images(m, "bone_si_albedo.png", "bone_si_rough.png", "bone_si_normal.png", 0.85)
    mats["bone"] = m
    m2 = bpy.data.materials.new("M_Bone_Si_Hole")
    m2.use_nodes = True
    nt2 = m2.node_tree
    for n in list(nt2.nodes):
        nt2.nodes.remove(n)
    out2 = nt2.nodes.new("ShaderNodeOutputMaterial")
    bs2 = nt2.nodes.new("ShaderNodeBsdfPrincipled")
    nt2.links.new(bs2.outputs[0], out2.inputs[0])
    bs2.inputs["Base Color"].default_value = (0.032, 0.020, 0.011, 1.0)
    bs2.inputs["Roughness"].default_value = 0.92
    bs2.inputs["Metallic"].default_value = 0.0
    if "Specular IOR Level" in bs2.inputs:
        bs2.inputs["Specular IOR Level"].default_value = 0.18
    # subtle porous micro-normal (no stretched albedo on cut walls)
    tn = nt2.nodes.new("ShaderNodeTexImage")
    tn.image = load_image("bone_si_porous_normal.png", "Non-Color")
    nm = nt2.nodes.new("ShaderNodeNormalMap")
    nm.inputs["Strength"].default_value = 0.7
    nt2.links.new(tn.outputs["Color"], nm.inputs["Color"])
    nt2.links.new(nm.outputs[0], bs2.inputs["Normal"])
    mats["bone_rough"] = m2
    mw = bpy.data.materials.new("M_Haft_Wood")
    setup_node_images(mw, "haft_wood_albedo.png", "haft_wood_rough.png", "haft_wood_normal.png", 0.9)
    mats["wood"] = mw
    mr = bpy.data.materials.new("M_Haft_Rattan")
    setup_node_images(mr, "rattan_albedo.png", "rattan_rough.png", "rattan_normal.png", 1.1)
    mats["rattan"] = mr
    return mats


# ---------------------------------------------------------------------------
# bone body
def make_superellipse_prism(name, cx, cz, rx, rz, exp=2.4, rot_deg=0.0, y0=-0.045, y1=0.045, n=48, coll=None,
                            bevel=0.0012, wobble=0.0, taper=0.0):
    rot = math.radians(rot_deg)
    ring = []
    for i in range(n):
        a = 2.0 * math.pi * i / n
        ca, sa = math.cos(a), math.sin(a)
        wob = 1.0 + wobble * (math.sin(3.0 * a + 0.7) + 0.55 * math.sin(5.0 * a + 2.1))
        px = math.copysign(abs(ca) ** (2.0 / exp), ca) * rx * wob
        pz = math.copysign(abs(sa) ** (2.0 / exp), sa) * rz * wob
        # taper: 0 = symmetric; >0 makes the bottom wider and the top narrower (pear/teardrop profile)
        px *= (1.0 - taper * sa)
        qx = cx + px * math.cos(rot) - pz * math.sin(rot)
        qz = cz + px * math.sin(rot) + pz * math.cos(rot)
        ring.append((qx, qz))
    verts = [(x, y0, z) for x, z in ring] + [(x, y1, z) for x, z in ring]
    faces = []
    for i in range(n):
        j = (i + 1) % n
        faces.append((i, j, n + j, n + i))
    faces.append(tuple(range(n - 1, -1, -1)))
    faces.append(tuple(range(n, 2 * n)))
    ob = make_mesh_object(name, verts, faces, coll)
    if bevel and bevel > 0:
        md = ob.modifiers.new("Bevel", "BEVEL")
        md.width = bevel
        md.segments = 2
        md.limit_method = "ANGLE"
        md.angle_limit = math.radians(50)
        apply_mod(ob, md.name)
    return ob


def make_chip_cutter(coll):
    # diagonal break through the lower corner: line through A=(-0.030,0.0) and B=(-0.060,0.034) in XZ
    ax, az = -0.0300, 0.0000
    bx, bz = -0.0600, 0.0340
    tx, tz = bx - ax, bz - az
    tl = math.hypot(tx, tz)
    tx, tz = tx / tl, tz / tl
    nx, nz = -tz, tx  # points outward toward lower-left? check: t=(-.66,.75) -> n=(-.75,-.66) outward down-left yes
    mx, mz = 0.5 * (ax + bx), 0.5 * (az + bz)
    cx, cz = mx + nx * 0.022, mz + nz * 0.022
    hu, hv = 0.038, 0.022
    y0, y1 = -0.060, 0.060
    corners = []
    for sx, sz in ((-1, -1), (1, -1), (1, 1), (-1, 1)):
        corners.append((cx + sx * hu * tx + sz * hv * nx, cz + sx * hu * tz + sz * hv * nz))
    verts = [(x, y0, z) for x, z in corners] + [(x, y1, z) for x, z in corners]
    faces = [(0, 1, 2, 3), (7, 6, 5, 4), (0, 4, 5, 1), (1, 5, 6, 2), (2, 6, 7, 3), (3, 7, 4, 0)]
    ob = make_mesh_object("CUT_Chip", verts, faces, coll)
    return ob


def apply_mod(ob, name):
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.modifier_apply(modifier=name)
    ob.select_set(False)


def apply_transforms(ob):
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    ob.select_set(False)


def bool_diff(obj, cutter, name):
    md = obj.modifiers.new(name, "BOOLEAN")
    md.operation = "DIFFERENCE"
    md.solver = "EXACT"
    md.object = cutter
    apply_mod(obj, md.name)


def build_bone(coll, mats):
    Ns, Nu = 60, 100
    noise.seed_set(20261231)
    verts_f, verts_b = [], []
    idx_f, idx_b = {}, {}
    for i in range(Ns + 1):
        s = -1.0 + 2.0 * i / Ns
        for j in range(Nu + 1):
            u = j / Nu
            x, z = xz_at(s, u)
            yf = bone_surface(s, u, True)
            yb = bone_surface(s, u, False)
            idx_f[(i, j)] = len(verts_f)
            verts_f.append((x, yf, z))
            idx_b[(i, j)] = len(verts_b)
            verts_b.append((x, yb, z))
    verts = verts_f + verts_b
    nF = len(verts_f)

    def B(i, j):
        return nF + idx_b[(i, j)]

    def F(i, j):
        return idx_f[(i, j)]

    faces = []
    for i in range(Ns):
        for j in range(Nu):
            # front faces normal +Y
            faces.append((F(i, j), F(i, j + 1), F(i + 1, j + 1), F(i + 1, j)))
            # back faces normal -Y
            faces.append((B(i, j), B(i + 1, j), B(i + 1, j + 1), B(i, j + 1)))
    # closed rim
    for i in range(Ns):
        # bottom j=0
        faces.append((F(i, 0), F(i + 1, 0), B(i + 1, 0), B(i, 0)))
        # top j=Nu
        faces.append((F(i, Nu), B(i, Nu), B(i + 1, Nu), F(i + 1, Nu)))
    for j in range(Nu):
        # left i=0
        faces.append((F(0, j), B(0, j), B(0, j + 1), F(0, j + 1)))
        # right i=Ns
        faces.append((F(Ns, j), F(Ns, j + 1), B(Ns, j + 1), B(Ns, j)))

    ob = make_mesh_object("BS_Bone", verts, faces, coll)
    me = ob.data
    for p in me.polygons:
        p.use_smooth = True

    # --- boolean cutters: two through-holes + chipped lower-left corner ---
    c_l = make_superellipse_prism("CUT_Hole_L", HOLE_L["cx"], HOLE_L["cz"], HOLE_L["rx"] * 0.96, HOLE_L["rz"],
                                  exp=HOLE_L["exp"], rot_deg=HOLE_L["rot"], coll=coll, bevel=0.0010, wobble=0.022, taper=0.24)
    c_r = make_superellipse_prism("CUT_Hole_R", HOLE_R["cx"], HOLE_R["cz"], HOLE_R["rx"], HOLE_R["rz"],
                                  exp=2.95, rot_deg=HOLE_R["rot"], coll=coll, bevel=0.0009, wobble=0.015, taper=0.06)
    bool_diff(ob, c_l, "CutHoleL")
    bool_diff(ob, c_r, "CutHoleR")
    for c in (c_l, c_r):
        bpy.data.objects.remove(c, do_unlink=True)

    # cleanup & gentle edge bevel
    md = ob.modifiers.new("SoftEdge", "BEVEL")
    md.width = 0.00055
    md.segments = 1
    md.limit_method = "ANGLE"
    md.angle_limit = math.radians(42)
    md.use_clamp_overlap = True
    apply_mod(ob, md.name)

    # merge stray doubles, recalc normals
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.remove_doubles(threshold=1e-6)
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    ob.select_set(False)

    # --- UVs: planar XZ projection matching procedural texture layout ---
    me = ob.data
    uv = me.uv_layers.new(name="UVMap")
    for poly in me.polygons:
        for li in poly.loop_indices:
            v = me.vertices[me.loops[li].vertex_index].co
            uu = min(0.999, max(0.001, (v.x - XB) / (XE - XB)))
            vv = min(0.999, max(0.001, (v.z - ZB) / (ZE - ZB)))
            uv.data[li].uv = (uu, vv)

    # --- materials: 0 continuous bone surface, 1 dark cancellous inner walls of the two holes ---
    me.materials.clear()
    me.materials.append(mats["bone"])
    me.materials.append(mats["bone_rough"])
    for p in me.polygons:
        c = p.center
        n = p.normal
        rough = False
        if abs(n.y) < 0.48:
            for h in (HOLE_L, HOLE_R):
                if abs(c.x - h["cx"]) < h["rx"] + 0.0045 and abs(c.z - h["cz"]) < h["rz"] + 0.0045:
                    rough = True
                    break
        p.material_index = 1 if rough else 0
        p.use_smooth = True

    # smooth-by-angle for boolean edges (best effort API across 4.x/5.x)
    try:
        me.set_sharp_from_angle(angle=math.radians(58))
    except Exception:
        pass

    # Mirror X so the displayed +Y face matches museum photos (rough vertebral border on viewer's right,
    # blade fan sweeping to viewer's left, chipped lower-left corner). UVs stay attached to the surface.
    for v in me.vertices:
        v.co.x = -v.co.x
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    me.update()
    return ob


# ---------------------------------------------------------------------------
# hafting: wooden stub seated in ventral groove + 16-coil rattan lashing
def build_wood_stub(coll, mats):
    nz, na = 40, 44
    z0, z1 = 0.101, 0.238
    # centre line follows bone ventral surface at groove, then rises vertically
    def y_center(z):
        u = max(0.02, min(0.96, z / H))
        # approximate front surface at x=0.004
        ht = 0.5 * thickness_at(0.02, u)
        arch = center_arch(0.02, u)
        keel_win = smoothstep(0.235, 0.34, u) * (1.0 - smoothstep(0.925, 1.0, u))
        ridge = 0.0054 * keel_win
        glen = -0.0060 * math.exp(-(((0.004 - 0.0025) / 0.0135) ** 2 + ((z - 0.1925) / 0.0090) ** 2))
        bone_y = arch + ht + ridge + glen
        # above bone neck keep a natural slight forward lean
        lean = 0.004 * smoothstep(0.13, 0.238, z)
        return bone_y + 0.0075 + lean

    def wx(z):
        # tapered rounded tongue at bottom, swelling to 26 mm shaft
        if z < 0.128:
            t = smoothstep(z0, 0.128, z)
            return 0.0045 + 0.0088 * t + 0.0010 * math.sin(z * 190.0)
        top_fade = 1.0 - 0.10 * smoothstep(0.220, z1, z)
        return (0.0133 + 0.0010 * math.sin((z - 0.128) * 85.0) + 0.0006 * math.sin(z * 230.0)) * top_fade

    def wy(z):
        if z < 0.128:
            t = smoothstep(z0, 0.128, z)
            return 0.0034 + 0.0066 * t
        return 0.0096 + 0.0007 * math.sin((z - 0.128) * 70.0) * smoothstep(0.128, 0.14, z)

    noise.seed_set(1947)
    verts, faces = [], []
    rings = []
    for j in range(nz + 1):
        fz = j / nz
        z = z0 + fz * (z1 - z0)
        cx_v = 0.0042 + 0.0025 * smoothstep(0.10, 0.238, z)
        cy_v = y_center(z)
        rx, ry = wx(z), wy(z)
        exp = 2.6
        ring = []
        for i in range(na):
            a = 2 * math.pi * i / na
            ca, sa = math.cos(a), math.sin(a)
            px = math.copysign(abs(ca) ** (2.0 / exp), ca) * rx
            py = math.copysign(abs(sa) ** (2.0 / exp), sa) * ry
            n = noise.noise(Vector((px * 95.0, py * 95.0, z * 95.0)))
            px += 0.0005 * n
            py += 0.0004 * n
            # hand-hewn irregular top cut
            dz = 0.0
            if j == nz:
                dz = 0.0022 * math.sin(a * 2.0 + 0.6) + 0.0012 * math.sin(a * 5.0 + 1.2) + 0.0010 * n
            ring.append((cx_v + px, cy_v + py, z + dz))
        rings.append(len(verts))
        verts.extend(ring)
    for j in range(nz):
        r0, r1 = rings[j], rings[j + 1]
        for i in range(na):
            k = (i + 1) % na
            faces.append((r0 + i, r0 + k, r1 + k, r1 + i))
    # caps
    bottom = len(verts)
    bz = z0
    verts.append((0.0042, y_center(bz), bz - 0.0010))
    for i in range(na):
        k = (i + 1) % na
        faces.append((bottom, rings[0] + k, rings[0] + i))
    top = len(verts)
    verts.append((0.0052, y_center(z1), z1 + 0.0008))
    for i in range(na):
        k = (i + 1) % na
        faces.append((top, rings[nz] + i, rings[nz] + k))
    ob = make_mesh_object("BS_HaftStub", verts, faces, coll)
    me = ob.data
    me.materials.append(mats["wood"])
    # UV: wrap horizontal around stub, vertical along grain (v = z); seam at back (-Y) => theta=0 at back
    uv = me.uv_layers.new(name="UVMap")
    for poly in me.polygons:
        for li in poly.loop_indices:
            v = me.vertices[me.loops[li].vertex_index].co
            dx = v.x - 0.0042
            dy = v.y - y_center(min(max(v.z, z0), z1))
            a = math.atan2(dx, -dy)  # 0 at back
            if a < 0:
                a += 2 * math.pi
            uu = a / (2 * math.pi)
            vv = (v.z - z0) / (z1 - z0)
            uv.data[li].uv = (uu, vv)
        poly.use_smooth = True
    try:
        me.set_sharp_from_angle(angle=math.radians(65))
    except Exception:
        pass
    return ob


def build_rattan_lashing(coll, mats):
    turns = 16
    pitch = 0.00455
    z0 = 0.1305
    per_turn = 28
    ntheta = 15
    tube_r = 0.00335
    total_steps = turns * per_turn
    xc0, yc0 = 0.0050, 0.0095

    def bundle_radii(z):
        t = smoothstep(0.13, 0.207, z)
        # narrows slightly over the top knob; swollen around both bone neck and wooden stub
        rx = 0.0268 - 0.0028 * t + 0.0009 * math.sin(z * 90.0)
        ry = 0.0280 - 0.0020 * t + 0.0007 * math.sin(z * 70.0 + 0.3)
        return rx, ry

    def path_point(t):  # t in [0, turns]
        z = z0 + pitch * t + 0.0014 * math.sin(2 * math.pi * 2.0 * t + 0.4) + 0.0007 * math.sin(2 * math.pi * 5.0 * t + 1.1)
        # path parameter around superellipse: one loop per turn
        a = 2 * math.pi * t + 0.34 * math.sin(2 * math.pi * 0.5 * t) + 0.12 * math.sin(2 * math.pi * 1.0 * t + 0.8)
        rx, ry = bundle_radii(z)
        exp = 2.7
        ca, sa = math.cos(a), math.sin(a)
        px = math.copysign(abs(ca) ** (2.0 / exp), ca) * rx
        py = math.copysign(abs(sa) ** (2.0 / exp), sa) * ry
        # hand-wrapped eccentricity & uneven coil tension
        px += 0.0018 * math.sin(2 * math.pi * t * 1.0 + 2.2) + 0.0007 * math.sin(2 * math.pi * 3.0 * t + 0.6)
        py += 0.0014 * math.cos(2 * math.pi * t * 1.0 + 0.3) + 0.0006 * math.sin(2 * math.pi * 4.0 * t + 1.4)
        return Vector((xc0 + px, yc0 + py, z))

    verts, faces = [], []
    rings = []
    for k in range(total_steps + 1):
        t = turns * k / total_steps
        p = path_point(t)
        p_next = path_point(t + turns / total_steps * 0.5)
        p_prev = path_point(t - turns / total_steps * 0.5)
        tan = (p_next - p_prev)
        if tan.length < 1e-9:
            tan = Vector((1, 0, 0))
        tan.normalize()
        up = Vector((0, 0, 1))
        n1 = tan.cross(up)
        if n1.length < 1e-5:
            n1 = Vector((1, 0, 0))
        n1.normalize()
        n2 = n1.cross(tan).normalized()
        ring = []
        for i in range(ntheta):
            th = 2 * math.pi * i / ntheta
            # 3-strand rope lobes twisting 3.4 times along one coil
            lobe = 1.0 + 0.24 * math.cos(3.0 * (th + 2 * math.pi * 3.4 * (t % 1.0)))
            rr = tube_r * lobe * (1.0 + 0.07 * math.sin(t * 13.0 + th))
            off = n1 * (math.cos(th) * rr) + n2 * (math.sin(th) * rr * 0.90)
            q = p + off
            ring.append((q.x, q.y, q.z))
        rings.append(len(verts))
        verts.extend(ring)
    for k in range(total_steps):
        r0, r1 = rings[k], rings[k + 1]
        for i in range(ntheta):
            j = (i + 1) % ntheta
            faces.append((r0 + i, r0 + j, r1 + j, r1 + i))
    # caps
    c0 = len(verts)
    p0 = path_point(0.0)
    verts.append((p0.x, p0.y, p0.z))
    for i in range(ntheta):
        j = (i + 1) % ntheta
        faces.append((c0, rings[0] + j, rings[0] + i))
    c1 = len(verts)
    p1 = path_point(turns)
    verts.append((p1.x, p1.y, p1.z))
    for i in range(ntheta):
        j = (i + 1) % ntheta
        faces.append((c1, rings[total_steps] + i, rings[total_steps] + j))
    ob_data = bpy.data.meshes.new("BS_RattanLashing_Mesh")
    ob_data.from_pydata(verts, [], faces)
    ob_data.update(calc_edges=True)
    ob = bpy.data.objects.new("BS_RattanLashing", ob_data)
    coll.objects.link(ob)
    me = ob.data
    me.materials.append(mats["rattan"])
    uv = me.uv_layers.new(name="UVMap")
    # UV: tile the braided rattan map once per coil so fibres read clearly at column scale
    step_of_vert = {}
    for k, start in enumerate(rings):
        for i in range(ntheta):
            step_of_vert[start + i] = ((k / per_turn) * 1.0, (i / ntheta) * 2.0)
    for poly in me.polygons:
        for li in poly.loop_indices:
            vi = me.loops[li].vertex_index
            if vi in step_of_vert:
                uu, vv = step_of_vert[vi]
                uv.data[li].uv = (uu, vv)
            else:
                v = me.vertices[vi].co
                uv.data[li].uv = ((v.x - xc0) * 8.0 + 0.5, (v.z - z0) * 20.0)
        poly.use_smooth = True
    # recalc normals through edit mode (keeps vertex order / UVs intact)
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    ob.select_set(False)
    return ob


# ---------------------------------------------------------------------------
# studio & camera
def look_at(obj, target):
    d = Vector(target) - obj.location
    obj.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()


def build_studio(coll):
    scene = bpy.context.scene
    # floor
    me = bpy.data.meshes.new("StudioFloor_Mesh")
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=2, y_segments=2, size=2.0)
    bm.to_mesh(me)
    bm.free()
    floor = bpy.data.objects.new("Studio_Floor", me)
    coll.objects.link(floor)
    floor.location = (0, 0, -0.022)
    mat = bpy.data.materials.new("M_StudioFloor")
    mat.use_nodes = True
    bs = mat.node_tree.nodes.get("Principled BSDF")
    bs.inputs["Base Color"].default_value = (0.007, 0.010, 0.016, 1)
    bs.inputs["Roughness"].default_value = 0.72
    if "Specular IOR Level" in bs.inputs:
        bs.inputs["Specular IOR Level"].default_value = 0.22
    me.materials.append(mat)

    # low circular plinth (top at z=0)
    me2 = bpy.data.meshes.new("StudioPlinth_Mesh")
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=96, radius1=0.118, radius2=0.115, depth=0.022)
    bm.to_mesh(me2)
    bm.free()
    plinth = bpy.data.objects.new("Studio_Plinth", me2)
    coll.objects.link(plinth)
    plinth.location = (0, -0.015, -0.011)
    mat2 = bpy.data.materials.new("M_StudioPlinth")
    mat2.use_nodes = True
    bs2 = mat2.node_tree.nodes.get("Principled BSDF")
    # near-black charcoal slate plinth
    bs2.inputs["Base Color"].default_value = (0.008, 0.009, 0.012, 1)
    bs2.inputs["Roughness"].default_value = 0.80
    if "Specular IOR Level" in bs2.inputs:
        bs2.inputs["Specular IOR Level"].default_value = 0.10
    me2.materials.append(mat2)
    # bevel plinth rim
    md = plinth.modifiers.new("Bevel", "BEVEL")
    md.width = 0.003
    md.segments = 3
    md.limit_method = "ANGLE"
    apply_mod(plinth, md.name)

    # dark curved-feel backdrop wall behind the plinth for a museum spotlight halo
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=2, y_segments=2, size=1.2)
    me3 = bpy.data.meshes.new("StudioBackdrop_Mesh")
    bm.to_mesh(me3)
    bm.free()
    backdrop = bpy.data.objects.new("Studio_Backdrop", me3)
    coll.objects.link(backdrop)
    backdrop.rotation_euler = (math.radians(90), 0, 0)
    backdrop.location = (0.0, -0.42, 0.45)
    mat3 = bpy.data.materials.new("M_StudioBackdrop")
    mat3.use_nodes = True
    bs3 = mat3.node_tree.nodes.get("Principled BSDF")
    bs3.inputs["Base Color"].default_value = (0.010, 0.018, 0.034, 1)
    bs3.inputs["Roughness"].default_value = 0.90
    if "Specular IOR Level" in bs3.inputs:
        bs3.inputs["Specular IOR Level"].default_value = 0.08
    me3.materials.append(mat3)

    # lights
    lights = []

    def area(name, loc, target, energy, color, size, shape="DISK"):
        ld = bpy.data.lights.new(name + "_Data", "AREA")
        ld.energy = energy
        ld.color = color
        ld.shape = shape
        ld.size = size
        ob = bpy.data.objects.new(name, ld)
        coll.objects.link(ob)
        ob.location = loc
        look_at(ob, target)
        lights.append(ob)
        return ob

    # warm museum key from front-left high
    area("Key_Warm", (-0.27, 0.30, 0.38), (0, 0, 0.105), 4.0, (1.0, 0.88, 0.74), 0.28)
    # cool cyan-slate rim from back-right (less saturated, kept off the plinth)
    area("Rim_Cool", (0.27, -0.30, 0.34), (0, 0, 0.12), 2.0, (0.62, 0.78, 1.0), 0.22)
    # soft warm fill from right front low
    area("Fill_Warm", (0.34, 0.16, 0.10), (0, 0, 0.09), 0.85, (1.0, 0.82, 0.66), 0.32)
    # thin top rim for keel / bone edge
    area("Top_Skim", (0.02, 0.03, 0.55), (0, 0, 0.12), 1.3, (0.90, 0.94, 1.0), 0.22)
    # weak backdrop spotlight pool behind object (aimed at backdrop wall, not the artifact)
    area("Backdrop_Wash", (0.0, -0.58, 0.22), (0.0, -0.42, 0.13), 3.2, (0.10, 0.26, 0.52), 0.34)

    # world: deep museum navy with slight gradient via world nodes? keep flat dark indigo
    world = bpy.data.worlds.get("World") or bpy.data.worlds.new("World")
    scene.world = world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    bg.inputs[0].default_value = (0.006, 0.010, 0.020, 1)
    bg.inputs[1].default_value = 0.40

    # camera
    cd = bpy.data.cameras.new("Studio_Cam_Data")
    cam = bpy.data.objects.new("Studio_Cam", cd)
    coll.objects.link(cam)
    scene.camera = cam
    cam.location = (0.22, 0.50, 0.20)
    look_at(cam, (0, 0, 0.102))
    cd.lens = 82
    cd.sensor_width = 36
    return floor, plinth, lights, cam


def setup_render():
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = 32
    scene.cycles.use_denoising = True
    try:
        scene.cycles.denoiser = "OPENIMAGEDENOISE"
    except Exception:
        pass
    scene.cycles.max_bounces = 6
    scene.cycles.diffuse_bounces = 3
    scene.cycles.glossy_bounces = 3
    scene.cycles.transmission_bounces = 2
    scene.render.resolution_x = 800
    scene.render.resolution_y = 800
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGB"
    scene.render.film_transparent = False
    scene.view_settings.view_transform = "AgX"
    try:
        scene.view_settings.look = "AgX - Medium High Contrast"
    except Exception:
        pass
    scene.view_settings.exposure = -0.35
    scene.view_settings.gamma = 1.0


def export_glb(objs, path):
    bpy.ops.object.select_all(action="DESELECT")
    for ob in objs:
        ob.hide_set(False)
        ob.hide_render = False
        ob.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.gltf(
        filepath=path,
        export_format="GLB",
        use_selection=True,
        export_apply=True,
        export_yup=True,
        export_materials="EXPORT",
        export_image_format="AUTO",
        export_normals=True,
        export_texcoords=True,
        export_cameras=False,
        export_lights=False,
        export_extras=False,
    )
    bpy.ops.object.select_all(action="DESELECT")


def write_meta(bone_tris, wood_tris, rattan_tris):
    meta = {
        "exhibit": "hemudu_bone_si",
        "title": "河姆渡文化骨耜 · 装柄残件结构示意（藤条缠缚与木柄残段）",
        "fact_note": "骨体依据宁波博物院/中国国家博物馆河姆渡文化骨耜形制建模；木柄残段与十六圈藤条缠缚参考余姚河姆渡遗址博物馆「带藤条骨耜」，属装柄使用示意复原，不是原件实测数据。骨体为单件肩胛骨修整，不对骨体做伪拆解。",
        "coordinate_system": {"units": "m", "up": "+Z", "origin": "骨耜刃部底面中心", "front": "+Y（双孔面）"},
        "source_object": "BS_Bone",
        "original_stats": {"verts": None, "tris": bone_tris + wood_tris + rattan_tris, "faces": None},
        "delivered_tris": {
            "bone": bone_tris,
            "haft_stub": wood_tris,
            "rattan_lashing": rattan_tris,
            "total": bone_tris + wood_tris + rattan_tris,
            "note": "拆解 glb 仅 3 个刚性节点；文字/引线为页面或渲染辅助，不计入模型面数"
        },
        "animation": {
            "fps": 30, "frame_start": 1, "frame_end": 300, "duration_sec": 10,
            "timeline": [
                {"t": [0, 1], "frames": [1, 30], "event": "合体环视", "ef": [0, 0]},
                {"t": [1, 3], "frames": [30, 90], "event": "藤条缠缚沿 +Z 上移 0.15 m（露出木柄残段与骨耜颈部）", "stage": 0},
                {"t": [3, 5], "frames": [90, 150], "event": "木柄残段沿 +Y 前移 0.075 m（从骨面浅槽中抽出）", "stage": 1},
                {"t": [5, 7], "frames": [150, 210], "event": "停留：高亮骨体浅槽、双孔与藤条圈", "ef": 1},
                {"t": [7, 9], "frames": [210, 270], "event": "逆序复位（木柄 → 藤条）", "ef": [1, 0]},
                {"t": [9, 10], "frames": [270, 300], "event": "收尾", "ef": 0}
            ]
        },
        "default_params": {"ef": 0, "label_visible": True, "highlight": True},
        "stages": [
            {"id": 0, "name": "藤条缠缚（十六圈）", "parts": ["BS_RattanLashing"], "axis": "+Z", "distance_m": 0.15, "ef_window": [0.0, 0.5], "ease": "smoothstep"},
            {"id": 1, "name": "木柄残段", "parts": ["BS_HaftStub"], "axis": "+Y", "distance_m": 0.075, "ef_window": [0.5, 1.0], "ease": "smoothstep"}
        ],
        "parts": [
            {"name": "BS_Bone", "stage": None, "axis": None, "distance_m": 0.0, "base_location": [0, 0, 0], "tris": bone_tris},
            {"name": "BS_HaftStub", "stage": 1, "axis": "+Y", "distance_m": 0.075, "base_location": [0, 0, 0], "tris": wood_tris},
            {"name": "BS_RattanLashing", "stage": 0, "axis": "+Z", "distance_m": 0.15, "base_location": [0, 0, 0], "tris": rattan_tris}
        ],
        "highlights": [
            {"name": "two_holes", "parts": ["BS_Bone"], "label": "双孔：穿绳/藤条绑缚木柄"},
            {"name": "ventral_groove", "parts": ["BS_Bone"], "label": "正面浅槽与圆舌形端：承托木柄"},
            {"name": "glenoid_socket", "parts": ["BS_Bone"], "label": "肩胛骨关节盂（骨臼）凹窝"}
        ],
        "labels": [
            {"name": "LBL_Bone", "text": "牛肩胛骨修整 · 双孔与正面浅槽", "anchor": [0.0, 0.025, 0.085], "visible_when": "ef > 0.55 && label_visible"},
            {"name": "LBL_Stub", "text": "木柄残段（装柄示意复原）", "anchor": [0.006, 0.06, 0.20], "visible_when": "ef > 0.55 && label_visible"},
            {"name": "LBL_Rattan", "text": "藤条缠缚 · 16 圈（参考带藤条骨耜）", "anchor": [0.03, 0.01, 0.31], "visible_when": "ef > 0.55 && label_visible"}
        ],
        "missing_features": [
            "骨体表面微孔、骨小梁与磨蚀为程序化贴图/几何位移近似，不是 CT 扫描",
            "木柄与藤条为装柄使用示意复原；原件木柄仅存残段，未复原整根长柄",
            "横穿方銎内的踏脚横木未建模（带藤条骨耜参考件中未外露）"
        ],
        "notes": "骨体为单件不可拆文物；拆解仅针对装柄结构（藤条缠缚、木柄残段），不得宣传为「文物本体可拆卸」。"
    }
    with open(META_PATH, "w", encoding="utf-8") as f:
        json.dump(meta, f, ensure_ascii=False, indent=2)


def mirror_x_keep_uv(ob):
    me = ob.data
    for v in me.vertices:
        v.co.x = -v.co.x
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    me.update()


def main():
    clear_scene()
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0
    col_asset = new_collection("NB9_Asset")
    col_haft = new_collection("NB9_Hafted")
    col_studio = new_collection("NB9_Studio")
    mats = build_materials()
    bone = build_bone(col_asset, mats)
    stub = build_wood_stub(col_haft, mats)
    lash = build_rattan_lashing(col_haft, mats)
    mirror_x_keep_uv(stub)
    mirror_x_keep_uv(lash)
    floor, plinth, lights, cam = build_studio(col_studio)
    setup_render()

    tb, tw, tr = tri_count(bone), tri_count(stub), tri_count(lash)
    print("TRIS", tb, tw, tr, "TOTAL_BARE", tb, "TOTAL_HAFT", tb + tw + tr)
    print("VERTS", len(bone.data.vertices), len(stub.data.vertices), len(lash.data.vertices))

    # export bare first, then hafted, then explode (same geometry, separate glb)
    export_glb([bone], GLB_BARE)
    export_glb([bone, stub, lash], GLB_HAFTED)
    export_glb([bone, stub, lash], GLB_EXPLODE)
    write_meta(tb, tw, tr)

    # default saved state: bare visible, hafted hidden
    stub.hide_render = True
    stub.hide_set(True)
    lash.hide_render = True
    lash.hide_set(True)
    # set default camera 3/4
    cam.location = (0.235, 0.48, 0.205)
    look_at(cam, (0, 0, 0.103))
    cam.data.lens = 82
    bpy.ops.wm.save_as_mainfile(filepath=BLEND_PATH)
    print("SAVED", BLEND_PATH)
    print("EXPORTED", GLB_BARE, GLB_HAFTED, GLB_EXPLODE)
    for p in (GLB_BARE, GLB_HAFTED, GLB_EXPLODE):
        print("SIZE", os.path.basename(p), os.path.getsize(p))


if __name__ == "__main__":
    main()
