using System.IO;
using System.Text;
using NUnit.Framework;
using TootSpeak.Core.AI.Realtime;
using TootSpeak.Core.Import;
using TootSpeak.Core.Json;
using TootSpeak.Core.Models;

namespace TootSpeak.Tests
{
    public class CoreEngineTests
    {
        [Test]
        public void DictationDiff_FlagsMissedWeakFormsInRoseQuartz()
        {
            var eval = DictationDiffEngine.Evaluate("We can walk to the next stop", "We can walk the next stop");
            Assert.AreEqual(0.857, eval.Accuracy, 0.01);
            Assert.Contains("to", eval.MissedWeakWords);
            Assert.AreEqual(7, eval.Tokens.Count);
            Assert.AreEqual(DictationTokenKind.MissedWeakForm, eval.Tokens[3].Kind);
        }

        [Test]
        public void DictationDiff_ExpandsContractionsAndToleratesOneTypo()
        {
            var eval = DictationDiffEngine.Evaluate("I don't think it's raining", "I do not think its raining");
            Assert.AreEqual(1.0, eval.Accuracy, 0.001);

            var typo = DictationDiffEngine.Evaluate("Because it was raining", "Becaus it was raining");
            Assert.AreEqual(DictationTokenKind.NearMiss, typo.Tokens[0].Kind);
        }

        [Test]
        public void LrcParser_StripsBilingualChineseAndKeepsMultiTimestamps()
        {
            var parsed = LessonTextParser.Parse("[ti:A Rainy Morning]\n[00:01.00][00:10.00]The rain stopped. 雨停了。\n[00:04.50]We walked on.", "lrc");
            Assert.AreEqual("A Rainy Morning", parsed.Title);
            Assert.AreEqual(3, parsed.Lines.Count);
            Assert.AreEqual("The rain stopped.", parsed.Lines[0].Text);
            Assert.AreEqual(4.5, parsed.Lines[1].Time);
            Assert.AreEqual(10.0, parsed.Lines[2].Time);
        }

        [Test]
        public void CoursePack_RoundTripsUstarArchiveAndValidatesPaths()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "tootspeak_test_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                string packPath = Path.Combine(tempDir, "sample.tootpack");
                var manifest = new CoursePackManifest { CollectionId = "c1", CollectionName = "Street Corner", Lessons = { "l1" } };
                var entry = new CoursePackEntry
                {
                    LessonId = "l1",
                    AudioFilename = "audio.wav",
                    LessonJson = Encoding.UTF8.GetBytes("{\"id\":\"l1\",\"audioFilename\":\"audio.wav\"}"),
                    AudioBytes = new byte[] { 1, 2, 3, 4, 5 }
                };
                CoursePack.Write(packPath, manifest, new[] { entry });
                var read = CoursePack.Read(packPath, Path.Combine(tempDir, "out"));
                Assert.AreEqual("Street Corner", read.Manifest.CollectionName);
                Assert.AreEqual(5, read.Entries[0].AudioBytes.Length);
                Assert.IsFalse(CoursePack.IsAllowedPath("lessons/../evil"));
                Assert.IsFalse(CoursePack.IsAllowedPath("manifest.sh"));
            }
            finally { Directory.Delete(tempDir, true); }
        }

        [Test]
        public void RealtimeSession_BuildsValidSessionUpdateAndMeasuresAmplitude()
        {
            var cfg = new RealtimeVoiceConfig { Provider = RealtimeProviderKind.QwenOmni, ApiKey = "test" };
            string json = RealtimeVoiceSession.BuildSessionUpdate(cfg, "Be a coach");
            var obj = SimpleJson.ParseObject(json);
            Assert.AreEqual("session.update", obj["type"]);
            StringAssert.Contains("dashscope.aliyuncs.com", cfg.ResolveWebSocketUrl());

            var pcm = new byte[] { 0, 0, 0xFF, 0x7F, 0, 0x80, 0, 0 }; // 0, +max, -max, 0
            float amp = RealtimeVoiceSession.ComputePcm16Amplitude(pcm);
            Assert.AreEqual(0.707f, amp, 0.01f);
        }
    }
}
