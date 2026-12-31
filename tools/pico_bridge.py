#!/usr/bin/env python3
"""R70 PICO 真机调试桥 PC 端客户端。

前置：
  1) 打包安装带调试桥的测试 APK（Build/Android/NB9-VR-TestBridge.apk）；
  2) adb forward tcp:9877 tcp:9877
  3) 启动游戏到场景后使用本脚本；长任务建议加 --keep-awake（定时唤醒头显，避免息屏暂停）。

用法：
  python tools/pico_bridge.py status
  python tools/pico_bridge.py hotspots
  python tools/pico_bridge.py tour start
  python tools/pico_bridge.py --keep-awake --wait-tour tour start
  python tools/pico_bridge.py tour goto 3
  python tools/pico_bridge.py tap b
  python tools/pico_bridge.py hold y 400
  python tools/pico_bridge.py stick left 0 1 800
  python tools/pico_bridge.py move 0 1 600
  python tools/pico_bridge.py look 120 0
  python tools/pico_bridge.py shot demo_01
  python tools/pico_bridge.py stereo stereo_01
  python tools/pico_bridge.py seq tools/pico_verify_example.txt
  python tools/pico_bridge.py --host 127.0.0.1 --port 9877 status
"""
import argparse
import json
import os
import shutil
import socket
import subprocess
import sys
import threading
import time


def safe_print(text):
    """被 PowerShell/管道提前关闭 stdout 时不要抛 BrokenPipeError。"""
    try:
        print(text)
    except (BrokenPipeError, OSError):
        pass


def send_line(host, port, line, timeout=25.0):
    with socket.create_connection((host, port), timeout=5.0) as s:
        s.settimeout(timeout)
        s.sendall((line.strip() + "\n").encode("utf-8"))
        buf = bytearray()
        while True:
            chunk = s.recv(4096)
            if not chunk:
                break
            buf.extend(chunk)
            if b"\n" in buf:
                break
        if not buf:
            raise RuntimeError("empty response from bridge")
        first = bytes(buf).split(b"\n", 1)[0]
        return first.decode("utf-8", errors="replace")


def pretty_response(resp):
    if resp.startswith("OK {") and resp.endswith("}"):
        try:
            obj = json.loads(resp[3:])
            return "OK " + json.dumps(obj, ensure_ascii=False, indent=2)
        except Exception:
            return resp
    return resp


def find_adb():
    candidates = [
        os.environ.get("ADB"),
        shutil.which("adb"),
        r"E:\Rea\tools\platform-tools\adb.exe",
        os.path.expanduser("~/Library/Android/sdk/platform-tools/adb"),
    ]
    for c in candidates:
        if c and os.path.isfile(c):
            return c
    return None


def start_keep_awake(serial):
    """后台线程每 1.2 秒发一次唤醒键（PICO 未佩戴时很快会息屏并暂停 Unity 主线程）。"""
    adb = find_adb()
    if not adb:
        safe_print("[keep-awake] 未找到 adb，跳过（可设置环境变量 ADB 指向 adb.exe）")
        return None
    stop = threading.Event()

    def loop():
        cmd = [adb] + (["-s", serial] if serial else []) + [
            "shell", "input keyevent KEYCODE_WAKEUP; input keyevent 82"]
        while not stop.is_set():
            try:
                subprocess.run(cmd, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL, timeout=8)
            except Exception:
                pass
            stop.wait(1.2)

    t = threading.Thread(target=loop, daemon=True)
    t.start()
    return stop


def run_sequence(args, port):
    lines = []
    with open(args.file, "r", encoding="utf-8") as f:
        for raw in f:
            line = raw.strip()
            if not line or line.startswith("#"):
                continue
            lines.append(line)
    for line in lines:
        low = line.lower()
        if low.startswith("sleep "):
            sec = float(line.split(None, 1)[1])
            safe_print(f"[sleep {sec:g}s]")
            time.sleep(sec)
            continue
        try:
            resp = send_line(args.host, port, line)
            safe_print(f"> {line}\n{pretty_response(resp)}")
        except Exception as e:
            safe_print(f"> {line}\nERR {e}")
            return 1
        time.sleep(0.12)
    return 0


def is_tour_command(line):
    low = line.strip().lower()
    if not low.startswith("tour "):
        return False
    if low.startswith("tour start") or low.startswith("tour goto"):
        return True
    return low in ("tour next", "tour prev", "tour resume")


def wait_tour(args, port, timeout=180.0):
    t0 = time.time()
    seen_running = False
    while time.time() - t0 < timeout:
        try:
            resp = send_line(args.host, port, "status")
        except Exception as e:
            safe_print(f"[wait-tour] status 失败：{e}")
            time.sleep(0.6)
            continue
        if not resp.startswith("OK {"):
            safe_print(pretty_response(resp))
            return 1
        try:
            st = json.loads(resp[3:])
        except Exception:
            safe_print(resp)
            return 1
        running = bool(st.get("tourRunning"))
        if running:
            seen_running = True
            safe_print(f"[tour {st.get('tourIndex', 0) + 1}/{st.get('tourCount', 0)}] {st.get('tourTitle', '')}"
                       f"  pos=({st.get('px', 0):.1f},{st.get('py', 0):.1f},{st.get('pz', 0):.1f})"
                       f"  hall={st.get('hallName', '')}  fps={st.get('fps', 0):.0f}")
        elif seen_running:
            safe_print(f"[tour finished] count={st.get('tourCount', 0)}")
            break
        else:
            safe_print(f"[waiting for tour to start] tourRunning={running}")
        time.sleep(0.6)
    else:
        safe_print(f"[wait-tour] 超时（{timeout:g}s）")
        return 1
    try:
        final = send_line(args.host, port, "status")
        safe_print(pretty_response(final))
    except Exception as e:
        safe_print(f"[wait-tour] 收尾 status 失败：{e}")
    return 0


def main():
    parser = argparse.ArgumentParser(description="NB9 R70 PICO test bridge client")
    parser.add_argument("--host", default="127.0.0.1")
    parser.add_argument("-p", "--port", type=int, default=9877)
    parser.add_argument("--wait-tour", action="store_true", help="发送巡馆启动/跳站命令后轮询 status 直到自动巡馆结束")
    parser.add_argument("--keep-awake", action="store_true", help="后台定时 adb 唤醒头显，防止未佩戴时息屏暂停")
    parser.add_argument("--serial", default=os.environ.get("ANDROID_SERIAL", ""), help="--keep-awake 使用的 adb 设备序列号")
    parser.add_argument("--timeout", type=float, default=240.0)
    parser.add_argument("command", nargs=argparse.REMAINDER)
    args = parser.parse_args()
    if not args.command:
        parser.print_help()
        return 2

    stop_evt = start_keep_awake(args.serial) if args.keep_awake else None
    try:
        if args.command[0] == "seq" and len(args.command) >= 2:
            args.file = args.command[1]
            return run_sequence(args, args.port)

        line = " ".join(args.command)
        try:
            resp = send_line(args.host, args.port, line)
        except Exception as e:
            safe_print(f"ERR connect/send failed: {e}")
            return 1
        safe_print(pretty_response(resp))
        if args.wait_tour and resp.startswith("OK"):
            if is_tour_command(line):
                return wait_tour(args, args.port, args.timeout)
            safe_print(f"[wait-tour] 「{line}」不是启动巡馆的命令，已忽略 --wait-tour")
        return 0
    finally:
        if stop_evt is not None:
            stop_evt.set()


if __name__ == "__main__":
    sys.exit(main())
