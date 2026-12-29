using System.Collections.Generic;

namespace NB9.AI
{
    /// <summary>
    /// F-2 离线白名单目录：32 件主展品（与 backend/content/exhibits.json v8 对齐）与 20 件扩展展品 id。
    /// 仅用于本地 Mock 校验/文案，不访问后端、不修改清单；主展品都带离线语音导览入口。
    /// </summary>
    public static class AiMainCatalog
    {
        static readonly Dictionary<string, string> Main = new Dictionary<string, string>
        {
            { "bronze_yue_rowing", "羽人竞渡纹铜钺" },
            { "bronze_mirror_chariot", "神人马车画像铜镜" },
            { "celadon_stack_jar", "青瓷堆塑罐" },
            { "celadon_chicken_ewer", "越窑提梁人物鸡头壶" },
            { "celadon_lotus_cup_saucer", "越窑荷叶盏托" },
            { "celadon_begonia_cup", "越窑划花卉海棠杯" },
            { "celadon_pillow", "越窑绞胎灵芝纹伏兽脉枕" },
            { "celadon_mise_bowl", "越窑秘色瓷碗" },
            { "celadon_crane_ewer", "越窑双鹤纹壶" },
            { "changsha_ewer", "长沙窑褐彩鱼藻纹执壶" },
            { "silver_palace", "镂银天封塔地宫（银殿）" },
            { "silver_pagoda", "「绍兴十四年」铭银塔" },
            { "wood_clog", "河姆渡文化木屐（二件）" },
            { "pottery_eagle_dou", "河姆渡文化鹰形陶豆" },
            { "sedan_chair", "万工轿" },
            { "qiangong_bed", "千工床（甬式朱金木雕拔步床）" },
            { "bamboo_maitreya", "圆雕五子戏弥勒" },
            { "bamboo_pine_cup", "竹根圆雕盘松杯" },
            { "bamboo_deer_cup", "竹圆雕卧鹿衔芝杯" },
            { "bamboo_brushpot", "浅刻「蕺山鸟扇」竹笔筒" },
            { "zodiac_rat", "圆明园兽首·鼠首" },
            { "zodiac_ox", "圆明园兽首·牛首" },
            { "zodiac_tiger", "圆明园兽首·虎首" },
            { "zodiac_rabbit", "圆明园兽首·兔首" },
            { "zodiac_dragon", "圆明园兽首·龙首" },
            { "zodiac_snake", "圆明园兽首·蛇首" },
            { "zodiac_horse", "圆明园兽首·马首" },
            { "zodiac_goat", "圆明园兽首·羊首" },
            { "zodiac_monkey", "圆明园兽首·猴首" },
            { "zodiac_rooster", "圆明园兽首·鸡首" },
            { "zodiac_dog", "圆明园兽首·狗首" },
            { "zodiac_pig", "圆明园兽首·猪首" },
        };

        static readonly Dictionary<string, string> Extended = new Dictionary<string, string>
        {
            { "early_e61_espresso", "E61 半自动咖啡机（第一版）" },
            { "early_e61_espresso2", "E61 半自动咖啡机（第二版）" },
            { "early_longcase_clock", "落地长摆钟（Sculta 方案）" },
            { "early_planetary_gearbox", "行星齿轮减速器（整机）" },
            { "early_planetary_gearbox_cutaway", "行星齿轮减速器（剖切）" },
            { "early_yue_lotus_cup", "越窑青釉荷叶带托茶盏（旧版示意）" },
            { "zenodo_adria_13079", "罗马玻璃杯（coppa Isings 17）" },
            { "zenodo_adria_21414", "罗马玻璃罐（olla Isings 64）" },
            { "zenodo_adria_21493", "罗马玻璃瓶（bottiglia Isings 50a）" },
            { "zenodo_adria_21657", "罗马玻璃扁壶（askos Isings 59）" },
            { "zenodo_adria_22039", "罗马玻璃托盘（vassoio）" },
            { "zenodo_adria_4562", "罗马玻璃盘（piatto Isings 97c）" },
            { "zenodo_adria_9061", "罗马玻璃梨形刻纹瓶（bottiglia con corpo piriforme）" },
            { "zenodo_adria_9212", "罗马玻璃带盖小盒（pisside）" },
            { "si_baluster_vase_F1980.191", "中国瓷瓶（观音尊式）" },
            { "si_beaker_vase_F1980.194", "中国瓷瓶（觚形花觚）" },
            { "si_gathering_buddhas_F1921.1", "佛教浮雕/诸佛菩萨集会" },
            { "si_incense_burner_F1947.15", "青铜带盖香炉（博山炉式）" },
            { "si_kneeling_winged_monster_F1916.345", "青铜跪姿翼兽" },
            { "si_western_paradise_F1921.2", "佛教浮雕/西方净土变" },
        };

        static readonly Dictionary<string, string> Aliases = new Dictionary<string, string>
        {
            { "羽人竞渡纹铜钺", "bronze_yue_rowing" },
            { "铜钺", "bronze_yue_rowing" },
            { "鸡头壶", "celadon_chicken_ewer" },
            { "提梁人物鸡头壶", "celadon_chicken_ewer" },
            { "龙首", "zodiac_dragon" },
            { "龙首铜像", "zodiac_dragon" },
            { "银塔", "silver_pagoda" },
            { "银殿", "silver_palace" },
            { "万工轿", "sedan_chair" },
            { "千工床", "qiangong_bed" },
            { "拔步床", "qiangong_bed" },
            { "卧鹿衔芝杯", "bamboo_deer_cup" },
            { "秘色瓷碗", "celadon_mise_bowl" },
            { "旧版荷叶茶盏", "early_yue_lotus_cup" },
            { "early_yue_lotus_cup", "early_yue_lotus_cup" },
        };

        static readonly HashSet<string> Inferred = new HashSet<string>
        {
            "zodiac_dragon", "zodiac_snake", "zodiac_goat", "zodiac_rooster", "zodiac_dog"
        };

        public static int MainCount { get { return Main.Count; } }
        public static int ExtendedCount { get { return Extended.Count; } }
        public static IEnumerable<KeyValuePair<string, string>> MainItems { get { return Main; } }
        public static IEnumerable<KeyValuePair<string, string>> ExtendedItems { get { return Extended; } }
        public static IEnumerable<KeyValuePair<string, string>> AliasItems { get { return Aliases; } }

        public static bool IsMain(string id) { return !string.IsNullOrEmpty(id) && Main.ContainsKey(id); }
        public static bool IsExtended(string id) { return !string.IsNullOrEmpty(id) && Extended.ContainsKey(id); }
        public static bool IsKnown(string id) { return IsMain(id) || IsExtended(id); }
        public static bool IsInferred(string id) { return !string.IsNullOrEmpty(id) && Inferred.Contains(id); }
        public static string GetName(string id)
        {
            string n;
            if (!string.IsNullOrEmpty(id) && Main.TryGetValue(id, out n)) return n;
            if (!string.IsNullOrEmpty(id) && Extended.TryGetValue(id, out n)) return n;
            return id ?? string.Empty;
        }
        public static string GetMainName(string id)
        {
            string n;
            return !string.IsNullOrEmpty(id) && Main.TryGetValue(id, out n) ? n : string.Empty;
        }
        public static IEnumerable<string> MainIds { get { return Main.Keys; } }

        /// <summary>从文本匹配主展品/扩展展品（先完整 id/名称，再别名）。</summary>
        public static string FindExhibitIdInText(string text, bool allowExtended = true)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            foreach (var kv in Main)
                if (text.Contains(kv.Key) || text.Contains(kv.Value)) return kv.Key;
            if (allowExtended)
            {
                foreach (var kv in Extended)
                    if (text.Contains(kv.Key) || text.Contains(kv.Value)) return kv.Key;
            }
            foreach (var kv in Aliases)
            {
                if (!text.Contains(kv.Key)) continue;
                if (!allowExtended && !IsMain(kv.Value)) continue;
                return kv.Value;
            }
            return string.Empty;
        }
    }
}