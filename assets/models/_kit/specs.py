"""19 件文物的建模参数表。

单位米，Z 轴向上，原点在器物底面中心。
family 决定用哪个 builder：
    vessel    回转体器皿（碗/壶/杯/罐/筒）
    plate     薄板类（镜/屐/枕面）
    composite 体块拼装（罐/殿/轿/人物/动物/豆）
"""

# ---------------- 器型轮廓模板（t 高度比, r 相对最大径） ----------------

PTS = {
    "bowl": [(0.00, 0.36), (0.05, 0.38), (0.12, 0.56), (0.32, 0.86),
             (0.62, 0.96), (0.90, 1.00), (0.97, 0.995), (1.00, 0.985)],
    "ewer": [(0.00, 0.30), (0.03, 0.32), (0.06, 0.37), (0.10, 0.56),
             (0.24, 0.83), (0.40, 0.96), (0.56, 1.00), (0.72, 0.90),
             (0.84, 0.62), (0.91, 0.42), (0.96, 0.36), (1.00, 0.34)],
    "jar": [(0.00, 0.40), (0.05, 0.43), (0.16, 0.62), (0.36, 0.88),
            (0.56, 1.00), (0.72, 0.94), (0.85, 0.78), (0.94, 0.60),
            (1.00, 0.54)],
    "cup": [(0.00, 0.38), (0.06, 0.40), (0.16, 0.60), (0.44, 0.88),
            (0.78, 0.97), (0.96, 1.00), (1.00, 0.99)],
    "cylinder": [(0.00, 0.90), (0.02, 0.97), (0.10, 1.00), (0.88, 1.00),
                 (0.97, 0.985), (1.00, 0.972)],
    "plate": [(0.00, 0.55), (0.04, 0.58), (0.10, 0.80), (0.22, 0.96),
              (0.30, 1.00), (0.34, 0.96)],
}


def prof(template, h, rmax):
    return [(r * rmax, t * h) for (t, r) in PTS[template]]


ITEMS = {
    # ---------------- 已完成 ----------------
    "bronze_yue_rowing": {
        "name": "羽人竞渡纹铜钺", "no": 1, "family": "done", "tris": 15000,
        "status_note": "已建，4160 面，待按拓片精修",
    },
    "silver_pagoda": {
        "name": "「绍兴十四年」铭银塔", "no": 12, "family": "done", "tris": 30000,
        "status_note": "已建，9451 面，待补刻文与瓦垄",
    },

    # ---------------- 批 1：器皿与薄板 ----------------
    "celadon_mise_bowl": {
        "name": "越窑秘色瓷碗", "no": 8, "family": "vessel", "material": "celadon",
        "h": 0.060, "d": 0.160, "foot_d": 0.060, "wall": 0.0035, "tris": 12000,
        "profile": ("bowl", 0.060, 0.080),
        "features": [("rib", 5, 0.0015), ("firing_marks", 0.034)],
    },
    "celadon_lotus_cup_saucer": {
        "name": "越窑荷叶盏托", "no": 5, "family": "vessel", "material": "celadon",
        "h": 0.065, "d": 0.120, "foot_d": 0.045, "wall": 0.004, "tris": 25000,
        "profile": ("cup", 0.065, 0.060),
        "features": [("lobes", 5, 0.008), ("saucer", 0.160, 0.028, 0.050)],
    },
    "celadon_begonia_cup": {
        "name": "越窑划花卉海棠杯", "no": 6, "family": "vessel", "material": "celadon",
        "h": 0.045, "d": 0.140, "foot_d": 0.045, "wall": 0.004, "tris": 15000,
        "profile": ("cup", 0.045, 0.070),
        "features": [("lobes", 4, 0.004), ("ellipse", 0.70)],
    },
    "celadon_crane_ewer": {
        "name": "越窑双鹤纹壶", "no": 9, "family": "vessel", "material": "celadon",
        "h": 0.200, "d": 0.130, "foot_d": 0.060, "wall": 0.004, "tris": 20000,
        "profile": ("ewer", 0.200, 0.065),
        "features": [("melon", 8, 0.003), ("spout", 0.05, 0.11, 0.035),
                     ("handle", 0.055, 0.145, 0.016), ("lid", 0.030, 0.012)],
    },
    "celadon_chicken_ewer": {
        "name": "越窑提梁人物鸡头壶", "no": 4, "family": "vessel", "material": "celadon",
        "h": 0.260, "d": 0.180, "foot_d": 0.075, "wall": 0.004, "tris": 25000,
        "profile": ("ewer", 0.260, 0.090),
        "features": [("spout", 0.06, 0.13, 0.040), ("handle", 0.070, 0.185, 0.022),
                     ("lugs", 2), ("bands", 2)],
    },
    "changsha_ewer": {
        "name": "长沙窑褐彩鱼藻纹执壶", "no": 10, "family": "vessel", "material": "changsha",
        "h": 0.220, "d": 0.120, "foot_d": 0.070, "wall": 0.004, "tris": 15000,
        "profile": ("ewer", 0.220, 0.060),
        "features": [("spout", 0.045, 0.10, 0.030), ("handle", 0.050, 0.160, 0.018),
                     ("lugs", 2)],
    },
    "bamboo_brushpot": {
        "name": "浅刻「蕺山鸟扇」竹笔筒", "no": 19, "family": "vessel", "material": "bamboo",
        "h": 0.140, "d": 0.090, "foot_d": 0.086, "wall": 0.005, "tris": 12000,
        "profile": ("cylinder", 0.140, 0.045),
        "features": [("node", 0.045), ("base_disk", 0.005)],
    },
    "bamboo_pine_cup": {
        "name": "竹根圆雕盘松杯", "no": 17, "family": "vessel", "material": "bamboo",
        "h": 0.100, "d": 0.090, "foot_d": 0.050, "wall": 0.004, "tris": 40000,
        "profile": ("cup", 0.100, 0.045),
        "features": [("pine_trunk", 0.008), ("branches", 3), ("needles", 90)],
    },

    "bronze_mirror_chariot": {
        "name": "神人马车画像铜镜", "no": 2, "family": "plate", "material": "bronze",
        "h": 0.006, "d": 0.180, "tris": 20000,
        "features": [("knob", 0.012, 0.010), ("nipples", 4, 0.008),
                     ("rings", [0.070, 0.082, 0.088]), ("figures", 6)],
    },
    "wood_clog": {
        "name": "河姆渡文化木屐（二件）", "no": 13, "family": "plate", "material": "wood",
        "h": 0.020, "d": 0.220, "tris": 8000,
        "features": [("two_pieces", 0.15), ("holes", 6, 0.008), ("toe_up", 3.0)],
    },

    # ---------------- 批 2 ----------------
    "celadon_stack_jar": {
        "name": "青瓷堆塑罐", "no": 3, "family": "composite", "material": "celadon",
        "h": 0.450, "d": 0.220, "tris": 45000,
        "features": [("jar_body",), ("tier_figures", 10, 0.040),
                     ("tier_birds", 8, 0.030), ("pavilion", 0.075, 0.060),
                     ("finial", 0.045), ("applique", 6)],
    },
    "celadon_pillow": {
        "name": "越窑绞胎灵芝纹伏兽脉枕", "no": 7, "family": "composite", "material": "celadon",
        "h": 0.090, "d": 0.160, "tris": 18000,
        "features": [("pillow_top", 0.160, 0.100, 0.030), ("marble_inlay", 0.070),
                     ("beast_base", 0.140, 0.090, 0.045), ("board", 0.004)],
    },
    "bamboo_maitreya": {
        "name": "圆雕五子戏弥勒", "no": 16, "family": "composite", "material": "bamboo",
        "h": 0.180, "d": 0.150, "tris": 30000,
        "features": [("figure_seated", 0.100), ("head", 0.038), ("children", 5, 0.035)],
    },
    "bamboo_deer_cup": {
        "name": "竹圆雕卧鹿衔芝杯", "no": 18, "family": "composite", "material": "bamboo",
        "h": 0.060, "d": 0.090, "tris": 30000,
        "features": [("deer_body", 0.090, 0.045), ("antler", 2), ("lingzhi", 0.030),
                     ("silver_foil",), ("seal", 0.006)],
    },

    # ---------------- 批 3 ----------------
    "silver_palace": {
        "name": "镂银天封塔地宫（银殿）", "no": 11, "family": "composite", "material": "silver",
        "h": 0.320, "d": 0.260, "tris": 50000,
        "features": [("plinth", 2), ("floors", 4, 0.070), ("roof", 0.085),
                     ("columns", 8), ("brackets",), ("gild",)],
    },

    # ---------------- 批 4 ----------------
    "sedan_chair": {
        "name": "万工轿", "no": 15, "family": "composite", "material": "lacquer",
        "h": 2.750, "d": 1.500, "tris": 80000,
        "features": [("poles", 2), ("body", 1.500, 0.950, 1.400), ("glass", 6),
                     ("eave_boards", 16), ("tassels", 16),
                     ("pavilions", 5, 0.520), ("kuixing", 0.220),
                     ("dragon_heads", 4)],
    },
    "pottery_eagle_dou": {
        "name": "河姆渡文化鹰形陶豆", "no": 14, "family": "composite", "material": "pottery",
        "h": 0.180, "d": 0.200, "tris": 20000,
        "features": [("bowl", 0.200, 0.040), ("stem", 0.075), ("foot", 0.120),
                     ("eagle_head", 0.040), ("wings", 2)],
    },
}

BATCHES = {
    1: ["celadon_mise_bowl", "celadon_lotus_cup_saucer", "celadon_begonia_cup",
        "celadon_crane_ewer", "celadon_chicken_ewer", "changsha_ewer",
        "bamboo_brushpot", "bamboo_pine_cup", "bronze_mirror_chariot", "wood_clog"],
    2: ["celadon_stack_jar", "celadon_pillow", "bamboo_maitreya", "bamboo_deer_cup"],
    3: ["silver_palace"],
    4: ["sedan_chair", "pottery_eagle_dou"],
}

ORDER = BATCHES[1] + BATCHES[2] + BATCHES[3] + BATCHES[4]