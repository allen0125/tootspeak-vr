using System;
using UnityEngine;

namespace TootSpeak.VR.Unity.Audio
{
    /// <summary>
    /// Captures 16-bit mono PCM from the Quest 3 microphone and resamples it to the target rate
    /// (16 kHz for Qwen Omni Realtime, 24 kHz for OpenAI Realtime).
    /// </summary>
    public sealed class MicrophoneCapture : MonoBehaviour
    {
        private const int NativeRate = 16000;
        private AudioClip _clip;
        private int _readPosition;
        private int _targetRate = 16000;
        private bool _running;
        private float[] _floatBuffer;
        private byte[] _pcmBuffer;

        public bool HasPermission => Application.HasUserAuthorization(UserAuthorization.Microphone);

        public bool StartCapture(int targetSampleRate)
        {
            StopCapture();
            _targetRate = targetSampleRate;
            if (!HasPermission)
            {
                Application.RequestUserAuthorization(UserAuthorization.Microphone);
            }
            if (Microphone.devices.Length == 0) return false;
            _clip = Microphone.Start(null, true, 10, NativeRate);
            if (_clip == null) return false;
            _readPosition = 0;
            _running = true;
            return true;
        }

        public void StopCapture()
        {
            _running = false;
            if (_clip != null)
            {
                Microphone.End(null);
                Destroy(_clip);
                _clip = null;
            }
        }

        /// <summary>Drains newly recorded samples and returns little-endian PCM16 bytes resampled to target rate.</summary>
        public byte[] ReadAvailableSamples()
        {
            if (!_running || _clip == null) return Array.Empty<byte>();
            int total = Microphone.GetPosition(null);
            if (total < 0 || total == _readPosition) return Array.Empty<byte>();
            int count = total > _readPosition ? total - _readPosition : (_clip.samples - _readPosition) + total;
            if (count <= 0) return Array.Empty<byte>();

            if (_floatBuffer == null || _floatBuffer.Length < count) _floatBuffer = new float[count];
            var temp = new float[count];
            _clip.GetData(temp, _readPosition);
            _readPosition = (_readPosition + count) % _clip.samples;

            float ratio = NativeRate / (float)_targetRate;
            int outCount = (int)(count / ratio);
            var bytes = new byte[outCount * 2];
            int written = 0;
            for (int i = 0; i < outCount; i++)
            {
                int idx = Mathf.Min(count - 1, (int)(i * ratio));
                short s = (short)(Mathf.Clamp(temp[idx], -1f, 1f) * 32767f);
                bytes[written++] = (byte)(s & 0xFF);
                bytes[written++] = (byte)((s >> 8) & 0xFF);
            }
            return bytes;
        }

        private void OnDisable() => StopCapture();
    }
}
