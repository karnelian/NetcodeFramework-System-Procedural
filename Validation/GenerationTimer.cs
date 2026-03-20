using UnityEngine;
using System.Diagnostics;

namespace GenreFramework.Procedural
{
    /// <summary>맵 생성 시간 측정 유틸리티</summary>
    public static class GenerationTimer
    {
        private static readonly Stopwatch _sw = new();

        public static void Start() => _sw.Restart();

        public static float StopAndLog(string generatorName, bool enableLog)
        {
            _sw.Stop();
            var ms = (float)_sw.Elapsed.TotalMilliseconds;
            if (enableLog)
                UnityEngine.Debug.Log($"[{generatorName}] 생성 시간: {ms:F1}ms");
            return ms;
        }
    }
}
