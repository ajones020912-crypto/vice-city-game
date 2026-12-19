using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Profiling;

// Logs managed / native memory a few times while the game loads, so the phone memory problem can be read off the
// browser console ("[Mem] ..."). Cheap: a handful of log lines in the first minute, nothing afterwards.
public class MemLog : MonoBehaviour
{
    IEnumerator Start()
    {
        Log("start"); ByType("start");
        foreach (var s in new[] { 2f, 5f, 10f, 20f, 40f }) { yield return new WaitForSecondsRealtime(s); Log("t+" + s); if (s == 5f || s == 20f) ByType("t+" + s); }
    }

    static void Log(string tag)
    {
        const float MB = 1048576f;
        Debug.Log($"[Mem] {tag}: managed used {GC.GetTotalMemory(false) / MB:0}MB, mono heap {Profiler.GetMonoHeapSizeLong() / MB:0}MB, " +
                  $"unity reserved {Profiler.GetTotalReservedMemoryLong() / MB:0}MB, allocated {Profiler.GetTotalAllocatedMemoryLong() / MB:0}MB, " +
                  $"gc runs {GC.CollectionCount(0)}, tex {Texture.currentTextureMemory / MB:0}MB");
    }

    // the biggest asset types by runtime size, e.g. "Texture2D 180MB x412, Mesh 35MB x2100": shows what the native memory is
    static void ByType(string tag)
    {
        try
        {
            var sum = new Dictionary<string, long>(); var cnt = new Dictionary<string, int>();
            foreach (var o in Resources.FindObjectsOfTypeAll<UnityEngine.Object>())
            {
                long b = Profiler.GetRuntimeMemorySizeLong(o); if (b <= 0) continue;
                string k = o.GetType().Name; sum[k] = (sum.TryGetValue(k, out var v) ? v : 0) + b; cnt[k] = (cnt.TryGetValue(k, out var c) ? c : 0) + 1;
            }
            var top = sum.OrderByDescending(kv => kv.Value).Take(10).Select(kv => $"{kv.Key} {kv.Value / 1048576f:0}MB x{cnt[kv.Key]}");
            Debug.Log($"[Mem] {tag} by type: " + string.Join(", ", top));
        }
        catch (System.Exception e) { Debug.Log("[Mem] by type failed: " + e.Message); }
    }
}
