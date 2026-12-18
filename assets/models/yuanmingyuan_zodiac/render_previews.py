# -*- coding: utf-8 -*-
"""为导出的十二兽首 GLB 渲染三张预览图（教学示意预览；不修改模型）。

用法：
    blender.exe -b --factory-startup --python render_previews.py -- --dir assets/models/yuanmingyuan_zodiac [--only rat] [--width 1200 --height 900 --samples 24]
"""
import bpy
import os
import sys
import math
from mathutils import Vector

ANIMALS = ["rat", "ox", "tiger", "rabbit", "dragon", "snake", "horse", "goat", "monkey", "rooster", "dog", "pig"]


def parse_args():
    argv = sys.argv
    args = argv[argv.index("--") + 1:] if "--" in argv else []
    opts = {"dir": os.path.dirname(os.path.abspath(__file__)), "only": None, "width": 1200, "height": 900, "samples": 24}
    i = 0
    while i < len(args):
        if args[i] == "--dir" and i + 1 < len(args):
            opts["dir"] = args[i + 1]; i += 2
        elif args[i] == "--only" and i + 1 < len(args):
            opts["only"] = args[i + 1]; i += 2
        elif args[i] == "--width" and i + 1 < len(args):
            opts["width"] = int(args[i + 1]); i += 2
        elif args[i] == "--height" and i + 1 < len(args):
            opts["height"] = int(args[i + 1]); i += 2
        elif args[i] == "--samples" and i + 1 < len(args):
            opts["samples"] = int(args[i + 1]); i += 2
        else:
            i += 1
    return opts


def look_at(obj, target):
    d = (Vector(target) - obj.location).normalized()
    obj.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()


def setup_scene(opts):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = opts["samples"]
    scene.cycles.use_denoising = True
    scene.render.resolution_x = opts["width"]
    scene.render.resolution_y = opts["height"]
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "AgX"
    try:
        scene.view_settings.look = "AgX - Medium High Contrast"
    except Exception:
        pass
    # world
    if scene.world is None:
        scene.world = bpy.data.worlds.new("ZodiacWorld")
    world = scene.world
    world.use_nodes = True
    bg = world.node_tree.nodes.get("Background")
    if bg:
        bg.inputs[0].default_value = (0.035, 0.043, 0.06, 1.0)
        bg.inputs[1].default_value = 0.55
    # camera
    cam_data = bpy.data.cameras.new("PreviewCam")
    cam = bpy.data.objects.new("PreviewCam", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    cam_data.lens = 70
    cam_data.clip_start = 0.01
    cam_data.clip_end = 100
    # lights (studio 3-light)
    def area(name, loc, energy, size, color=(1, 1, 1)):
        ld = bpy.data.lights.new(name, "AREA")
        ld.energy = energy
        ld.size = size
        ld.color = color
        lo = bpy.data.objects.new(name, ld)
        scene.collection.objects.link(lo)
        lo.location = loc
        look_at(lo, (0, 0, 0.22))
        return lo

    area("Key", (1.4, 1.8, 2.2), 220, 2.0, (1.0, 0.94, 0.86))
    area("Fill", (-2.0, 1.2, 1.3), 90, 2.5, (0.78, 0.86, 1.0))
    area("Rim", (-0.6, -2.0, 1.9), 160, 1.6, (1.0, 0.92, 0.82))
    # dark floor
    bpy.ops.mesh.primitive_plane_add(size=200, location=(0, 0, 0))
    floor = bpy.context.object
    floor.name = "_PreviewFloor"
    mat = bpy.data.materials.new("_PreviewFloorMat")
    mat.use_nodes = True
    bsdf = mat.node_tree.nodes.get("Principled BSDF")
    if bsdf:
        bsdf.inputs["Base Color"].default_value = (0.025, 0.03, 0.04, 1)
        bsdf.inputs["Roughness"].default_value = 0.65
    floor.data.materials.append(mat)
    return scene, cam


def clear_model():
    for ob in list(bpy.data.objects):
        if ob.name.startswith("ZS_") or ob.name == "_PreviewFloor" or ob.name == "PreviewCam" or ob.name in ("Key", "Fill", "Rim"):
            pass
    # remove previous imported meshes only (keep camera/lights/floor? re-setup each piece simpler: full reset)
    bpy.ops.wm.read_factory_settings(use_empty=True)


def main():
    opts = parse_args()
    out_dir = os.path.abspath(opts["dir"])
    animals = [opts["only"]] if opts["only"] else ANIMALS
    views = [
        ("full", (-0.75, 2.15, 0.95), 1.15),
        ("3q", (-1.9, 1.5, 0.95), 1.15),
        ("detail", (0.55, 1.75, 0.85), 0.72),
    ]
    for animal in animals:
        sub_dir = os.path.join(out_dir, animal)
        glb = os.path.join(sub_dir, "zodiac_%s.glb" % animal)
        if not os.path.exists(glb):
            print("MISSING", glb); continue
        bpy.ops.wm.read_factory_settings(use_empty=True)
        scene, cam = setup_scene(opts)
        bpy.ops.import_scene.gltf(filepath=glb)
        # compute bbox of imported model
        meshes = [o for o in bpy.data.objects if o.type == "MESH" and not o.name.startswith("_Preview")]
        mn = Vector((1e9, 1e9, 1e9)); mx = Vector((-1e9, -1e9, -1e9))
        for o in meshes:
            for c in o.bound_box:
                w = o.matrix_world @ Vector(c)
                for i in range(3):
                    mn[i] = min(mn[i], w[i]); mx[i] = max(mx[i], w[i])
        ctr = (mn + mx) * 0.5
        size = max((mx - mn).x, (mx - mn).y, (mx - mn).z)
        # target look height ~0.25
        for name, direction, zoom in views:
            d = Vector(direction).normalized()
            cam.location = Vector((ctr.x, ctr.y, max(0.24, ctr.z))) + d * (size / zoom * 3.2)
            look_at(cam, (ctr.x, ctr.y, ctr.z))
            cam.data.lens = 68
            out = os.path.join(sub_dir, "zodiac_%s_%s.png" % (animal, name))
            scene.render.filepath = out
            bpy.ops.render.render(write_still=True)
            print("RENDERED", out, flush=True)


if __name__ == "__main__":
    main()