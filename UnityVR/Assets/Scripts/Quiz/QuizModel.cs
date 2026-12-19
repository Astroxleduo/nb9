using System;
using System.Collections.Generic;

namespace NB9.Quiz
{
    [Serializable]
    public class QuizQuestion
    {
        public string id;
        public string exhibitId;
        public string prompt;
        public string[] options;
        public int correctIndex;
        public string explanation;
    }

    /// <summary>
    /// 离线问答闯关题库：8 道确定性单选题，全部依据 backend/content/exhibits.json 的 31 件主展品真实信息，
    /// 不调用云端/不读取网络/不编造未确认内容。
    /// </summary>
    public static class QuizBank
    {
        public static QuizQuestion[] BuildDefault()
        {
            return new[]
            {
                new QuizQuestion
                {
                    id = "q_bronze_yue",
                    exhibitId = "bronze_yue_rowing",
                    prompt = "「羽人竞渡纹铜钺」一面铸有哪种纹饰？",
                    options = new[] { "四乳钉间隔神人与车马", "双龙与四人持桨竞渡", "盘曲老松与鹤纹", "五子攀附嬉戏" },
                    correctIndex = 1,
                    explanation = "战国青铜钺，一面铸双龙与四人持桨竞渡纹，被认为现存最早的“竞渡纹”文物之一，另一面素面。"
                },
                new QuizQuestion
                {
                    id = "q_celadon_group",
                    exhibitId = "celadon_stack_jar",
                    prompt = "以下哪三件都属于越窑青瓷？",
                    options = new[]
                    {
                        "青瓷堆塑罐、长沙窑褐彩鱼藻纹执壶、越窑秘色瓷碗",
                        "长沙窑褐彩鱼藻纹执壶、镂银天封塔地宫、万工轿",
                        "青瓷堆塑罐、越窑提梁人物鸡头壶、越窑秘色瓷碗",
                        "圆雕五子戏弥勒、竹根圆雕盘松杯、越窑荷叶盏托"
                    },
                    correctIndex = 2,
                    explanation = "青瓷堆塑罐、越窑提梁人物鸡头壶、越窑秘色瓷碗等均属越窑青瓷；长沙窑褐彩鱼藻纹执壶属长沙窑。"
                },
                new QuizQuestion
                {
                    id = "q_sedan_chair",
                    exhibitId = "sedan_chair",
                    prompt = "「万工轿」对应哪个时代与地域？",
                    options = new[] { "南宋·临安", "盛唐·长安", "明·苏州", "清末民初·宁波" },
                    correctIndex = 3,
                    explanation = "清末民初宁波万工轿，朱漆木构、金箔贴饰、彩绘玻璃，五座牌楼顶立魁星，通高 2.74 米。"
                },
                new QuizQuestion
                {
                    id = "q_silver_pagoda",
                    exhibitId = "silver_pagoda",
                    prompt = "「绍兴十四年」铭银塔有什么主要特征？",
                    options = new[]
                    {
                        "七层塔身带塔刹与垂链，通高 287 毫米",
                        "面阔三间、单檐歇山顶的银殿",
                        "鼓腹罐体堆塑人物、鸟兽与楼阁",
                        "椭圆枕面嵌绞胎灵芝纹"
                    },
                    correctIndex = 0,
                    explanation = "南宋「绍兴十四年」铭银塔，七层塔身带塔刹与垂链，通高 287 毫米，并配有拆解动画。"
                },
                new QuizQuestion
                {
                    id = "q_silver_palace",
                    exhibitId = "silver_palace",
                    prompt = "哪件展品是南宋天封塔地宫出土的镂银银殿？",
                    options = new[] { "「绍兴十四年」铭银塔", "越窑双鹤纹壶", "镂银天封塔地宫（银殿）", "青瓷堆塑罐" },
                    correctIndex = 2,
                    explanation = "南宋天封塔地宫出土镂银银殿（通体鎏金），面阔三间、单檐歇山顶，总高 300 毫米。"
                },
                new QuizQuestion
                {
                    id = "q_wood_clog",
                    exhibitId = "wood_clog",
                    prompt = "河姆渡文化木屐属于哪类材质与年代？",
                    options = new[]
                    {
                        "战国·青铜器",
                        "新石器时代·河姆渡文化·木器",
                        "南宋·银器",
                        "清·乾隆·竹刻"
                    },
                    correctIndex = 1,
                    explanation = "河姆渡文化木屐为新石器时代河姆渡文化整木挖制木器，两件一完整一残缺，每件长约 220 毫米。"
                },
                new QuizQuestion
                {
                    id = "q_bamboo_maitreya",
                    exhibitId = "bamboo_maitreya",
                    prompt = "「圆雕五子戏弥勒」是用什么材料雕成的？",
                    options = new[] { "橄榄核", "黄杨木", "寿山石", "竹根" },
                    correctIndex = 3,
                    explanation = "明代竹根圆雕五子戏弥勒，袒胸盘坐，五童子攀附嬉戏，通高 115 毫米。"
                },
                new QuizQuestion
                {
                    id = "q_zodiac",
                    exhibitId = "zodiac_rat",
                    prompt = "本展厅圆明园十二兽首主题展品在清单中标注的时代是？",
                    options = new[] { "明·永乐", "宋·绍兴", "清·乾隆（主题）", "唐·开元" },
                    correctIndex = 2,
                    explanation = "十二兽首为清·乾隆（主题）教学示意雕塑，部分标注推测复原，非文物扫描件。"
                }
            };
        }

        public static bool Validate(QuizQuestion[] questions, out string error)
        {
            error = null;
            if (questions == null || questions.Length == 0)
            {
                error = "empty_bank";
                return false;
            }
            HashSet<string> ids = new HashSet<string>();
            for (int i = 0; i < questions.Length; i++)
            {
                QuizQuestion q = questions[i];
                if (q == null)
                {
                    error = "null_question";
                    return false;
                }
                if (string.IsNullOrEmpty(q.id) || !ids.Add(q.id))
                {
                    error = "bad_or_duplicate_id";
                    return false;
                }
                if (string.IsNullOrEmpty(q.exhibitId) || string.IsNullOrEmpty(q.prompt) || string.IsNullOrEmpty(q.explanation))
                {
                    error = "question_text_missing";
                    return false;
                }
                if (q.options == null || q.options.Length < 2)
                {
                    error = "options_too_few";
                    return false;
                }
                HashSet<string> opts = new HashSet<string>();
                for (int j = 0; j < q.options.Length; j++)
                {
                    string opt = (q.options[j] ?? string.Empty).Trim();
                    if (string.IsNullOrEmpty(opt) || !opts.Add(opt))
                    {
                        error = "option_empty_or_duplicate";
                        return false;
                    }
                }
                if (q.correctIndex < 0 || q.correctIndex >= q.options.Length)
                {
                    error = "correct_index_out_of_range";
                    return false;
                }
            }
            return true;
        }
    }

    /// <summary>问答闯关状态机：确定性、无 Unity 依赖，便于 Editor 探针与离线测试。</summary>
    public class QuizModel
    {
        readonly QuizQuestion[] questions;
        int index;
        int selected = -1;
        int score;

        public QuizModel(QuizQuestion[] questions)
        {
            this.questions = questions ?? new QuizQuestion[0];
            Begin();
        }

        public int Total { get { return questions.Length; } }
        public int Index { get { return index; } }
        public int Score { get { return score; } }
        public int SelectedIndex { get { return selected; } }
        public bool IsAnswered { get { return selected >= 0; } }
        public bool IsFinished { get; private set; }
        public bool IsCorrect { get { return selected >= 0 && Current != null && selected == Current.correctIndex; } }
        public QuizQuestion Current { get { return index >= 0 && index < questions.Length ? questions[index] : null; } }

        public void Begin()
        {
            index = 0;
            selected = -1;
            score = 0;
            IsFinished = questions.Length == 0;
        }

        public void Restart()
        {
            Begin();
        }

        /// <summary>选择当前题选项；只有首次选择生效，重复选择/越界/已结束返回 false。</summary>
        public bool Answer(int optionIndex)
        {
            if (IsFinished || IsAnswered || Current == null) return false;
            if (Current.options == null || optionIndex < 0 || optionIndex >= Current.options.Length) return false;
            selected = optionIndex;
            if (selected == Current.correctIndex) score++;
            return true;
        }

        /// <summary>答完后前进：成功进入下一题返回 true；最后一题答完则置 IsFinished 并返回 false。</summary>
        public bool Next()
        {
            if (IsFinished || !IsAnswered) return false;
            if (index >= questions.Length - 1)
            {
                IsFinished = true;
                return false;
            }
            index++;
            selected = -1;
            return true;
        }
    }
}