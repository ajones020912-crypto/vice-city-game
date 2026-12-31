using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;

// BUILDING_DETAIL_V1: the 3D detail the browser game adds to its city buildings (js/building-detail.js): roof
// parapets, corner pilasters, storefront piers, cornices, deco ledges and fins, hotel and apartment balconies,
// office sun shades, curtain-wall fins, warehouse canopies and roof equipment. The browser records every detail box
// and tools/unity-export/run-bdetail.js writes them to StreamingAssets/World/real/bdetail.bin, grouped in 200 m
// cells. Cells near the camera are turned into meshes (one per material) and dropped again when far away.
// Shaded with ViceCity/Real like the world tiles, so they get the same sky light, reflections and wet weather.
public class BuildingDetail : MonoBehaviour
{
    struct Cell { public int cx, cz, start, count; public Vector2 center; }
    Cell[] cells;
    byte[] data;
    int cellSize = 200;
    readonly Dictionary<int, GameObject> live = new Dictionary<int, GameObject>();
    Material[] mats;
    public string file = "bdetail.bin";   // STOREFRONT_V1 reuses this loader for storefronts.bin
    public float yOffset;                 // added to heights by the exporter (storefronts.bin: 5)
    float radius, unload;
    bool shadows;
    public bool Ready { get; private set; }

    async void Start()
    {
        string url = Application.streamingAssetsPath + "/World/real/" + file;
        using (var r = UnityWebRequest.Get(url))
        {
            var op = r.SendWebRequest(); while (!op.isDone) await System.Threading.Tasks.Task.Yield();
            if (r.result != UnityWebRequest.Result.Success) { Debug.LogWarning("BuildingDetail: " + r.error); return; }
            data = r.downloadHandler.data;
        }
        if (this == null || data == null || data.Length < 12 || data[0] != 'B' || data[1] != 'D' || data[2] != 'T' || data[3] != '1') { Debug.LogWarning("BuildingDetail: bad " + file); return; }
        cellSize = System.BitConverter.ToInt32(data, 4);
        int n = System.BitConverter.ToInt32(data, 8), o = 12;
        cells = new Cell[n];
        for (int i = 0; i < n; i++)
        {
            var c = new Cell { cx = System.BitConverter.ToInt16(data, o), cz = System.BitConverter.ToInt16(data, o + 2), count = System.BitConverter.ToInt32(data, o + 4) };
            c.start = o + 8;
            // cell centre in Unity space (game x is flipped)
            c.center = new Vector2(-(c.cx + .5f) * cellSize, (c.cz + .5f) * cellSize);
            cells[i] = c;
            o = c.start + c.count * 16;
            if (o > data.Length) { Debug.LogWarning("BuildingDetail: truncated " + file); System.Array.Resize(ref cells, i); break; }
        }
        bool lite = GameState.Lite;
        radius = lite ? 380 : 720; unload = radius + 160; shadows = !lite;
        mats = new[] { Mat("trim", .8f, 0, 2), Mat("dark", .7f, .05f, 2), Mat("metal", .38f, .75f, 2), Mat("glass", .06f, .35f, 4), Glow() };
        Ready = true;
        StartCoroutine(Stream());
    }

    static Material Mat(string name, float rough, float metal, float surf)
    {
        var sh = Shader.Find("ViceCity/Real");
        var m = new Material(sh ? sh : Shader.Find("Standard")) { name = "BuildingDetail " + name, enableInstancing = false };
        if (sh)
        {
            m.SetColor("_Color", Color.white);
            m.SetFloat("_Rough", rough); m.SetFloat("_Metal", metal); m.SetFloat("_Surf", surf);
            m.SetFloat("_HasTex", 0); m.SetFloat("_Cull", 2); m.SetFloat("_Detail", .6f);
        }
        else { m.SetFloat("_Glossiness", 1 - rough); m.SetFloat("_Metallic", metal); }
        return m;
    }

    // material 4: lit shop windows and lanterns
    static Material Glow()
    {
        var sh = Shader.Find("ViceCity/Neon");
        return sh ? new Material(sh) { name = "BuildingDetail glow" } : Mat("glow", .5f, 0, 2);
    }

    System.Collections.IEnumerator Stream()
    {
        var wait = new WaitForSeconds(.4f);
        while (true)
        {
            var cam = Camera.main;
            if (cam)
            {
                var p = new Vector2(cam.transform.position.x, cam.transform.position.z);
                float half = cellSize * .71f;
                // drop far cells
                var drop = new List<int>();
                foreach (var kv in live) if (Vector2.Distance(cells[kv.Key].center, p) - half > unload) drop.Add(kv.Key);
                foreach (var k in drop) { DestroyCell(live[k]); live.Remove(k); }
                // build the nearest missing cell, one per frame
                for (int pass = 0; pass < 6; pass++)
                {
                    int best = -1; float bd = float.MaxValue;
                    for (int i = 0; i < cells.Length; i++)
                    {
                        if (live.ContainsKey(i)) continue;
                        float d = Vector2.Distance(cells[i].center, p) - half;
                        if (d < radius && d < bd) { bd = d; best = i; }
                    }
                    if (best < 0) break;
                    live[best] = BuildCell(best);
                    yield return null;
                }
            }
            yield return wait;
        }
    }

    static void DestroyCell(GameObject go)
    {
        if (!go) return;
        foreach (var mf in go.GetComponentsInChildren<MeshFilter>()) if (mf.sharedMesh) Destroy(mf.sharedMesh);
        Destroy(go);
    }

    // the 6 faces of a unit box: normal, then 4 corners (0/1 per axis), counter-clockwise seen from outside
    static readonly Vector3[] FaceN = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
    static readonly int[,] FaceC = {
        { 1,0,0, 1,1,0, 1,1,1, 1,0,1 }, { 0,0,1, 0,1,1, 0,1,0, 0,0,0 },
        { 0,1,0, 0,1,1, 1,1,1, 1,1,0 }, { 0,0,1, 0,0,0, 1,0,0, 1,0,1 },
        { 1,0,1, 1,1,1, 0,1,1, 0,0,1 }, { 0,0,0, 0,1,0, 1,1,0, 1,0,0 } };

    GameObject BuildCell(int idx)
    {
        var c = cells[idx];
        var go = new GameObject("BuildingDetail " + c.cx + "_" + c.cz);
        go.transform.SetParent(transform, false);
        float ox = c.cx * cellSize, oz = c.cz * cellSize;
        var V = new List<Vector3>[5]; var N = new List<Vector3>[5]; var C = new List<Color32>[5]; var I = new List<int>[5];
        for (int m = 0; m < 5; m++) { V[m] = new List<Vector3>(); N[m] = new List<Vector3>(); C[m] = new List<Color32>(); I[m] = new List<int>(); }
        for (int b = 0; b < c.count; b++)
        {
            int o = c.start + b * 16;
            float x0 = U16(o) / 100f - 50 + ox, z0 = U16(o + 2) / 100f - 50 + oz, x1 = U16(o + 4) / 100f - 50 + ox, z1 = U16(o + 6) / 100f - 50 + oz;
            float y0 = U16(o + 8) / 100f - yOffset, y1 = U16(o + 10) / 100f - yOffset;
            var col = new Color32(data[o + 12], data[o + 13], data[o + 14], 255);
            int m = Mathf.Clamp(data[o + 15], 0, 4);
            // game -> Unity: x flips, so the box spans -x1..-x0
            float ux0 = -x1, ux1 = -x0;
            var lo = new Vector3(ux0, y0, z0); var size = new Vector3(ux1 - ux0, y1 - y0, z1 - z0);
            var vl = V[m];
            for (int f = 0; f < 6; f++)
            {
                int vb = vl.Count;
                for (int k = 0; k < 4; k++)
                {
                    vl.Add(new Vector3(lo.x + FaceC[f, k * 3] * size.x, lo.y + FaceC[f, k * 3 + 1] * size.y, lo.z + FaceC[f, k * 3 + 2] * size.z));
                    N[m].Add(FaceN[f]); C[m].Add(col);
                }
                // the front side in Unity is the one cross(v1 - v0, v2 - v0) points to: the corners above give the outward normal
                I[m].Add(vb); I[m].Add(vb + 1); I[m].Add(vb + 2); I[m].Add(vb); I[m].Add(vb + 2); I[m].Add(vb + 3);
            }
        }
        for (int m = 0; m < 5; m++)
        {
            if (V[m].Count == 0) continue;
            var mesh = new Mesh { name = go.name + " " + m };
            if (V[m].Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(V[m]); mesh.SetNormals(N[m]); mesh.SetColors(C[m]); mesh.SetTriangles(I[m], 0);
            mesh.RecalculateBounds(); mesh.UploadMeshData(true);
            var part = new GameObject("m" + m);
            part.transform.SetParent(go.transform, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = part.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mats[m];
            mr.shadowCastingMode = shadows && m < 3 ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = shadows;
        }
        return go;
    }

    int U16(int o) => data[o] | (data[o + 1] << 8);
}
