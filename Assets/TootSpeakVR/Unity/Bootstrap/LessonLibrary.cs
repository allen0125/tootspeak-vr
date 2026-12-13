using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TootSpeak.Core.Import;
using TootSpeak.Core.Models;

namespace TootSpeak.VR.Unity.Bootstrap
{
    /// <summary>
    /// Stores imported .tootpack lessons under Application.persistentDataPath/Library so
    /// re-importing a pack from the iOS app keeps lesson IDs and learner progress intact.
    /// </summary>
    public sealed class LessonLibrary
    {
        private readonly string _root = Path.Combine(UnityEngine.Application.persistentDataPath, "Library");

        public List<Lesson> LoadAll()
        {
            var lessons = new List<Lesson>();
            if (!Directory.Exists(_root)) return lessons;
            foreach (string dir in Directory.GetDirectories(_root, "lesson_*"))
            {
                string jsonPath = Path.Combine(dir, "lesson.json");
                if (File.Exists(jsonPath))
                    lessons.AddRange(LoadFromJson(File.ReadAllBytes(jsonPath)));
            }
            return lessons.OrderBy(l => l.Order).ToList();
        }

        public void ImportPack(string packPath)
        {
            string staging = Path.Combine(UnityEngine.Application.persistentDataPath, "ImportStaging");
            var contents = CoursePack.Read(packPath, staging);
            foreach (var entry in contents.Entries)
            {
                string dest = Path.Combine(_root, $"lesson_{entry.LessonId}");
                Directory.CreateDirectory(dest);
                File.WriteAllBytes(Path.Combine(dest, "lesson.json"), entry.LessonJson);
                File.WriteAllBytes(Path.Combine(dest, entry.AudioFilename), entry.AudioBytes);
            }
        }

        private static IEnumerable<Lesson> LoadFromJson(byte[] utf8)
        {
            var root = TootSpeak.Core.Json.SimpleJson.ParseObject(System.Text.Encoding.UTF8.GetString(utf8));
            var lesson = new Lesson
            {
                Id = GetStr(root, "id"),
                CollectionID = GetStr(root, "collectionID"),
                Title = GetStr(root, "title"),
                Subtitle = GetStr(root, "subtitle"),
                AudioFilename = GetStr(root, "audioFilename"),
                GuidingQuestion = GetStr(root, "guidingQuestion"),
                Order = GetInt(root, "order"),
                Duration = GetDouble(root, "duration"),
                NativeWPM = GetInt(root, "nativeWPM", 120)
            };
            if (root.TryGetValue("sentences", out var s) && s is List<object> list)
            {
                int idx = 0;
                foreach (var item in list.OfType<Dictionary<string, object>>())
                {
                    var sentence = new LessonSentence
                    {
                        Id = GetStr(item, "id"),
                        Index = idx++,
                        Text = GetStr(item, "text"),
                        StartTime = GetDouble(item, "startTime"),
                        EndTime = GetDouble(item, "endTime"),
                        IsPreamble = item.TryGetValue("isPreamble", out var p) && p is bool b && b
                    };
                    if (item.TryGetValue("notes", out var n) && n is Dictionary<string, object> notes)
                    {
                        sentence.Notes = new SentenceNotes
                        {
                            Translation = GetStr(notes, "translation"),
                            Structure = GetStr(notes, "structure")
                        };
                    }
                    lesson.Sentences.Add(sentence);
                }
            }
            return new[] { lesson };
        }

        private static string GetStr(Dictionary<string, object> d, string k, string def = "") =>
            d.TryGetValue(k, out var v) ? v as string ?? def : def;
        private static int GetInt(Dictionary<string, object> d, string k, int def = 0) =>
            d.TryGetValue(k, out var v) ? Convert.ToInt32(v) : def;
        private static double GetDouble(Dictionary<string, object> d, string k, double def = 0) =>
            d.TryGetValue(k, out var v) ? Convert.ToDouble(v) : def;

        /// <summary>Built-in demo lesson so the Quest 3 build is immediately playable without sideloading.</summary>
        public static Lesson CreateSampleLesson()
        {
            var lesson = new Lesson
            {
                Id = "sample-rainy-morning",
                CollectionID = "street-corner-english",
                Order = 1,
                Title = "A Rainy Morning",
                Subtitle = "街角英语 · 雨天早晨",
                Duration = 19.0,
                NativeWPM = 118,
                GuidingQuestion = "Why did the two people miss the bus, and what did they decide to do instead?",
                AudioFilename = "audio.mp3"
            };
            string[] lines =
            {
                "The rain had just stopped when Maya reached the corner of Fifth Street.",
                "She checked her watch and realized that the number 42 bus had already left.",
                "\"We can walk to the next stop,\" said Tom, opening his old blue umbrella.",
                "They hurried down the wet pavement, laughing at their splashed shoes.",
                "Although they missed the bus, the unexpected walk turned into a lovely morning."
            };
            for (int i = 0; i < lines.Length; i++)
            {
                lesson.Sentences.Add(new LessonSentence
                {
                    Index = i,
                    StartTime = i * 3.8,
                    EndTime = (i + 1) * 3.8,
                    Text = lines[i],
                    Notes = new SentenceNotes
                    {
                        Translation = new[]
                        {
                            "玛雅走到第五街街角时，雨刚刚停。",
                            "她看了看手表，意识到42路公交车已经开走了。",
                            "“我们可以走到下一站，”汤姆说着，撑开了他那把旧的蓝伞。",
                            "他们沿着湿漉漉的人行道快步走着，笑着看彼此溅湿的鞋子。",
                            "虽然错过了公交车，但这次意外的散步却让那个早晨变得格外美好。"
                        }[i],
                        Structure = "过去完成时 (had stopped) 表示发生在主句动作之前的背景。",
                        Speech = { "连读：reached‿the，the 弱读 /ðə/" }
                    }
                });
            }
            lesson.RetellingAnchors.Add("开篇背景 (Setting)：rain / stopped / corner of Fifth Street");
            lesson.RetellingAnchors.Add("核心推进 (Development)：checked watch / missed bus 42 / blue umbrella");
            lesson.RetellingAnchors.Add("结局/观点 (Resolution)：walked / laughed / lovely morning");
            return lesson;
        }
    }
}
