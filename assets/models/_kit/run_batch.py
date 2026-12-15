"""无人值守批处理调度器（普通 Python，不在 Blender 内运行）。

用法：
    python run_batch.py --batch 1
    python run_batch.py --items celadon_mise_bowl celadon_begonia_cup
    python run_batch.py --all --skip-done

行为：
- 读 ../_progress.json，挑出 pending / failed 的件
- 每件用一个独立的 blender --background 进程跑 parts/<key>.py
- 单件超时 3 小时；失败重试 1 次；失败不阻断后续
- 日志写 ../_logs/<key>_<时间戳>.log
- 每件结束立即回写进度文件（原子替换）
"""
import argparse
import json
import os
import subprocess
import sys
import tempfile
import time
from datetime import datetime

HERE = os.path.dirname(os.path.abspath(__file__))
MODELS = os.path.dirname(HERE)
PROGRESS = os.path.join(MODELS, "_progress.json")
LOGS = os.path.join(MODELS, "_logs")
PARTS = os.path.join(HERE, "parts")
BLENDER = os.environ.get("BLENDER_EXE",
                         r"I:\soft\Blender Foundation\Blender 5.3\blender.exe")
TIMEOUT = 3 * 3600


def load_progress():
    with open(PROGRESS, encoding="utf-8") as f:
        return json.load(f)


def save_progress(data):
    data["meta"]["updated"] = datetime.now().strftime("%Y-%m-%d %H:%M:%S")
    fd, tmp = tempfile.mkstemp(dir=MODELS, suffix=".tmp")
    with os.fdopen(fd, "w", encoding="utf-8") as f:
        json.dump(data, f, ensure_ascii=False, indent=2)
    os.replace(tmp, PROGRESS)


def pick_items(data, batch=None, items=None, all_items=False, skip_done=True):
    meta = data["meta"]["batch_plan"]
    selected = []
    if items:
        selected = list(items)
    elif all_items:
        selected = list(data["items"].keys())
    elif batch:
        selected = meta.get("batch%s" % batch, [])
    else:
        sys.exit("需要 --batch / --items / --all 之一")
    out = []
    for k in selected:
        st = data["items"].get(k, {}).get("status", "pending")
        if skip_done and st == "done":
            continue
        out.append(k)
    return out


def run_one(key):
    script = os.path.join(PARTS, key + ".py")
    if not os.path.exists(script):
        return False, "缺少脚本 parts/%s.py" % key, 0.0
    out_dir = os.path.join(MODELS, key)
    os.makedirs(out_dir, exist_ok=True)
    done_flag = os.path.join(out_dir, ".done")
    if os.path.exists(done_flag):
        os.remove(done_flag)
    os.makedirs(LOGS, exist_ok=True)
    stamp = datetime.now().strftime("%Y%m%d_%H%M%S")
    log_path = os.path.join(LOGS, "%s_%s.log" % (key, stamp))
    cmd = [BLENDER, "--background", "--factory-startup",
           "--python", script, "--", "--item", key]
    t0 = time.time()
    with open(log_path, "w", encoding="utf-8", errors="replace") as logf:
        logf.write("CMD %s\n" % " ".join(cmd))
        logf.flush()
        try:
            proc = subprocess.run(cmd, stdout=logf, stderr=subprocess.STDOUT,
                                  timeout=TIMEOUT)
            code = proc.returncode
        except subprocess.TimeoutExpired:
            return False, "超时 3 小时", time.time() - t0
    dur = time.time() - t0
    if code != 0:
        return False, "退出码 %d，见日志 %s" % (code, os.path.basename(log_path)), dur
    if not os.path.exists(done_flag):
        return False, "脚本未产出 .done 标记，见日志 %s" % os.path.basename(log_path), dur
    return True, os.path.basename(log_path), dur


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--batch")
    ap.add_argument("--items", nargs="*")
    ap.add_argument("--all", action="store_true")
    ap.add_argument("--retry-failed", action="store_true")
    args = ap.parse_args()

    data = load_progress()
    keys = pick_items(data, args.batch, args.items, args.all,
                      skip_done=not args.retry_failed)
    if not keys:
        print("没有待处理的件")
        return 0

    print("待处理 %d 件：%s" % (len(keys), ", ".join(keys)))
    for i, key in enumerate(keys, 1):
        print("\n[%d/%d] %s 开始 %s" % (i, len(keys), key, datetime.now().strftime("%H:%M:%S")))
        data["items"].setdefault(key, {})["status"] = "building"
        save_progress(data)

        ok, info, dur = run_one(key)
        if not ok:
            print("    失败：%s，重试一次" % info)
            ok, info2, dur2 = run_one(key)
            dur += dur2
            info = info2 if ok else (info + " / " + info2)

        item = data["items"].setdefault(key, {})
        item["status"] = "done" if ok else "failed"
        item["elapsed_s"] = round(dur, 1)
        item["last_log"] = info
        if not ok:
            item["error"] = info
        save_progress(data)
        print("    %s，用时 %.1f 分钟" % ("完成" if ok else "失败", dur / 60))

    done = sum(1 for v in data["items"].values() if v.get("status") == "done")
    print("\n全部结束：done %d / %d" % (done, len(data["items"])))
    return 0


if __name__ == "__main__":
    sys.exit(main())