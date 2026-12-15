"""夜间无人值守批量建模。

按 specs.ORDER 逐件生成，状态写入 _progress.json，日志写入 _logs/。
与 AI 是否在线无关，纯本机进程。

用法：
    python run_night.py --dry-run              # 只打印计划
    python run_night.py --batch 1 --limit 2    # 批 1 只跑 2 件
    python run_night.py                        # 跑所有 pending
    python run_night.py --only celadon_mise_bowl
"""

import argparse
import json
import os
import subprocess
import sys
import time
from datetime import datetime

HERE = os.path.dirname(os.path.abspath(__file__))
KIT = os.path.join(HERE, "_kit")
sys.path.insert(0, KIT)

import specs  # noqa: E402

PROGRESS = os.path.join(HERE, "_progress.json")
LOGS = os.path.join(HERE, "_logs")
TEXGEN = os.path.join(KIT, "texgen.py")
BUILD = os.path.join(KIT, "build_one.py")

BLENDER_CANDIDATES = [
    r"I:\soft\Blender Foundation\Blender 5.3\blender.exe",
    r"C:\Program Files\Blender Foundation\Blender 5.3\blender.exe",
    r"C:\Program Files\Blender Foundation\Blender 5.2\blender.exe",
    r"C:\Program Files\Blender Foundation\Blender 5.1\blender.exe",
    r"C:\Program Files\Blender Foundation\Blender 5.0\blender.exe",
    r"C:\Program Files\Blender Foundation\Blender 4.5\blender.exe",
]


def find_blender():
    for p in BLENDER_CANDIDATES:
        if os.path.exists(p):
            return p
    for root in (r"C:\Program Files\Blender Foundation", r"D:\Program\Blender Foundation"):
        if os.path.isdir(root):
            for name in sorted(os.listdir(root), reverse=True):
                exe = os.path.join(root, name, "blender.exe")
                if os.path.exists(exe):
                    return exe
    return None


def find_python():
    for p in (sys.executable, r"D:\Program\Python\Python313\python.exe"):
        if p and os.path.exists(p) and "python" in os.path.basename(p).lower():
            return p
    return sys.executable


def load_progress():
    if os.path.exists(PROGRESS):
        with open(PROGRESS, "r", encoding="utf-8") as f:
            return json.load(f)
    return {"meta": {}, "items": {}}


def save_progress(data):
    data.setdefault("meta", {})["updated"] = datetime.now().strftime("%Y-%m-%d %H:%M")
    tmp = PROGRESS + ".tmp"
    with open(tmp, "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False, indent=2)
    os.replace(tmp, PROGRESS)


def status_of(data, key):
    return data["items"].get(key, {}).get("status", "pending")


def order_for(batch):
    if batch:
        return specs.BATCHES.get(batch, [])
    return specs.ORDER


def run(cmd, log_path, timeout):
    os.makedirs(os.path.dirname(log_path), exist_ok=True)
    with open(log_path, "w", encoding="utf-8", errors="replace") as log:
        log.write("CMD " + " ".join(cmd) + "\n")
        log.flush()
        try:
            p = subprocess.run(cmd, stdout=log, stderr=subprocess.STDOUT,
                               timeout=timeout, cwd=HERE)
            return p.returncode
        except subprocess.TimeoutExpired:
            log.write("\nTIMEOUT after %d s\n" % timeout)
            return 124


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--batch", type=int, default=0)
    ap.add_argument("--only", default="")
    ap.add_argument("--limit", type=int, default=0)
    ap.add_argument("--samples", type=int, default=96)
    ap.add_argument("--res", type=int, default=1000)
    ap.add_argument("--texsize", type=int, default=2048)
    ap.add_argument("--timeout", type=int, default=2400)
    ap.add_argument("--dry-run", action="store_true")
    ap.add_argument("--retry-failed", action="store_true")
    a = ap.parse_args()

    blender = find_blender()
    python = find_python()
    data = load_progress()

    if a.only:
        queue = [a.only]
    else:
        queue = [k for k in order_for(a.batch)
                 if status_of(data, k) in ("pending", "failed" if a.retry_failed else "pending")]

    if a.limit:
        queue = queue[:a.limit]

    print("=" * 60)
    print("blender :", blender or "NOT FOUND")
    print("python  :", python)
    print("queue   :", len(queue), queue)
    print("=" * 60)

    if a.dry_run:
        for k in queue:
            s = specs.ITEMS.get(k, {})
            print("  %-28s %-10s tris<=%-6s %s" %
                  (k, s.get("family"), s.get("tris"), s.get("name")))
        return

    if not blender:
        print("找不到 blender.exe，请把路径写进 BLENDER_CANDIDATES")
        return

    os.makedirs(LOGS, exist_ok=True)
    ok, fail = 0, 0

    for i, key in enumerate(queue, 1):
        spec = specs.ITEMS.get(key)
        if not spec or spec.get("family") == "done":
            continue
        stamp = datetime.now().strftime("%m%d_%H%M%S")
        root = os.path.join(HERE, key)
        tex = os.path.join(root, "textures")
        os.makedirs(tex, exist_ok=True)

        data["items"].setdefault(key, {})["status"] = "building"
        save_progress(data)

        print("\n[%d/%d] %s %s" % (i, len(queue), key, spec.get("name", "")))

        # 1. 贴图
        rc = run([python, TEXGEN, "--type", spec.get("material", "celadon"),
                  "--prefix", key, "--out", tex, "--size", str(a.texsize)],
                 os.path.join(LOGS, "%s_%s_tex.log" % (key, stamp)), 900)
        if rc != 0:
            data["items"][key] = {"status": "failed", "note": "texgen rc=%d" % rc}
            save_progress(data)
            fail += 1
            print("    贴图失败，跳过")
            continue

        # 2. 建模
        rc = run([blender, "--background", "--factory-startup", "--python", BUILD, "--",
                  "--item", key, "--samples", str(a.samples), "--res", str(a.res),
                  "--texsize", str(a.texsize)],
                 os.path.join(LOGS, "%s_%s_build.log" % (key, stamp)), a.timeout)

        glb = os.path.join(root, key + ".glb")
        if rc == 0 and os.path.exists(glb):
            data["items"][key] = {"status": "done",
                                  "glb_mb": round(os.path.getsize(glb) / 1048576, 2),
                                  "built": datetime.now().strftime("%Y-%m-%d %H:%M")}
            ok += 1
            print("    完成 %.1f MB" % (os.path.getsize(glb) / 1048576))
        else:
            data["items"][key] = {"status": "failed", "note": "build rc=%d" % rc}
            fail += 1
            print("    失败 rc=%d，日志 _logs/%s_%s_build.log" % (rc, key, stamp))
        save_progress(data)

    print("\n" + "=" * 60)
    print("完成 %d 件，失败 %d 件，进度见 %s" % (ok, fail, PROGRESS))


if __name__ == "__main__":
    main()