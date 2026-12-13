using System;
using System.Collections.Generic;
using System.Linq;

namespace TootSpeak.Core.Models
{
    public enum DictationTokenKind
    {
        Exact,
        NearMiss,
        MissedWeakForm,
        MissedContent
    }

    public struct DictationToken
    {
        public DictationTokenKind Kind;
        public string Expected;
        public string Typed;

        public DictationToken(DictationTokenKind kind, string expected, string typed = null)
        {
            Kind = kind;
            Expected = expected;
            Typed = typed;
        }
    }

    public sealed class DictationEvaluation
    {
        public List<DictationToken> Tokens = new List<DictationToken>();
        public double Accuracy;
        public List<string> MissedWeakWords = new List<string>();
        public List<string> MissedContentWords = new List<string>();
        public string Encouragement =>
            Accuracy >= 0.9 ? "太棒了！连读弱读都抓得很准！" :
            Accuracy >= 0.65 ? "不错，注意玫瑰色标出的弱读虚词，再跟读一遍！" :
            "别灰心，先听原音第 1 句的节奏，我们再试一次。";
    }

    /// <summary>
    /// Word-level dictation comparison ported from TootSpeak/Models/LessonModels.swift.
    /// Uses a 3-word lookahead window, contraction expansion, and Levenshtein near-miss tolerance.
    /// </summary>
    public static class DictationDiffEngine
    {
        private static readonly HashSet<string> WeakFunctionWords = new HashSet<string>(StringComparer.Ordinal)
        {
            "a", "an", "the", "to", "of", "in", "on", "at", "for", "from", "by", "with",
            "as", "and", "or", "but", "is", "am", "are", "was", "were", "be", "been",
            "have", "has", "had", "do", "does", "did", "can", "could", "will", "would",
            "it", "him", "her", "them", "us", "his", "your", "my", "our", "their", "that"
        };

        private static readonly Dictionary<string, string> Contractions = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["don't"] = "do not", ["doesn't"] = "does not", ["didn't"] = "did not",
            ["can't"] = "cannot", ["couldn't"] = "could not", ["won't"] = "will not",
            ["wouldn't"] = "would not", ["isn't"] = "is not", ["aren't"] = "are not",
            ["wasn't"] = "was not", ["weren't"] = "were not", ["haven't"] = "have not",
            ["hasn't"] = "has not", ["hadn't"] = "had not", ["i'm"] = "i am",
            ["you're"] = "you are", ["he's"] = "he is", ["she's"] = "she is",
            ["it's"] = "it is", ["we're"] = "we are", ["they're"] = "they are",
            ["i've"] = "i have", ["i'd"] = "i would", ["i'll"] = "i will",
            ["where's"] = "where is", ["what's"] = "what is", ["that's"] = "that is",
            ["there's"] = "there is"
        };

        public static string Normalize(string word)
        {
            if (string.IsNullOrEmpty(word)) return string.Empty;
            var span = word.Replace('’', '\'').ToLowerInvariant();
            int start = 0;
            while (start < span.Length && !char.IsLetterOrDigit(span[start])) start++;
            int end = span.Length - 1;
            while (end >= start && !char.IsLetterOrDigit(span[end])) end--;
            if (end < start) return string.Empty;
            return span.Substring(start, end - start + 1).Replace(",", string.Empty);
        }

        public static DictationEvaluation Evaluate(string expectedSentence, string userTyped)
        {
            var expectedRaw = Tokenize(expectedSentence);
            var typedNorms = Tokenize(userTyped).Select(Normalize).Where(t => t.Length > 0).ToList();
            var result = new DictationEvaluation();
            if (expectedRaw.Count == 0)
            {
                result.Accuracy = 1.0;
                return result;
            }

            int tIdx = 0;
            double scoreSum = 0;
            var weakMissed = new HashSet<string>(StringComparer.Ordinal);
            var contentMissed = new HashSet<string>(StringComparer.Ordinal);

            foreach (string expWord in expectedRaw)
            {
                string expNorm = Normalize(expWord);
                string expandedExp = ExpandContraction(expNorm);
                // Voice dictation often expands a contraction into two words ("don't" -> "do not").
                if (expandedExp.Contains(" ") && tIdx < typedNorms.Count)
                {
                    string[] parts = expandedExp.Split(' ');
                    if (tIdx + parts.Length <= typedNorms.Count &&
                        string.Join(" ", typedNorms.Skip(tIdx).Take(parts.Length)) == expandedExp)
                    {
                        result.Tokens.Add(new DictationToken(DictationTokenKind.Exact, expWord, string.Join(" ", parts)));
                        scoreSum += 1.0;
                        tIdx += parts.Length;
                        continue;
                    }
                }

                int? matchedOffset = null;
                bool isExact = false;
                int window = Math.Min(3, Math.Max(0, typedNorms.Count - tIdx));

                for (int offset = 0; offset < window; offset++)
                {
                    string candidate = typedNorms[tIdx + offset];
                    if (candidate == expNorm || candidate.Replace("'", "") == expNorm.Replace("'", "")
                        || ExpandContraction(candidate) == ExpandContraction(expNorm))
                    {
                        matchedOffset = offset;
                        isExact = true;
                        break;
                    }
                    if (expNorm.Length >= 4 && Levenshtein(candidate, expNorm) <= 1)
                    {
                        matchedOffset = offset;
                        isExact = false;
                        break;
                    }
                }

                if (matchedOffset.HasValue)
                {
                    string usedTyped = typedNorms[tIdx + matchedOffset.Value];
                    tIdx += matchedOffset.Value + 1;
                    if (isExact)
                    {
                        result.Tokens.Add(new DictationToken(DictationTokenKind.Exact, expWord, usedTyped));
                        scoreSum += 1.0;
                    }
                    else
                    {
                        result.Tokens.Add(new DictationToken(DictationTokenKind.NearMiss, expWord, usedTyped));
                        scoreSum += 0.65;
                    }
                }
                else if (WeakFunctionWords.Contains(expNorm))
                {
                    result.Tokens.Add(new DictationToken(DictationTokenKind.MissedWeakForm, expWord));
                    weakMissed.Add(expNorm);
                }
                else
                {
                    result.Tokens.Add(new DictationToken(DictationTokenKind.MissedContent, expWord));
                    contentMissed.Add(expNorm);
                }
            }

            result.Accuracy = Math.Min(1.0, Math.Max(0.0, scoreSum / expectedRaw.Count));
            result.MissedWeakWords = weakMissed.OrderBy(w => w, StringComparer.Ordinal).ToList();
            result.MissedContentWords = contentMissed.OrderBy(w => w, StringComparer.Ordinal).ToList();
            return result;
        }

        private static List<string> Tokenize(string sentence) =>
            string.IsNullOrEmpty(sentence)
                ? new List<string>()
                : sentence.Split((char[])null, StringSplitOptions.RemoveEmptyEntries)
                    .Where(w => Normalize(w).Length > 0)
                    .ToList();

        private static string ExpandContraction(string s) => Contractions.TryGetValue(s, out string expanded) ? expanded : s;

        private static int Levenshtein(string aStr, string bStr)
        {
            if (aStr.Length == 0) return bStr.Length;
            if (bStr.Length == 0) return aStr.Length;
            var prev = new int[bStr.Length + 1];
            var curr = new int[bStr.Length + 1];
            for (int j = 0; j <= bStr.Length; j++) prev[j] = j;

            for (int i = 1; i <= aStr.Length; i++)
            {
                curr[0] = i;
                for (int j = 1; j <= bStr.Length; j++)
                {
                    int cost = aStr[i - 1] == bStr[j - 1] ? 0 : 1;
                    curr[j] = Math.Min(Math.Min(curr[j - 1] + 1, prev[j] + 1), prev[j - 1] + cost);
                }
                (prev, curr) = (curr, prev);
            }
            return prev[bStr.Length];
        }
    }
}
