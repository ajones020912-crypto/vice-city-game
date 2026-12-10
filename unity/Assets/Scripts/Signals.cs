using System.Collections.Generic;
using UnityEngine;

// Traffic-light lamps (buildSignals / updateSignals): three lamps per signal head, lit by sigState on the shared
// 28 s cycle (horizontal roads green 0-10 s, amber to 12 s; vertical roads green 14-24 s, amber to 26 s, per-junction
// offset). The poles and housings are part of the exported city; this draws the lamps on top, GPU-instanced.
public class Signals : MonoBehaviour
{
    public Transform player;
    Mesh disc;
    readonly Material[] mats = new Material[6];          // [lamp*2 + lit]
    readonly List<Matrix4x4>[] lists = new List<Matrix4x4>[6];
    static readonly Color[] SCOL = { new Color(1f, .12f, .1f), new Color(1f, .8f, .1f), new Color(.15f, 1f, .3f) };

    void Start()
    {
        disc = new Mesh();
        var v = new List<Vector3> { Vector3.zero }; var tri = new List<int>();
        for (int i = 0; i <= 24; i++) { float a = i / 24f * Mathf.PI * 2; v.Add(new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0)); }
        for (int i = 1; i <= 24; i++) { tri.Add(0); tri.Add(i); tri.Add(i + 1); }
        disc.SetVertices(v); disc.SetTriangles(tri, 0); disc.RecalculateBounds();
        var sh = Shader.Find("ViceCity/Lamp");
        for (int lamp = 0; lamp < 3; lamp++)
            for (int lit = 0; lit < 2; lit++)
            {
                var c = SCOL[lamp] * (lit == 1 ? 1f : .035f); c.a = 1;
                var m = new Material(sh) { enableInstancing = true };
                m.SetColor("_Color", c.gamma);
                mats[lamp * 2 + lit] = m; lists[lamp * 2 + lit] = new List<Matrix4x4>();
            }
    }

    void Update()
    {
        if (!RoadNet.Ready || disc == null || mats[0] == null || mats[0].shader == null) return;
        foreach (var l in lists) l.Clear();
        float px = player ? -player.position.x : 0, pz = player ? player.position.z : 0;
        var scale = new Vector3(.225f, .225f, 1f);
        foreach (var hd in RoadNet.heads)
        {
            float dx = hd.x - px, dz = hd.z - pz; if (dx * dx + dz * dz > 450 * 450) continue;
            int active = RoadNet.SigState(RoadNet.nodes[hd.n], GameState.time, hd.axis);
            var rot = Quaternion.Euler(0, -hd.a * Mathf.Rad2Deg, 0);
            for (int lamp = 0; lamp < 3; lamp++)
            {
                var pos = new Vector3(-hd.x, hd.y + 1.42f - lamp * .56f, hd.z);
                lists[lamp * 2 + (lamp == active ? 1 : 0)].Add(Matrix4x4.TRS(pos, rot, scale));
            }
        }
        for (int i = 0; i < 6; i++)
        {
            var l = lists[i];
            for (int k = 0; k < l.Count; k += 1023)
                Graphics.DrawMeshInstanced(disc, 0, mats[i], l.GetRange(k, Mathf.Min(1023, l.Count - k)));
        }
    }
}
