"""定时向豆包客户端发送固定提示词，让建模任务整夜连续执行。

原理：模拟你在输入框里打字并回车。不发 API、不改客户端，只用 UI 自动化。
每次只发一条，等够时间再发下一条，避免打断正在执行的轮次。

前置条件（缺一不可）：
  1. 关闭锁屏：设置 → 账户 → 登录选项 → "需要登录"设为"从不"；屏幕保护关掉
  2. 电源：睡眠设为"从不"，合盖不休眠
  3. 夜间不要动键鼠，不要切到别的窗口（会抢焦点）
  4. 豆包客户端开着，停在一个能发消息的会话里

依赖：
  pip install pywinauto pyperclip

用法：
  python auto_prompt.py --dry-run          # 只找窗口，不发
  python auto_prompt.py --once             # 立刻发一条，验证效果
  python auto_prompt.py                    # 正式跑：23:00 起，每 40 分钟一条，最多 12 条
  python auto_prompt.py --interval 35 --rounds 10 --start 23:00 --end 07:00
"""

import argparse
import json
import os
import sys
import time
from datetime import datetime, timedelta

HERE = os.path.dirname(os.path.abspath(__file__))
PROGRESS = os.path.join(HERE, "_progress.json")
LOGFILE = os.path.join(HERE, "_logs", "auto_prompt.log")

PROMPT = """【建模续跑·只做一件】
1. 读 E:\\GitRepositories\\MetaCourseDesign\\nb9\\assets\\models\\_progress.json
2. 按 specs.ORDER 找第一个 status=pending 的条目
3. 按 assets/models/建模任务清单.md 建这一件，用 _kit/build_kit.py 与 _kit/builders.py
4. 渲染正面 / 三分之四 / 近景三张，导出 glb，写 README
5. 更新 _progress.json：status=done，写 tris 与 glb 大小
6. 只做这一件，做完立刻结束，不要开始下一件，不要 git commit
失败则把错误写进 _logs/ 并标 status=failed，然后结束"""


def log(msg):
    os.makedirs(os.path.dirname(LOGFILE), exist_ok=True)
    line = "[%s] %s" % (datetime.now().strftime("%H:%M:%S"), msg)
    print(line)
    with open(LOGFILE, "a", encoding="utf-8") as f:
        f.write(line + "\n")


def progress_snapshot():
    try:
        with open(PROGRESS, "r", encoding="utf-8") as f:
            data = json.load(f)
        items = data.get("items", {})
        pending = [k for k, v in items.items() if v.get("status") in (None, "pending")]
        updated = data.get("meta", {}).get("updated", "")
        return len(pending), updated
    except Exception:
        return -1, ""


def find_window():
    """找豆包主窗口。标题关键字可按实际客户端改。"""
    try:
        from pywinauto import Desktop
    except ImportError:
        log("缺少 pywinauto，先执行 pip install pywinauto pyperclip")
        return None
    keywords = ["豆包", "Doubao", "doubao"]
    for w in Desktop(backend="uia").windows():
        try:
            title = w.window_text() or ""
            cls = w.class_name() or ""
            if any(k in title for k in keywords) and w.is_visible():
                return w
            if "doubao" in cls.lower() or "doubao" in (w.element_info.name or "").lower():
                return w
        except Exception:
            continue
    return None


def send_prompt(window, text):
    """把文本放进剪贴板再粘贴，避开中文输入法问题。"""
    import pyperclip
    from pywinauto.keyboard import send_keys

    pyperclip.copy(text)
    window.set_focus()
    time.sleep(0.8)
    send_keys("^v", pause=0.05)
    time.sleep(0.6)
    send_keys("{ENTER}", pause=0.05)
    return True


def wait_until(hhmm):
    now = datetime.now()
    h, m = map(int, hhmm.split(":"))
    target = now.replace(hour=h, minute=m, second=0, microsecond=0)
    if target <= now:
        target += timedelta(days=1)
    delta = (target - now).total_seconds()
    log("等到 %s（%.0f 分钟）" % (target.strftime("%H:%M"), delta / 60))
    time.sleep(max(delta, 0))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--interval", type=int, default=40, help="两条之间等多少分钟")
    ap.add_argument("--rounds", type=int, default=12, help="最多发几条")
    ap.add_argument("--start", default="", help="开始时间 HH:MM")
    ap.add_argument("--end", default="", help="停止时间 HH:MM")
    ap.add_argument("--dry-run", action="store_true")
    ap.add_argument("--once", action="store_true")
    a = ap.parse_args()

    pending, updated = progress_snapshot()
    log("启动：剩余 pending %s，进度文件更新于 %s" % (pending, updated or "未知"))

    w = find_window()
    if w is None:
        log("没找到豆包窗口。请确认客户端已打开，或改 find_window 里的标题关键字")
        return
    log("已找到窗口：%s" % (w.window_text() or w.class_name()))

    if a.dry_run:
        log("dry-run 结束，没有发送")
        return

    if a.once:
        send_prompt(w, PROMPT)
        log("已发送一条，请观察是否被正确接收")
        return

    if a.start:
        wait_until(a.start)

    sent = 0
    last_updated = updated
    idle_rounds = 0

    while sent < a.rounds:
        pending, updated = progress_snapshot()
        if pending == 0:
            log("没有 pending 了，提前结束")
            break

        if a.end:
            hh, mm = map(int, a.end.split(":"))
            stop = datetime.now().replace(hour=hh, minute=mm, second=0, microsecond=0)
            if datetime.now() >= stop:
                log("到 %s，结束" % a.end)
                break

        w = find_window()
        if w is None:
            log("窗口丢失，等 2 分钟重试")
            time.sleep(120)
            continue

        try:
            send_prompt(w, PROMPT)
            sent += 1
            log("第 %d 条已发送（剩余 pending %d）" % (sent, pending))
        except Exception as e:
            log("发送失败：%s" % e)

        # 等一轮执行完
        for _ in range(a.interval * 2):
            time.sleep(30)
            _, now_updated = progress_snapshot()
            if now_updated != last_updated:
                last_updated = now_updated
                idle_rounds = 0
                break
        else:
            idle_rounds += 1
            log("警告：%d 分钟内进度文件没变化（第 %d 次），可能卡住或被窗口遮挡"
                % (a.interval, idle_rounds))
            if idle_rounds >= 2:
                log("连续两轮没进展，停止，避免无效发送")
                break

    log("结束，共发送 %d 条" % sent)


if __name__ == "__main__":
    main()