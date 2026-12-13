using System.Collections;
using UnityEngine;

namespace TootSpeak.VR.Unity.Robot
{
    public enum RobotEmotion
    {
        Neutral,
        Happy,
        Listening,
        Thinking,
        Confused,
        Encouraging,
        Celebrating,
        Speaking
    }

    /// <summary>
    /// Procedural animation layer for TOOT-01: breathing hover, blinking, saccadic gaze,
    /// smooth head tracking, equalizer mouth, ear-fin poses and contextual gestures.
    /// </summary>
    public sealed class RobotAnimator : MonoBehaviour
    {
        [SerializeField] private RobotRig _rig;
        [SerializeField] private Transform _lookTarget;

        private RobotEmotion _emotion = RobotEmotion.Neutral;
        private float _blinkTimer = 2.5f;
        private float _blinkPhase = -1f;
        private Vector2 _saccade;
        private float _saccadeTimer = 0.8f;
        private float _voiceAmplitude;
        private Vector3 _bodyBaseLocalPos;
        private Coroutine _gestureRoutine;

        public RobotEmotion CurrentEmotion => _emotion;

        public void Initialize(RobotRig rig, Transform lookTarget)
        {
            _rig = rig;
            _lookTarget = lookTarget;
            _bodyBaseLocalPos = rig.HoverBody.localPosition;
            ApplyEmotionPose(RobotEmotion.Neutral);
        }

        public void SetLookTarget(Transform target) => _lookTarget = target;

        public void SetVoiceAmplitude(float amplitude) => _voiceAmplitude = Mathf.Lerp(_voiceAmplitude, amplitude, 0.6f);

        public void SetEmotion(RobotEmotion emotion)
        {
            if (_emotion == emotion) return;
            _emotion = emotion;
            ApplyEmotionPose(emotion);
        }

        public void PlayGesture(string gesture)
        {
            if (_rig == null) return;
            if (_gestureRoutine != null) StopCoroutine(_gestureRoutine);
            switch (gesture)
            {
                case "wave": _gestureRoutine = StartCoroutine(WaveRoutine()); break;
                case "nod": _gestureRoutine = StartCoroutine(NodRoutine()); break;
                case "celebrate": _gestureRoutine = StartCoroutine(CelebrateRoutine()); break;
                case "encourage": _gestureRoutine = StartCoroutine(EncourageRoutine()); break;
            }
        }

        private void Update()
        {
            if (_rig == null) return;
            float t = Time.time;

            // 1. Gentle hover bob + magnetic ring pulse
            float bob = Mathf.Sin(t * 1.7f) * 0.018f;
            _rig.HoverBody.localPosition = _bodyBaseLocalPos + new Vector3(0f, bob, 0f);
            _rig.HoverBody.localRotation = Quaternion.Euler(Mathf.Sin(t * 1.1f) * 2.2f, 0f, Mathf.Sin(t * 0.8f) * 1.8f);
            if (_rig.HoverRing != null)
            {
                float pulse = 1f + Mathf.Sin(t * 2.4f) * 0.06f;
                _rig.HoverRing.localScale = new Vector3(0.34f * pulse, 0.008f, 0.34f * pulse);
            }

            // 2. Blink cycle (lid hinge rotates to close over the lens)
            UpdateBlink();

            // 3. Gaze saccades + smooth head tracking
            UpdateGazeAndHead(t);

            // 4. Mouth equalizer reacts to live PCM amplitude (or subtle idle breathing)
            for (int i = 0; i < _rig.MouthBars.Length; i++)
            {
                float wave = _emotion == RobotEmotion.Speaking || _voiceAmplitude > 0.01f
                    ? 0.35f + Mathf.Abs(Mathf.Sin(t * (14f + i * 2.3f))) * _voiceAmplitude * 6.5f
                    : 0.22f + Mathf.Sin(t * 1.8f + i) * 0.05f;
                var s = _rig.MouthBars[i].localScale;
                _rig.MouthBars[i].localScale = new Vector3(s.x, Mathf.Clamp(wave, 0.12f, 2.6f), s.z);
            }
        }

        private void UpdateBlink()
        {
            if (_blinkPhase < 0f)
            {
                _blinkTimer -= Time.deltaTime;
                if (_blinkTimer <= 0f)
                {
                    _blinkPhase = 0f;
                    _blinkTimer = Random.Range(2.4f, 5.2f);
                }
            }
            else
            {
                _blinkPhase += Time.deltaTime / 0.13f;
                if (_blinkPhase >= 1f) _blinkPhase = -1f;
            }
            float close = _blinkPhase >= 0f ? Mathf.Sin(_blinkPhase * Mathf.PI) : 0f;
            float happySquint = _emotion == RobotEmotion.Happy || _emotion == RobotEmotion.Celebrating ? 0.35f : 0f;
            float upperAngle = Mathf.Lerp(18f, -68f, Mathf.Max(close, happySquint));
            float lowerAngle = Mathf.Lerp(-12f, 45f, close);
            ApplyLidRotation(_rig.LeftUpperLid, upperAngle);
            ApplyLidRotation(_rig.RightUpperLid, upperAngle);
            ApplyLidRotation(_rig.LeftLowerLid, lowerAngle);
            ApplyLidRotation(_rig.RightLowerLid, lowerAngle);
        }

        private static void ApplyLidRotation(Transform lid, float pitch)
        {
            if (lid == null) return;
            lid.parent.localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        private void UpdateGazeAndHead(float t)
        {
            _saccadeTimer -= Time.deltaTime;
            if (_saccadeTimer <= 0f)
            {
                _saccade = new Vector2(Random.Range(-0.06f, 0.06f), Random.Range(-0.03f, 0.04f));
                _saccadeTimer = Random.Range(0.7f, 2.0f);
            }

            Vector3 targetPos = _lookTarget != null ? _lookTarget.position : _rig.Head.position + _rig.Root.transform.forward * 2f;
            Vector3 localTarget = _rig.Neck.InverseTransformPoint(targetPos);
            float yaw = Mathf.Clamp(Mathf.Atan2(localTarget.x, localTarget.z) * Mathf.Rad2Deg, -42f, 42f);
            float pitch = Mathf.Clamp(-Mathf.Atan2(localTarget.y - 0.45f, localTarget.z) * Mathf.Rad2Deg, -22f, 26f);

            // Head tilt adds personality per emotion (listening / confused tilt)
            float rollTarget = _emotion == RobotEmotion.Listening ? 9f :
                               _emotion == RobotEmotion.Confused ? -12f : 0f;
            Quaternion targetRot = Quaternion.Euler(pitch + Mathf.Sin(t * 0.9f) * 1.5f, yaw, rollTarget);
            _rig.Head.localRotation = Quaternion.Slerp(_rig.Head.localRotation, targetRot, Time.deltaTime * 4.5f);

            UpdateIris(_rig.LeftIris, _saccade);
            UpdateIris(_rig.RightIris, _saccade);
        }

        private static void UpdateIris(Transform irisPivot, Vector2 saccade)
        {
            if (irisPivot == null) return;
            Vector3 p = irisPivot.localPosition;
            irisPivot.localPosition = new Vector3(
                Mathf.Lerp(p.x, saccade.x, Time.deltaTime * 9f),
                Mathf.Lerp(p.y, saccade.y, Time.deltaTime * 9f),
                p.z);
        }

        private void ApplyEmotionPose(RobotEmotion emotion)
        {
            if (_rig == null) return;
            float browLeftZ = 0f, browRightZ = 0f, browY = 0f;
            float finPitch = 0f, finRoll = 0f;
            float lightIntensity = 0.35f;

            switch (emotion)
            {
                case RobotEmotion.Happy:
                case RobotEmotion.Celebrating:
                    browLeftZ = -10f; browRightZ = 10f; browY = 0.035f;
                    finPitch = -14f; finRoll = 10f; lightIntensity = 0.65f;
                    break;
                case RobotEmotion.Listening:
                    browY = 0.02f; finPitch = -22f; finRoll = 14f; lightIntensity = 0.45f;
                    break;
                case RobotEmotion.Thinking:
                    browLeftZ = 12f; browRightZ = -4f; finPitch = 8f; lightIntensity = 0.25f;
                    break;
                case RobotEmotion.Confused:
                case RobotEmotion.Correcting:
                    browLeftZ = 18f; browRightZ = -18f; finPitch = 14f; finRoll = -8f; lightIntensity = 0.30f;
                    break;
                case RobotEmotion.Encouraging:
                    browLeftZ = -6f; browRightZ = 6f; browY = 0.015f; finPitch = -8f; lightIntensity = 0.50f;
                    break;
            }

            SetBrow(_rig.LeftBrow, browY, browLeftZ);
            SetBrow(_rig.RightBrow, browY, browRightZ);
            if (_rig.LeftFin != null) _rig.LeftFin.localRotation = Quaternion.Euler(finPitch, 0f, -finRoll);
            if (_rig.RightFin != null) _rig.RightFin.localRotation = Quaternion.Euler(finPitch, 0f, finRoll);
            if (_rig.ChestLight != null) _rig.ChestLight.intensity = lightIntensity;
        }

        private static void SetBrow(Transform brow, float liftY, float rollZ)
        {
            if (brow == null) return;
            var p = brow.localPosition;
            brow.localPosition = new Vector3(p.x, 0.24f + liftY, p.z);
            brow.localRotation = Quaternion.Euler(0f, 0f, rollZ);
        }

        private IEnumerator WaveRoutine()
        {
            SetEmotion(RobotEmotion.Happy);
            for (float t = 0f; t < 1.4f; t += Time.deltaTime)
            {
                float angle = Mathf.Sin(t * 10f) * 22f;
                _rig.LeftShoulder.localRotation = Quaternion.Euler(-125f, 0f, angle);
                _rig.LeftElbow.localRotation = Quaternion.Euler(0f, 0f, 35f + angle * 0.5f);
                yield return null;
            }
            ResetArms();
        }

        private IEnumerator NodRoutine()
        {
            for (int i = 0; i < 2; i++)
            {
                for (float t = 0f; t < 0.22f; t += Time.deltaTime)
                {
                    _rig.Head.localRotation *= Quaternion.Euler(10f * Time.deltaTime / 0.22f, 0f, 0f);
                    yield return null;
                }
                yield return new WaitForSeconds(0.08f);
            }
        }

        private IEnumerator CelebrateRoutine()
        {
            SetEmotion(RobotEmotion.Celebrating);
            for (float t = 0f; t < 1.6f; t += Time.deltaTime)
            {
                float bounce = Mathf.Abs(Mathf.Sin(t * 8f)) * 0.06f;
                _bodyBaseLocalPos.y = 0f + bounce;
                float wave = Mathf.Sin(t * 9f) * 18f;
                _rig.LeftShoulder.localRotation = Quaternion.Euler(-135f, 0f, wave);
                _rig.RightShoulder.localRotation = Quaternion.Euler(-135f, 0f, -wave);
                if (_rig.LeftFin != null) _rig.LeftFin.localRotation = Quaternion.Euler(-15f, 0f, Mathf.Sin(t * 14f) * 18f);
                if (_rig.RightFin != null) _rig.RightFin.localRotation = Quaternion.Euler(-15f, 0f, -Mathf.Sin(t * 14f) * 18f);
                yield return null;
            }
            _bodyBaseLocalPos = new Vector3(0f, 0.58f, 0f);
            _rig.HoverBody.localPosition = _bodyBaseLocalPos;
            ResetArms();
            SetEmotion(RobotEmotion.Happy);
        }

        private IEnumerator EncourageRoutine()
        {
            SetEmotion(RobotEmotion.Encouraging);
            for (float t = 0f; t < 0.9f; t += Time.deltaTime)
            {
                float k = Mathf.Sin(t / 0.9f * Mathf.PI);
                _rig.RightShoulder.localRotation = Quaternion.Euler(-65f * k, 0f, 0f);
                _rig.RightElbow.localRotation = Quaternion.Euler(-20f * k, 0f, 0f);
                yield return null;
            }
            ResetArms();
        }

        private void ResetArms()
        {
            if (_rig == null) return;
            _rig.LeftShoulder.localRotation = Quaternion.identity;
            _rig.RightShoulder.localRotation = Quaternion.identity;
            _rig.LeftElbow.localRotation = Quaternion.identity;
            _rig.RightElbow.localRotation = Quaternion.identity;
        }
    }
}
