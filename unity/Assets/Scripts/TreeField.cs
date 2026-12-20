using System.Collections.Generic;
using System.Globalization;
using GLTFast;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;

// High-quality oaks, pines and bald cypresses in place of the browser game's old baked ones (the palms have PalmField).
// StreamingAssets/World/real/trees.json holds every spot ([kind, x, groundY, z, scaleXZ, scaleY, yaw, variant] in game
// coordinates) and trees.glb the models (oak0_lod0 ... cypress1_lod1, bark + leaf primitives on one atlas), both
// written by tools/unity-export/trees from the browser game's js/hq-trees.js, so the two versions grow the same trees.
// Drawn with GPU instancing per 128 m cell, culled by distance and frustum. Once planted, the old baked trees in the
// world tiles are hidden by ViceCity/Real (global _VCHideTrees), which drops their vertices by their exact colours.
public class TreeField : MonoBehaviour
{
    const float Cell = 128, Near = 140, Far = 900, ShadowFar = 300;
    class Lod { public Mesh mesh; public Material[] mats; }
    class Kind { public Lod lod0, lod1; public readonly Matrix4x4[] buf0 = new Matrix4x4[1023], buf1 = new Matrix4x4[1023], buf1s = new Matrix4x4[1023]; public int n0, n1, n1s; }
    class CellData { public Bounds bounds; public Matrix4x4[] m; public Vector3[] pos; public Kind[] kind; }
    readonly Dictionary<string, Kind> kinds = new Dictionary<string, Kind>();
    readonly List<CellData> cells = new List<CellData>();
    readonly Plane[] planes = new Plane[6];
    public bool Ready { get; private set; }

    async void Start()
    {
        string root = Application.streamingAssetsPath + "/World/real/";
        string json;
        using (var r = UnityWebRequest.Get(root + "trees.json"))
        {
            var op = r.SendWebRequest(); while (!op.isDone) await System.Threading.Tasks.Task.Yield();
            if (r.result != UnityWebRequest.Result.Success) { Debug.LogError("TreeField: " + r.error); return; }
            json = r.downloadHandler.text;
        }
        var gltf = new GltfImport();
        if (!await gltf.Load(root + "trees.glb")) { Debug.LogError("TreeField: trees.glb failed"); return; }
        var holder = new GameObject("TreeModels"); holder.SetActive(false); holder.transform.SetParent(transform, false);
        if (!await gltf.InstantiateMainSceneAsync(holder.transform)) return;
        var conv = new Dictionary<Material, Material>();
        foreach (var mf in holder.GetComponentsInChildren<MeshFilter>(true))
        {
            string n = mf.name; int us = n.LastIndexOf("_lod"); if (us < 0) continue;
            string kind = n.Substring(0, us); bool far = n.EndsWith("1");
            var src = mf.GetComponent<MeshRenderer>().sharedMaterials; var mats = new Material[src.Length];
            for (int i = 0; i < src.Length; i++) { if (!conv.TryGetValue(src[i], out var m)) conv[src[i]] = m = Convert(src[i]); mats[i] = m; }
            if (!kinds.TryGetValue(kind, out var k)) kinds[kind] = k = new Kind();
            var l = new Lod { mesh = mf.sharedMesh, mats = mats };
            if (far) k.lod1 = l; else k.lod0 = l;
        }
        foreach (var kv in kinds) if (kv.Value.lod0 == null || kv.Value.lod1 == null) { Debug.LogError("TreeField: LODs missing for " + kv.Key); return; }
        Build(json);
        Shader.SetGlobalFloat("_VCHideTrees", 1);
        Ready = true;
    }

    static Material Convert(Material s)
    {
        var m = new Material(Shader.Find("ViceCity/Foliage")) { enableInstancing = true, name = s.name + " (tree)" };
        if (s.HasProperty("baseColorTexture") && s.GetTexture("baseColorTexture")) m.SetTexture("_MainTex", s.GetTexture("baseColorTexture"));
        bool leaf = s.name.Contains("leaf");
        m.SetFloat("_Frond", leaf ? 1 : 0);
        m.SetFloat("_Cull", leaf ? 0 : 2);
        m.SetFloat("_Cutoff", leaf ? .42f : 0f);
        m.SetFloat("_Smooth", leaf ? .25f : .1f);
        m.SetFloat("_VCol", 1);
        m.SetFloat("_UVFlutter", 0);
        return m;
    }

    void Build(string json)
    {
        var byCell = new Dictionary<long, (List<Matrix4x4> m, List<Kind> k)>();
        int i = 0, n = json.Length;
        var vals = new float[7];
        while (i < n)
        {
            int q = json.IndexOf('"', i); if (q < 0) break;
            int q2 = json.IndexOf('"', q + 1); string kind = json.Substring(q + 1, q2 - q - 1); i = q2 + 1;
            for (int v = 0; v < 7; v++)
            {
                while (i < n && !(json[i] == '-' || json[i] == '.' || (json[i] >= '0' && json[i] <= '9'))) i++;
                int j = i + 1; while (j < n && (json[j] == '.' || json[j] == 'e' || json[j] == 'E' || json[j] == '-' || json[j] == '+' || (json[j] >= '0' && json[j] <= '9'))) j++;
                vals[v] = float.Parse(json.Substring(i, j - i), CultureInfo.InvariantCulture); i = j;
            }
            float gx = vals[0], gy = vals[1], gz = vals[2], s = vals[3], sy = vals[4], yaw = vals[5];
            if (!kinds.TryGetValue(kind + (int)vals[6], out var k)) continue;
            // game -> Unity: x mirrored (glTFast mirrors the model too), so a three.js yaw of a becomes a Unity yaw of -a
            var p = new Vector3(-gx, gy, gz);
            var mtx = Matrix4x4.TRS(p, Quaternion.Euler(0, -yaw * Mathf.Rad2Deg, 0), new Vector3(s, sy, s));
            long key = ((long)Mathf.FloorToInt(p.x / Cell) << 32) ^ (uint)Mathf.FloorToInt(p.z / Cell);
            if (!byCell.TryGetValue(key, out var l)) byCell[key] = l = (new List<Matrix4x4>(), new List<Kind>());
            l.m.Add(mtx); l.k.Add(k);
        }
        foreach (var l in byCell.Values)
        {
            var b = new Bounds(l.m[0].GetColumn(3), Vector3.zero);
            var pos = new Vector3[l.m.Count];
            for (int k = 0; k < pos.Length; k++) { pos[k] = l.m[k].GetColumn(3); b.Encapsulate(pos[k]); }
            b.Expand(new Vector3(16, 0, 16)); b.max += Vector3.up * 16;
            cells.Add(new CellData { bounds = b, m = l.m.ToArray(), pos = pos, kind = l.k.ToArray() });
        }
    }

    void LateUpdate()
    {
        if (!Ready) return;
        var cam = Camera.main; if (!cam) return;
        GeometryUtility.CalculateFrustumPlanes(cam, planes);
        Vector3 c = cam.transform.position;
        foreach (var cell in cells)
        {
            if (cell.bounds.SqrDistance(c) > Far * Far || !GeometryUtility.TestPlanesAABB(planes, cell.bounds)) continue;
            for (int i = 0; i < cell.m.Length; i++)
            {
                float d2 = (cell.pos[i] - c).sqrMagnitude;
                if (d2 > Far * Far) continue;
                var k = cell.kind[i];
                if (d2 < Near * Near) { k.buf0[k.n0++] = cell.m[i]; if (k.n0 == k.buf0.Length) { Draw(k.lod0, k.buf0, k.n0, true); k.n0 = 0; } }
                else if (d2 < ShadowFar * ShadowFar) { k.buf1s[k.n1s++] = cell.m[i]; if (k.n1s == k.buf1s.Length) { Draw(k.lod1, k.buf1s, k.n1s, true); k.n1s = 0; } }
                else { k.buf1[k.n1++] = cell.m[i]; if (k.n1 == k.buf1.Length) { Draw(k.lod1, k.buf1, k.n1, false); k.n1 = 0; } }
            }
        }
        foreach (var k in kinds.Values)
        {
            if (k.n0 > 0) Draw(k.lod0, k.buf0, k.n0, true);
            if (k.n1s > 0) Draw(k.lod1, k.buf1s, k.n1s, true);
            if (k.n1 > 0) Draw(k.lod1, k.buf1, k.n1, false);
            k.n0 = k.n1 = k.n1s = 0;
        }
    }

    static void Draw(Lod l, Matrix4x4[] m, int count, bool shadows)
    {
        var sc = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
        for (int s = 0; s < l.mesh.subMeshCount && s < l.mats.Length; s++)
        {
            if (SystemInfo.supportsInstancing) Graphics.DrawMeshInstanced(l.mesh, s, l.mats[s], m, count, null, sc, true);
            else for (int i = 0; i < count; i++) Graphics.DrawMesh(l.mesh, m[i], l.mats[s], 0, null, s, null, sc, true);
        }
    }
}
