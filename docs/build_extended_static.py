# -*- coding: utf-8 -*-
"""已合并到 docs/build_preview_data.py（T26 起生成主展厅 31 + 展板 12 + 拆解 5 + 特别展 20 全量静态数据）。

保留本文件仅为兼容旧命令；执行时会调用 build_preview_data 完整重建 exhibit-preview-data.js。
"""
from __future__ import annotations

import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
if str(HERE) not in sys.path:
    sys.path.insert(0, str(HERE))

import build_preview_data  # noqa: E402

if __name__ == "__main__":
    print("[deprecated] build_extended_static.py -> build_preview_data.py（完整重建 51 模型静态数据）")
    sys.exit(build_preview_data.main())