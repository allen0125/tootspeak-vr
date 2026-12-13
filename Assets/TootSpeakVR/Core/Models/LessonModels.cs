using System;
using System.Collections.Generic;
using System.Linq;

namespace TootSpeak.Core.Models
{
    /// <summary>
    /// Shang Wenjie 5-Stage Mastery Loop (尚雯婕五阶精修法), ported from toot-speak.
    /// </summary>
    public enum LearningStage
    {
        Immersion = 0,
        Dictation = 1,
        Analysis = 2,
        Recitation = 3,
        Retelling = 4
    }

    public static class LearningStageExtensions
    {
        public static readonly LearningStage[] All =
        {
            LearningStage.Immersion,
            LearningStage.Dictation,
            LearningStage.Analysis,
            LearningStage.Recitation,
            LearningStage.Retelling
        };

        public static int StepIndex(this LearningStage stage) => (int)stage + 1;

        public static string ShortTitle(this LearningStage stage)
        {
            switch (stage)
            {
                case LearningStage.Immersion: return "盲听泛听";
                case LearningStage.Dictation: return "逐句听写";
                case LearningStage.Analysis: return "词句精析";
                case LearningStage.Recitation: return "原速背诵";
                case LearningStage.Retelling: return "内化转述";
                default: return stage.ToString();
            }
        }

        public static string FullTitle(this LearningStage stage)
        {
            switch (stage)
            {
                case LearningStage.Immersion: return "Stage 1 · 盲听预热与语感校准";
                case LearningStage.Dictation: return "Stage 2 · 魔鬼精听与逐词听写";
                case LearningStage.Analysis: return "Stage 3 · 原文精析与连读消盲";
                case LearningStage.Recitation: return "Stage 4 · 脱稿背诵与原速同步";
                case LearningStage.Retelling: return "Stage 5 · 破壳输出与同义转述";
                default: return stage.ToString();
            }
        }

        public static string MethodPrinciple(this LearningStage stage)
        {
            switch (stage)
            {
                case LearningStage.Immersion:
                    return "不看任何文字盲听 2–3 遍，捕捉英音节奏、重弱读起伏与叙事主线，带着问题建立宏观语境。";
                case LearningStage.Dictation:
                    return "单句循环精听，用语音或手柄写下每个词，精准暴露连读弱读盲区。";
                case LearningStage.Analysis:
                    return "逐句核对原文，拆解长难句结构、失爆连读规律与核心词搭，不留语法死角。";
                case LearningStage.Recitation:
                    return "从骨架提示过渡到完全脱稿，紧贴原音频语速同步背诵，重塑口腔肌肉记忆。";
                case LearningStage.Retelling:
                    return "抛开原文原句，依据核心语义锚点用自己的词汇句式完成复述输出。";
                default: return string.Empty;
            }
        }
    }

    public sealed class LessonCollection
    {
        public string Id = Guid.NewGuid().ToString("N");
        public string Name = string.Empty;
        public DateTime CreatedAt = DateTime.UtcNow;
    }

    public enum AlignmentMethod
    {
        Speech,
        Transcript,
        Lrc,
        Estimated
    }

    public sealed class AlignmentInfo
    {
        public AlignmentMethod Method = AlignmentMethod.Lrc;
        public double Coverage;
        public double? MedianShift;
        public string Note;
        public DateTime Date = DateTime.UtcNow;
    }

    public sealed class AnalysisInfo
    {
        public string Provider = string.Empty;
        public string Model = string.Empty;
        public int Level = 2;
        public int TextFixes;
        public DateTime Date = DateTime.UtcNow;
    }

    public sealed class Lesson
    {
        public string Id = Guid.NewGuid().ToString("N");
        public string CollectionID = string.Empty;
        public int Order;
        public string Title = string.Empty;
        public string Subtitle = string.Empty;
        public double Duration;
        public int WordCount;
        public int NativeWPM = 120;
        public string GuidingQuestion;
        public string AudioFilename = string.Empty;
        public List<LessonSentence> Sentences = new List<LessonSentence>();
        public List<KeyExpression> KeyExpressions = new List<KeyExpression>();
        public List<Collocation> Collocations = new List<Collocation>();
        public List<string> RetellingAnchors = new List<string>();
        public DateTime CreatedAt = DateTime.UtcNow;
        public AlignmentInfo Alignment;
        public AnalysisInfo Analysis;
        public string NumberLabel;

        public IEnumerable<LessonSentence> ContentSentences
        {
            get
            {
                var body = Sentences.Where(s => !s.IsPreamble).ToList();
                return body.Count > 0 ? body : Sentences;
            }
        }

        public bool HasStudyNotes => Analysis != null;

        public string FormattedDuration
        {
            get
            {
                int total = (int)Math.Round(Duration);
                return $"{total / 60}:{total % 60:D2}";
            }
        }
    }

    public sealed class LessonSentence
    {
        public string Id = Guid.NewGuid().ToString("N");
        public int Index;
        public double StartTime;
        public double EndTime;
        public string Text = string.Empty;
        public bool IsPreamble;
        public List<string> LiaisonHints = new List<string>();
        public string GrammarNote;
        public SentenceNotes Notes;

        public double ClipDuration => Math.Max(1.2, EndTime - StartTime);
    }

    public sealed class KeyExpression
    {
        public string Term = string.Empty;
        public string Pos = string.Empty;
        public string Phonetic = string.Empty;
        public string Meaning = string.Empty;
    }

    public sealed class SentenceNotes
    {
        public string Translation = string.Empty;
        public string Structure = string.Empty;
        public List<string> Points = new List<string>();
        public List<string> Speech = new List<string>();
    }

    public sealed class Collocation
    {
        public string Phrase = string.Empty;
        public string Ipa = string.Empty;
        public string Category = string.Empty;
        public string Meaning = string.Empty;
        public string Usage = string.Empty;
        public string SentenceID = string.Empty;
    }

    public sealed class LessonProgress
    {
        public string LessonID = string.Empty;
        public int BlindListenPasses;
        public int ComprehensionLevel; // 0: unset, 1: ~35%, 2: ~65%, 3: 85%+
        public HashSet<LearningStage> CompletedStages = new HashSet<LearningStage>();
        public HashSet<string> DictatedSentenceIDs = new HashSet<string>();
        public List<string> MissedWords = new List<string>();
        public double BestDictationAccuracy;
        public int RecitationPasses;
        public double BestRecitationSpeedRatio;
        public string RetellingDraft = string.Empty;
        public int BestRetellingScore;
        public DateTime LastStudiedAt = DateTime.UtcNow;

        public double MasteryPercentage => CompletedStages.Count / (double)LearningStageExtensions.All.Length;
        public bool IsMasteredPiece => CompletedStages.Count == LearningStageExtensions.All.Length;
    }

    public sealed class DailyActivityLog
    {
        public string DateKey = string.Empty; // yyyy-MM-dd
        public int TotalSeconds;
        public Dictionary<string, int> StageSeconds = new Dictionary<string, int>();
        public int SentencesDictated;
        public int RecitationCount;
        public int RetellingCount;
        public HashSet<string> LessonsStudied = new HashSet<string>();

        public int TotalMinutes => (int)Math.Ceiling(TotalSeconds / 60.0);

        public int IntensityLevel
        {
            get
            {
                if (TotalSeconds <= 0 && SentencesDictated == 0) return 0;
                double score = TotalSeconds / 60.0 + SentencesDictated * 0.8 + (RecitationCount * 3 + RetellingCount * 5);
                if (score < 8) return 1;
                if (score < 20) return 2;
                if (score < 40) return 3;
                return 4;
            }
        }
    }
}
