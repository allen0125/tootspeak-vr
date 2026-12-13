# TootSpeak VR

An open-source **Meta Quest 3 VR English speaking & deep-listening tutor**, ported from [TootSpeak (iOS)](https://github.com/allen0125/toot-speak).

Practice English inside a calm, sunlit study nook with **TOOT-01**, an expressive binocular companion robot. Connect **OpenAI Realtime** or Mainland-China low-latency full-duplex voice APIs (**Alibaba Qwen-Omni-Realtime** / **Volcengine Doubao Realtime**) for hands-free speaking practice, dictation, recitation reminders and gentle error correction.

## Features

- **Shang Wenjie 5-Stage Mastery Loop** (尚雯婕五阶精修法), ported from the iOS app:
  1. **Immersion (盲听)** — hidden subtitles with a guiding question and comprehension self-rating.
  2. **Dictation (听写)** — speak each sentence; word-level diff highlights missed weak forms in rose quartz (`DictationDiffEngine`).
  3. **Analysis (精析)** — Chinese translation, sentence structure, collocations, and British RP connected-speech cues (liaison, elision, weak forms).
  4. **Recitation (背诵)** — 4-level cloze teleprompter at native WPM pace; TOOT-01 whispers the first word if you pause for more than 3 seconds.
  5. **Retelling (转述)** — paraphrase from semantic anchors (Setting / Development / Resolution) with live grammar and vocabulary coaching.
- **TOOT-01 Companion Robot** — an original pearl-ceramic binocular robot inspired by classic desk companions, built 100% from procedural meshes and animated in code: breathing hover, random blinks, gaze saccades + HMD eye-tracking, ear-fin poses, equalizer mouth lip-sync, nodding, waving, encouraging and celebrating gestures. *(Original design — no third-party copyrighted character assets.)*
- **Full-Duplex Realtime Voice (`IRealtimeVoiceSession`)**:
  - **OpenAI Realtime** (`gpt-realtime`, WebSocket, 24 kHz PCM16, server VAD, barge-in interruption).
  - **通义千问 Qwen-Omni-Realtime** (Alibaba Cloud DashScope, Mainland China direct connection, 16 kHz input / 24 kHz output).
  - **豆包 Doubao Realtime** (Volcengine Ark Realtime endpoint).
  - API keys stay on-device in local storage and are never committed to the repository.
- **`.tootpack` Course Pack Compatibility** — import the same ustar course packs exported by TootSpeak for iOS (including the sample lesson *A Rainy Morning*). A built-in sample lesson lets you try the app immediately after sideloading.
- **Native Unity uGUI + TextMeshPro** — spacious frosted-glass world-space UI, celadon focal accent, serif-inspired reading hierarchy, controller ray / poke support.

## Tech Stack

- Unity **6000.3 LTS**, URP, Linear color space, Vulkan
- Meta Quest 3 (Android ARM64, IL2CPP, minSdk 29)
- OpenXR + XR Interaction Toolkit
- Native **uGUI (Canvas / Image / Button / ScrollRect)** + **TextMeshPro**
- Pure C# Core (`TootSpeak.Core`, zero UnityEngine dependency) + NUnit EditMode tests

## Getting Started

1. Open the project in **Unity 6000.3.30f1** with **Android Build Support** installed.
2. Open `Assets/Scenes/Main.unity` (or press Play in any empty scene — `AppBootstrap` assembles the study nook, robot and panel automatically).
3. For Quest 3: switch build target to **Android**, enable **OpenXR** under Project Settings → XR Plug-in Management, and build & run to your headset over USB/Wi-Fi.
4. Inside VR, tap **⚙ 语音设置** on the floating dock to enter your API key and select OpenAI Realtime or Qwen-Omni-Realtime / Doubao Realtime.

### Run Core Tests Headlessly

```bash
unity run /path/to/tootspeak-vr --editor-version 6000.3.30f1 -- \
  -executeMethod ProjectBootstrap.QuestProjectConfigurator.Configure
unity test /path/to/tootspeak-vr --editor-version 6000.3.30f1 --platform EditMode
```

## Repository Layout

```
Assets/TootSpeakVR/
  Core/                  Pure C# domain logic (no UnityEngine dependency)
    Json/                Lightweight JSON parser/writer
    Models/              Lesson models, 5-stage enum, DictationDiffEngine
    Import/              LRC parser, ustar .tootpack reader/writer
    AI/                  Provider presets, Chinese analysis prompts, Realtime voice session
  Unity/
    Robot/               RobotPalette (art bible), RobotBuilder, RobotAnimator
    Audio/               MicrophoneCapture (16/24 kHz PCM16), PcmAudioPlayer (lip-sync)
    UI/                  GlassTheme, StudyPanelController (uGUI), VoiceTutorController
    Bootstrap/           AppBootstrap scene composition, LessonLibrary
  Tests/EditMode/        NUnit unit tests
docs/                    Architecture & porting notes
```

## License

Released under the [MIT License](LICENSE). The pedagogy and `.tootpack` format are shared with the original MIT-licensed [toot-speak](https://github.com/allen0125/toot-speak) project.
