"""按 family 生成几何。所有函数只依赖 build_kit 与 mathutils，不调 bpy.ops。"""

import bpy
import bmesh
import math
from mathutils import Vector, Matrix

import build_kit as kit


# ---------------------------------------------------------------- 基础体块


def box(name, sx, sy, sz, loc=(0, 0, 0), rot=(0, 0, 0), mat=None, bevel=0.0015):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=(sx, sy, sz), verts=bm.verts)
    if bevel > 0:
        bmesh.ops.bevel(bm, geom=list(bm.verts) + list(bm.edges), offset=bevel,
                        offset_type='OFFSET', segments=2, profile=0.5, affect='EDGES')
    ob = kit.obj_from_bmesh(name, bm, mat, smooth=False)
    ob.location = loc
    ob.rotation_euler = rot
    return ob


def cyl(name, r, h, loc=(0, 0, 0), seg=48, mat=None, r2=None, smooth=True):
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=seg,
                          radius1=r, radius2=(r if r2 is None else r2), depth=h)
    ob = kit.obj_from_bmesh(name, bm, mat, smooth=smooth)
    ob.location = (loc[0], loc[1], loc[2] + h / 2)
    return ob


def ball(name, r, loc=(0, 0, 0), seg=32, mat=None, scale=(1, 1, 1)):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=max(seg // 2, 8), radius=r)
    bmesh.ops.scale(bm, vec=scale, verts=bm.verts)
    ob = kit.obj_from_bmesh(name, bm, mat, smooth=True)
    ob.location = loc
    return ob


def tube(name, points, radius, mat=None, seg=12, close=False):
    """沿折线扫出圆管。points 为 Vector 列表。"""
    pts = [Vector(p) for p in points]
    bm = bmesh.new()
    rings = []
    up = Vector((0, 0, 1))
    for i, p in enumerate(pts):
        if i == 0:
            d = (pts[1] - pts[0]).normalized()
        elif i == len(pts) - 1:
            d = (pts[-1] - pts[-2]).normalized()
        else:
            d = (pts[i + 1] - pts[i - 1]).normalized()
        ref = up if abs(d.dot(up)) < 0.95 else Vector((1, 0, 0))
        n1 = d.cross(ref).normalized()
        n2 = d.cross(n1).normalized()
        ring = []
        for k in range(seg):
            a = 2 * math.pi * k / seg
            ring.append(bm.verts.new(p + n1 * (math.cos(a) * radius) + n2 * (math.sin(a) * radius)))
        rings.append(ring)
    for i in range(len(rings) - 1):
        for k in range(seg):
            k2 = (k + 1) % seg
            bm.faces.new((rings[i][k], rings[i][k2], rings[i + 1][k2], rings[i + 1][k]))
    if close:
        bm.faces.new(list(reversed(rings[0])))
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return kit.obj_from_bmesh(name, bm, mat, smooth=True)


def revolve_mod(name, profile, segments=96, mat=None, thick=0.004,
                lobes=0, lobe_amp=0.0, melon=0, melon_amp=0.0, smooth=True):
    """带角向调制的回转体：lobes 花瓣、melon 瓜棱。"""
    def radius_at(r, ang):
        k = 1.0
        if lobes:
            k += lobe_amp * math.cos(lobes * ang)
        if melon:
            k -= melon_amp * abs(math.cos(melon * ang / 2.0))
        return r * k

    bm = bmesh.new()
    rings_out, rings_in = [], []
    for (r, z) in profile:
        outer, inner = [], []
        for i in range(segments):
            a = 2 * math.pi * i / segments
            rr = radius_at(r, a)
            outer.append(bm.verts.new((math.cos(a) * rr, math.sin(a) * rr, z)))
            rri = max(rr - thick, 0.0004)
            inner.append(bm.verts.new((math.cos(a) * rri, math.sin(a) * rri, z)))
        rings_out.append(outer)
        rings_in.append(inner)

    for i in range(len(rings_out) - 1):
        for k in range(segments):
            k2 = (k + 1) % segments
            bm.faces.new((rings_out[i][k], rings_out[i][k2],
                          rings_out[i + 1][k2], rings_out[i + 1][k]))
            bm.faces.new((rings_in[i][k2], rings_in[i][k],
                          rings_in[i + 1][k], rings_in[i + 1][k2]))

    for k in range(segments):
        k2 = (k + 1) % segments
        bm.faces.new((rings_out[-1][k], rings_out[-1][k2],
                      rings_in[-1][k2], rings_in[-1][k]))
        bm.faces.new((rings_in[0][k], rings_in[0][k2], rings_out[0][k2], rings_out[0][k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return kit.obj_from_bmesh(name, bm, mat, smooth=smooth)


# ---------------------------------------------------------------- 器皿


def build_vessel(key, spec, mat):
    import specs
    tmpl, h, rmax = spec["profile"]
    profile = specs.prof(tmpl, h, rmax)
    parts = []
    feat = spec.get("features", [])
    lobes = next((f for f in feat if f[0] == "lobes"), None)
    melon = next((f for f in feat if f[0] == "melon"), None)

    body = revolve_mod(
        "BODY_" + key, profile, 128, mat, thick=spec.get("wall", 0.004),
        lobes=lobes[1] if lobes else 0, lobe_amp=(lobes[2] / rmax) if lobes else 0.0,
        melon=melon[1] if melon else 0, melon_amp=(melon[2] / rmax) if melon else 0.0)
    parts.append(body)

    # 圈足
    foot_d = spec.get("foot_d", rmax * 0.6)
    parts.append(cyl("FOOT_" + key, foot_d / 2, 0.008, (0, 0, 0), 64, mat))

    # 流
    for f in feat:
        if f[0] == "spout":
            _, r0, h0, rr = f
            pts = [(rmax * 0.85, 0, h0 * 0.75), (rmax * 1.15, 0, h0 * 0.95),
                   (rmax * 1.28, 0, h0 * 1.10)]
            parts.append(tube("SPOUT_" + key, pts, rr * 0.55, mat, close=True))
        if f[0] == "handle":
            _, r0, h1, rr = f
            pts = [(-rmax * 0.72, 0, h1 * 0.55), (-rmax * 1.10, 0, h1 * 0.80),
                   (-rmax * 1.05, 0, h1 * 0.98), (-rmax * 0.55, 0, h1 * 1.02)]
            parts.append(tube("HANDLE_" + key, pts, rr * 0.40, mat, close=True))
        if f[0] == "lid":
            _, hh, rr = f
            lp = [(rr * 0.2, 0.0), (rr, hh * 0.25), (rr * 0.92, hh * 0.55),
                  (rr * 0.42, hh * 0.9), (0.0, hh)]
            parts.append(revolve_mod("LID_" + key, [(r, z + h) for r, z in lp],
                                     64, mat, thick=0.003))
            parts.append(ball("LID_KNOB_" + key, rr * 0.16, (0, 0, h + hh * 1.02), 20, mat))
        if f[0] == "lugs":
            for i in range(f[1]):
                a = math.pi / 2 + i * math.pi
                parts.append(box("LUG_%s_%d" % (key, i), 0.010, 0.006, 0.016,
                                 (math.cos(a) * rmax * 0.96, math.sin(a) * rmax * 0.96, h * 0.82),
                                 (0, 0, a), mat, 0.001))
        if f[0] == "bands":
            for j in range(f[1]):
                z = h * (0.45 + 0.2 * j)
                parts.append(cyl("BAND_%s_%d" % (key, j), rmax * 1.005, 0.0018, (0, 0, z), 128, mat))
        if f[0] == "saucer":
            _, sd, sh, seat = f
            sp = [(sd * 0.30, 0.0), (sd * 0.5, sh * 0.35), (sd * 0.90, sh * 0.95),
                  (sd * 0.96, sh)]
            parts.append(revolve_mod("SAUCER_" + key, sp, 128, mat, thick=0.004))
        if f[0] == "node":
            parts.append(cyl("NODE_" + key, rmax * 1.01, 0.0022, (0, 0, f[1] * h), 96, mat))
        if f[0] == "base_disk":
            parts.append(cyl("BASEDISK_" + key, rmax * 0.92, f[1], (0, 0, 0), 64, mat))
        if f[0] == "pine_trunk":
            pts = [(rmax * 0.98, 0, h * 0.12), (rmax * 1.02, math.pi * 0.4, h * 0.45),
                   (rmax * 0.96, math.pi * 0.9, h * 0.78), (rmax * 0.80, math.pi * 1.4, h * 0.98)]
            pts = [(math.cos(a) * r, math.sin(a) * r, z) for (r, a, z) in pts]
            parts.append(tube("PINE_" + key, pts, f[1], mat, close=True))
        if f[0] == "branches":
            for b in range(f[1]):
                a = b * 2.0
                pts = [(rmax * 0.9, 0, h * 0.80),
                       (rmax * 1.10 * math.cos(a), rmax * 1.10 * math.sin(a), h * 0.92),
                       (rmax * 1.05 * math.cos(a + 0.4), rmax * 1.05 * math.sin(a + 0.4), h * 0.70)]
                parts.append(tube("BRANCH_%s_%d" % (key, b), pts, f[1] and 0.004 or 0.004, mat))

    ob = kit.join(parts, spec_name(key, spec))
    kit.uv_cylindrical(ob, h, rmax)
    return ob


def spec_name(key, spec):
    prefix = {"celadon": "YW", "changsha": "YW", "bamboo": "BM", "bronze": "BR",
              "silver": "AG", "lacquer": "OB", "pottery": "OB", "wood": "BM"}.get(
        spec.get("material", "celadon"), "OB")
    return "%s_%s" % (prefix, key.title().replace("_", ""))


# ---------------------------------------------------------------- 薄板


def build_plate(key, spec, mat):
    import specs
    d = spec["d"]
    h = spec["h"]
    parts = []
    feat = spec.get("features", [])

    if key == "wood_clog":
        two = next((f for f in feat if f[0] == "two_pieces"), None)
        gap = two[1] if two else 0.15
        holes = next((f for f in feat if f[0] == "holes"), None)
        for i in range(2):
            sx = d
            sy = d * 0.41
            ob = box("CLOG_%d" % i, sx, sy, h, (i * gap - gap / 2, 0, h / 2), (0, 0, 0), mat, 0.004)
            parts.append(ob)
            if holes:
                n, hd = holes[1], holes[2]
                for k in range(n):
                    x = -sx * 0.36 + k * (sx * 0.72 / max(n - 1, 1))
                    y = sy * 0.12 * (1 if k % 2 == 0 else -1)
                    parts.append(cyl("HOLE_%d_%d" % (i, k), hd / 2, h * 1.2,
                                     (i * gap - gap / 2 + x, y, -h * 0.1), 16, mat))
    else:
        # 圆形板：镜
        r = d / 2
        parts.append(cyl("PLATE_" + key, r, h, (0, 0, 0), 128, mat))
        knob = next((f for f in feat if f[0] == "knob"), None)
        if knob:
            _, kr, kh = knob
            parts.append(ball("KNOB_" + key, kr, (0, 0, h), 24, mat, scale=(1, 1, kh / kr)))
        nip = next((f for f in feat if f[0] == "nipples"), None)
        if nip:
            _, n, nr = nip
            for i in range(n):
                a = math.pi * 2 * i / n + math.pi / 4
                parts.append(ball("NIP_%d" % i, nr,
                                  (math.cos(a) * r * 0.62, math.sin(a) * r * 0.62, h + nr * 0.4),
                                  20, mat, scale=(1, 1, 0.55)))
        rings = next((f for f in feat if f[0] == "rings"), None)
        if rings:
            for i, rr in enumerate(rings[1]):
                parts.append(cyl("RING_%d" % i, rr, h * 1.6, (0, 0, h * 0.2), 128, mat))

    ob = kit.join(parts, spec_name(key, spec))
    kit.uv_front_back(ob, d, max(d * 0.6, 0.01), thick=h, split=0.004)
    return ob


# ---------------------------------------------------------------- 体块拼装


def build_composite(key, spec, mat):
    h = spec["h"]
    d = spec["d"]
    feat = spec.get("features", [])
    parts = []

    def f_of(name):
        return next((f for f in feat if f[0] == name), None)

    if key == "celadon_stack_jar":
        import specs
        body = revolve_mod("JAR_BODY", specs.prof("jar", h * 0.55, d / 2), 96, mat, thick=0.006)
        parts.append(body)
        z0 = h * 0.55
        # 三层堆塑
        for i in range(10):
            a = 2 * math.pi * i / 10
            parts.append(ball("FIG_%d" % i, 0.014, (math.cos(a) * d * 0.44, math.sin(a) * d * 0.44, z0 + 0.020), 16, mat))
        for i in range(8):
            a = 2 * math.pi * i / 8 + 0.3
            parts.append(ball("BIRD_%d" % i, 0.010, (math.cos(a) * d * 0.40, math.sin(a) * d * 0.40, z0 + 0.050), 14, mat, scale=(1.6, 0.8, 0.9)))
        # 楼阁
        pw, ph = 0.075, 0.060
        parts.append(box("PAV_BASE", pw, pw * 0.6, 0.035, (0, 0, z0 + 0.078), (0, 0, 0), mat, 0.002))
        for i in range(4):
            a = math.pi / 2 * i + math.pi / 4
            parts.append(cyl("PAV_COL_%d" % i, 0.004, 0.030,
                             (math.cos(a) * pw * 0.4, math.sin(a) * pw * 0.4, z0 + 0.095), 12, mat))
        parts.append(box("PAV_ROOF", pw * 1.5, pw * 0.95, 0.010, (0, 0, z0 + 0.128), (0, 0, 0), mat, 0.002))
        parts.append(cyl("PAV_RIDGE", pw * 0.55, 0.008, (0, 0, z0 + 0.136), 4, mat, r2=pw * 0.30, smooth=False))
        parts.append(cyl("FINIAL", 0.012, h - z0 - 0.140, (0, 0, z0 + 0.140), 24, mat, r2=0.001))

    elif key == "celadon_pillow":
        parts.append(box("PILLOW_TOP", 0.160, 0.100, 0.030, (0, 0, 0.060), (0, 0, 0), mat, 0.008))
        parts.append(box("MARBLE", 0.070, 0.050, 0.004, (0, 0, 0.077), (0, 0, 0), mat, 0.001))
        parts.append(ball("BEAST", 0.055, (0, 0, 0.030), 32, mat, scale=(1.25, 0.85, 0.62)))
        parts.append(ball("BEAST_HEAD", 0.030, (0.062, 0, 0.042), 24, mat, scale=(1.0, 0.9, 0.9)))
        parts.append(box("BOARD", 0.140, 0.090, 0.008, (0, 0, 0.004), (0, 0, 0), mat, 0.002))

    elif key == "bamboo_maitreya":
        parts.append(ball("BODY", 0.070, (0, 0, 0.075), 40, mat, scale=(1.05, 0.95, 0.85)))
        parts.append(ball("HEAD", 0.032, (0, -0.010, 0.145), 32, mat, scale=(1.0, 1.0, 1.05)))
        parts.append(tube("ARM_L", [(-0.055, -0.02, 0.115), (-0.075, -0.045, 0.070)], 0.014, mat))
        parts.append(tube("ARM_R", [(0.055, -0.02, 0.115), (0.070, -0.050, 0.065)], 0.014, mat))
        for i in range(5):
            a = 2 * math.pi * i / 5 + 0.4
            parts.append(ball("CHILD_%d" % i, 0.022,
                              (math.cos(a) * 0.070, math.sin(a) * 0.055, 0.040 + 0.02 * (i % 2)),
                              18, mat, scale=(1.0, 1.0, 1.15)))

    elif key == "bamboo_deer_cup":
        parts.append(ball("DEER_BODY", 0.045, (0, 0, 0.028), 40, mat, scale=(1.15, 0.85, 0.62)))
        parts.append(ball("DEER_HEAD", 0.020, (-0.045, 0, 0.055), 24, mat, scale=(1.2, 0.85, 0.95)))
        parts.append(tube("NECK", [(-0.030, 0, 0.040), (-0.045, 0, 0.052)], 0.012, mat))
        for i in range(2):
            s = -1 if i == 0 else 1
            pts = [(-0.050, 0.006 * s, 0.066), (-0.058, 0.020 * s, 0.082), (-0.062, 0.030 * s, 0.092)]
            parts.append(tube("ANTLER_%d" % i, pts, 0.0035, mat))
        parts.append(tube("LINGZHI", [(-0.055, 0, 0.062), (-0.030, 0, 0.075), (0.005, 0, 0.080)], 0.006, mat))
        parts.append(ball("LINGZHI_CAP", 0.016, (0.010, 0, 0.082), 18, mat, scale=(1.4, 1.0, 0.55)))
        for i in range(4):
            a = math.pi * 2 * i / 4 + 0.5
            parts.append(tube("LEG_%d" % i,
                              [(math.cos(a) * 0.030, math.sin(a) * 0.025, 0.018),
                               (math.cos(a) * 0.045, math.sin(a) * 0.035, 0.002)], 0.008, mat))
        parts.append(cyl("SEAL", 0.006, 0.002, (0.030, 0.020, 0.004), 16, mat))

    elif key == "silver_palace":
        # 台基
        parts.append(box("PLINTH_1", d * 1.05, d * 0.85, 0.016, (0, 0, 0.008), (0, 0, 0), mat, 0.002))
        parts.append(box("PLINTH_2", d * 0.92, d * 0.74, 0.014, (0, 0, 0.023), (0, 0, 0), mat, 0.002))
        z = 0.030
        fw, fd = d * 0.80, d * 0.62
        for fl in range(4):
            fh = 0.062 - fl * 0.008
            parts.append(box("FLOOR_%d" % fl, fw, fd, fh, (0, 0, z + fh / 2), (0, 0, 0), mat, 0.002))
            # 柱
            for cx in (-1, 1):
                for cy in (-1, 1):
                    parts.append(cyl("COL_%d_%d_%d" % (fl, cx, cy), 0.004, fh,
                                     (cx * fw * 0.46, cy * fd * 0.44, z), 10, mat))
            # 腰檐
            eave = fw * 1.18
            parts.append(box("EAVE_%d" % fl, eave, fd * 1.20, 0.004, (0, 0, z + fh + 0.002), (0, 0, 0), mat, 0.001))
            parts.append(box("EAVE_TRIM_%d" % fl, eave * 1.02, fd * 1.24, 0.003,
                             (0, 0, z + fh + 0.005), (0, 0, 0), mat, 0.001))
            z += fh + 0.008
            fw *= 0.88
            fd *= 0.88
        # 屋顶
        parts.append(cyl("ROOF", fw * 0.82, 0.070, (0, 0, z), 4, mat, r2=0.002, smooth=False))
        parts.append(ball("FINIAL_P", 0.010, (0, 0, z + 0.072), 20, mat))

    elif key == "pottery_eagle_dou":
        parts.append(revolve_mod("BOWL", [(0.020, 0.120), (0.090, 0.126), (0.100, 0.140), (0.098, 0.152), (0.090, 0.156)],
                                 96, mat, thick=0.006))
        parts.append(cyl("STEM", 0.026, 0.070, (0, 0, 0.050), 40, mat, r2=0.034))
        parts.append(cyl("FOOT_D", 0.060, 0.050, (0, 0, 0.0), 64, mat, r2=0.040))
        parts.append(ball("EAGLE_HEAD", 0.020, (0.085, 0, 0.170), 24, mat, scale=(1.3, 0.9, 1.0)))
        parts.append(cyl("BEAK", 0.007, 0.014, (0.100, 0, 0.168), 12, mat, r2=0.001, smooth=False))
        for s in (-1, 1):
            parts.append(box("WING_%d" % s, 0.070, 0.006, 0.030,
                             (0.0, s * 0.085, 0.150), (0, 0, 0), mat, 0.002))

    else:  # sedan_chair 等未细化件，先出体积
        parts.append(box("BODY", d * 0.62, d * 0.95, h * 0.5, (0, 0, h * 0.28), (0, 0, 0), mat, 0.01))
        parts.append(box("ROOF", d * 0.80, d * 1.10, h * 0.06, (0, 0, h * 0.56), (0, 0, 0), mat, 0.01))
        for i in range(2):
            parts.append(cyl("POLE_%d" % i, 0.018, d * 1.6,
                             (-d * 0.34 + i * d * 0.68, 0, h * 0.10), 16, mat,
                             r2=0.018, smooth=True))

    ob = kit.join(parts, spec_name(key, spec))
    kit.uv_cylindrical(ob, h, d / 2)
    return ob