"""19 件文物建模的共用骨架。

设计原则：
1. 只用 bmesh 与 data API，不依赖 bpy.ops（MCP 环境下 ops 的 context 经常失效）。
2. 每个函数幂等，可重复调用。
3. 贴图由件目录下 build/make_textures.py 生成，本模块只负责挂接。

用法：
    import sys, os
    sys.path.insert(0, os.path.join(REPO, "assets", "models", "_kit"))
    import build_kit as kit
    kit.reset_scene()
    obj = kit.mesh_object("YW_Celadon_Bowl", verts, faces)
"""

import bpy
import bmesh
import math
import os
from mathutils import Vector

# ---------------------------------------------------------------- 场景


def reset_scene(keep_camera=True):
    """清空网格/灯光/集合，保留相机（没有就新建）。"""
    for o in list(bpy.data.objects):
        if o.type == 'CAMERA' and keep_camera:
            continue
        bpy.data.objects.remove(o, do_unlink=True)
    for c in list(bpy.data.collections):
        bpy.data.collections.remove(c)
    for m in list(bpy.data.materials):
        bpy.data.materials.remove(m)
    cam = bpy.data.objects.get("Camera")
    if cam is None:
        cd = bpy.data.cameras.new("Camera")
        cam = bpy.data.objects.new("Camera", cd)
        bpy.context.scene.collection.objects.link(cam)
    cam.data.lens = 85
    cam.data.clip_start = 0.005
    bpy.context.scene.camera = cam
    return cam


def mesh_object(name, verts, faces, material=None, smooth=False):
    me = bpy.data.meshes.new(name + "_mesh")
    me.from_pydata(verts, [], faces)
    me.validate()
    me.update()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    for p in me.polygons:
        p.use_smooth = smooth
    if material:
        me.materials.append(material)
    return ob


def obj_from_bmesh(name, bm, material=None, smooth=False):
    me = bpy.data.meshes.new(name + "_mesh")
    bm.to_mesh(me)
    bm.free()
    me.validate()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    for p in me.polygons:
        p.use_smooth = smooth
    if material:
        me.materials.append(material)
    return ob


def join(objs, name):
    """bmesh 合并，避开 bpy.ops.object.join 的 context 问题。"""
    bm = bmesh.new()
    for o in objs:
        tmp = o.data.copy()
        tmp.transform(o.matrix_world)
        bm.from_mesh(tmp)
        bpy.data.meshes.remove(tmp)
    me = bpy.data.meshes.new(name + "_mesh")
    bm.to_mesh(me)
    bm.free()
    me.validate()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    for o in objs:
        bpy.data.objects.remove(o, do_unlink=True)
    for p in me.polygons:
        p.material_index = 0
    return ob


def bevel_edges(ob, width=0.00015, segments=2, angle=30.0):
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    edges = [e for e in bm.edges if e.calc_face_angle(0) > math.radians(angle)]
    if edges:
        bmesh.ops.bevel(bm, geom=edges, offset=width, offset_type='OFFSET',
                        segments=segments, profile=0.5, affect='EDGES')
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(ob.data)
    bm.free()
    ob.data.update()


# ---------------------------------------------------------------- 回转体


def lathe(name, profile, segments=64, material=None, smooth=True, close_top=True,
          close_bottom=True, thickness=0.0):
    """profile: [(r, z), ...] 自下而上；thickness>0 时沿法线向内偏移生成内壁。"""
    bm = bmesh.new()
    rings = []
    for (r, z) in profile:
        ring = []
        for i in range(segments):
            a = 2 * math.pi * i / segments
            ring.append(bm.verts.new((math.cos(a) * r, math.sin(a) * r, z)))
        rings.append(ring)

    for i in range(len(rings) - 1):
        for k in range(segments):
            k2 = (k + 1) % segments
            bm.faces.new((rings[i][k], rings[i][k2], rings[i + 1][k2], rings[i + 1][k]))
    if close_bottom:
        bm.faces.new(list(reversed(rings[0])))
    if close_top:
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)

    if thickness > 0:
        # 向内偏移一圈，形成口沿厚度
        inner = bmesh.ops.inset_region(bm, faces=list(bm.faces), thickness=thickness,
                                       depth=0.0, use_boundary=True, use_even_offset=True)
    ob = obj_from_bmesh(name, bm, material, smooth)
    return ob


def revolve_profile(name, profile, segments=48, material=None, thick=0.0025):
    """带壁厚的回转体：profile 是外轮廓 (r,z)，向内偏移 thick。"""
    bm = bmesh.new()
    outer = []
    inner = []
    for (r, z) in profile:
        outer.append((r, z))
        inner.append((max(r - thick, 0.0005), z))

    def ring(coords, zs):
        out = []
        for i in range(segments):
            a = 2 * math.pi * i / segments
            out.append(bm.verts.new((math.cos(a) * coords, math.sin(a) * coords, zs)))
        return out

    rings = [ring(r, z) for (r, z) in outer]
    for i in range(len(rings) - 1):
        for k in range(segments):
            k2 = (k + 1) % segments
            bm.faces.new((rings[i][k], rings[i][k2], rings[i + 1][k2], rings[i + 1][k]))

    rings_in = [ring(r, z) for (r, z) in inner]
    for i in range(len(rings_in) - 1):
        for k in range(segments):
            k2 = (k + 1) % segments
            bm.faces.new((rings_in[i][k2], rings_in[i][k], rings_in[i + 1][k],
                          rings_in[i + 1][k2]))

    # 口沿与底
    for k in range(segments):
        k2 = (k + 1) % segments
        bm.faces.new((rings[-1][k], rings[-1][k2], rings_in[-1][k2], rings_in[-1][k]))
        bm.faces.new((rings_in[0][k], rings_in[0][k2], rings[0][k2], rings[0][k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return obj_from_bmesh(name, bm, material, True)


# ---------------------------------------------------------------- UV


def uv_front_back(ob, width, height, thick=0.0, split=0.005):
    """薄板类：前后两面各占半张，侧边贴条。"""
    me = ob.data
    if me.uv_layers:
        me.uv_layers.remove(me.uv_layers[0])
    uv = me.uv_layers.new(name="UVMap")
    for poly in me.polygons:
        n = poly.normal
        for li in poly.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            ux = (co.x + width / 2) / width
            vy = co.z / height
            if n.y < -0.35:
                u, v = split + ux * (0.5 - split * 1.6), split + vy * (1 - split * 2)
            elif n.y > 0.35:
                u, v = 0.5 + split * 0.6 + ux * (0.5 - split * 1.6), split + vy * (1 - split * 2)
            else:
                u, v = 0.998 - 0.006 * ((co.y + thick) / (2 * thick) if thick else 0.5), \
                       split + vy * (1 - split * 2)
            uv.data[li].uv = (u, v)


def uv_cylindrical(ob, height, radius, seam_margin=0.01):
    """回转体：u 沿周向，v 沿高度；顶部与底部投影到同一区域。"""
    me = ob.data
    if me.uv_layers:
        me.uv_layers.remove(me.uv_layers[0])
    uv = me.uv_layers.new(name="UVMap")
    zmin = min(v.co.z for v in me.vertices)
    zmax = max(v.co.z for v in me.vertices)
    span = max(zmax - zmin, 1e-6)
    for poly in me.polygons:
        for li in poly.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            ang = math.atan2(co.y, co.x)
            u = (ang + math.pi) / (2 * math.pi)
            u = seam_margin + u * (1 - seam_margin * 2)
            v = seam_margin + (co.z - zmin) / span * (1 - seam_margin * 2)
            uv.data[li].uv = (u, v)


# ---------------------------------------------------------------- 材质


def load_image(path, non_color=False):
    img = bpy.data.images.load(path, check_existing=True)
    if non_color:
        img.colorspace_settings.name = 'Non-Color'
    return img


def textured_material(name, tex_dir, prefix, base_mult=0.82, rough=(0.24, 0.72),
                      metal=(0.0, 0.9), normal_strength=1.2):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nt = mat.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    out.location = (380, 0)
    bsdf = nt.nodes.new("ShaderNodeBsdfPrincipled")
    bsdf.location = (-120, 0)
    nt.links.new(bsdf.outputs["BSDF"], out.inputs["Surface"])

    path = os.path.join(tex_dir, prefix + "_albedo.png")
    if os.path.exists(path):
        tc = nt.nodes.new("ShaderNodeTexImage")
        tc.image = load_image(path)
        tc.location = (-880, 340)
        mix = nt.nodes.new("ShaderNodeMix")
        mix.data_type = 'RGBA'
        mix.blend_type = 'MULTIPLY'
        mix.location = (-540, 340)
        mix.inputs["Factor"].default_value = 1.0
        mix.inputs[7].default_value = (base_mult, base_mult, base_mult, 1)
        nt.links.new(tc.outputs["Color"], mix.inputs[6])
        nt.links.new(mix.outputs[2], bsdf.inputs["Base Color"])

    def ramp(suffix, target, lo, hi, y):
        p = os.path.join(tex_dir, prefix + "_" + suffix + ".png")
        if not os.path.exists(p):
            return
        tex = nt.nodes.new("ShaderNodeTexImage")
        tex.image = load_image(p, True)
        tex.location = (-880, y)
        mr = nt.nodes.new("ShaderNodeMapRange")
        mr.location = (-540, y)
        mr.inputs["From Min"].default_value = 0.0
        mr.inputs["From Max"].default_value = 1.0
        mr.inputs["To Min"].default_value = lo
        mr.inputs["To Max"].default_value = hi
        nt.links.new(tex.outputs["Color"], mr.inputs["Value"])
        nt.links.new(mr.outputs["Result"], bsdf.inputs[target])

    ramp("rough", "Roughness", rough[0], rough[1], 40)
    ramp("metal", "Metallic", metal[0], metal[1], -240)

    p = os.path.join(tex_dir, prefix + "_normal.png")
    if os.path.exists(p):
        tn = nt.nodes.new("ShaderNodeTexImage")
        tn.image = load_image(p, True)
        tn.location = (-880, -540)
        nm = nt.nodes.new("ShaderNodeNormalMap")
        nm.location = (-500, -540)
        nm.inputs["Strength"].default_value = normal_strength
        nt.links.new(tn.outputs["Color"], nm.inputs["Color"])
        nt.links.new(nm.outputs["Normal"], bsdf.inputs["Normal"])
    return mat


# ---------------------------------------------------------------- 灯光


def studio_lights(scale=1.0, ground_z=None, ground_color=(0.17, 0.17, 0.18, 1)):
    for o in list(bpy.data.objects):
        if o.type == 'LIGHT':
            bpy.data.objects.remove(o, do_unlink=True)

    def add(name, loc, rot, size, energy, color=(1, 1, 1)):
        d = bpy.data.lights.new(name, 'AREA')
        d.shape = 'RECTANGLE'
        d.size = size * scale
        d.size_y = size * scale * 1.5
        d.energy = energy * scale * scale
        d.color = color
        o = bpy.data.objects.new(name, d)
        o.location = (loc[0] * scale, loc[1] * scale, loc[2] * scale)
        o.rotation_euler = rot
        bpy.context.scene.collection.objects.link(o)

    add("Key", (-0.20, -0.24, 0.26), (math.radians(46), 0, math.radians(-40)), 0.22, 4.2,
        (1.0, 0.96, 0.90))
    add("Fill", (0.24, -0.16, 0.08), (math.radians(82), 0, math.radians(56)), 0.26, 1.1,
        (0.88, 0.93, 1.0))
    add("Rim", (0.12, 0.22, 0.20), (math.radians(118), 0, math.radians(160)), 0.18, 2.2,
        (1.0, 0.98, 0.94))
    add("Bounce", (0.0, -0.06, -0.10), (math.radians(180), 0, 0), 0.26, 0.4,
        (1.0, 0.94, 0.86))

    gm = bpy.data.materials.get("M_Studio_Ground") or bpy.data.materials.new("M_Studio_Ground")
    gm.use_nodes = True
    gb = gm.node_tree.nodes["Principled BSDF"]
    gb.inputs["Base Color"].default_value = ground_color
    gb.inputs["Roughness"].default_value = 0.42
    gb.inputs["Metallic"].default_value = 0.08

    ground = bpy.data.objects.get("Studio_Ground")
    if ground is None:
        z = ground_z if ground_z is not None else -0.0002
        me = bpy.data.meshes.new("Studio_Ground_mesh")
        s = 1.0 * max(scale, 1.0)
        me.from_pydata([(-s, -s, 0), (s, -s, 0), (s, s, 0), (-s, s, 0)], [], [(0, 1, 2, 3)])
        me.validate()
        ground = bpy.data.objects.new("Studio_Ground", me)
        ground.location = (0, 0, z)
        bpy.context.scene.collection.objects.link(ground)
    ground.data.materials.clear()
    ground.data.materials.append(gm)
    return ground


# ---------------------------------------------------------------- 渲染与导出


def setup_render(samples=180, res=1400, exposure=-0.3):
    scene = bpy.context.scene
    scene.render.engine = 'CYCLES'
    scene.cycles.device = 'CPU'
    scene.cycles.samples = samples
    scene.cycles.use_denoising = True
    scene.render.resolution_x = res
    scene.render.resolution_y = res
    scene.view_settings.view_transform = 'AgX'
    scene.view_settings.exposure = exposure
    return scene


def render_from(name, target, offset, out_path, fstop=11.0, res=1400):
    scene = bpy.context.scene
    cam = bpy.data.objects["Camera"]
    cam.data.type = 'PERSP'
    cam.data.lens = 85
    cam.data.dof.use_dof = True
    cam.data.dof.aperture_fstop = fstop
    t = Vector(target)
    loc = t + Vector(offset)
    cam.location = loc
    cam.rotation_euler = (t - loc).to_track_quat('-Z', 'Y').to_euler()
    cam.data.dof.focus_distance = (t - loc).length
    scene.camera = cam
    scene.render.resolution_x = res
    scene.render.resolution_y = res
    os.makedirs(os.path.dirname(out_path), exist_ok=True)
    scene.render.filepath = out_path
    bpy.ops.render.render(write_still=True)
    return out_path


def pack_and_export(objs, blend_path, glb_path):
    for img in bpy.data.images:
        if img.source == 'FILE' and not img.packed_file:
            try:
                img.pack()
            except Exception:
                pass
    bpy.ops.wm.save_as_mainfile(filepath=blend_path)
    bpy.ops.object.select_all(action='DESELECT')
    for o in objs:
        o.select_set(True)
    bpy.ops.export_scene.gltf(filepath=glb_path, export_format='GLB',
                              use_selection=True, export_apply=True, export_yup=True)
    return os.path.getsize(glb_path)


def stats(objs):
    tris = 0
    for o in objs:
        tris += sum(len(p.vertices) - 2 for p in o.data.polygons)
    return tris