using System;
using System.Collections.Generic;
using UnityEngine;

namespace TootSpeak.VR.Unity.Audio
{
    /// <summary>
    /// Low-latency streaming player for 24 kHz PCM16 chunks from a realtime voice session.
    /// Feeds a rolling Unity AudioClip and exposes smoothed RMS amplitude for robot lip-sync.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class PcmAudioPlayer : MonoBehaviour
    {
        private const int SampleRate = 24000;
        private const int ClipSeconds = 30;
        private AudioSource _source;
        private AudioClip _clip;
        private float[] _ring;
        private int _writeIndex;
        private bool _playing;
        private float _amplitude;

        public float CurrentAmplitude => _amplitude;
        public bool IsPlaying => _playing && _source.isPlaying;

        private void Awake()
        {
            _source = GetComponent<AudioSource>();
            _source.spatialBlend = 0f; // voice sits close and clear inside the headset
            _source.playOnAwake = false;
            _ring = new float[SampleRate * ClipSeconds];
            _clip = AudioClip.Create("RealtimeVoiceStream", _ring.Length, 1, SampleRate, false);
        }

        public void EnqueuePcm16(byte[] pcm)
        {
            if (pcm == null || pcm.Length < 2) return;
            int count = pcm.Length / 2;
            var samples = new float[count];
            double sum = 0;
            for (int i = 0; i < count; i++)
            {
                short s = (short)(pcm[i * 2] | (pcm[i * 2 + 1] << 8));
                samples[i] = s / 32768f;
                sum += samples[i] * samples[i];
            }
            float rms = (float)Math.Sqrt(sum / Math.Max(1, count));
            _amplitude = Mathf.Lerp(_amplitude, rms, 0.55f);

            if (_writeIndex + count > _ring.Length) _writeIndex = 0;
            Array.Copy(samples, 0, _ring, _writeIndex, count);
            _clip.SetData(samples, _writeIndex);
            _writeIndex = (_writeIndex + count) % _ring.Length;

            if (!_playing)
            {
                _playing = true;
                _source.clip = _clip;
                _source.loop = true;
                _source.Play();
            }
        }

        public void Flush()
        {
            _source.Stop();
            _playing = false;
            _writeIndex = 0;
            Array.Clear(_ring, 0, _ring.Length);
            _amplitude = 0f;
        }

        private void Update()
        {
            _amplitude = Mathf.Lerp(_amplitude, 0f, Time.deltaTime * 4f);
            if (_playing && !_source.isPlaying) _playing = false;
        }
    }
}
