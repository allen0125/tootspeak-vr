using UnityEngine;
using UnityEngine.Rendering;
using TootSpeak.VR.Unity.Robot;
using TootSpeak.VR.Unity.UI;

namespace TootSpeak.VR.Unity.Bootstrap
{
    /// <summary>
    /// Composition root for the Quest 3 study nook. Can be attached to an empty GameObject
    /// in the scene (or auto-created via RuntimeInitializeOnLoadMethod) to assemble the full
    /// environment, native uGUI panel, TOOT-01 robot and voice tutor at runtime.
    /// </summary>
    public sealed class AppBootstrap : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (FindFirstObjectByType<AppBootstrap>() != null) return;
            var go = new GameObject("[TootSpeakVR] Bootstrap");
            go.AddComponent<AppBootstrap>();
        }

        private void Awake()
        {
            SetupEnvironment();
            var cameraTransform = SetupCamera();

            var panelRoot = new GameObject("VRStudyPanel");
            panelRoot.transform.position = new Vector3(0f, 1.62f, 2.05f);
            panelRoot.transform.rotation = Quaternion.identity;
            var panel = panelRoot.AddComponent<StudyPanelController>();
            panel.BuildUI();

            var robotRoot = new GameObject("RobotStage");
            var rig = RobotBuilder.Build(new Vector3(-1.18f, 0.42f, 1.65f), Quaternion.Euler(0f, 14f, 0f));
            var animator = robotRoot.AddComponent<RobotAnimator>();
            animator.Initialize(rig, cameraTransform);

            var tutorRoot = new GameObject("VoiceTutor");
            var tutor = tutorRoot.AddComponent<VoiceTutorController>();
            tutor.Initialize(panel, animator);

            var library = new LessonLibrary();
            var lessons = library.LoadAll();
            tutor.SetLesson(lessons.Count > 0 ? lessons[0] : LessonLibrary.CreateSampleLesson());

            animator.PlayGesture("wave");
        }

        private static void SetupEnvironment()
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = RobotPalette.MistLight;
            RenderSettings.ambientEquatorColor = RobotPalette.Mist;
            RenderSettings.ambientGroundColor = RobotPalette.Ink;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = RobotPalette.Ink;
            RenderSettings.fogDensity = 0.035f;

            var matFloor = RobotPalette.CreateLit("Nook_Floor", RobotPalette.Mist, 0.05f, 0.35f);
            var matWall = RobotPalette.CreateLit("Nook_Wall", RobotPalette.Ink, 0.0f, 0.25f);
            var matWood = RobotPalette.CreateLit("Nook_DeskWood", RobotPalette.Brass * 0.55f, 0.0f, 0.42f);
            var matTrim = RobotPalette.CreateEmissive("Nook_Trim", RobotPalette.Mist, RobotPalette.Celadon * 0.5f, 0.8f);

            CreateBox("Floor", new Vector3(0f, -0.04f, 2f), new Vector3(8f, 0.08f, 8f), matFloor);
            CreateBox("BackWall", new Vector3(0f, 2.2f, 4.4f), new Vector3(8f, 4.4f, 0.15f), matWall);
            CreateBox("SideWallL", new Vector3(-3.8f, 2.2f, 1.5f), new Vector3(0.15f, 4.4f, 6f), matWall);
            CreateBox("SideWallR", new Vector3(3.8f, 2.2f, 1.5f), new Vector3(0.15f, 4.4f, 6f), matWall);
            CreateBox("Desk", new Vector3(0f, 0.76f, 1.85f), new Vector3(2.9f, 0.06f, 0.9f), matWood);
            CreateBox("DeskLegL", new Vector3(-1.3f, 0.37f, 1.85f), new Vector3(0.08f, 0.74f, 0.75f), matWall);
            CreateBox("DeskLegR", new Vector3(1.3f, 0.37f, 1.85f), new Vector3(0.08f, 0.74f, 0.75f), matWall);
            CreateBox("WallAccent", new Vector3(0f, 2.85f, 4.30f), new Vector3(3.4f, 0.03f, 0.04f), matTrim);

            var keyGo = new GameObject("WarmKeyLight");
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = new Color(1f, 0.92f, 0.80f);
            key.intensity = 1.15f;
            key.shadows = LightShadows.Soft;
            keyGo.transform.rotation = Quaternion.Euler(48f, -28f, 0f);

            var fillGo = new GameObject("CoolFillLight");
            fillGo.transform.position = new Vector3(0f, 2.8f, 1.0f);
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Point;
            fill.color = RobotPalette.Celadon;
            fill.intensity = 0.6f;
            fill.range = 5f;
        }

        private static Transform SetupCamera()
        {
            var existing = Camera.main;
            if (existing != null) return existing.transform;
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = go.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = RobotPalette.Ink;
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 60f;
            go.transform.position = new Vector3(0f, 1.6f, 0f);
            return go.transform;
        }

        private static GameObject CreateBox(string name, Vector3 pos, Vector3 scale, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }
    }
}
