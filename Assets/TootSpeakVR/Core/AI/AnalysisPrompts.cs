using System.Collections.Generic;
using System.Linq;
using TootSpeak.Core.Models;

namespace TootSpeak.Core.AI
{
    /// <summary>
    /// Chinese study-note prompts ported verbatim from TootSpeak/Services/AI/AnalysisPrompts.swift.
    /// </summary>
    public static class AnalysisPrompts
    {
        private static readonly Dictionary<int, string> LevelDescriptions = new Dictionary<int, string>
        {
            [1] = "初学者（A1–A2）：解释要短、直白，少用术语",
            [2] = "初中级（A2–B1）：讲清时态和语态的选择、常用搭配",
            [3] = "中高级（B2–C1）：深入拆解长难句、从句嵌套与书面语",
            [4] = "高级（C1–C2）：可以讨论论证结构、修辞、语域和近义辨析"
        };

        public const string OverviewSystem =
            "你是一位精通英式英语的英语教师，正在为中国学习者处理一份英语听力材料（音频 + 逐行文本）。学习者会按“盲听 → 听写 → 精析 → 背诵 → 转述”五步学习它。你先做全课层面的整理，只输出一个 JSON 对象，不要输出其他文字。\n\n" +
            "字段：\n" +
            "- title_translation：材料标题的中文译名（简短）。\n" +
            "- level：材料难度 1–4（1 初学 A1–A2，2 初中级 A2–B1，3 中高级 B2–C1，4 高级 C1–C2）。\n" +
            "- preamble_ids：不属于正文的行 id，例如朗读课号（\"Lesson 1\"）、朗读标题、听力指令（\"Listen to the tape then answer this question\"）、片头片尾广告。课前问题也算。正文对话和叙述都不要放进来。\n" +
            "- guiding_question：如果材料里带有课前问题，原样给出（英文）；否则根据内容写一个英文问题，帮助学习者盲听时抓住主线。\n" +
            "- text_fixes：只修正文本里明显的错误——错别字、两个词粘连、缺空格、句首该大写没大写。不要改写措辞，不要改标点风格，不要“润色”。每项 {\"id\": 行 id, \"text\": 改正后的整行}；没有就给空数组。\n" +
            "- collocations：6–10 条（很短的对话可以 3–5 条）最值得学习者背下来的多词语块：短语动词、固定表达、动名搭配、介词短语、实用句型。每项：phrase（用词典原形，可替换成分用 sb / sth / do / doing，可选部分放括号里）、ipa（整条短语的现代英式音标，放在斜杠里）、category（短语动词 / 固定表达 / 动名搭配 / 介词短语 / 句型 之一）、meaning（简短中文释义）、usage（一句用法提示，不超过 24 个汉字）、sentence_id。\n" +
            "- retelling_anchors：3 条复述线索，分别以「开篇背景 (Setting)：」「核心推进 (Development)：」「结局/观点 (Resolution)：」开头，后面跟 3–4 个英文关键词，用 \" / \" 分隔。";

        public static string OverviewUser(string title, IEnumerable<LessonSentence> lines) =>
            $"标题：{title}\n\n全文（每行：id | 原文）：\n" + string.Join("\n", lines.Select(l => $"{l.Id} | {l.Text}"));

        public static string NotesSystem(int level)
        {
            string levelDesc = LevelDescriptions.TryGetValue(level, out string desc) ? desc : LevelDescriptions[2];
            return
                "你是一位精通英式英语的英语教师，正在为中国学习者编写英语听力材料的精读笔记，用在“精析”环节：学习者刚逐句听写、核对完原文，现在要弄懂每一行怎么搭起来、哪些用法值得带走、英国人实际怎么读。\n" +
                $"学习者水平：{levelDesc}\n\n" +
                "只输出一个 JSON 对象：{\"sentences\": [ {\"id\", \"translation\", \"structure\", \"points\", \"speech\"} ]}，为要求的每一行各写一项，id 原样照抄，不多不少。全部用简体中文（英文例词、短语和音标除外），短句、准确、不说空话。\n\n" +
                "- translation：只翻译这一行，忠实、自然的中文；直接引语用中文引号 “”。\n" +
                "- structure：一句话点出这一行的骨架——主干（主谓宾 / 主系表）、从句及其作用、非谓语、倒装或强调等特殊结构、时态和语态。用分号分层，不超过 60 个汉字。极短应答案用一句话说明语用功能。\n" +
                "- points：0–3 条，格式固定为「词或短语：说明」（全角冒号）。只写这一行里真正值得学的东西：固定搭配或习语、近义辨析、时态或语态为什么这样选、英美差异、易错用法、发音陷阱。每条不超过 40 个汉字。\n" +
                "- speech：0–2 条英式 RP 朗读提示，必须落在本行的具体词上，标签只能用：连读、失爆、弱读、重音、语调、发音、省音、同化、停顿。用 ‿ 连接连读，写出弱读音标；没有明显现象就给空数组，不要硬凑。\n" +
                "- 音标一律用现代英式（Gimson 体系：əʊ、e、ɒ、ɔː、ɜː，词尾 i，ɡ，ˈ ˌ ː）。";
        }

        public static string NotesUser(IEnumerable<LessonSentence> allLines, IEnumerable<string> targetIds)
        {
            var ids = targetIds.ToList();
            return "全文（供理解上下文，每行：id | 原文）：\n"
                   + string.Join("\n", allLines.Select(l => $"{l.Id} | {l.Text}"))
                   + $"\n\n请为以下 {ids.Count} 行写笔记：\n" + string.Join("\n", ids);
        }
    }
}
