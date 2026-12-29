#if DEVELOPMENT_BUILD
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace NeonDash
{
    /// <summary>Development builds only: run with "-perf file.txt" (and "-graphics 0..2") to log frame times for 20 s of running (nothing can end the run) and quit.
    /// Slow frames are listed with where their time went. A screenshot is saved next to the file.</summary>
    static class PerfProbe
    {
        [RuntimeInitializeOnLoadMethod]
        static void Start()
        {
            var args = System.Environment.GetCommandLineArgs();
            int i = System.Array.IndexOf(args, "-perf"), g = System.Array.IndexOf(args, "-graphics");
            if (i < 0 || i + 1 >= args.Length) return;
            Save.UseSlot("neondash.perf"); if (g > 0) { Save.Data.graphics = int.Parse(args[g + 1]); Save.Write(); }
            if (System.Array.IndexOf(args, "-silent") > 0) Object.FindAnyObjectByType<AudioDirector>().enabled = false;      // to see what sound costs
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            new GameObject("PerfProbe").AddComponent<Runner>().path = args[i + 1];
        }

        sealed class Runner : MonoBehaviour
        {
            public string path;
            readonly List<float> times = new List<float>(8192);
            readonly List<string> slow = new List<string>();
            readonly FrameTiming[] timing = new FrameTiming[1];
            GameFlow flow; RunnerMotor motor; float began = -1f; int gc; bool idle; Unity.Profiling.ProfilerRecorder garbage;

            void Start() { flow = FindAnyObjectByType<GameFlow>(); motor = FindAnyObjectByType<RunnerMotor>(); FindAnyObjectByType<ObstacleField>().Invulnerable = true;
                var args = System.Environment.GetCommandLineArgs();
                bool empty = System.Array.IndexOf(args, "-empty") > 0;           // hides the whole game: what is left is the computer
                idle = empty || System.Array.IndexOf(args, "-idle") > 0;         // stays in the menu
                if (empty) foreach (var r in gameObject.scene.GetRootGameObjects()) if (r != gameObject && r.GetComponentInChildren<Camera>() == null) r.SetActive(false);
                garbage = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Memory, "GC Allocated In Frame", 600);
            }

            void Update()
            {
                float now = Time.realtimeSinceStartup;
                if (now < 4f) return;
                                if (flow.State == GameState.Menu && !idle) flow.Play();
                if (motor.Distance < 25f && !idle) return;                       // past loading and the opening swing
                if (began < 0f) { began = now; gc = System.GC.CollectionCount(0); return; }
                float ms = Time.unscaledDeltaTime * 1000f; times.Add(ms);
                FrameTimingManager.CaptureFrameTimings();
                if (ms > 33f && FrameTimingManager.GetLatestTimings(1, timing) > 0)
                    slow.Add($"{now - began:F1}s {ms:F0}ms (main {timing[0].cpuMainThreadFrameTime:F0}, render {timing[0].cpuRenderThreadFrameTime:F0}, gpu {timing[0].gpuFrameTime:F0})");
                if (now - began < 20f) return;
                ScreenCapture.CaptureScreenshot(Path.ChangeExtension(path, ".png"));
                float sum = 0f; foreach (var t in times) sum += t;
                times.Sort(); float At(float share) => times[(int)((times.Count - 1) * share)];
                File.WriteAllText(path, $"{Screen.width}x{Screen.height} graphics {GraphicsLevel.Current}: avg {times.Count * 1000f / sum:F1} fps, median {At(0.5f):F1} ms, p95 {At(0.95f):F1}, p99 {At(0.99f):F1}, worst {times[^1]:F0}, {slow.Count} of {times.Count} over 33 ms, gc runs {System.GC.CollectionCount(0) - gc}, garbage {Garbage():F0} bytes a frame, ran {motor.Distance:F0} m\n" + string.Join("\n", slow));
                enabled = false; Invoke(nameof(Quit), 0.5f);
            }

            double Garbage() { double all = 0; for (int i = 0; i < garbage.Count; i++) all += garbage.GetSample(i).Value; return garbage.Count > 0 ? all / garbage.Count : -1; }

            void Quit() { PlayerPrefs.DeleteKey("neondash.perf"); Application.Quit(); }
        }
    }
}
#endif
