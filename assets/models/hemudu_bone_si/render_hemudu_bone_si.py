# -*- coding: utf-8 -*-
"""Render preview shots for hemudu_bone_si inside the open Blender scene.

Usage via MCP execute_code:
  g = {"__name__": "__main__", "__file__": script, "JOB": {"shots": [...], "res": 900, "samples": 32, "outdir": "..."}}
  exec(compile(open(script).read(), script, "exec"), g)
Shot names: bare_front, bare_3q, bare_detail, bare_back, hafted_front, hafted_3q, hafted_detail,
explode_mid, explode_full, explode_front.
"""
from __future__ import annotations

import os
import bpy
from mathutils import Vector

DEFAULT_OUT = r"C:\Users\Administrator\AppData\Local\Temp\nb9_bone_iter"
SHOTS = {
    "bare_front": dict(cam=(0.0, 0.58, 0.118), target=(0, 0, 0.102), lens=82, mode="bare"),
    "bare_3q": dict(cam=(0.235, 0.48, 0.205), target=(0, 0, 0.103), lens=82, mode="bare"),
    "bare_3q_left": dict(cam=(-0.235, 0.48, 0.205), target=(0, 0, 0.103), lens=82, mode="bare"),
    "bare_back": dict(cam=(-0.20, -0.49, 0.205), target=(0, 0, 0.102), lens=82, mode="bare_back"),
    "bare_detail": dict(cam=(0.055, 0.30, 0.150), target=(-0.002, 0.005, 0.112), lens=102, mode="bare"),
    "hafted_front": dict(cam=(0.0, 0.78, 0.135), target=(0, 0, 0.122), lens=82, mode="hafted"),
    "hafted_3q": dict(cam=(0.30, 0.64, 0.245), target=(0, 0, 0.122), lens=74, mode="hafted"),
    "hafted_detail": dict(cam=(0.105, 0.37, 0.235), target=(0.002, 0.018, 0.172), lens=96, mode="hafted"),
    "explode_mid": dict(cam=(0.25, 0.68, 0.27), target=(0, 0.02, 0.135), lens=66, mode="explode_mid"),
    "explode_full": dict(cam=(0.31, 0.74, 0.335), target=(0.0, 0.035, 0.185), lens=64, mode="explode_full"),
    "explode_front": dict(cam=(0.0, 0.82, 0.215), target=(0, 0.03, 0.175), lens=68, mode="explode_full"),
}


def look_at(obj, target):
    d = Vector(target) - obj.location
    obj.rotation_euler = d.to_track_quat("-Z", "Y").to_euler()


def get_objs():
    return (bpy.data.objects.get("BS_Bone"), bpy.data.objects.get("BS_HaftStub"),
            bpy.data.objects.get("BS_RattanLashing"), bpy.data.objects.get("Studio_Cam"),
            bpy.data.objects.get("Studio_Plinth"))


def set_visibility(mode):
    bone, stub, lash, cam, plinth = get_objs()
    hafted = mode != "bare"
    for ob in (stub, lash):
        ob.hide_render = not hafted
        ob.hide_set(not hafted)
        # reset transforms
        ob.location = (0.0, 0.0, 0.0)
    if mode == "bare" or mode == "bare_back":
        stub.hide_render = True
        lash.hide_render = True
    elif mode == "explode_mid":
        lash.location = (0.0, 0.0, 0.15)
        stub.location = (0.0, 0.0, 0.0)
    elif mode == "explode_full":
        lash.location = (0.0, 0.0, 0.15)
        stub.location = (0.0, 0.075, 0.0)
    # back shot needs a little extra light from behind; move Rim_Cool/fill slightly for that shot only
    key = bpy.data.objects.get("Key_Warm")
    rim = bpy.data.objects.get("Rim_Cool")
    fill = bpy.data.objects.get("Fill_Warm")
    top = bpy.data.objects.get("Top_Skim")
    if mode == "bare_back":
        if key:
            key.location = (0.27, -0.30, 0.38)
            look_at(key, (0, 0, 0.105))
        if fill:
            fill.location = (-0.32, -0.18, 0.12)
            look_at(fill, (0, 0, 0.10))
    else:
        if key:
            key.location = (-0.27, 0.30, 0.38)
            look_at(key, (0, 0, 0.105))
        if fill:
            fill.location = (0.34, 0.16, 0.10)
            look_at(fill, (0, 0, 0.09))
    return cam


def render_shot(name, res=800, samples=32, outdir=DEFAULT_OUT, fmt="PNG"):
    cfg = SHOTS[name]
    cam = set_visibility(cfg["mode"])
    cam.location = cfg["cam"]
    look_at(cam, cfg["target"])
    cam.data.lens = cfg["lens"]
    scene = bpy.context.scene
    scene.camera = cam
    scene.render.resolution_x = res
    scene.render.resolution_y = res
    scene.render.resolution_percentage = 100
    scene.cycles.samples = samples
    scene.render.image_settings.file_format = fmt
    scene.render.image_settings.color_mode = "RGB"
    os.makedirs(outdir, exist_ok=True)
    out = os.path.join(outdir, name + ("." + fmt.lower() if fmt != "JPEG" else ".jpg"))
    scene.render.filepath = out
    bpy.ops.render.render(write_still=True)
    print("RENDERED", out)
    return out


def run_job(job):
    res = int(job.get("res", 800))
    samples = int(job.get("samples", 32))
    outdir = job.get("outdir", DEFAULT_OUT)
    outs = []
    for s in job.get("shots", ["bare_front", "bare_3q"]):
        outs.append(render_shot(s, res, samples, outdir))
    return outs


if __name__ == "__main__":
    JOB = globals().get("JOB", {"shots": ["bare_front", "bare_3q"], "res": 760, "samples": 28, "outdir": DEFAULT_OUT})
    run_job(JOB)
