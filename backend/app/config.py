"""后端配置：展品清单、换展预设、运行状态与资源目录（均可用环境变量覆盖）。"""

import os
from pathlib import Path

BASE_DIR = Path(__file__).resolve().parent.parent
DATA_DIR = BASE_DIR / "data"
# 仓库根目录（nb9/），展品模型在 assets/models 下，与 Unity 前端共用同一份文件
REPO_DIR = BASE_DIR.parent

# 展品清单（布展方改这个文件即可换展，不需要重新打包客户端）
CONTENT_DIR = BASE_DIR / "content"
CONTENT_FILE = Path(os.getenv("NB9_CONTENT_FILE") or CONTENT_DIR / "exhibits.json")
# 换展预设（GET /exhibitions/presets、POST /exhibitions/switch 用）
PRESETS_FILE = Path(os.getenv("NB9_PRESETS_FILE") or CONTENT_DIR / "exhibition_presets.json")
# 展品批次/分区配置（GET /exhibits/batches 用；独立文件，不改 exhibits.json 清单版本）
BATCHES_FILE = Path(os.getenv("NB9_BATCHES_FILE") or CONTENT_DIR / "exhibit_batches.json")
# 多展厅配置（GET /halls 用；把主展品划分为多个独立展厅：主题/故事线/装饰/入口/展品清单）
HALLS_FILE = Path(os.getenv("NB9_HALLS_FILE") or CONTENT_DIR / "exhibition_halls.json")
# 动态展厅配置（GET/POST/PUT/DELETE /dynamic-halls 用；在默认五厅之外自由组合展品、展台与故事文字）
DYNAMIC_HALLS_FILE = Path(
    os.getenv("NB9_DYNAMIC_HALLS_FILE") or CONTENT_DIR / "dynamic_halls.json"
)
DYNAMIC_HALL_TEMPLATES_FILE = Path(
    os.getenv("NB9_DYNAMIC_HALL_TEMPLATES_FILE") or CONTENT_DIR / "dynamic_hall_templates.json"
)
# 电子屏只读配置（GET /screens 用；独立文件，不修改展品清单 version）
SCREENS_FILE = Path(os.getenv("NB9_SCREENS_FILE") or CONTENT_DIR / "screens.json")
# 服务/临展信息只读配置（GET /service/info 用；本地占位模板，待馆方确认后替换）
SERVICE_INFO_FILE = Path(os.getenv("NB9_SERVICE_INFO_FILE") or CONTENT_DIR / "service_info.json")
# 当前启用的展览状态（后台切换展览的模型后持久化在这里，属于运行时数据，不进仓库）
ACTIVE_STATE_FILE = Path(os.getenv("NB9_ACTIVE_STATE_FILE") or DATA_DIR / "active_exhibition.json")
# 可下载的资源根目录；只能在它内部取文件
ASSET_ROOT = Path(os.getenv("NB9_ASSET_ROOT") or REPO_DIR / "assets" / "models")
# 扩展/特别展资产索引（GET /exhibits/extended 用；独立数据源，不并入 exhibits.json 主清单）
EXTENDED_INDEX_FILE = Path(
    os.getenv("NB9_EXTENDED_INDEX_FILE") or ASSET_ROOT / "extended_index.json"
)
# 语音导览离线音频（docs/audio/<id>.mp3 + voice_index.json）与口播稿（docs/audio-scripts.json）
# Unity / 网页可经后端 /assets/docs/audio/... 按需读取，不复制进 assets/models
AUDIO_DIR = Path(os.getenv("NB9_AUDIO_DIR") or REPO_DIR / "docs" / "audio")
AUDIO_SCRIPTS_FILE = Path(os.getenv("NB9_AUDIO_SCRIPTS_FILE") or REPO_DIR / "docs" / "audio-scripts.json")
