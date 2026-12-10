using System.Collections.Generic;
using UnityEngine;

// The browser game's building collision boxes in its own coordinates, in the same 24 m spatial hash it uses
// (addCol / queryCols / circleBox in index.html). Used by the car model; the player uses Unity BoxColliders.
public static class WorldColliders
{
    public struct Box { public float x0, z0, x1, z1, h, gy; }

    const float CG = 24f;
    static readonly Dictionary<long, List<int>> grid = new Dictionary<long, List<int>>();
    static readonly List<Box> boxes = new List<Box>();
    static readonly List<Box> result = new List<Box>();
    static readonly HashSet<int> seen = new HashSet<int>();

    static long Key(int gx, int gz) => ((long)gx << 32) ^ (uint)gz;

    public static void Add(Box b)
    {
        int id = boxes.Count; boxes.Add(b);
        for (int gx = Mathf.FloorToInt(b.x0 / CG); gx <= Mathf.FloorToInt(b.x1 / CG); gx++)
            for (int gz = Mathf.FloorToInt(b.z0 / CG); gz <= Mathf.FloorToInt(b.z1 / CG); gz++)
            {
                var k = Key(gx, gz);
                if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<int>();
                l.Add(id);
            }
    }

    public static List<Box> Query(float x, float z, float r)
    {
        result.Clear(); seen.Clear();
        for (int gx = Mathf.FloorToInt((x - r) / CG); gx <= Mathf.FloorToInt((x + r) / CG); gx++)
            for (int gz = Mathf.FloorToInt((z - r) / CG); gz <= Mathf.FloorToInt((z + r) / CG); gz++)
                if (grid.TryGetValue(Key(gx, gz), out var l))
                    foreach (var id in l) if (seen.Add(id)) result.Add(boxes[id]);
        return result;
    }

    public static bool CircleBox(float px, float pz, float r, Box c, out float nx, out float nz, out float pen)
    {
        float cx = Mathf.Clamp(px, c.x0, c.x1), cz = Mathf.Clamp(pz, c.z0, c.z1);
        float dx = px - cx, dz = pz - cz, d = Mathf.Sqrt(dx * dx + dz * dz);
        nx = nz = pen = 0;
        if (d >= r) return false;
        if (d < 1e-4f)
        {
            float l = px - c.x0, rr = c.x1 - px, t = pz - c.z0, b = c.z1 - pz, m = Mathf.Min(Mathf.Min(l, rr), Mathf.Min(t, b));
            if (m == l) { nx = -1; d = -l; } else if (m == rr) { nx = 1; d = -rr; } else if (m == t) { nz = -1; d = -t; } else { nz = 1; d = -b; }
            pen = r - d; return true;
        }
        nx = dx / d; nz = dz / d; pen = r - d; return true;
    }
}
