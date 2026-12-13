using System.Collections.Generic;
using UnityEngine;

namespace TootSpeak.VR.Unity.Robot
{
    /// <summary>
    /// References to the articulated bones of TOOT-01 so the procedural animator can drive them.
    /// </summary>
    public sealed class RobotRig
    {
        public GameObject Root;
        public Transform HoverBody;
        public Transform HoverRing;
        public Transform Neck;
        public Transform Head;
        public Transform LeftEyeSocket;
        public Transform RightEyeSocket;
        public Transform LeftIris;
        public Transform RightIris;
        public Transform LeftUpperLid;
        public Transform RightUpperLid;
        public Transform LeftLowerLid;
        public Transform RightLowerLid;
        public Transform LeftBrow;
        public Transform RightBrow;
        public Transform LeftFin;
        public Transform RightFin;
        public Transform[] MouthBars;
        public Transform LeftShoulder;
        public Transform RightShoulder;
        public Transform LeftElbow;
        public Transform RightElbow;
        public Light ChestLight;
    }

    /// <summary>
    /// Procedurally builds TOOT-01, an original binocular companion robot:
    /// pearl ceramic shell, brass optical rings, layered glass irises with catchlights,
    /// expressive eyelids/brows, reactive ear fins, an equalizer mouth and two 2-joint arms.
    /// </summary>
    public static class RobotBuilder
    {
        private static Material _ceramic, _ceramicDark, _graphite, _brass, _lens, _iris, _catchlight, _celadonGlow;

        public static RobotRig Build(Vector3 position, Quaternion rotation)
        {
            EnsureMaterials();
            var rig = new RobotRig();
            rig.Root = new GameObject("TOOT-01");
            rig.Root.transform.SetPositionAndRotation(position, rotation);

            // Hover torso: a slightly squashed egg-capsule with a celadon magnetic base ring
            rig.HoverBody = CreatePart(rig.Root.transform, "HoverBody", PrimitiveType.Capsule, _ceramic,
                new Vector3(0f, 0.58f, 0f), new Vector3(0.42f, 0.24f, 0.36f)).transform;

            var belly = CreatePart(rig.HoverBody, "ChestPlate", PrimitiveType.Sphere, _ceramicDark,
                new Vector3(0f, -0.05f, 0.17f), new Vector3(0.62f, 0.72f, 0.32f));
            var badge = CreatePart(rig.HoverBody, "ChestBadge", PrimitiveType.Cylinder, _celadonGlow,
                new Vector3(0f, 0.02f, 0.255f), new Vector3(0.085f, 0.012f, 0.085f));
            badge.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            rig.HoverRing = CreatePart(rig.Root.transform, "HoverRing", PrimitiveType.Cylinder, _celadonGlow,
                new Vector3(0f, 0.12f, 0f), new Vector3(0.34f, 0.008f, 0.34f)).transform;
            var hoverCore = CreatePart(rig.HoverRing, "HoverCore", PrimitiveType.Cylinder, _graphite,
                new Vector3(0f, 0.5f, 0f), new Vector3(0.72f, 0.6f, 0.72f));

            rig.ChestLight = new GameObject("RobotFillLight").AddComponent<Light>();
            rig.ChestLight.transform.SetParent(rig.Root.transform, false);
            rig.ChestLight.transform.localPosition = new Vector3(0f, 0.85f, 0.25f);
            rig.ChestLight.type = LightType.Point;
            rig.ChestLight.color = RobotPalette.CeladonGlow;
            rig.ChestLight.intensity = 0.35f;
            rig.ChestLight.range = 1.6f;

            BuildArm(rig, rig.Root.transform, true, out rig.LeftShoulder, out rig.LeftElbow);
            BuildArm(rig, rig.Root.transform, false, out rig.RightShoulder, out rig.RightElbow);

            // Neck gimbal
            rig.Neck = CreatePart(rig.HoverBody, "Neck", PrimitiveType.Cylinder, _graphite,
                new Vector3(0f, 0.55f, 0f), new Vector3(0.32f, 0.35f, 0.32f)).transform;

            // Head: binocular bridge, the emotional centrepiece (~1.4x exaggerated silhouette)
            rig.Head = CreatePart(rig.Neck, "Head", PrimitiveType.Cube, _ceramic,
                new Vector3(0f, 0.48f, 0.02f), new Vector3(1.18f, 0.44f, 0.42f)).transform;
            BevelHead(rig.Head);

            rig.LeftEyeSocket = BuildEye(rig.Head, "LeftEye", new Vector3(-0.30f, 0.02f, 0.20f), out rig.LeftIris, out rig.LeftUpperLid, out rig.LeftLowerLid);
            rig.RightEyeSocket = BuildEye(rig.Head, "RightEye", new Vector3(0.30f, 0.02f, 0.20f), out rig.RightIris, out rig.RightUpperLid, out rig.RightLowerLid);

            rig.LeftBrow = CreatePart(rig.Head, "LeftBrow", PrimitiveType.Cube, _graphite,
                new Vector3(-0.30f, 0.24f, 0.21f), new Vector3(0.42f, 0.06f, 0.08f)).transform;
            rig.RightBrow = CreatePart(rig.Head, "RightBrow", PrimitiveType.Cube, _graphite,
                new Vector3(0.30f, 0.24f, 0.21f), new Vector3(0.42f, 0.06f, 0.08f)).transform;

            rig.LeftFin = BuildFin(rig.Head, "LeftFin", new Vector3(-0.66f, 0.06f, 0f), true);
            rig.RightFin = BuildFin(rig.Head, "RightFin", new Vector3(0.66f, 0.06f, 0f), false);

            // 5-bar LED equalizer mouth under the binocular bridge
            var mouthRoot = new GameObject("MouthEqualizer").transform;
            mouthRoot.SetParent(rig.Head, false);
            mouthRoot.localPosition = new Vector3(0f, -0.17f, 0.225f);
            rig.MouthBars = new Transform[5];
            for (int i = 0; i < 5; i++)
            {
                var bar = CreatePart(mouthRoot, $"MouthBar_{i}", PrimitiveType.Cube, _celadonGlow,
                    new Vector3((i - 2) * 0.055f, 0f, 0f), new Vector3(0.03f, 0.35f, 0.3f));
                rig.MouthBars[i] = bar.transform;
            }
            return rig;
        }

        private static void EnsureMaterials()
        {
            if (_ceramic != null) return;
            _ceramic = RobotPalette.CreateLit("TOOT_Ceramic", RobotPalette.Ceramic, 0.05f, 0.55f);
            _ceramicDark = RobotPalette.CreateLit("TOOT_CeramicInset", RobotPalette.CeramicShadow, 0.1f, 0.4f);
            _graphite = RobotPalette.CreateLit("TOOT_Graphite", RobotPalette.Graphite, 0.45f, 0.5f);
            _brass = RobotPalette.CreateLit("TOOT_Brass", RobotPalette.Brass, 0.75f, 0.65f);
            _lens = RobotPalette.CreateLit("TOOT_Lens", RobotPalette.Ink, 0.25f, 0.92f);
            _iris = RobotPalette.CreateEmissive("TOOT_Iris", RobotPalette.Ink, RobotPalette.CeladonGlow, 2.2f);
            _catchlight = RobotPalette.CreateEmissive("TOOT_Catchlight", RobotPalette.Paper, RobotPalette.Paper, 1.5f);
            _celadonGlow = RobotPalette.CreateEmissive("TOOT_CeladonGlow", RobotPalette.Celadon, RobotPalette.CeladonGlow, 1.8f);
        }

        private static void BevelHead(Transform head)
        {
            // Rounded binocular bridge using two overlapping cylinders along X
            CreatePart(head, "BridgeLeft", PrimitiveType.Cylinder, _ceramic,
                new Vector3(-0.28f, 0f, 0f), new Vector3(0.98f, 0.44f, 0.96f)).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            CreatePart(head, "BridgeRight", PrimitiveType.Cylinder, _ceramic,
                new Vector3(0.28f, 0f, 0f), new Vector3(0.98f, 0.44f, 0.96f)).transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        }

        private static Transform BuildEye(Transform head, string name, Vector3 localPos,
            out Transform iris, out Transform upperLid, out Transform lowerLid)
        {
            var socket = CreatePart(head, name, PrimitiveType.Sphere, _ceramic,
                localPos, new Vector3(0.46f, 0.46f, 0.46f)).transform;
            CreatePart(socket, "Barrel", PrimitiveType.Cylinder, _graphite,
                new Vector3(0f, 0f, 0.12f), new Vector3(0.82f, 0.24f, 0.82f)).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            CreatePart(socket, "BrassRing", PrimitiveType.Cylinder, _brass,
                new Vector3(0f, 0f, 0.27f), new Vector3(0.74f, 0.035f, 0.74f)).transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            CreatePart(socket, "LensGlass", PrimitiveType.Sphere, _lens,
                new Vector3(0f, 0f, 0.28f), new Vector3(0.68f, 0.68f, 0.16f));

            // Iris pivots slightly inside the lens so gaze saccades are visible
            var irisPivot = new GameObject($"{name}_IrisPivot").transform;
            irisPivot.SetParent(socket, false);
            irisPivot.localPosition = new Vector3(0f, 0f, 0.29f);
            iris = CreatePart(irisPivot, "Iris", PrimitiveType.Sphere, _iris,
                new Vector3(0f, 0f, 0.025f), new Vector3(0.34f, 0.34f, 0.08f)).transform;
            CreatePart(irisPivot, "Catchlight", PrimitiveType.Sphere, _catchlight,
                new Vector3(-0.08f, 0.09f, 0.065f), new Vector3(0.10f, 0.10f, 0.04f));

            // Upper and lower eyelids sit on hinge pivots at top/bottom of the lens
            var upperPivot = new GameObject($"{name}_UpperLidHinge").transform;
            upperPivot.SetParent(socket, false);
            upperPivot.localPosition = new Vector3(0f, 0.30f, 0.30f);
            upperLid = CreatePart(upperPivot, "UpperLid", PrimitiveType.Sphere, _ceramic,
                new Vector3(0f, -0.22f, -0.02f), new Vector3(0.72f, 0.40f, 0.14f)).transform;

            var lowerPivot = new GameObject($"{name}_LowerLidHinge").transform;
            lowerPivot.SetParent(socket, false);
            lowerPivot.localPosition = new Vector3(0f, -0.30f, 0.30f);
            lowerLid = CreatePart(lowerPivot, "LowerLid", PrimitiveType.Sphere, _ceramic,
                new Vector3(0f, 0.18f, -0.02f), new Vector3(0.72f, 0.30f, 0.14f)).transform;
            return socket;
        }

        private static Transform BuildFin(Transform head, string name, Vector3 pos, bool isLeft)
        {
            var pivot = new GameObject(name).transform;
            pivot.SetParent(head, false);
            pivot.localPosition = pos;
            CreatePart(pivot, "FinBlade", PrimitiveType.Cube, _ceramic,
                new Vector3(isLeft ? -0.10f : 0.10f, 0.06f, 0f), new Vector3(0.16f, 0.30f, 0.06f))
                .transform.localRotation = Quaternion.Euler(0f, 0f, isLeft ? 18f : -18f);
            CreatePart(pivot, "FinTip", PrimitiveType.Sphere, _celadonGlow,
                new Vector3(isLeft ? -0.16f : 0.16f, 0.20f, 0f), Vector3.one * 0.07f);
            return pivot;
        }

        private static void BuildArm(RobotRig rig, Transform parent, bool isLeft, out Transform shoulder, out Transform elbow)
        {
            float side = isLeft ? -1f : 1f;
            var shoulderObj = CreatePart(parent, isLeft ? "LeftShoulder" : "RightShoulder", PrimitiveType.Sphere, _graphite,
                new Vector3(side * 0.23f, 0.60f, 0f), Vector3.one * 0.11f);
            shoulder = shoulderObj.transform;
            CreatePart(shoulder, "UpperArm", PrimitiveType.Capsule, _ceramic,
                new Vector3(side * 0.07f, -0.09f, 0f), new Vector3(0.07f, 0.10f, 0.07f))
                .transform.localRotation = Quaternion.Euler(0f, 0f, side * -22f);
            var elbowObj = CreatePart(shoulder, isLeft ? "LeftElbow" : "RightElbow", PrimitiveType.Sphere, _brass,
                new Vector3(side * 0.13f, -0.18f, 0.01f), Vector3.one * 0.075f);
            elbow = elbowObj.transform;
            CreatePart(elbow, "Forearm", PrimitiveType.Capsule, _ceramic,
                new Vector3(0f, -0.07f, 0.04f), new Vector3(0.065f, 0.08f, 0.065f))
                .transform.localRotation = Quaternion.Euler(-18f, 0f, 0f);
            CreatePart(elbow, "Hand", PrimitiveType.Sphere, _graphite,
                new Vector3(0f, -0.15f, 0.07f), new Vector3(0.09f, 0.08f, 0.10f));
        }

        private static GameObject CreatePart(Transform parent, string name, PrimitiveType type, Material mat, Vector3 localPos, Vector3 localScale)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            Object.Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }
    }
}
