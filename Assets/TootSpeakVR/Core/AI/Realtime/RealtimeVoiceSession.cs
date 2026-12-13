using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TootSpeak.Core.Json;

namespace TootSpeak.Core.AI.Realtime
{
    /// <summary>
    /// Full-duplex WebSocket voice session implementing the OpenAI Realtime event protocol,
    /// which is shared by OpenAI Realtime, Alibaba DashScope Qwen-Omni-Realtime and Volcengine Ark Doubao Realtime.
    /// Thread-safe outgoing queue; events are raised on the receive loop and marshalled by the Unity layer.
    /// </summary>
    public sealed class RealtimeVoiceSession : IDisposable
    {
        private ClientWebSocket _socket;
        private CancellationTokenSource _cts;
        private readonly ConcurrentQueue<string> _sendQueue = new ConcurrentQueue<string>();
        private Task _receiveTask;
        private Task _sendTask;
        private string _sessionUpdateJson;

        public RealtimeConnectionState State { get; private set; } = RealtimeConnectionState.Disconnected;
        public bool IsSpeaking { get; private set; }
        public event EventHandler<RealtimeVoiceEventArgs> EventReceived;

        public async Task ConnectAsync(RealtimeVoiceConfig config, string instructions, CancellationToken cancellationToken = default)
        {
            if (State == RealtimeConnectionState.Connected || State == RealtimeConnectionState.Connecting) return;
            SetState(RealtimeConnectionState.Connecting, RobotVoiceCue.Connecting);
            _cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            _socket = new ClientWebSocket();
            _socket.Options.SetRequestHeader("Authorization", $"Bearer {config.ApiKey}");
            if (config.Provider == RealtimeProviderKind.OpenAI)
                _socket.Options.SetRequestHeader("OpenAI-Beta", "realtime=v1");

            _sessionUpdateJson = BuildSessionUpdate(config, instructions);
            try
            {
                await _socket.ConnectAsync(new Uri(config.ResolveWebSocketUrl()), _cts.Token).ConfigureAwait(false);
                SetState(RealtimeConnectionState.Connected, RobotVoiceCue.Idle);
                Enqueue(_sessionUpdateJson);
                _receiveTask = Task.Run(() => ReceiveLoopAsync(_cts.Token));
                _sendTask = Task.Run(() => SendLoopAsync(_cts.Token));
            }
            catch (Exception ex)
            {
                SetState(RealtimeConnectionState.Error, RobotVoiceCue.Idle, $"WebSocket 连接失败：{ex.Message}");
                throw;
            }
        }

        public static string BuildSessionUpdate(RealtimeVoiceConfig config, string instructions)
        {
            var turnDetection = new Dictionary<string, object>
            {
                ["type"] = "server_vad",
                ["threshold"] = 0.5,
                ["prefix_padding_ms"] = 300,
                ["silence_duration_ms"] = 650
            };
            var session = new Dictionary<string, object>
            {
                ["modalities"] = new List<object> { "text", "audio" },
                ["instructions"] = instructions,
                ["voice"] = string.IsNullOrEmpty(config.Voice) ? "alloy" : config.Voice,
                ["input_audio_format"] = "pcm16",
                ["output_audio_format"] = "pcm16",
                ["turn_detection"] = turnDetection
            };
            if (config.EnableInputTranscription)
            {
                session["input_audio_transcription"] = new Dictionary<string, object>
                {
                    ["model"] = config.Provider == RealtimeProviderKind.OpenAI ? "whisper-1" : "qwen3-asr-flash"
                };
            }
            return SimpleJson.Stringify(new Dictionary<string, object>
            {
                ["type"] = "session.update",
                ["session"] = session
            });
        }

        /// <summary>Sends a mono 16-bit little-endian PCM chunk captured from the Quest 3 microphone.</summary>
        public void AppendAudio(byte[] pcm16)
        {
            if (State != RealtimeConnectionState.Connected || pcm16 == null || pcm16.Length == 0) return;
            Enqueue(SimpleJson.Stringify(new Dictionary<string, object>
            {
                ["type"] = "input_audio_buffer.append",
                ["audio"] = Convert.ToBase64String(pcm16)
            }));
        }

        public void CommitAndCreateResponse()
        {
            Enqueue("{\"type\":\"input_audio_buffer.commit\"}");
            Enqueue("{\"type\":\"response.create\"}");
        }

        public void Interrupt()
        {
            IsSpeaking = false;
            Enqueue("{\"type\":\"response.cancel\"}");
        }

        public void SendTextPrompt(string text)
        {
            Enqueue(SimpleJson.Stringify(new Dictionary<string, object>
            {
                ["type"] = "conversation.item.create",
                ["item"] = new Dictionary<string, object>
                {
                    ["type"] = "message",
                    ["role"] = "user",
                    ["content"] = new List<object>
                    {
                        new Dictionary<string, object> { ["type"] = "input_text", ["text"] = text }
                    }
                }
            }));
            Enqueue("{\"type\":\"response.create\"}");
        }

        private void Enqueue(string json)
        {
            if (State == RealtimeConnectionState.Connected) _sendQueue.Enqueue(json);
        }

        private async Task SendLoopAsync(CancellationToken ct)
        {
            var buffer = new byte[4096];
            try
            {
                while (!ct.IsCancellationRequested && _socket.State == WebSocketState.Open)
                {
                    if (_sendQueue.TryDequeue(out string json))
                    {
                        int offset = 0;
                        int byteCount = Encoding.UTF8.GetByteCount(json);
                        char[] chars = json.ToCharArray();
                        // Encode in chunks to avoid large LOH allocations on Quest 3
                        var bytes = Encoding.UTF8.GetBytes(json);
                        while (offset < bytes.Length)
                        {
                            int n = Math.Min(buffer.Length, bytes.Length - offset);
                            Array.Copy(bytes, offset, buffer, 0, n);
                            offset += n;
                            await _socket.SendAsync(new ArraySegment<byte>(buffer, 0, n), WebSocketMessageType.Text,
                                offset >= bytes.Length, ct).ConfigureAwait(false);
                        }
                    }
                    else
                    {
                        await Task.Delay(8, ct).ConfigureAwait(false);
                    }
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (!ct.IsCancellationRequested)
                    SetState(RealtimeConnectionState.Error, RobotVoiceCue.Idle, $"发送音频失败：{ex.Message}");
            }
        }

        private async Task ReceiveLoopAsync(CancellationToken ct)
        {
            var buffer = new byte[16384];
            var ms = new System.IO.MemoryStream();
            try
            {
                while (!ct.IsCancellationRequested && _socket.State == WebSocketState.Open)
                {
                    ms.SetLength(0);
                    WebSocketReceiveResult result;
                    do
                    {
                        result = await _socket.ReceiveAsync(new ArraySegment<byte>(buffer), ct).ConfigureAwait(false);
                        if (result.MessageType == WebSocketMessageType.Close)
                        {
                            SetState(RealtimeConnectionState.Disconnected, RobotVoiceCue.Idle);
                            return;
                        }
                        ms.Write(buffer, 0, result.Count);
                    } while (!result.EndOfMessage);

                    if (result.MessageType == WebSocketMessageType.Text)
                        HandleServerMessage(Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length));
                }
            }
            catch (OperationCanceledException) { }
            catch (Exception ex)
            {
                if (!ct.IsCancellationRequested)
                    SetState(RealtimeConnectionState.Disconnected, RobotVoiceCue.Idle, $"实时语音连接断开：{ex.Message}");
            }
        }

        private void HandleServerMessage(string json)
        {
            Dictionary<string, object> msg;
            try { msg = SimpleJson.ParseObject(json); }
            catch { return; }

            string type = msg.TryGetValue("type", out var t) ? t as string ?? string.Empty : string.Empty;
            var args = new RealtimeVoiceEventArgs { RawEventType = type };

            switch (type)
            {
                case "input_audio_buffer.speech_started":
                    IsSpeaking = false;
                    args.Cue = RobotVoiceCue.Listening;
                    break;
                case "input_audio_buffer.speech_stopped":
                    args.Cue = RobotVoiceCue.Thinking;
                    break;
                case "response.created":
                    IsSpeaking = true;
                    args.Cue = RobotVoiceCue.Thinking;
                    break;
                case "response.output_audio.delta":
                case "response.audio.delta":
                {
                    string b64 = msg.TryGetValue("delta", out var d) ? d as string : null;
                    if (!string.IsNullOrEmpty(b64))
                    {
                        byte[] pcm = Convert.FromBase64String(b64);
                        args.AudioPcm16 = pcm;
                        args.AudioAmplitude = ComputePcm16Amplitude(pcm);
                        args.Cue = RobotVoiceCue.Speaking;
                    }
                    break;
                }
                case "response.output_audio_transcript.delta":
                case "response.audio_transcript.delta":
                    args.AssistantTranscriptDelta = msg.TryGetValue("delta", out var td) ? td as string : null;
                    break;
                case "response.output_audio_transcript.done":
                case "response.audio_transcript.done":
                    args.AssistantTranscriptDone = msg.TryGetValue("transcript", out var tt) ? tt as string : null;
                    args.Cue = RobotVoiceCue.Correcting;
                    break;
                case "conversation.item.input_audio_transcription.completed":
                    args.UserTranscript = msg.TryGetValue("transcript", out var ut) ? ut as string : null;
                    break;
                case "response.done":
                    IsSpeaking = false;
                    args.Cue = RobotVoiceCue.Idle;
                    break;
                case "error":
                {
                    string message = "Unknown realtime error";
                    if (msg.TryGetValue("error", out var e) && e is Dictionary<string, object> err && err.TryGetValue("message", out var m))
                        message = m as string ?? message;
                    args.ErrorMessage = message;
                    break;
                }
            }
            EventReceived?.Invoke(this, args);
        }

        public static float ComputePcm16Amplitude(byte[] pcm)
        {
            if (pcm == null || pcm.Length < 2) return 0f;
            double sum = 0;
            int samples = pcm.Length / 2;
            for (int i = 0; i < samples; i++)
            {
                short s = (short)(pcm[i * 2] | (pcm[i * 2 + 1] << 8));
                float f = s / 32768f;
                sum += f * f;
            }
            return (float)Math.Sqrt(sum / Math.Max(1, samples));
        }

        private void SetState(RealtimeConnectionState state, RobotVoiceCue cue, string error = null)
        {
            State = state;
            EventReceived?.Invoke(this, new RealtimeVoiceEventArgs { State = state, Cue = cue, ErrorMessage = error });
        }

        public async Task DisconnectAsync()
        {
            _cts?.Cancel();
            try
            {
                if (_socket?.State == WebSocketState.Open)
                    await _socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", CancellationToken.None).ConfigureAwait(false);
            }
            catch { }
            _socket?.Dispose();
            SetState(RealtimeConnectionState.Disconnected, RobotVoiceCue.Idle);
        }

        public void Dispose()
        {
            _ = DisconnectAsync();
            _cts?.Dispose();
            _socket?.Dispose();
        }
    }
}
