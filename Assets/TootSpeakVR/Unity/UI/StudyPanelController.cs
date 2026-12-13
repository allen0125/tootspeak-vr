using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using TootSpeak.Core.AI.Realtime;
using TootSpeak.Core.Models;
using TootSpeak.VR.Unity.Robot;

namespace TootSpeak.VR.Unity.UI
{
    /// <summary>
    /// World-space native uGUI study workspace for the 5-stage loop.
    /// Mirrors TootSpeak's LessonStudioView: generous reading area (>70% of viewport),
    /// compact floating bottom capsule, celadon active progress and rose-quartz weak-form cues.
    /// </summary>
    public sealed class StudyPanelController : MonoBehaviour
    {
        public event Action<LearningStage> StageChanged;
        public event Action<int> SentenceNavigation;
        public event Action<float> ComprehensionRated;
        public event Action<bool> LiveVoiceToggled;
        public event Action RealtimeSettingsSaved;

        private Lesson _lesson;
        private LearningStage _stage = LearningStage.Immersion;
        private int _focusedIndex;
        private int _clozeMode; // 0: all, 1: first letters, 2: anchors, 3: blank

        private TextMeshProUGUI _lessonTitle, _lessonSubtitle, _stagePrinciple, _contentText, _secondaryText, _statusText;
        private RectTransform _contentRoot, _settingsModal;
        private readonly List<Button> _stageButtons = new List<Button>();
        private TMP_InputField _apiKeyInput, _baseUrlInput, _modelInput, _voiceInput;
        private Button _voiceToggleBtn;

        public void BuildUI()
        {
            GlassTheme.InitializeFonts();
            var canvasGo = new GameObject("StudyCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            var rt = (RectTransform)canvasGo.transform;
            rt.sizeDelta = new Vector2(1600f, 980f);
            rt.localScale = Vector3.one * 0.00095f; // ~1.52m wide in VR

            var card = GlassTheme.CreatePanel(rt, "GlassCard", new Vector2(1600f, 980f), RobotPalette.GlassTint);
            GlassTheme.Stretch(card);

            // Header: lesson title + Chinese subtitle
            var header = GlassTheme.CreatePanel(rt, "Header", new Vector2(1500f, 90f), new Color(1f, 1f, 1f, 0.04f));
            header.anchoredPosition = new Vector2(0f, 415f);
            _lessonTitle = GlassTheme.CreateText(header, "Title", "TootSpeak VR", 38f, RobotPalette.Paper, FontStyles.Bold);
            GlassTheme.AnchorTop(_lessonTitle.rectTransform, new Vector2(30f, -8f), new Vector2(900f, 48f));
            _lessonSubtitle = GlassTheme.CreateText(header, "Subtitle", "点击右下角麦克风，开始与 TOOT-01 全双工对话", 22f, RobotPalette.Graphite);
            GlassTheme.AnchorTop(_lessonSubtitle.rectTransform, new Vector2(30f, -54f), new Vector2(1000f, 32f));

            // 5-stage segmented tabs
            var tabs = GlassTheme.CreatePanel(rt, "StageTabs", new Vector2(1500f, 64f), new Color(1f, 1f, 1f, 0.03f));
            tabs.anchoredPosition = new Vector2(0f, 330f);
            var hlg = tabs.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 12f;
            hlg.padding = new RectOffset(14, 14, 8, 8);
            hlg.childControlWidth = true;
            hlg.childForceExpandWidth = true;
            hlg.childControlHeight = true;
            foreach (var stage in LearningStageExtensions.All)
            {
                var btn = GlassTheme.CreateButton(tabs, $"{stage.StepIndex()} {stage.ShortTitle()}", new Vector2(270f, 48f),
                    new Color(1f, 1f, 1f, 0.05f), RobotPalette.Paper, 24f);
                var captured = stage;
                btn.onClick.AddListener(() => SetStage(captured));
                _stageButtons.Add(btn);
            }

            // Main reading / study surface
            _contentRoot = GlassTheme.CreatePanel(rt, "Content", new Vector2(1500f, 560f), new Color(0f, 0f, 0f, 0.10f));
            _contentRoot.anchoredPosition = new Vector2(0f, -5f);
            _stagePrinciple = GlassTheme.CreateText(_contentRoot, "Principle", "", 22f, RobotPalette.Celadon);
            GlassTheme.AnchorTop(_stagePrinciple.rectTransform, new Vector2(32f, -18f), new Vector2(1436f, 34f));

            _contentText = GlassTheme.CreateText(_contentRoot, "MainContent", "", 42f, RobotPalette.Paper, FontStyles.Normal);
            GlassTheme.AnchorTop(_contentText.rectTransform, new Vector2(32f, -70f), new Vector2(1436f, 280f));
            _contentText.enableWordWrapping = true;

            _secondaryText = GlassTheme.CreateText(_contentRoot, "SecondaryContent", "", 25f, new Color(0.85f, 0.87f, 0.90f));
            GlassTheme.AnchorTop(_secondaryText.rectTransform, new Vector2(32f, -365f), new Vector2(1436f, 180f));

            // Bottom floating capsule: navigation + voice toggle + settings
            var dock = GlassTheme.CreatePanel(rt, "FloatingDock", new Vector2(1240f, 80f), new Color(0.08f, 0.10f, 0.14f, 0.96f), capsule: true);
            dock.anchoredPosition = new Vector2(0f, -425f);
            var dockLayout = dock.gameObject.AddComponent<HorizontalLayoutGroup>();
            dockLayout.spacing = 14f;
            dockLayout.padding = new RectOffset(20, 20, 12, 12);
            dockLayout.childControlWidth = false;
            dockLayout.childForceExpandWidth = false;
            dockLayout.childAlignment = TextAnchor.MiddleCenter;

            var prev = GlassTheme.CreateButton(dock, "⏮ 上一句", new Vector2(170f, 56f), new Color(1f, 1f, 1f, 0.08f), RobotPalette.Paper);
            prev.onClick.AddListener(() => SentenceNavigation?.Invoke(-1));
            var play = GlassTheme.CreateButton(dock, "▶ 跟读 / 提示", new Vector2(200f, 56f), new Color(1f, 1f, 1f, 0.08f), RobotPalette.Paper);
            play.onClick.AddListener(() => SentenceNavigation?.Invoke(0));
            var next = GlassTheme.CreateButton(dock, "下一句 ⏭", new Vector2(170f, 56f), new Color(1f, 1f, 1f, 0.08f), RobotPalette.Paper);
            next.onClick.AddListener(() => SentenceNavigation?.Invoke(1));
            _voiceToggleBtn = GlassTheme.CreateButton(dock, "🎙 开启实时语音", new Vector2(270f, 56f), RobotPalette.Paper, RobotPalette.Ink, 24f, prominent: true);
            _voiceToggleBtn.onClick.AddListener(() => LiveVoiceToggled?.Invoke(true));
            var settings = GlassTheme.CreateButton(dock, "⚙ 语音设置", new Vector2(180f, 56f), new Color(1f, 1f, 1f, 0.08f), RobotPalette.Paper);
            settings.onClick.AddListener(() => _settingsModal.gameObject.SetActive(true));

            _statusText = GlassTheme.CreateText(rt, "StatusBar", "本地模式 · 导入 .tootpack 即可同步 iOS 课程进度", 20f, RobotPalette.Graphite, FontStyles.Normal, TextAlignmentOptions.Center);
            GlassTheme.AnchorTop(_statusText.rectTransform, new Vector2(0f, -18f), new Vector2(1200f, 28f));
            _statusText.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            _statusText.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            _statusText.rectTransform.pivot = new Vector2(0.5f, 0f);

            BuildSettingsModal(rt);
            SetStage(LearningStage.Immersion);
        }

        public void SetLesson(Lesson lesson)
        {
            _lesson = lesson;
            _focusedIndex = 0;
            if (lesson == null) return;
            _lessonTitle.text = lesson.Title;
            _lessonSubtitle.text = string.IsNullOrEmpty(lesson.Subtitle) ? "跟着 TOOT-01 完成五阶精修" : lesson.Subtitle;
            RefreshStageContent();
        }

        public void SetStage(LearningStage stage)
        {
            _stage = stage;
            for (int i = 0; i < _stageButtons.Count; i++)
            {
                bool active = (int)_stage == i;
                var img = _stageButtons[i].GetComponent<Image>();
                img.color = active ? RobotPalette.Celadon : new Color(1f, 1f, 1f, 0.05f);
                _stageButtons[i].GetComponentInChildren<TextMeshProUGUI>().color = active ? RobotPalette.Ink : RobotPalette.Paper;
            }
            RefreshStageContent();
            StageChanged?.Invoke(stage);
        }

        public void SetVoiceActive(bool active, string status)
        {
            _voiceToggleBtn.GetComponent<Image>().color = active ? RobotPalette.Celadon : RobotPalette.Paper;
            _voiceToggleBtn.GetComponentInChildren<TextMeshProUGUI>().text = active ? "🎙 语音陪练中 (点击停止)" : "🎙 开启实时语音";
            _statusText.text = status;
        }

        public void FocusSentence(int index)
        {
            if (_lesson == null) return;
            var body = _lesson.ContentSentences.ToList();
            _focusedIndex = Mathf.Clamp(index, 0, Mathf.Max(0, body.Count - 1));
            RefreshStageContent();
        }

        public void CycleClozeMode()
        {
            _clozeMode = (_clozeMode + 1) % 4;
            RefreshStageContent();
        }

        public void ShowDictationResult(DictationEvaluation eval)
        {
            var sb = new StringBuilder();
            foreach (var tok in eval.Tokens)
            {
                switch (tok.Kind)
                {
                    case DictationTokenKind.Exact:
                        sb.Append($"<color=#8FB8A8>{tok.Expected}</color> ");
                        break;
                    case DictationTokenKind.NearMiss:
                        sb.Append($"<color=#D4A364>{tok.Expected}({tok.Typed})</color> ");
                        break;
                    case DictationTokenKind.MissedWeakForm:
                        sb.Append($"<color=#D98C8C>{tok.Expected}</color> ");
                        break;
                    case DictationTokenKind.MissedContent:
                        sb.Append($"<color=#D98C8C><u>{tok.Expected}</u></color> ");
                        break;
                }
            }
            _contentText.text = sb.ToString();
            _secondaryText.text = $"正确率 {eval.Accuracy:P0} · {eval.Encouragement}\n" +
                                  $"弱读遗漏：{string.Join(", ", eval.MissedWeakWords)}\n实词遗漏：{string.Join(", ", eval.MissedContentWords)}";
        }

        public void ShowRetellingFeedback(string transcript, string feedback)
        {
            _contentText.text = transcript;
            _secondaryText.text = feedback;
        }

        public void SetLiveTranscript(string assistantDelta, string userTranscript)
        {
            if (!string.IsNullOrEmpty(assistantDelta)) _secondaryText.text = $"TOOT-01：{assistantDelta}";
            if (!string.IsNullOrEmpty(userTranscript))
            {
                if (_stage == LearningStage.Dictation) _secondaryText.text = $"你的听写：{userTranscript}";
                else if (_stage == LearningStage.Retelling) _contentText.text = userTranscript;
            }
        }

        private void RefreshStageContent()
        {
            if (_lesson == null || _contentText == null) return;
            var body = _lesson.ContentSentences.ToList();
            var current = body.Count > 0 ? body[Mathf.Clamp(_focusedIndex, 0, body.Count - 1)] : null;
            _stagePrinciple.text = _stage.FullTitle();

            switch (_stage)
            {
                case LearningStage.Immersion:
                    _contentText.text = _lesson.GuidingQuestion ?? "Listen to the passage without reading the subtitles. What is the main idea?";
                    _contentText.fontStyle = FontStyles.Italic;
                    _secondaryText.text = $"{_lesson.Title} · {_lesson.FormattedDuration} · 约 {_lesson.NativeWPM} WPM\n\n自评理解程度：35%（抓到大意） / 65%（听懂细节） / 85%+（接近全懂）";
                    break;
                case LearningStage.Dictation:
                    _contentText.fontStyle = FontStyles.Normal;
                    _contentText.text = $"第 {_focusedIndex + 1} / {body.Count} 句\n\n按住语音说出你听到的英文，TOOT-01 会逐词比对弱读与连读。";
                    _secondaryText.text = current != null && current.Notes != null ? $"提示（音标/结构）：{current.Notes.Structure}" : "提示：先听整句节奏，再逐词复述，注意冠词、介词和助动词的弱读。";
                    break;
                case LearningStage.Analysis:
                    _contentText.fontStyle = FontStyles.Normal;
                    _contentText.text = current?.Text ?? string.Empty;
                    if (current?.Notes != null)
                    {
                        _secondaryText.text = $"{current.Notes.Translation}\n结构：{current.Notes.Structure}\n朗读：{string.Join("；", current.Notes.Speech)}\n要点：{string.Join("；", current.Notes.Points)}";
                    }
                    else
                    {
                        _secondaryText.text = "暂无 AI 精析笔记。在 iOS 端用 toot-speak 生成后导出 .tootpack，或在 VR 中直接问 TOOT-01 讲解本句。";
                    }
                    break;
                case LearningStage.Recitation:
                    _contentText.fontStyle = FontStyles.Normal;
                    _contentText.text = current != null ? ApplyCloze(current.Text, _clozeMode) : string.Empty;
                    _secondaryText.text = $"遮罩档位 {_clozeMode + 1}/4（全显 / 首字母 / 骨架 / 全脱稿） · 目标语速 {_lesson.NativeWPM} WPM\n跟着原音节拍背诵，停顿超过 3 秒 TOOT-01 会给出首词提醒。";
                    break;
                case LearningStage.Retelling:
                    _contentText.fontStyle = FontStyles.Normal;
                    _contentText.text = "Retell the story in your own words.";
                    _secondaryText.text = string.Join("\n", _lesson.RetellingAnchors) + "\n\n不要照抄原句！TOOT-01 会检查语法、时态并给出同义替换建议。";
                    break;
            }
        }

        private static string ApplyCloze(string sentence, int mode)
        {
            if (mode == 0) return sentence;
            var words = sentence.Split(' ');
            for (int i = 0; i < words.Length; i++)
            {
                string clean = new string(words[i].Where(char.IsLetterOrDigit).ToArray());
                if (mode == 1 && clean.Length > 0) words[i] = clean[0] + new string('_', Mathf.Max(1, clean.Length - 1));
                else if (mode == 2 && clean.Length >= 4 && i % 2 == 1) words[i] = "______";
                else if (mode == 3) words[i] = "______";
            }
            return string.Join(" ", words);
        }

        private void BuildSettingsModal(RectTransform parent)
        {
            _settingsModal = GlassTheme.CreatePanel(parent, "SettingsModal", new Vector2(880f, 600f), new Color(0.09f, 0.11f, 0.16f, 0.98f));
            _settingsModal.anchoredPosition = new Vector2(0f, 0f);
            var title = GlassTheme.CreateText(_settingsModal, "SettingsTitle", "实时语音服务设置（仅保存在本机）", 30f, RobotPalette.Paper, FontStyles.Bold);
            GlassTheme.AnchorTop(title.rectTransform, new Vector2(30f, -24f), new Vector2(820f, 42f));
            var hint = GlassTheme.CreateText(_settingsModal, "Hint", "支持 OpenAI Realtime、通义千问 Qwen-Omni-Realtime、豆包火山方舟 Realtime", 20f, RobotPalette.Celadon);
            GlassTheme.AnchorTop(hint.rectTransform, new Vector2(30f, -72f), new Vector2(820f, 32f));

            _apiKeyInput = CreateInput(_settingsModal, "API Key (sk-...)", new Vector2(30f, -122f));
            _baseUrlInput = CreateInput(_settingsModal, "WebSocket URL（可选，留空使用默认）", new Vector2(30f, -198f));
            _modelInput = CreateInput(_settingsModal, "模型（如 qwen3-omni-flash-realtime / gpt-realtime）", new Vector2(30f, -274f));
            _voiceInput = CreateInput(_settingsModal, "音色（如 Cherry / alloy / 知性女声）", new Vector2(30f, -350f));

            var save = GlassTheme.CreateButton(_settingsModal, "保存并应用", new Vector2(220f, 54f), RobotPalette.Celadon, RobotPalette.Ink);
            GlassTheme.AnchorTop((RectTransform)save.transform, new Vector2(30f, -440f), new Vector2(220f, 54f));
            save.onClick.AddListener(() =>
            {
                _settingsModal.gameObject.SetActive(false);
                RealtimeSettingsSaved?.Invoke();
            });
            var close = GlassTheme.CreateButton(_settingsModal, "关闭", new Vector2(160f, 54f), new Color(1f, 1f, 1f, 0.1f), RobotPalette.Paper);
            GlassTheme.AnchorTop((RectTransform)close.transform, new Vector2(270f, -440f), new Vector2(160f, 54f));
            close.onClick.AddListener(() => _settingsModal.gameObject.SetActive(false));
            _settingsModal.gameObject.SetActive(false);
        }

        private static TMP_InputField CreateInput(Transform parent, string placeholder, Vector2 pos)
        {
            var rt = GlassTheme.CreatePanel(parent, "Input", new Vector2(820f, 62f), new Color(1f, 1f, 1f, 0.08f));
            GlassTheme.AnchorTop(rt, pos, new Vector2(820f, 62f));
            var input = rt.gameObject.AddComponent<TMP_InputField>();
            var text = GlassTheme.CreateText(rt, "Text", "", 24f, RobotPalette.Paper);
            GlassTheme.Stretch(text.rectTransform, 16f);
            var ph = GlassTheme.CreateText(rt, "Placeholder", placeholder, 22f, RobotPalette.Graphite);
            GlassTheme.Stretch(ph.rectTransform, 16f);
            input.textViewport = rt;
            input.textComponent = text;
            input.placeholder = ph;
            input.targetGraphic = rt.GetComponent<Image>();
            return input;
        }
    }
}
