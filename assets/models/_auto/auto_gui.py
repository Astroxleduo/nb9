import os
import queue
import subprocess
import sys
import threading
import tkinter as tk
from datetime import datetime

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
POS_FILE = os.path.join(HERE, "window.json")

from night_runner import (NightRunner, DEFAULT_PROMPT, LOGDIR, PROGRESS, MODELS,
                          PROMPT_FILE, load_prompt)  # noqa: E402

BG = "#1b1c1f"
CARD = "#26282c"
CARD2 = "#2f3237"
FG = "#e8e8ea"
SUB = "#9aa0a6"
ACCENT = "#4c8dff"
OK = "#3fb950"
WARN = "#d29922"
ERR = "#f85149"


class App(tk.Tk):
    def __init__(self):
        super().__init__()
        self.title("NB9 夜间建模自动化")
        self.geometry("906x2000+2940+90")
        self.minsize(760, 900)
        self.configure(bg=BG)
        self.q = queue.Queue()
        self.runner = None
        self.deps_ok = self._check_deps()
        self._build()
        # 布局稳定后再定位，避免窗口被内容撑宽后跑出屏幕
        self.after(800, self._initial_place)
        self.protocol("WM_DELETE_WINDOW", self._on_close)
        self.after(200, self._drain)
        self.after(1000, self._tick)
        if "--auto-start" in sys.argv:
            self.after(1800, self.on_start)

    # -------------------------------------------------------- 位置

    def _hwnd(self):
        import ctypes
        return ctypes.windll.user32.GetAncestor(self.winfo_id(), 2)

    def _get_rect(self):
        import ctypes
        from ctypes import wintypes

        class RECT(ctypes.Structure):
            _fields_ = [("left", wintypes.LONG), ("top", wintypes.LONG),
                        ("right", wintypes.LONG), ("bottom", wintypes.LONG)]

        r = RECT()
        ctypes.windll.user32.GetWindowRect(self._hwnd(), ctypes.byref(r))
        return r.left, r.top, r.right - r.left, r.bottom - r.top

    def _initial_place(self):
        if self._apply_saved():
            self._clamp()
            return
        try:
            wl = self.winfo_width()
            sw = self._real_screen_width()
            self.geometry("+%d+%d" % (max(sw - wl - 16, 0), 90))
        except Exception:
            pass

    def _phys(self):
        """物理分辨率（3840×2160），tk 报的是缩放后的 2560×1440。"""
        try:
            import ctypes
            u = ctypes.windll.user32
            return u.GetSystemMetrics(0), u.GetSystemMetrics(1)
        except Exception:
            return self.winfo_screenwidth(), self.winfo_screenheight()
    def _real_screen_width(self):
        """tk 报 2560，窗口实际落在 3840 物理坐标，直接取系统度量。"""
        try:
            import ctypes
            return ctypes.windll.user32.GetSystemMetrics(0)
        except Exception:
            return self.winfo_screenwidth()

    def _clamp(self):
        """窗口若超出屏幕（换缩放、换显示器），拉回可见范围。"""
        try:
            l, t, wp, hp = self._get_rect()
            sw, sh = self._phys()
            nx, ny = l, t
            if l < 0 or l + wp > sw:
                nx = max(sw - wp - 16, 0)
            if t < 0 or t + hp > sh:
                ny = max(sh - hp - 8, 0)
            if (nx, ny) != (l, t):
                self.geometry("+%d+%d" % (nx, ny))
        except Exception:
            pass

    def _apply_saved(self):
        try:
            import json
            with open(POS_FILE, "r", encoding="utf-8") as f:
                rect = json.load(f).get("rect")
            if not rect or len(rect) != 4:
                return False
            l, t, wp, hp = rect
            sw, sh = self._phys()
            if wp < 300 or hp < 300 or l < -50 or t < -50:
                return False
            # 右/下边界必须落在屏幕内，否则视为无效记忆
            if l + wp > sw + 40 or t + hp > sh + 40:
                return False
            self.geometry("%dx%d+%d+%d" % (wp, hp, l, t))
            return True
        except Exception:
            return False

    def _on_close(self):
        try:
            import json
            l, t, wp, hp = self._get_rect()
            with open(POS_FILE, "w", encoding="utf-8") as f:
                json.dump({"rect": [l, t, wp, hp]}, f)
        except Exception:
            pass
        self.destroy()

    # -------------------------------------------------------- 依赖

    def _check_deps(self):
        missing = []
        for mod in ("pywinauto", "pyperclip"):
            try:
                __import__(mod)
            except ImportError:
                missing.append(mod)
        self.missing = missing
        return not missing

    # -------------------------------------------------------- 布局

    def _build(self):
        head = tk.Frame(self, bg=BG)
        head.pack(fill="x", padx=18, pady=(10, 4))
        tk.Label(head, text="NB9 夜间建模自动化", bg=BG, fg=FG,
                 font=("Microsoft YaHei UI", 15, "bold")).pack(side="left")
        self.lamp = tk.Canvas(head, width=14, height=14, bg=BG, highlightthickness=0)
        self.lamp.pack(side="right", padx=(8, 0))
        self.lamp_id = self.lamp.create_oval(2, 2, 12, 12, fill="#555", outline="")
        self.status_text = tk.Label(head, text="未运行", bg=BG, fg=SUB,
                                    font=("Microsoft YaHei UI", 10))
        self.status_text.pack(side="right")
        tk.Button(head, text="记住位置", command=self.on_remember, bg="#3d3348",
                  fg=FG, relief="flat", bd=0, cursor="hand2",
                  font=("Microsoft YaHei UI", 9),
                  activebackground="#4a3f57", activeforeground=FG).pack(
                      side="right", padx=(0, 14), ipady=3, ipadx=6)

        box = tk.Frame(self, bg=CARD)
        box.pack(fill="x", padx=18, pady=6)
        grid = tk.Frame(box, bg=CARD)
        grid.pack(fill="x", padx=14, pady=6)

        def field(parent, label, value, width=5, col=0, row=0):
            tk.Label(parent, text=label, bg=CARD, fg=SUB,
                     font=("Microsoft YaHei UI", 9)).grid(row=row, column=col * 2,
                                                          sticky="w", padx=(0, 6), pady=4)
            e = tk.Entry(parent, width=width, bg=CARD2, fg=FG, insertbackground=FG,
                         relief="flat", font=("Consolas", 10))
            e.insert(0, value)
            e.grid(row=row, column=col * 2 + 1, sticky="w", padx=(0, 22), pady=4)
            return e

        self.e_interval = field(grid, "间隔(分钟)", "30", 6, 0, 0)
        self.e_rounds = field(grid, "最多几条", "12", 6, 1, 0)
        self.e_start = field(grid, "开始时间", "", 6, 2, 0)
        self.e_end = field(grid, "结束时间", "12:00", 6, 3, 0)

        self.v_commit = tk.BooleanVar(value=True)
        tk.Checkbutton(grid, text="每件成功后自动提交", variable=self.v_commit,
                       bg=CARD, fg=FG, selectcolor=CARD2, activebackground=CARD,
                       font=("Microsoft YaHei UI", 9), bd=0,
                       highlightthickness=0).grid(row=1, column=0, columnspan=2,
                                                  sticky="w", pady=(6, 0))
        self.v_dry = tk.BooleanVar(value=False)
        tk.Checkbutton(grid, text="试运行（不发消息，只检测窗口）", variable=self.v_dry,
                       bg=CARD, fg=FG, selectcolor=CARD2, activebackground=CARD,
                       font=("Microsoft YaHei UI", 9), bd=0,
                       highlightthickness=0).grid(row=1, column=2, columnspan=2,
                                                  sticky="w", pady=(6, 0))
        self.v_shutdown = tk.BooleanVar(value=True)
        tk.Checkbutton(grid, text="全部建完后 5 分钟关机", variable=self.v_shutdown,
                       bg=CARD, fg=FG, selectcolor=CARD2, activebackground=CARD,
                       font=("Microsoft YaHei UI", 9), bd=0,
                       highlightthickness=0).grid(row=2, column=0, columnspan=2,
                                                  sticky="w", pady=(6, 0))

        cards = tk.Frame(self, bg=BG)
        cards.pack(fill="x", padx=18, pady=6)
        self.card = {}
        for i, (key, title) in enumerate([("round", "轮次"), ("pending", "待建"),
                                          ("done", "已完成"), ("window", "窗口"),
                                          ("phase", "当前状态")]):
            f = tk.Frame(cards, bg=CARD)
            f.pack(side="left", fill="both", expand=True,
                   padx=(0 if i == 0 else 6, 0))
            tk.Label(f, text=title, bg=CARD, fg=SUB,
                     font=("Microsoft YaHei UI", 9)).pack(anchor="w", padx=12, pady=(8, 0))
            v = tk.Label(f, text="-", bg=CARD, fg=FG,
                         font=("Microsoft YaHei UI", 13, "bold"))
            v.pack(anchor="w", padx=12, pady=(0, 8))
            self.card[key] = v

        pf = tk.Frame(self, bg=CARD)
        pf.pack(fill="x", padx=18, pady=6)
        hdr = tk.Frame(pf, bg=CARD)
        hdr.pack(fill="x", padx=12, pady=(8, 2))
        tk.Label(hdr, text="发送内容（来自 prompt.md）", bg=CARD, fg=SUB,
                 font=("Microsoft YaHei UI", 9)).pack(side="left")
        tk.Label(hdr, text=PROMPT_FILE, bg=CARD, fg="#6b7076",
                 font=("Consolas", 8)).pack(side="right")
        self.txt = tk.Text(pf, height=2, bg=CARD2, fg=FG, insertbackground=FG,
                           relief="flat", wrap="word",
                           font=("Microsoft YaHei UI", 9))
        self.txt.insert("1.0", load_prompt())
        self.txt.pack(fill="x", padx=12, pady=(0, 10))

        bar = tk.Frame(self, bg=BG)
        bar.pack(fill="x", padx=18, pady=(4, 8))

        def btn(text, cmd, color=ACCENT, width=9):
            b = tk.Button(bar, text=text, command=cmd, bg=color, fg="white",
                          relief="flat", bd=0, width=width, cursor="hand2",
                          font=("Microsoft YaHei UI", 10, "bold"),
                          activebackground=color, activeforeground="white")
            b.pack(side="left", padx=(0, 8), ipady=6)
            return b

        self.b_start = btn("开始", self.on_start)
        self.b_stop = btn("停止", self.on_stop, "#555b63")
        btn("发一条测试", self.on_send_once, "#2f6f4f", 9)
        btn("保存提示词", self.on_save_prompt, "#3d4f6b", 9)
        btn("安装依赖", self.on_install, "#6b4b1f", 9)
        btn("打开日志", lambda: os.startfile(LOGDIR), "#3a3f46", 9)
        btn("打开进度", lambda: os.startfile(PROGRESS) if os.path.exists(PROGRESS)
            else self.log("进度文件还不存在", "WARN"), "#3a3f46", 9)

        lf = tk.Frame(self, bg=BG)
        lf.pack(fill="both", expand=True, padx=18, pady=(0, 14))
        tk.Label(lf, text="运行日志（每 20 分钟一条心跳）", bg=BG, fg=SUB,
                 font=("Microsoft YaHei UI", 9)).pack(anchor="w", pady=(0, 4))
        self.logbox = tk.Text(lf, height=8, bg="#121316", fg="#cfd3d8", relief="flat",
                              font=("Consolas", 9), wrap="word", state="disabled")
        sb = tk.Scrollbar(lf, command=self.logbox.yview, bg=BG, troughcolor=CARD)
        self.logbox.configure(yscrollcommand=sb.set)
        sb.pack(side="right", fill="y")
        self.logbox.pack(fill="both", expand=True)

        self.log("界面就绪。依赖状态：%s" %
                 ("齐全" if self.deps_ok else "缺少 " + ", ".join(self.missing)),
                 "INFO" if self.deps_ok else "WARN")
        if not self.deps_ok:
            self.log("点「安装依赖」按钮，或手动执行 pip install pywinauto pyperclip", "WARN")
        self.after(300, self._init_state)

    def _init_state(self):
        try:
            import json
            with open(PROGRESS, "r", encoding="utf-8") as f:
                data = json.load(f)
            counts = {"pending": 0, "done": 0, "failed": 0}
            for v in data.get("items", {}).values():
                s = v.get("status", "pending")
                if s in counts:
                    counts[s] += 1
            self.card["pending"].config(text=str(counts["pending"]))
            self.card["done"].config(text="%d / %d" % (counts["done"], counts["failed"]))
            up = data.get("meta", {}).get("updated", "")
            self.log("当前进度：待建 %d，已完成 %d，失败 %d" %
                     (counts["pending"], counts["done"], counts["failed"]), "INFO")
            if up:
                self.log("进度文件更新于 %s" % up, "INFO")
        except Exception as e:
            self.log("读取进度失败：%s" % e, "WARN")

    # -------------------------------------------------------- 日志

    def log(self, text, level="INFO"):
        color = {"ERROR": ERR, "WARN": WARN, "SEND": ACCENT,
                 "PROGRESS": OK, "GIT": "#b392f0", "HEARTBEAT": "#7d8590",
                 "REPORT": ACCENT}.get(level, "#cfd3d8")
        self.logbox.configure(state="normal")
        self.logbox.insert("end", text + "\n", (level,))
        self.logbox.tag_config(level, foreground=color)
        self.logbox.see("end")
        self.logbox.configure(state="disabled")

    def _drain(self):
        try:
            while True:
                text, level = self.q.get_nowait()
                self.log(text, level)
        except queue.Empty:
            pass
        self.after(200, self._drain)

    def _on_log(self, line, level):
        self.q.put((line, level.upper()))

    def _on_state(self, st):
        self.card["round"].config(text="%d/%s" % (st["round"], self.e_rounds.get() or "-"))
        self.card["pending"].config(text=str(st["pending"] if st["pending"] >= 0 else "-"))
        self.card["done"].config(text="%s / %s" % (
            st["done"] if st["done"] >= 0 else "-",
            st["failed"] if st["failed"] >= 0 else "-"))
        self.card["window"].config(text=st["window"],
                                   fg=OK if st["window"] == "已找到" else WARN)
        self.card["phase"].config(text=st["phase"], font=("Microsoft YaHei UI", 10, "bold"))

    # -------------------------------------------------------- 动作

    def _config(self):
        try:
            minutes = int(self.e_interval.get() or 30)
            rounds = int(self.e_rounds.get() or 12)
        except ValueError:
            raise ValueError("间隔和条数必须填数字")
        if minutes < 1:
            raise ValueError("间隔至少 1 分钟")
        if rounds < 1:
            raise ValueError("条数至少 1")
        return {
            "interval_sec": minutes * 60,
            "max_rounds": rounds,
            "start_at": self.e_start.get().strip(),
            "end_at": self.e_end.get().strip(),
            "prompt": load_prompt(),
            "repo": os.path.dirname(os.path.dirname(MODELS)),
            "auto_commit": bool(self.v_commit.get()),
            "shutdown_on_done": bool(self.v_shutdown.get()),
        }

    def on_start(self):
        if self.runner and self.runner.state["running"]:
            self.log("已经在跑了", "WARN")
            return
        if not self.deps_ok:
            self.log("依赖不全，先点「安装依赖」", "ERROR")
            return
        try:
            cfg = self._config()
        except ValueError as e:
            self.log(str(e), "ERROR")
            return
        if self.v_dry.get():
            self._dry_run()
            return
        self.runner = NightRunner(cfg, on_log=self._on_log, on_state=self._on_state)
        self.runner.start()
        self.lamp.itemconfig(self.lamp_id, fill=OK)
        self.status_text.config(text="运行中", fg=OK)
        self.log("已启动：间隔 %d 分钟，最多 %d 条，结束 %s" %
                 (cfg["interval_sec"] // 60, cfg["max_rounds"], cfg["end_at"] or "不限"), "START")

    def _dry_run(self):
        def work():
            try:
                from pywinauto import Desktop
                hits = []
                for w in Desktop(backend="uia").windows():
                    try:
                        t = w.window_text() or ""
                        if w.is_visible() and ("豆包" in t or "Doubao" in t):
                            hits.append(t)
                    except Exception:
                        pass
                if hits:
                    self.q.put(("找到窗口：" + " | ".join(hits[:5]), "INFO"))
                else:
                    self.q.put(("没找到豆包窗口，请把客户端打开并停在会话页", "WARN"))
            except Exception as e:
                self.q.put(("检测失败：%s" % e, "ERROR"))
        threading.Thread(target=work, daemon=True).start()

    def on_stop(self):
        if self.runner:
            self.runner.stop()
            self.lamp.itemconfig(self.lamp_id, fill="#555")
            self.status_text.config(text="已停止", fg=SUB)
        self.log("已请求停止", "STOP")

    def on_remember(self):
        try:
            import json
            l, t, wp, hp = self._get_rect()
            with open(POS_FILE, "w", encoding="utf-8") as f:
                json.dump({"rect": [l, t, wp, hp]}, f)
            self.log("已记住窗口位置：%d, %d，%d×%d" % (l, t, wp, hp), "INFO")
        except Exception as e:
            self.log("记住失败：%s" % e, "ERROR")
    def on_save_prompt(self):
        text = self.txt.get("1.0", "end").strip()
        if not text:
            self.log("内容为空，没有保存", "WARN")
            return
        try:
            with open(PROMPT_FILE, "w", encoding="utf-8") as f:
                f.write(text + "\n")
            self.log("已写入 prompt.md，%d 字，之后每条都按这个发" % len(text), "INFO")
        except Exception as e:
            self.log("保存失败：%s" % e, "ERROR")

    def on_send_once(self):
        if not self.deps_ok:
            self.log("依赖不全，先点「安装依赖」", "ERROR")
            return
        try:
            cfg = self._config()
        except ValueError as e:
            self.log(str(e), "ERROR")
            return

        def work():
            try:
                r = NightRunner(cfg, on_log=self._on_log)
                w, st = r._find_window()
                if w is None:
                    self.q.put(("窗口未找到，先打开豆包客户端", "ERROR"))
                    return
                r._send(load_prompt(), w)
                self.q.put(("已发送一条测试消息，请去豆包窗口确认", "SEND"))
            except Exception as e:
                self.q.put(("发送失败：%s" % e, "ERROR"))
        threading.Thread(target=work, daemon=True).start()

    def on_install(self):
        def work():
            for pkg in ("pywinauto", "pyperclip"):
                self.q.put(("正在安装 %s ..." % pkg, "INFO"))
                p = subprocess.run([sys.executable, "-m", "pip", "install", pkg],
                                   capture_output=True, text=True)
                self.q.put((("%s 安装成功" % pkg) if p.returncode == 0
                            else ("%s 安装失败：%s" % (pkg, p.stderr[-300:])),
                            "INFO" if p.returncode == 0 else "ERROR"))
            self.deps_ok = self._check_deps()
            self.q.put(("依赖检查：%s" % ("齐全" if self.deps_ok else "仍缺 " + ", ".join(self.missing)),
                        "INFO" if self.deps_ok else "WARN"))
        threading.Thread(target=work, daemon=True).start()

    # -------------------------------------------------------- 计时

    def _tick(self):
        if self.runner and self.runner.state["running"]:
            st = self.runner.state
            self._on_state(st)
            nt = st.get("next_send_at")
            if nt:
                left = int((nt - datetime.now()).total_seconds())
                if left > 0:
                    self.status_text.config(
                        text="运行中 · 下次 %02d:%02d" % (left // 60, left % 60), fg=OK)
        else:
            self.lamp.itemconfig(self.lamp_id, fill="#555")
            if self.status_text.cget("text") == "运行中":
                self.status_text.config(text="已停止", fg=SUB)
        self.after(1000, self._tick)


if __name__ == "__main__":
    App().mainloop()















