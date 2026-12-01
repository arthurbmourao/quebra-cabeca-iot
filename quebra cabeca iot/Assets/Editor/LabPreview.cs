using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace IoTLab.Editor
{
    /// <summary>
    /// Renders the lab from a few fixed points of view to PNG files in Build/Preview, to check the room and the
    /// components without opening the game. It builds the lab in the scene the same way play mode does.
    /// Menu "IoT Lab / Capture Lab Views", or from the command line (needs a graphics device, so no -nographics):
    /// Unity -batchmode -quit -projectPath [project] -executeMethod IoTLab.Editor.LabPreview.Capture
    /// </summary>
    public static class LabPreview
    {
        public const string OutputFolder = "Build/Preview";
        private const int Width = 1280;
        private const int Height = 720;

        private readonly struct View
        {
            public readonly string Name;
            public readonly Vector3 Position;
            public readonly Vector3 LookAt;

            public View(string name, Vector3 position, Vector3 lookAt)
            {
                Name = name;
                Position = position;
                LookAt = lookAt;
            }
        }

        [MenuItem("IoT Lab/Capture Lab Views")]
        public static void Capture()
        {
            EditorSceneManager.OpenScene("Assets/Scenes/SampleScene.unity", OpenSceneMode.Single);

            var environment = Object.FindAnyObjectByType<LabEnvironment>();
            environment.Build();
            Object.FindAnyObjectByType<LabLighting>().Apply();
            Object.FindAnyObjectByType<ComponentSpawner>().Spawn();

            Camera camera = Camera.main;
            Vector3 start = environment.CameraStartPosition;
            Vector3 bench = environment.CameraStartTarget;

            var views = new[]
            {
                new View("1_start", start, bench),
                new View("2_back_wall", new Vector3(0f, 1.6f, -1.2f), new Vector3(0f, 1.5f, 3f)),
                new View("3_left_wall", new Vector3(1.2f, 1.6f, 0f), new Vector3(-3.5f, 1.4f, 0f)),
                new View("4_right_wall", new Vector3(-1.2f, 1.6f, 0f), new Vector3(3.5f, 1.2f, 0f)),
                new View("5_front_wall", new Vector3(0f, 1.6f, 1.6f), new Vector3(0f, 1.2f, -3f)),
                new View("6_ceiling", new Vector3(0f, 1.6f, -1.6f), new Vector3(0f, 3f, 1f)),
                new View("7_overview", new Vector3(3.0f, 2.6f, -2.5f), new Vector3(0f, 0.9f, 0f)),
                new View("8_bench_close", new Vector3(0f, 1.35f, -0.9f), new Vector3(0f, 0.9f, 0.1f))
            };

            Directory.CreateDirectory(OutputFolder);
            var target = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            var previousTarget = camera.targetTexture;
            Vector3 previousPosition = camera.transform.position;
            Quaternion previousRotation = camera.transform.rotation;

            try
            {
                camera.targetTexture = target;

                // The first render of a session still lacks the ambient light and the shader variants, and comes out
                // wrong. Two throwaway renders first, so every saved view is made in the same state.
                camera.transform.SetPositionAndRotation(views[0].Position, Quaternion.LookRotation(views[0].LookAt - views[0].Position, Vector3.up));
                camera.Render();
                camera.Render();

                foreach (View view in views)
                {
                    camera.transform.position = view.Position;
                    camera.transform.rotation = Quaternion.LookRotation(view.LookAt - view.Position, Vector3.up);
                    camera.Render();

                    var texture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
                    RenderTexture.active = target;
                    texture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                    texture.Apply();
                    RenderTexture.active = null;

                    string path = Path.Combine(OutputFolder, view.Name + ".png");
                    File.WriteAllBytes(path, texture.EncodeToPNG());
                    Object.DestroyImmediate(texture);
                    Debug.Log("LabPreview: " + Path.GetFullPath(path));
                }
            }
            finally
            {
                camera.targetTexture = previousTarget;
                camera.transform.SetPositionAndRotation(previousPosition, previousRotation);
                target.Release();
                Object.DestroyImmediate(target);
            }
        }
    }
}
