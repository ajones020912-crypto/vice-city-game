using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Profiling;

// Logs managed / native memory a few times while the game loads, so the phone memory problem can be read off the
// browser console ("[Mem] ..."). Cheap: a handful of log lines in the first minute, nothing afterwards.
public class MemLog : MonoBehaviour
{
    IEnumerator Start()
    {
        Log("start");
        foreach (var s in new[] { 2f, 5f, 10f, 20f, 40f }) { yield return new WaitForSecondsRealtime(s); Log("t+" + s); }
    }

    static void Log(string tag)
    {
        const float MB = 1048576f;
        Debug.Log($"[Mem] {tag}: managed used {GC.GetTotalMemory(false) / MB:0}MB, mono heap {Profiler.GetMonoHeapSizeLong() / MB:0}MB, " +
                  $"unity reserved {Profiler.GetTotalReservedMemoryLong() / MB:0}MB, allocated {Profiler.GetTotalAllocatedMemoryLong() / MB:0}MB, " +
                  $"gc runs {GC.CollectionCount(0)}, tex {Texture.currentTextureMemory / MB:0}MB");
    }
}
