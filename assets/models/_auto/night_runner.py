"""夜间建模任务的执行引擎（无界面）。

职责：
1. 定时向豆包客户端发送固定提示词
2. 每 20 分钟写一条心跳日志
3. 读 _progress.json 判断进度是否推进
4. 每件完成后在指定分支自动提交
5. 满足退出条件时安全停止，并写夜间报告

界面在 auto_gui.py，通过回调拿日志与状态。
"""

import hashlib
import json
import os
import subprocess
import sys
import threading
import time
from datetime import datetime, timedelta

HERE = os.path.dirname(os.path.abspath(__file__))
MODELS = os.path.dirname(HERE)
REPO = os.path.dirname(os.path.dirname(MODELS))
PROGRESS = os.path.join(MODELS, "_progress.json")
LOGDIR = os.path.join(HERE, "logs")
STOPFLAG = os.path.join(MODELS, "stop.flag")
PROMPT_FILE = os.path.join(HERE, "prompt.md")
HISTORY_FILE = os.path.join(HERE, "prompt_history.md")

DEFAULT_PROMPT = """读 assets/models/_progress.json，取第一个 status=pending 的件。
用 Blender MCP 手工精修这一件：定尺寸与器型 → 做材质与贴图 → 打光渲染三张 → 导出 glb 和 README，标 done。
只做这一件。不要用参数化批量脚本。"""


def load_prompt():
    """发送内容以 prompt.md 为准，改文件即可生效，不用改代码。"""
    try:
        with open(PROMPT_FILE, "r", encoding="utf-8") as f:
            text = f.read().strip()
        return text or DEFAULT_PROMPT
    except Exception:
        return DEFAULT_PROMPT


class NightRunner:
    def __init__(self, config, on_log=None, on_state=None):
        self.cfg = config
        self.on_log = on_log or (lambda msg, level="info": None)
        self.on_state = on_state or (lambda st: None)
        self._stop = threading.Event()
        self._thread = None
        self.state = {
            "running": False,
            "round": 0,
            "phase": "空闲",
            "next_send_at": None,
            "pending": -1,
            "done": -1,
            "failed": -1,
            "window": "未检测",
            "last_progress": "",
        }
        self._logpath = os.path.join(LOGDIR, "night_%s.log" % datetime.now().strftime("%Y%m%d"))
        os.makedirs(LOGDIR, exist_ok=True)
        self._beats = 0
        self._last_beat = 0.0
        self._win_cache = None
        self._last_move = time.time()
        self._end_dt = None
        self._prompt_hash = None
        self._round_started = None
        self._events = []

    # ------------------------------------------------------------ 日志

    def _write(self, msg, level="info"):
        stamp = datetime.now().strftime("%H:%M:%S")
        line = "[%s] %-9s %s" % (stamp, level, msg)
        try:
            with open(self._logpath, "a", encoding="utf-8") as f:
                f.write(line + "\n")
        except Exception:
            pass
        self.on_log(line, level)

    # ------------------------------------------------------------ 状态

    def read_progress(self):
        try:
            with open(PROGRESS, "r", encoding="utf-8") as f:
                data = json.load(f)
            items = data.get("items", {})
            counts = {"pending": 0, "done": 0, "failed": 0, "building": 0}
            for v in items.values():
                s = v.get("status", "pending")
                if s in counts:
                    counts[s] += 1
            return counts, data.get("meta", {}).get("updated", "")
        except Exception:
            return None, ""

    def _item_names(self):
        """从 _progress.json 读取队列件名（保持声明顺序）；读不到返回空列表。"""
        try:
            with open(PROGRESS, "r", encoding="utf-8") as f:
                return list(json.load(f).get("items", {}).keys())
        except Exception:
            return []

    def _refresh_state(self):
        counts, updated = self.read_progress()
        if counts:
            self.state.update(pending=counts["pending"], done=counts["done"],
                              failed=counts["failed"])
        self.state["last_progress"] = updated
        self.on_state(self.state)

    # ------------------------------------------------------------ 窗口

    def _find_window(self):
        # 窗口对象缓存：5 秒高频轮询时，重复遍历 UIA 树会白白吃掉几秒
        if self._win_cache is not None:
            try:
                if self._win_cache.is_visible():
                    return self._win_cache, "已找到"
            except Exception:
                pass
            self._win_cache = None
        try:
            from pywinauto import Desktop
        except ImportError:
            return None, "缺少 pywinauto"
        best, best_score = None, -1
        try:
            for w in Desktop(backend="uia").windows():
                try:
                    if not w.is_visible():
                        continue
                    t = w.window_text() or ""
                    low = t.lower()
                    if not t.strip():
                        continue
                    score = -1
                    if "豆包" in t and ("工作" in t or "对话" in t):
                        score = 100
                    elif "豆包" in t and "obsidian" not in low and "笔记" not in t:
                        score = 50
                    # 误匹配常见的：Obsidian 里带 doubao 字样的笔记
                    if "obsidian" in low or "笔记" in t or "biji" in low:
                        score = -50
                    if score > best_score:
                        best, best_score = w, score
                except Exception:
                    continue
        except Exception as e:
            return None, "枚举失败 %s" % e
        if best_score < 0:
            return None, "未找到"
        self._win_cache = best
        return best, "已找到"

    def _ensure_foreground(self, window):
        """把豆包窗口抢到前台；抢不到返回 False，避免把内容粘到别的窗口。"""
        try:
            import ctypes
            u = ctypes.windll.user32
            hwnd = window.handle
        except Exception:
            return True
        try:
            if u.IsIconic(hwnd):
                u.ShowWindow(hwnd, 9)  # SW_RESTORE
                time.sleep(0.35)
            for _ in range(3):
                u.SetForegroundWindow(hwnd)
                time.sleep(0.35)
                if u.GetForegroundWindow() == hwnd:
                    return True
                try:
                    window.set_focus()
                except Exception:
                    pass
                time.sleep(0.35)
                if u.GetForegroundWindow() == hwnd:
                    return True
            return False
        except Exception:
            return True

    def _find_input(self, window):
        """豆包输入框是 ProseMirror 富文本区，不是原生 Edit，必须点一下才拿到焦点。"""
        try:
            for c in window.descendants():
                cn = c.element_info.class_name or ""
                if "ProseMirror" in cn or "tiptap" in cn:
                    return c
        except Exception:
            pass
        return None

    def _send(self, text, window):
        import pyperclip
        from pywinauto.keyboard import send_keys
        if not self._ensure_foreground(window):
            raise RuntimeError("无法把豆包切到前台，本轮跳过（避免误发到别的窗口）")
        box = self._find_input(window)
        if box is not None:
            # 优先用 UIA 直接给控件焦点，不依赖鼠标坐标（避免 DPI 缩放导致点偏）
            for attempt in ("set_focus", "click_input"):
                try:
                    getattr(box, attempt)()
                    time.sleep(0.35)
                    break
                except Exception:
                    continue
        pyperclip.copy(text)
        time.sleep(0.2)
        send_keys("^v", pause=0.05)
        time.sleep(0.6)
        send_keys("{ENTER}", pause=0.05)

    # ------------------------------------------------------------ git

    def _git(self, args, timeout=120):
        return subprocess.run(["git", "-C", self.cfg["repo"]] + args,
                              capture_output=True, text=True, timeout=timeout)

    def _commit_item(self):
        if not self.cfg.get("auto_commit"):
            return
        # 只提交 assets/models 下属于建模清单的件目录，不碰别人的改动
        known = set(self._item_names())
        try:
            r = self._git(["status", "--porcelain", "--", "assets/models"])
            dirs = set()
            for l in r.stdout.splitlines():
                if not l.strip():
                    continue
                p = l[3:].strip().strip('"')
                parts = p.split("/")
                if len(parts) >= 3:
                    name = parts[2]
                    if not known or name in known:
                        dirs.add("/".join(parts[:3]))
            if not dirs:
                return
            for d in sorted(dirs):
                self._git(["add", d])
            msg = "feat(models): 夜间建模产出 %s" % datetime.now().strftime("%H:%M")
            c = self._git(["commit", "-m", msg])
            if c.returncode == 0:
                self._write("已提交：%s" % ", ".join(sorted(dirs)), "GIT")
            else:
                self._write("提交失败（记一笔继续）：%s" % (c.stderr or c.stdout).strip()[:200], "GIT")
        except Exception as e:
            self._write("提交异常（记一笔继续）：%s" % e, "GIT")

    # ------------------------------------------------------------ 提示词变更

    def _watch_prompt(self):
        """prompt.md 一变就记一笔，不管是程序改的还是人改的。"""
        try:
            text = load_prompt()
            h = hashlib.md5(text.encode("utf-8")).hexdigest()[:8]
            if self._prompt_hash is None:
                self._prompt_hash = h
                return
            if h == self._prompt_hash:
                return
            self._prompt_hash = h
            line = "| %s | 程序检测 | 内容变更，新指纹 %s，%d 字 | 自动记录 |\n" % (
                datetime.now().strftime("%Y-%m-%d %H:%M"), h, len(text))
            if not os.path.exists(HISTORY_FILE):
                with open(HISTORY_FILE, "w", encoding="utf-8") as f:
                    f.write("# 提示词变更记录\n\n| 时间 | 修改人 | 改了什么 | 原因 |\n")
                    f.write("| --- | --- | --- | --- |\n")
            with open(HISTORY_FILE, "a", encoding="utf-8") as f:
                f.write(line)
            self._write("prompt.md 已变更（%s），记录已追加" % h, "PROMPT")
        except Exception as e:
            self._write("提示词监控异常：%s" % e, "WARN")

    # ------------------------------------------------------------ 关机

    def _maybe_shutdown(self):
        if not self.cfg.get("shutdown_on_done"):
            return
        counts, _ = self.read_progress()
        if not counts:
            return
        total = len(self._item_names()) or 19
        if (counts["pending"] == 0 and counts["building"] == 0
                and counts["failed"] == 0 and counts["done"] >= total):
            self._write("全部 %d 件完成，5 分钟后关机；要取消执行 shutdown /a" % total, "SHUTDOWN")
            try:
                subprocess.run(["shutdown", "/s", "/t", "300",
                                "/c", "NB9 建模全部完成，5 分钟后关机"],
                               check=False, capture_output=True)
            except Exception as e:
                self._write("关机指令失败：%s" % e, "ERROR")
    # ------------------------------------------------------------ 心跳

    def _maybe_beat(self):
        now = time.time()
        if now - self._last_beat < 20 * 60:
            return
        self._last_beat = now
        self._beats += 1
        counts, updated = self.read_progress()
        msg = "HEARTBEAT 轮次 %d/%d | pending %s done %s failed %s | 进度更新 %s | 窗口 %s | 状态 %s" % (
            self.state["round"], self.cfg.get("max_rounds", 0),
            counts["pending"] if counts else "?", counts["done"] if counts else "?",
            counts["failed"] if counts else "?",
            updated or "未知", self.state["window"], self.state["phase"])
        self._write(msg, "HEARTBEAT")

    # ------------------------------------------------------------ 退出条件

    def _resolve_end(self):
        """结束时间若在今天已过，视为次日，避免一启动就判定到点。"""
        end = self.cfg.get("end_at") or ""
        if not end:
            return None
        try:
            h, m = map(int, end.split(":"))
            dt = datetime.now().replace(hour=h, minute=m, second=0, microsecond=0)
            if dt <= datetime.now():
                dt += timedelta(days=1)
            return dt
        except Exception:
            self._write("结束时间解析失败：%s，忽略该条件" % end, "WARN")
            return None

    def _should_stop(self):
        if self._stop.is_set():
            return True, "人工停止"
        if os.path.exists(STOPFLAG):
            try:
                os.remove(STOPFLAG)
            except Exception:
                pass
            return True, "检测到 stop.flag"
        counts, _ = self.read_progress()
        if counts and counts["pending"] == 0 and counts["building"] == 0:
            return True, "没有待建件了"
        if self._end_dt and datetime.now() >= self._end_dt:
            return True, "到 %s" % self._end_dt.strftime("%m-%d %H:%M")
        if self.state["round"] >= self.cfg.get("max_rounds", 999):
            return True, "发满 %d 条" % self.cfg.get("max_rounds", 0)
        stall = max(600, int(self.cfg.get("interval_sec", 30)) * 5)
        if time.time() - self._last_move >= stall:
            return True, "连续 %d 分钟无进展" % (stall // 60)
        return False, ""

    # ------------------------------------------------------------ 主循环

    def start(self):
        if self._thread and self._thread.is_alive():
            return
        self._stop.clear()
        self._idle_rounds = 0
        self._last_beat = time.time()
        self._last_move = time.time()
        self._end_dt = self._resolve_end()
        self.state["running"] = True
        if self._end_dt:
            self._write("结束时间定在 %s" % self._end_dt.strftime("%m-%d %H:%M"), "START")
        self._thread = threading.Thread(target=self._loop, daemon=True)
        self._thread.start()

    def stop(self, reason="人工停止"):
        self._stop.set()
        self._write("收到停止指令：%s" % reason, "STOP")
        self.state["running"] = False

    def _loop(self):
        self._write("启动，间隔 %s 秒，最多 %s 条" %
                    (self.cfg.get("interval_sec", 30), self.cfg.get("max_rounds")), "START")
        self._refresh_state()

        start_at = self.cfg.get("start_at") or ""
        if start_at:
            try:
                h, m = map(int, start_at.split(":"))
                target = datetime.now().replace(hour=h, minute=m, second=0, microsecond=0)
                if target <= datetime.now():
                    target += timedelta(days=1)
                self.state["phase"] = "等待开始时间"
                self.state["next_send_at"] = target
                self.on_state(self.state)
                while datetime.now() < target:
                    if self._stop.is_set():
                        break
                    self._maybe_beat()
                    time.sleep(5)
            except Exception as e:
                self._write("开始时间解析失败：%s" % e, "WARN")

        while True:
            stop, reason = self._should_stop()
            if stop:
                self._write("结束：%s" % reason, "STOP")
                break

            w, wstate = self._find_window()
            self.state["window"] = wstate
            if w is None:
                self._write("窗口未找到（%s），2 分钟后重试" % wstate, "WARN")
                self.state["phase"] = "等待窗口"
                self.on_state(self.state)
                time.sleep(120)
                continue

            try:
                self._send(load_prompt(), w)
                self.state["round"] += 1
                self.state["phase"] = "已发送，等待执行"
                self._round_started = time.time()
                self.on_state(self.state)
                self._write("第 %d 条已发送" % self.state["round"], "SEND")
            except Exception as e:
                self._write("发送失败：%s" % e, "ERROR")
                self._stop.wait(60)
                continue

            # 等这一轮：进度一变就提前进入下一轮，否则最多等间隔时间
            deadline = time.time() + self.cfg.get("interval_sec", 1800)
            moved = False
            while time.time() < deadline:
                if self._stop.is_set() or os.path.exists(STOPFLAG):
                    break
                self._maybe_beat()
                self._watch_prompt()
                counts, updated = self.read_progress()
                if counts:
                    self.state.update(pending=counts["pending"], done=counts["done"],
                                      failed=counts["failed"])
                self.state["next_send_at"] = datetime.fromtimestamp(deadline)
                self.on_state(self.state)
                if updated != self.state["last_progress"]:
                    self.state["last_progress"] = updated
                    self._last_move = time.time()
                    moved = True
                    self._write("检测到进度更新，本轮提前结束", "PROGRESS")
                    self._commit_item()
                    break
                self._stop.wait(min(2.0, max(deadline - time.time(), 0.2)))

            if moved:
                self._idle_rounds = 0
                self._stop.wait(1.0)
            else:
                self._idle_rounds += 1
                self._write("本轮 %d 秒内无进展（第 %d 次）" %
                            (self.cfg.get("interval_sec", 30), self._idle_rounds), "WARN")

        self._maybe_shutdown()
        self.state["running"] = False
        self.state["phase"] = "已停止"
        self.on_state(self.state)
        self._write("线程退出", "END")
        self._write_report()

    # ------------------------------------------------------------ 报告

    def _write_report(self):
        counts, updated = self.read_progress()
        path = os.path.join(LOGDIR, "夜间报告_%s.md" % datetime.now().strftime("%Y%m%d"))
        rows = []
        try:
            with open(PROGRESS, "r", encoding="utf-8") as f:
                data = json.load(f)
            for k, v in data.get("items", {}).items():
                rows.append("| %s | %s | %s | %s |" % (
                    k, v.get("status", "-"), v.get("tris", "-"), v.get("glb_mb", "-")))
        except Exception:
            pass
        text = "# 夜间建模报告 %s\n\n" % datetime.now().strftime("%Y-%m-%d %H:%M")
        text += "- 发送条数：%d\n- 心跳次数：%d\n- 剩余 pending：%s\n- 完成：%s\n- 失败：%s\n" % (
            self.state["round"], self._beats,
            counts["pending"] if counts else "?", counts["done"] if counts else "?",
            counts["failed"] if counts else "?")
        text += "- 进度文件最后更新：%s\n\n" % (updated or "未知")
        text += "| 件 | 状态 | 面数 | glb(MB) |\n| --- | --- | --- | --- |\n"
        text += "\n".join(rows) if rows else "| - | - | - | - |"
        text += "\n\n日志：`%s`\n" % self._logpath
        with open(path, "w", encoding="utf-8") as f:
            f.write(text)
        self._write("夜间报告已生成：%s" % path, "REPORT")
        return path



