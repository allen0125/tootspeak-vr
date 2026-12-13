using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;
using TootSpeak.Core.AI.Realtime;
using TootSpeak.Core.Models;
using TootSpeak.VR.Unity.Audio;
using TootSpeak.VR.Unity.Robot;

namespace TootSpeak.VR.Unity.UI
{
    /// <summary>
    /// Bridges the Core realtime WebSocket session with Quest 3 audio, the TOOT-01 robot
    /// and the uGUI study panel. Handles interruption (barge-in), dictation scoring,
    /// recitation pace reminders and gentle error correction.
    /// </summary>
    public sealed class VoiceTutorController : MonoBehaviour
    {
        [SerializeField] private StudyPanelController _panel;
        [SerializeField] private RobotAnimator _robot;
        [SerializeField] private PcmAudioPlayer _player;

        private RealtimeVoiceSession _session;
        private MicrophoneCapture _mic;
        private Lesson _lesson;
        private LearningStage _stage = LearningStage.Immersion;
        private int _focusedSentence;
        private readonly Queue<RealtimeVoiceEventArgs> _mainThreadEvents = new Queue<RealtimeVoiceEventArgs>();
        private float _recitationSilenceTimer;
        private bool _recitationHintGiven;

        public RealtimeVoiceConfig Config { get; private set; } = new RealtimeVoiceConfig();
        public bool IsLive => _session?.State == RealtimeConnectionState.Connected;

        public void Initialize(StudyPanelController panel, RobotAnimator robot)
        {
            _panel = panel;
            _robot = robot;
            _player = gameObject.AddComponent<PcmAudioPlayer>();
            _mic = gameObject.AddComponent<MicrophoneCapture>();

            _panel.LiveVoiceToggled += _ => _ = ToggleLiveAsync();
            _panel.StageChanged += OnStageChanged;
            _panel.SentenceNavigation += OnSentenceNavigation;
            _panel.RealtimeSettingsSaved += ApplySettingsToRobot;
        }

        public void SetLesson(Lesson lesson)
        {
            _lesson = lesson;
            _focusedSentence = 0;
            _panel.SetLesson(lesson);
        }

        private void Update()
        {
            while (_mainThreadEvents.Count > 0)
            {
                var e = _mainThreadEvents.Dequeue();
                HandleVoiceEvent(e);
            }

            if (IsLive && _mic != null)
            {
                byte[] pcm = _mic.ReadAvailableSamples();
                if (pcm.Length > 0) _session.AppendAudio(pcm);
            }

            if (_stage == LearningStage.Recitation && IsLive)
            {
                if (_player.IsPlaying || _session.IsSpeaking)
                {
                    _recitationSilenceTimer = 0f;
                }
                else
                {
                    _recitationSilenceTimer += Time.deltaTime;
                    if (_recitationSilenceTimer > 3.2f && !_recitationHintGiven)
                    {
                        _recitationHintGiven = true;
                        var body = _lesson?.ContentSentences.ToList();
                        if (body != null && _focusedSentence < body.Count)
                        {
                            string hint = body[_focusedSentence].Text.Split(' ')[0];
                            _panel.SetLiveTranscript($"别紧张，第一个词是 “{hint}”，跟着节奏继续！", null);
                            _robot.PlayGesture("encourage");
                        }
                    }
                }
            }

            _robot.SetVoiceAmplitude(_player.CurrentAmplitude);
        }

        private async Task ToggleLiveAsync()
        {
            if (IsLive)
            {
                _mic.StopCapture();
                _player.Flush();
                if (_session != null) await _session.DisconnectAsync();
                _panel.SetVoiceActive(false, "已停止实时语音 · 点击麦克风重新连接");
                _robot.SetEmotion(RobotEmotion.Neutral);
                return;
            }

            if (string.IsNullOrWhiteSpace(Config.ApiKey))
            {
                _panel.SetVoiceActive(false, "请先在右下角「⚙ 语音设置」中填入 API Key（支持国内百炼/火山方舟）");
                return;
            }

            _robot.SetEmotion(RobotEmotion.Thinking);
            _panel.SetVoiceActive(true, $"正在连接 {Config.Provider} 实时语音…");
            try
            {
                _session?.Dispose();
                _session = new RealtimeVoiceSession();
                _session.EventReceived += (_, e) => { lock (_mainThreadEvents) _mainThreadEvents.Enqueue(e); };
                string instructions = RealtimeVoiceConfig.BuildTutorInstructions(_stage, _lesson, _focusedSentence);
                await _session.ConnectAsync(Config, instructions);
                _mic.StartCapture(Config.InputSampleRate);
            }
            catch (Exception ex)
            {
                _panel.SetVoiceActive(false, $"连接失败：{ex.Message}");
                _robot.SetEmotion(RobotEmotion.Confused);
            }
        }

        private void HandleVoiceEvent(RealtimeVoiceEventArgs e)
        {
            switch (e.Cue)
            {
                case RobotVoiceCue.Listening:
                    _player.Flush(); // barge-in: stop robot speech immediately
                    _robot.SetEmotion(RobotEmotion.Listening);
                    _recitationSilenceTimer = 0f;
                    break;
                case RobotVoiceCue.Thinking:
                    _robot.SetEmotion(RobotEmotion.Thinking);
                    break;
                case RobotVoiceCue.Speaking:
                    if (_robot.CurrentEmotion != RobotEmotion.Speaking) _robot.SetEmotion(RobotEmotion.Speaking);
                    break;
                case RobotVoiceCue.Correcting:
                    _robot.SetEmotion(RobotEmotion.Encouraging);
                    _robot.PlayGesture("nod");
                    break;
                case RobotVoiceCue.Idle:
                    _robot.SetEmotion(RobotEmotion.Neutral);
                    break;
            }

            if (e.AudioPcm16 != null) _player.EnqueuePcm16(e.AudioPcm16);
            if (e.ErrorMessage != null) _panel.SetVoiceActive(false, e.ErrorMessage);
            if (!string.IsNullOrEmpty(e.AssistantTranscriptDelta))
                _panel.SetLiveTranscript(e.AssistantTranscriptDelta, null);

            if (!string.IsNullOrEmpty(e.UserTranscript))
            {
                _recitationSilenceTimer = 0f;
                _recitationHintGiven = false;
                _panel.SetLiveTranscript(null, e.UserTranscript);
                if (_stage == LearningStage.Dictation)
                {
                    var body = _lesson?.ContentSentences.ToList();
                    if (body != null && _focusedSentence < body.Count)
                    {
                        var eval = DictationDiffEngine.Evaluate(body[_focusedSentence].Text, e.UserTranscript);
                        _panel.ShowDictationResult(eval);
                        if (eval.Accuracy >= 0.85)
                        {
                            _robot.SetEmotion(RobotEmotion.Happy);
                            _robot.PlayGesture("celebrate");
                        }
                    }
                }
            }
        }

        private void OnStageChanged(LearningStage stage)
        {
            _stage = stage;
            _recitationSilenceTimer = 0f;
            _recitationHintGiven = false;
            if (IsLive)
                _session.SendTextPrompt($"The learner just switched to {stage.FullTitle()}. Briefly introduce this step in one encouraging sentence.");
        }

        private void OnSentenceNavigation(int delta)
        {
            if (_lesson == null) return;
            var body = _lesson.ContentSentences.ToList();
            if (delta == 0)
            {
                _panel.CycleClozeMode();
                return;
            }
            _focusedSentence = Mathf.Clamp(_focusedSentence + delta, 0, Mathf.Max(0, body.Count - 1));
            _panel.FocusSentence(_focusedSentence);
            _recitationSilenceTimer = 0f;
            _recitationHintGiven = false;
            if (IsLive && _stage == LearningStage.Dictation)
            {
                string target = body[_focusedSentence].Text;
                _session.SendTextPrompt($"Read this sentence once clearly at a natural pace for dictation, then wait silently: \"{target}\"");
            }
        }

        private void ApplySettingsToRobot()
        {
            PlayerPrefs.SetString("vr.apikey", Config.ApiKey);
            PlayerPrefs.SetString("vr.wsurl", Config.CustomWebSocketUrl ?? string.Empty);
            PlayerPrefs.Save();
        }

        private void OnDestroy()
        {
            _mic?.StopCapture();
            _session?.Dispose();
        }
    }
}
