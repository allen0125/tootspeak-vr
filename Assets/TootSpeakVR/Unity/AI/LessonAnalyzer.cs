using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using UnityEngine.Networking;
using TootSpeak.Core.AI;
using TootSpeak.Core.Json;
using TootSpeak.Core.Models;

namespace TootSpeak.VR.Unity.AI
{
    /// <summary>
    /// Calls any OpenAI-compatible /chat/completions endpoint from Unity to generate
    /// the 5-stage study notes (overview + per-sentence translation/structure/speech cues).
    /// Ported from TootSpeak/Services/AI/LessonAnalyzer.swift.
    /// </summary>
    public static class LessonAnalyzer
    {
        public static async Task<bool> AnalyzeAsync(Lesson lesson, string baseUrl, string apiKey, string model, int level = 2)
        {
            string url = baseUrl.TrimEnd('/') + "/chat/completions";
            var overview = await PostChatAsync(url, apiKey, model, AnalysisPrompts.OverviewSystem,
                AnalysisPrompts.OverviewUser(lesson.Title, lesson.Sentences));
            if (overview == null) return false;

            if (overview.TryGetValue("title_translation", out var tt) && tt is string titleTr)
                lesson.Subtitle = titleTr;
            if (overview.TryGetValue("guiding_question", out var gq) && gq is string q && !string.IsNullOrEmpty(q))
                lesson.GuidingQuestion = q;
            if (overview.TryGetValue("retelling_anchors", out var ra) && ra is List<object> anchors)
                lesson.RetellingAnchors = anchors.Select(a => a as string).Where(s => !string.IsNullOrEmpty(s)).ToList();
            if (overview.TryGetValue("collocations", out var col) && col is List<object> colList)
            {
                lesson.Collocations = colList.OfType<Dictionary<string, object>>().Select(c => new Collocation
                {
                    Phrase = GetStr(c, "phrase"),
                    Ipa = GetStr(c, "ipa"),
                    Category = GetStr(c, "category"),
                    Meaning = GetStr(c, "meaning"),
                    Usage = GetStr(c, "usage"),
                    SentenceID = GetStr(c, "sentence_id")
                }).ToList();
            }

            var body = lesson.ContentSentences.ToList();
            var notes = await PostChatAsync(url, apiKey, model, AnalysisPrompts.NotesSystem(level),
                AnalysisPrompts.NotesUser(lesson.Sentences, body.Select(s => s.Id)));
            if (notes != null && notes.TryGetValue("sentences", out var sn) && sn is List<object> snList)
            {
                var byId = snList.OfType<Dictionary<string, object>>().ToDictionary(x => GetStr(x, "id"));
                foreach (var sentence in body)
                {
                    if (!byId.TryGetValue(sentence.Id, out var n)) continue;
                    sentence.Notes = new SentenceNotes
                    {
                        Translation = GetStr(n, "translation"),
                        Structure = GetStr(n, "structure"),
                        Points = n.TryGetValue("points", out var p) && p is List<object> pl ? pl.Select(x => x as string).Where(x => x != null).ToList() : new List<string>(),
                        Speech = n.TryGetValue("speech", out var sp) && sp is List<object> sl ? sl.Select(x => x as string).Where(x => x != null).ToList() : new List<string>()
                    };
                }
            }

            lesson.Analysis = new AnalysisInfo { Provider = baseUrl, Model = model, Level = level };
            return true;
        }

        private static async Task<Dictionary<string, object>> PostChatAsync(string url, string apiKey, string model, string system, string user)
        {
            var payload = new Dictionary<string, object>
            {
                ["model"] = model,
                ["messages"] = new List<object>
                {
                    new Dictionary<string, object> { ["role"] = "system", ["content"] = system },
                    new Dictionary<string, object> { ["role"] = "user", ["content"] = user }
                },
                ["response_format"] = new Dictionary<string, object> { ["type"] = "json_object" }
            };
            byte[] bodyRaw = Encoding.UTF8.GetBytes(SimpleJson.Stringify(payload));
            using var req = new UnityWebRequest(url, "POST");
            req.uploadHandler = new UploadHandlerRaw(bodyRaw);
            req.downloadHandler = new DownloadHandlerBuffer();
            req.SetRequestHeader("Content-Type", "application/json");
            if (!string.IsNullOrEmpty(apiKey)) req.SetRequestHeader("Authorization", $"Bearer {apiKey}");
            req.timeout = 60;

            var tcs = new TaskCompletionSource<bool>();
            req.SendWebRequest().completed += _ => tcs.SetResult(req.result == UnityWebRequest.Result.Success);
            if (!await tcs.Task) return null;

            try
            {
                var root = SimpleJson.ParseObject(req.downloadHandler.text);
                var choices = root["choices"] as List<object>;
                var message = (choices[0] as Dictionary<string, object>)["message"] as Dictionary<string, object>;
                string content = message["content"] as string;
                return SimpleJson.ParseObject(content);
            }
            catch { return null; }
        }

        private static string GetStr(Dictionary<string, object> d, string k) =>
            d.TryGetValue(k, out var v) ? v as string ?? string.Empty : string.Empty;
    }
}
