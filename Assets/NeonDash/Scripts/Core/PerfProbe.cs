#if DEVELOPMENT_BUILD
using System.IO;
using UnityEngine;

namespace NeonDash
{
    /// <summary>Development builds only: run with "-perf file.txt" to log frame times for 20 s (nothing can end the run) and quit. A screenshot is saved next to it.</summary>
    static class PerfProbe
    {
        [RuntimeInitializeOnLoadMethod]
        static void Start()
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-perf");
            if (i < 0 || i + 1 >= args.Length) return;
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            new GameObject("PerfProbe").AddComponent<Runner>().path = args[i + 1];
        }

        sealed class Runner : MonoBehaviour
        {
            public string path;
            readonly System.Collections.Generic.List<float> times = new System.Collections.Generic.List<float>(8192);
            void Update()
            {
                if (Time.realtimeSinceStartup < 4f) return;
                if (times.Count == 0) { var flow = FindAnyObjectByType<GameFlow>(); if (flow != null) flow.Play(); ScreenCapture.CaptureScreenshot(Path.ChangeExtension(path, ".png")); var field = FindAnyObjectByType<ObstacleField>(); if (field != null) field.Invulnerable = true; }
                times.Add(Time.unscaledDeltaTime);
                if (Time.realtimeSinceStartup < 24f) return;
                float sum = 0f; foreach (var t in times) sum += t;
                times.Sort();
                var motor = FindAnyObjectByType<RunnerMotor>();
                File.WriteAllText(path, $"{Screen.width}x{Screen.height} {QualitySettings.names[QualitySettings.GetQualityLevel()]}: avg {times.Count / sum:F1} fps, 1% low {1f / times[(int)(times.Count * 0.99f)]:F1} fps, worst {times[^1] * 1000f:F0} ms, ran {motor.Distance:F0} m");
                enabled = false; Application.Quit();
            }
        }
    }
}
#endif
