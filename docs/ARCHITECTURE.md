# TootSpeak VR — Porting Architecture

## Why a split Core / Unity architecture?

TootSpeak (iOS) keeps its models, LRC cleaning, ustar course-pack format, dictation diffing and AI prompts in pure Swift types. In the Quest 3 port we mirror that boundary:

- **`TootSpeak.Core`** (`noEngineReferences: true`) compiles without `UnityEngine`, so lesson import, dictation evaluation and Realtime WebSocket protocol serialization can be unit-tested headlessly in CI and reused outside VR.
- **`TootSpeak.Unity`** owns rendering, audio hardware, native uGUI, OpenXR and the procedural robot.

## Realtime voice flow (full duplex)

```mermaid
sequenceDiagram
    participant Mic as Quest 3 Mic (16 kHz)
    participant VC as VoiceTutorController
    participant WS as RealtimeVoiceSession (WebSocket)
    participant API as OpenAI / Qwen-Omni / Doubao
    participant Bot as TOOT-01 Robot
    participant UI as Native uGUI Panel

    Mic->>VC: PCM16 chunks (resampled to 16/24 kHz)
    VC->>WS: input_audio_buffer.append (base64)
    WS->>API: stream frames
    API-->>WS: input_audio_buffer.speech_started (barge-in)
    WS-->>VC: Cue = Listening
    VC->>Bot: Flush playback + Listening pose (ear fins perked)
    API-->>WS: response.output_audio.delta + transcript.delta
    WS-->>VC: PCM16 + transcript
    VC->>Bot: PcmAudioPlayer.EnqueuePcm16 -> RMS amplitude -> mouth equalizer
    VC->>UI: Live transcript / DictationDiff evaluation / recitation hint
```

### Mainland China low-latency providers

1. **Alibaba Cloud DashScope — Qwen-Omni-Realtime**: `wss://dashscope.aliyuncs.com/api-ws/v1/realtime?model=qwen3-omni-flash-realtime`. Speaks the OpenAI Realtime JSON event protocol natively; accepts 16 kHz PCM16 input and returns 24 kHz PCM16 audio.
2. **Volcengine Ark — Doubao Realtime**: `wss://ark.cn-beijing.volces.com/api/v3/realtime?model=<endpoint-id>`. Uses the Ark API key and inference endpoint ID.
3. **OpenAI Realtime**: `wss://api.openai.com/v1/realtime?model=gpt-realtime`, 24 kHz PCM16 mono in/out, `server_vad` turn detection.

## Robot design notes

TOOT-01 is an original character created for this MIT project. Rather than reproducing Wall-E's copyrighted design, it borrows the *cinematic language* of binocular optics (two telescoping lens barrels with brass retaining rings, layered irises with catchlights, hinged eyelids) on a hovering ceramic body. Every animation is procedural (`RobotAnimator.cs`): no external FBX clips or licensing encumbrances.

## Art Bible

- **Style**: Serene futuristic study nook; pearl-ceramic rounded robot, warm key light, cool slate shadows, frosted-glass editorial UI.
- **Palette**: `Ink #141A24` · `Mist #232C3B` · `Ceramic #E8E6DF` · `Graphite #5A6472` · `Brass #D4A364` · `Celadon #8FB8A8` · `RoseQuartz #D98C8C` · `Paper #F4F1EA`.
- **UI discipline**: >70% of the panel is dedicated to the active sentence/passage; celadon marks active stage/correct tokens; rose quartz marks missed weak forms.
