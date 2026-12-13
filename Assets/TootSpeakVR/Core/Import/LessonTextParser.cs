using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace TootSpeak.Core.Import
{
    public struct ParsedLine
    {
        public double? Time;
        public string Text;

        public ParsedLine(double? time, string text)
        {
            Time = time;
            Text = text;
        }
    }

    public sealed class ParsedTranscript
    {
        public string Title;
        public List<ParsedLine> Lines = new List<ParsedLine>();
        public bool HasTimestamps => Lines.Any(l => l.Time.HasValue);
    }

    /// <summary>
    /// LRC and plain-text transcript parser ported from toot-speak's LessonTextParser.swift.
    /// </summary>
    public static class LessonTextParser
    {
        private static readonly Regex TagRegex = new Regex(@"\[(\d{1,3}):(\d{1,2}(?:[.:]\d{1,3})?)\]", RegexOptions.Compiled);
        private static readonly Regex MetaRegex = new Regex(@"^\[(ti|ar|al|by|offset|re|ve|length):(.*)\]$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex LrcStartRegex = new Regex(@"(^|\n)\s*\[\d{1,3}:\d{1,2}(?:[.:]\d{1,3})?\]", RegexOptions.Compiled);
        private static readonly HashSet<string> Abbreviations = new HashSet<string>(StringComparer.Ordinal)
        {
            "mr.", "mrs.", "ms.", "dr.", "st.", "no.", "e.g.", "i.e.", "etc.", "vs."
        };

        static LessonTextParser()
        {
            // Registers GB18030 / GB2312 on .NET Standard / IL2CPP when available.
            try { Encoding.RegisterProvider(CodePagesEncodingProvider.Instance); } catch { }
        }

        public static string Decode(byte[] data)
        {
            if (data == null || data.Length == 0) return string.Empty;
            if (data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF)
                return Encoding.UTF8.GetString(data, 3, data.Length - 3);
            if ((data[0] == 0xFF && data[1] == 0xFE) || (data[0] == 0xFE && data[1] == 0xFF))
                return Encoding.Unicode.GetString(data);
            try { return new UTF8Encoding(false, true).GetString(data); }
            catch (DecoderFallbackException)
            {
                try { return Encoding.GetEncoding("GB18030").GetString(data); }
                catch { return Encoding.UTF8.GetString(data); }
            }
        }

        public static ParsedTranscript Parse(string raw, string fileExtension)
        {
            bool looksLikeLrc = string.Equals(fileExtension, "lrc", StringComparison.OrdinalIgnoreCase)
                                || LrcStartRegex.IsMatch(raw);
            return looksLikeLrc ? ParseLrc(raw) : ParsePlainText(raw);
        }

        public static ParsedTranscript ParseLrc(string raw)
        {
            string title = null;
            var lines = new List<ParsedLine>();
            foreach (string rawLine in raw.Split('\n'))
            {
                string line = rawLine.Trim();
                if (line.Length == 0) continue;
                var meta = MetaRegex.Match(line);
                if (meta.Success)
                {
                    if (string.Equals(meta.Groups[1].Value, "ti", StringComparison.OrdinalIgnoreCase))
                    {
                        string t = meta.Groups[2].Value.Trim();
                        if (t.Length > 0) title = t;
                    }
                    continue;
                }
                var matches = TagRegex.Matches(line);
                if (matches.Count == 0) continue;
                var last = matches[matches.Count - 1];
                string body = Clean(line.Substring(last.Index + last.Length));
                if (!IsStudyText(body)) continue;
                foreach (Match m in matches)
                {
                    double mins = double.Parse(m.Groups[1].Value);
                    double secs = double.Parse(m.Groups[2].Value.Replace(':', '.'));
                    lines.Add(new ParsedLine(mins * 60 + secs, body));
                }
            }
            lines.Sort((a, b) => (a.Time ?? 0).CompareTo(b.Time ?? 0));
            return new ParsedTranscript { Title = title, Lines = lines };
        }

        public static ParsedTranscript ParsePlainText(string raw)
        {
            var lines = new List<ParsedLine>();
            foreach (string rawLine in raw.Split('\n'))
            {
                string paragraph = Clean(rawLine);
                if (!IsStudyText(paragraph)) continue;
                foreach (string sentence in SplitSentences(paragraph))
                    lines.Add(new ParsedLine(null, sentence));
            }
            return new ParsedTranscript { Lines = lines };
        }

        public static List<string> SplitSentences(string text)
        {
            var words = text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            var result = new List<string>();
            if (words.Length <= 25) { result.Add(text); return result; }
            var current = new List<string>();
            for (int i = 0; i < words.Length; i++)
            {
                string w = words[i];
                current.Add(w);
                string next = i + 1 < words.Length ? words[i + 1] : string.Empty;
                bool endsSentence = Regex.IsMatch(w, @"[.?!]['""”’)]*$")
                                    && !Abbreviations.Contains(w.ToLowerInvariant())
                                    && (next.Length == 0 || char.IsUpper(next[0]) || next[0] == '\'' || next[0] == '"');
                if (endsSentence)
                {
                    result.Add(string.Join(" ", current));
                    current.Clear();
                }
            }
            if (current.Count > 0) result.Add(string.Join(" ", current));
            return result;
        }

        public static bool IsStudyText(string text)
        {
            if (string.IsNullOrEmpty(text) || !Regex.IsMatch(text, "[A-Za-z]")) return false;
            string lower = text.ToLowerInvariant();
            return !lower.Contains("http://") && !lower.Contains("https://") && !lower.Contains("www.");
        }

        public static string Clean(string text)
        {
            string t = (text ?? string.Empty).Trim();
            var cjk = Regex.Match(t, @"[\u4E00-\u9FFF\u3000-\u303F\uFF00-\uFFEF]");
            if (cjk.Success && Regex.IsMatch(t.Substring(0, cjk.Index), "[A-Za-z]{2,}"))
                t = t.Substring(0, cjk.Index);

            t = Regex.Replace(t, @"(\d),\s+(\d{3})", "$1,$2");
            t = Regex.Replace(t, @"\b(Mr|Mrs|Ms|Dr|St)\.(?=[A-Z])", "$1. ");
            t = Regex.Replace(t, @"(?<=[A-Za-z]):(?=['A-Za-z])", ": ");
            t = Regex.Replace(t, @"(?<=\S)\s+([?!,;])", "$1");
            t = Regex.Replace(t, @"\s*--\s*", " — ");
            t = t.Replace('\uFFE1', '£').Replace('\u2018', '\'').Replace('\u2019', '\'');
            t = Regex.Replace(t, @"\s+", " ");
            return t.Trim();
        }
    }
}
