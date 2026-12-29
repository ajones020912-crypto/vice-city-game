using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;

// NIGHT_LIGHTS_V1: the city lights up at night, as in the browser game (js/night-lights.js).
//  - a soft glow halo around every streetlight head and along every neon tube (ViceCity/Glow, additive billboards)
//  - neon outlines along the rooflines of art deco, hotel and mission buildings and up some deco corners
//    (ViceCity/Neon, pushed into HDR at night so the bloom catches it)
//  - the six streetlights nearest the camera cast real light on the street at night
//  - a share of lit windows switch off in the small hours (_VCLightsOff, read by ViceCity/Real)
// The browser records everything and tools/unity-export/run-nightlights.js writes World/real/nightlights.bin.
public class NightLights : MonoBehaviour
{
    Vector3[] lamps;
    readonly List<Light> pool = new List<Light>();
    readonly List<Renderer> halos = new List<Renderer>();
    Material glowMat, neonMat;
    float nearT;

    async void Start()
    {
        byte[] data;
        string url = Application.streamingAssetsPath + "/World/real/nightlights.bin";
        using (var r = UnityWebRequest.Get(url))
        {
            var op = r.SendWebRequest(); while (!op.isDone) await System.Threading.Tasks.Task.Yield();
            if (r.result != UnityWebRequest.Result.Success) { Debug.LogWarning("NightLights: " + r.error); return; }
            data = r.downloadHandler.data;
        }
        if (this == null || data == null || data.Length < 16 || data[0] != 'N' || data[1] != 'L' || data[2] != 'T' || data[3] != '1') { Debug.LogWarning("NightLights: bad nightlights.bin"); return; }
        int nl = System.BitConverter.ToInt32(data, 4), nh = System.BitConverter.ToInt32(data, 8), nr = System.BitConverter.ToInt32(data, 12);
        if (data.Length < 16 + nl * 12 + nh * 20 + nr * 28) { Debug.LogWarning("NightLights: truncated nightlights.bin"); return; }
        int o = 16;
        float F() { float v = System.BitConverter.ToSingle(data, o); o += 4; return v; }

        var gs = Shader.Find("ViceCity/Glow"); var ns = Shader.Find("ViceCity/Neon");
        glowMat = gs ? new Material(gs) { name = "NightLights glow" } : null;
        neonMat = ns ? new Material(ns) { name = "NightLights neon" } : new Material(Shader.Find("Standard"));

        // game -> Unity: x flips
        lamps = new Vector3[nl];
        var hp = new List<Vector3>(); var hs = new List<float>(); var hc = new List<Color32>();
        var warm = new Color32(140, 109, 70, 255);   // streetlight halos, toned down
        for (int i = 0; i < nl; i++)
        {
            float x = F(), y = F(), z = F();
            lamps[i] = new Vector3(-x, y, z);
            hp.Add(lamps[i]); hs.Add(3.4f); hc.Add(warm);
        }
        for (int i = 0; i < nh; i++)
        {
            float x = F(), y = F(), z = F(), s = F();
            hp.Add(new Vector3(-x, y, z)); hs.Add(s); hc.Add(new Color32(data[o], data[o + 1], data[o + 2], 255)); o += 4;
        }
        var rb = new List<(Vector3 lo, Vector3 hi, Color32 c)>();
        for (int i = 0; i < nr; i++)
        {
            float x0 = F(), y0 = F(), z0 = F(), x1 = F(), y1 = F(), z1 = F();
            rb.Add((new Vector3(-x1, y0, z0), new Vector3(-x0, y1, z1), new Color32(data[o], data[o + 1], data[o + 2], 255))); o += 4;
        }

        if (glowMat) BuildHalos(hp, hs, hc);
        BuildNeon(rb);
        // a few real lights that follow the camera from streetlight to streetlight
        int count = GameState.Lite ? 2 : 6;
        for (int i = 0; i < count; i++)
        {
            var l = new GameObject("Streetlight " + i).AddComponent<Light>();
            l.transform.SetParent(transform, false);
            l.type = LightType.Point; l.range = 24; l.intensity = 0; l.color = new Color(1f, .82f, .58f);
            l.shadows = LightShadows.None; l.enabled = false;
            pool.Add(l);
        }
    }

    void BuildHalos(List<Vector3> p, List<float> s, List<Color32> c)
    {
        const int Per = 16000;   // quads per mesh (4 vertices each, fits 16-bit indices)
        for (int start = 0; start < p.Count; start += Per)
        {
            int n = Mathf.Min(Per, p.Count - start);
            var V = new Vector3[n * 4]; var UV = new Vector2[n * 4]; var UV2 = new Vector2[n * 4]; var C = new Color32[n * 4]; var I = new int[n * 6];
            Vector3 lo = Vector3.one * float.MaxValue, hi = Vector3.one * float.MinValue;
            for (int i = 0; i < n; i++)
            {
                var q = p[start + i]; lo = Vector3.Min(lo, q); hi = Vector3.Max(hi, q);
                for (int k = 0; k < 4; k++)
                {
                    V[i * 4 + k] = q; C[i * 4 + k] = c[start + i]; UV2[i * 4 + k] = new Vector2(s[start + i], 0);
                    UV[i * 4 + k] = new Vector2(k == 0 || k == 3 ? -1 : 1, k < 2 ? -1 : 1);
                }
                int b = i * 4, t = i * 6;
                I[t] = b; I[t + 1] = b + 1; I[t + 2] = b + 2; I[t + 3] = b; I[t + 4] = b + 2; I[t + 5] = b + 3;
            }
            var mesh = new Mesh { name = "NightLights halos " + start };
            mesh.vertices = V; mesh.uv = UV; mesh.uv2 = UV2; mesh.colors32 = C; mesh.SetIndices(I, MeshTopology.Triangles, 0);
            // corners only spread out in the shader: pad the bounds by the largest halo
            var b0 = new Bounds(); b0.SetMinMax(lo - Vector3.one * 5, hi + Vector3.one * 5); mesh.bounds = b0;
            mesh.UploadMeshData(true);
            var go = new GameObject("Halos"); go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = glowMat;
            mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
            halos.Add(mr);
        }
    }

    // the 6 faces of a unit box, as in BuildingDetail
    static readonly int[,] FaceC = {
        { 1,0,0, 1,1,0, 1,1,1, 1,0,1 }, { 0,0,1, 0,1,1, 0,1,0, 0,0,0 },
        { 0,1,0, 0,1,1, 1,1,1, 1,1,0 }, { 0,0,1, 0,0,0, 1,0,0, 1,0,1 },
        { 1,0,1, 1,1,1, 0,1,1, 0,0,1 }, { 0,0,0, 0,1,0, 1,1,0, 1,0,0 } };

    void BuildNeon(List<(Vector3 lo, Vector3 hi, Color32 c)> boxes)
    {
        var V = new List<Vector3>(); var C = new List<Color32>(); var I = new List<int>();
        foreach (var b in boxes)
        {
            var size = b.hi - b.lo;
            for (int f = 0; f < 6; f++)
            {
                int vb = V.Count;
                for (int k = 0; k < 4; k++) { V.Add(new Vector3(b.lo.x + FaceC[f, k * 3] * size.x, b.lo.y + FaceC[f, k * 3 + 1] * size.y, b.lo.z + FaceC[f, k * 3 + 2] * size.z)); C.Add(b.c); }
                I.Add(vb); I.Add(vb + 1); I.Add(vb + 2); I.Add(vb); I.Add(vb + 2); I.Add(vb + 3);
            }
        }
        if (V.Count == 0) return;
        var mesh = new Mesh { name = "NightLights neon", indexFormat = V.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        mesh.SetVertices(V); mesh.SetColors(C); mesh.SetTriangles(I, 0); mesh.RecalculateBounds(); mesh.UploadMeshData(true);
        var go = new GameObject("Roofline neon"); go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = neonMat;
        mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
    }

    void Update()
    {
        float night = Shader.GetGlobalFloat("_VCNight");
        // lights out: none before 23:00, up to 35% of windows dark around 03:00, all back on by 06:00
        float h = GameState.clock;
        float late = h >= 23 ? (h - 23) / 4 : h < 3 ? (h + 1) / 4 : h < 6 ? (6 - h) / 3 : 0;
        Shader.SetGlobalFloat("_VCLightsOff", Mathf.Clamp01(late) * .35f);
        bool on = night > .02f;
        foreach (var r in halos) if (r) r.enabled = on;
        if (lamps == null || pool.Count == 0) return;
        nearT -= Time.deltaTime; if (nearT > 0) return; nearT = .3f;
        var cam = Camera.main;
        if (!cam || night < .15f) { foreach (var l in pool) l.enabled = false; return; }
        var cp = cam.transform.position;
        // nearest streetlights within 70 m (simple partial selection: the pool is tiny)
        var best = new int[pool.Count]; var bd = new float[pool.Count];
        for (int k = 0; k < best.Length; k++) { best[k] = -1; bd[k] = 70 * 70; }
        for (int i = 0; i < lamps.Length; i++)
        {
            float dx = lamps[i].x - cp.x, dz = lamps[i].z - cp.z, d = dx * dx + dz * dz;
            if (d >= bd[best.Length - 1]) continue;
            int j = best.Length - 1;
            while (j > 0 && bd[j - 1] > d) { bd[j] = bd[j - 1]; best[j] = best[j - 1]; j--; }
            bd[j] = d; best[j] = i;
        }
        for (int k = 0; k < pool.Count; k++)
        {
            var l = pool[k];
            if (best[k] < 0) { l.enabled = false; continue; }
            l.enabled = true; l.transform.position = lamps[best[k]] - new Vector3(0, .9f, 0);
            l.intensity = 1.6f * night;
        }
    }
}
