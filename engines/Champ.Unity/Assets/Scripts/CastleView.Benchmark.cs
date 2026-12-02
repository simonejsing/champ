using System.Collections.Generic;
using System.IO;
using Champ.Sim;
using UnityEngine;

namespace Champ.Unity
{
    // ---- Benchmark ----
    //
    // Run the player with -benchmark to measure rendering: the hero stands in the keep (where most
    // torches are in view) and then out at the Forest, frame times are recorded at each with vsync
    // off, written to benchmark.txt beside the executable, and the player quits.
    public sealed partial class CastleView
    {
        const float BenchSettle = 2f;
        const float BenchMeasure = 5f;

        static readonly bool Benchmarking = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-benchmark") >= 0;

        readonly List<float> _benchFrames = new List<float>();
        readonly List<string> _benchLines = new List<string>();
        int _benchStage = -1;
        float _benchStageStart;

        // Places worth measuring, in order: the keep's courtyard and the Forest's clearing.
        Vec2 BenchSpot(int stage) => stage == 0 ? CastleWorld.Home : _world.Objectives[0].Center;
        static string BenchName(int stage) => stage == 0 ? "keep" : "forest";

        void TickBenchmark()
        {
            if (!Benchmarking)
                return;
            if (_benchStage < 0)
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                ApplyBenchVariant();
                _world.Invulnerable = true;
                _world.WavesPaused = true;
                StartBenchStage(0);
                return;
            }

            _world.PlaceHero(BenchSpot(_benchStage));
            var t = Time.unscaledTime - _benchStageStart;
            if (t < BenchSettle)
                return;
            if (t < BenchSettle + BenchMeasure)
            {
                if (_benchFrames.Count == 0)
                {
                    var shot = BenchArg("-bench-shot", -1f);
                    if (shot >= 0f)
                        ScreenCapture.CaptureScreenshot(Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".",
                            $"bench-{BenchName(_benchStage)}-{shot:0}.png"));
                }

                _benchFrames.Add(Time.unscaledDeltaTime * 1000f);
                return;
            }

            _benchFrames.Sort();
            var sum = 0f;
            foreach (var f in _benchFrames)
                sum += f;
            var avg = sum / Mathf.Max(1, _benchFrames.Count);
            var p95 = _benchFrames.Count == 0 ? 0f : _benchFrames[(int)(_benchFrames.Count * 0.95f)];
            _benchLines.Add($"{BenchName(_benchStage)}: {1000f / avg:0} fps, {avg:0.00} ms average, {p95:0.00} ms p95, {_benchFrames.Count} frames at {Screen.width}x{Screen.height}");

            if (_benchStage + 1 < 2)
            {
                StartBenchStage(_benchStage + 1);
                return;
            }

            var path = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", "benchmark.txt");
            File.WriteAllLines(path, _benchLines);
            Application.Quit();
        }

        // A number given on the command line after name, or fallback.
        static float BenchArg(string name, float fallback)
        {
            var args = System.Environment.GetCommandLineArgs();
            var i = System.Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length && float.TryParse(args[i + 1], out var v) ? v : fallback;
        }

        // Experiments without a rebuild: -bench-shadowres N (torch shadow cube size), -bench-msaa N,
        // -bench-noshadows (torches cast none, a floor to measure against).
        void ApplyBenchVariant()
        {
            var args = System.Environment.GetCommandLineArgs();
            var label = new List<string>();
            for (var i = 0; i < args.Length; i++)
            {
                var next = i + 1 < args.Length ? args[i + 1] : "";
                switch (args[i])
                {
                    case "-bench-shadowres":
                        foreach (var l in _torchLights)
                            l.shadowCustomResolution = int.Parse(next);
                        label.Add("torch shadows " + next);
                        break;
                    case "-bench-msaa":
                        QualitySettings.antiAliasing = int.Parse(next);
                        label.Add("msaa " + next);
                        break;
                    case "-bench-chunk":
                        label.Add("ground chunks " + next);
                        break;
                    case "-bench-noshadows":
                        foreach (var l in _torchLights)
                            l.shadows = LightShadows.None;
                        label.Add("no torch shadows");
                        break;
                    case "-bench-deferred":
                        _camera.renderingPath = RenderingPath.DeferredShading;
                        label.Add("deferred, actually " + _camera.actualRenderingPath);
                        break;
                    case "-bench-allshadows":
                        foreach (var l in _torchLights)
                            l.shadows = LightShadows.Hard;
                        label.Add("every torch shadowed");
                        break;
                }
            }

            _benchLines.Add(label.Count == 0 ? "as built" : string.Join(", ", label));
        }

        void StartBenchStage(int stage)
        {
            _benchStage = stage;
            _benchStageStart = Time.unscaledTime;
            _benchFrames.Clear();
            _world.PlaceHero(BenchSpot(stage));
        }
    }
}
