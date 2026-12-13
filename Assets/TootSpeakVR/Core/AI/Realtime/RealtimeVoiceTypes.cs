using System;
using System.Collections.Generic;
using TootSpeak.Core.Models;

namespace TootSpeak.Core.AI.Realtime
{
    public enum RealtimeProviderKind
    {
        OpenAI,
        QwenOmni,
        DoubaoArk
    }

    public sealed class RealtimeVoiceConfig
    {
        public RealtimeProviderKind Provider = RealtimeProviderKind.QwenOmni;
        public string ApiKey = string.Empty;
        public string Model = string.Empty;
        public string CustomWebSocketUrl = string.Empty;
        public string Voice = "alloy";
        public string LearnerLevel = "A2-B1";
        public string TargetAccent = "British RP";
        public bool EnableInputTranscription = true;

        public string ResolveWebSocketUrl()
        {
            if (!string.IsNullOrWhiteSpace(CustomWebSocketUrl)) return CustomWebSocketUrl;
            switch (Provider)
            {
                case RealtimeProviderKind.OpenAI:
                    return $"wss://api.openai.com/v1/realtime?model={(string.IsNullOrEmpty(Model) ? "gpt-realtime" : Model)}";
                case RealtimeProviderKind.QwenOmni:
                    return $"wss://dashscope.aliyuncs.com/api-ws/v1/realtime?model={(string.IsNullOrEmpty(Model) ? "qwen3-omni-flash-realtime" : Model)}";
                case RealtimeProviderKind.DoubaoArk:
                    return $"wss://ark.cn-beijing.volces.com/api/v3/realtime?model={Model}";
                default: throw new ArgumentOutOfRangeException();
            }
        }

        /// <summary>
        /// OpenAI Realtime expects 24 kHz PCM16 input; Qwen Omni accepts 16 kHz PCM16 input (24 kHz output).
        /// </summary>
        public int InputSampleRate => Provider == RealtimeProviderKind.OpenAI ? 24000 : 16000;
        public int OutputSampleRate => 24000;

        public static string BuildTutorInstructions(LearningStage stage, Lesson lesson, int focusedSentenceIndex = -1, string customContext = "")
        {
            string lessonBlock = lesson == null
                ? "No lesson selected yet. Greet the learner warmly and help them pick a lesson or start a free English conversation."
                : $"Lesson title: {lesson.Title} ({lesson.Subtitle}). Native pace: {lesson.NativeWPM} WPM. Guiding question: {lesson.GuidingQuestion}";

            string stageBlock = stage switch
            {
                LearningStage.Immersion => "Stage 1 (Immersion): Encourage the learner to listen for the main idea without reading subtitles. Ask the guiding question and give brief oral hints only if they struggle.",
                LearningStage.Dictation => "Stage 2 (Dictation): Play or read one sentence at a time. After the learner repeats or dictates it, point out missed weak forms (articles, prepositions, auxiliaries) and liaison/elision in a supportive tone.",
                LearningStage.Analysis => "Stage 3 (Analysis): Explain sentence structure, collocations and British connected-speech phenomena (linking, weak forms, assimilation) concisely in Chinese with English examples.",
                LearningStage.Recitation => "Stage 4 (Recitation): Act as a recitation coach. Give a short lead-in or first word if the learner pauses for more than 3 seconds (背诵提醒). Check word order, grammar and fluency; correct gently without interrupting mid-sentence unless needed.",
                LearningStage.Retelling => "Stage 5 (Retelling): Listen to the learner's paraphrase based on the retelling anchors. Do NOT let them copy the original verbatim. Give 2 specific corrections and 1 natural alternative expression.",
                _ => "Be a friendly English speaking partner."
            };

            string sentenceBlock = "";
            if (lesson != null && focusedSentenceIndex >= 0)
            {
                var body = new List<LessonSentence>(lesson.ContentSentences);
                if (focusedSentenceIndex < body.Count)
                    sentenceBlock = $"Current focused sentence #{focusedSentenceIndex + 1}: \"{body[focusedSentenceIndex].Text}\"";
            }

            return
                "You are TOOT-01, an encouraging, patient English speaking coach inside a Quest 3 VR classroom, ported from the Toot Speak 5-stage method. " +
                "The learner is a native Chinese speaker. Keep spoken replies concise (1–3 sentences), natural, and at a clear pace. " +
                $"Target accent model: {TargetAccent}. Learner level: {LearnerLevel}. " +
                "When correcting errors: first acknowledge what was good, then quote the exact wrong phrase and give the corrected version plus a 1-line Chinese explanation if helpful. " +
                $"{lessonBlock}\n{stageBlock}\n{sentenceBlock}\n{customContext}";
        }
    }

    public enum RealtimeConnectionState
    {
        Disconnected,
        Connecting,
        Connected,
        Reconnecting,
        Error
    }

    public enum RobotVoiceCue
    {
        Idle,
        Connecting,
        Listening,
        Thinking,
        Speaking,
        Correcting,
        Celebrating
    }

    public sealed class RealtimeVoiceEventArgs : EventArgs
    {
        public RealtimeConnectionState? State;
        public RobotVoiceCue? Cue;
        public string UserTranscript;
        public string AssistantTranscriptDelta;
        public string AssistantTranscriptDone;
        public byte[] AudioPcm16;
        public float AudioAmplitude;
        public string ErrorMessage;
        public string RawEventType;
    }
}
