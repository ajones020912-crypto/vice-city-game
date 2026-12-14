using System.Collections.Generic;
using System.Globalization;
using GLTFast;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;

// Realistic palms in place of the browser game's baked ones. StreamingAssets/World/real/palms.json holds every palm
// the game plants ([x, groundY, z, scale, rot] in game coordinates, recorded from palm() in index.html) and palm.glb
// the model (palm_lod0 near, palm_lod1 far; tools/unity-export/palm). Palms are drawn with GPU instancing per 128 m
// cell, culled by distance and the camera frustum. Once planted, the old baked palms are hidden by ViceCity/Real
// (global _VCHidePalms), which removes the palm trunk / frond vertices by their exact colours.
public class PalmField : MonoBehaviour
{
    const float Cell = 128, Near = 150, Far = 900, ShadowFar = 320;
    class Lod { public Mesh mesh; public Material[] mats; }
    class CellData { public Bounds bounds; public Matrix4x4[] m; public Vector3[] pos; }
    readonly List<CellData> cells = new List<CellData>();
    Lod lod0, lod1;
    readonly Matrix4x4[] buf0 = new Matrix4x4[1023], buf1 = new Matrix4x4[1023], buf1s = new Matrix4x4[1023];
    readonly Plane[] planes = new Plane[6];
    public bool Ready { get; private set; }

    async void Start()
    {
        string root = Application.streamingAssetsPath + "/World/real/";
        string json = null;
        using (var r = UnityWebRequest.Get(root + "palms.json"))
        {
            var op = r.SendWebRequest(); while (!op.isDone) await System.Threading.Tasks.Task.Yield();
            if (r.result != UnityWebRequest.Result.Success) { Debug.LogError("PalmField: " + r.error); return; }
            json = r.downloadHandler.text;
        }
        var gltf = new GltfImport();
        if (!await gltf.Load(root + "palm.glb")) { Debug.LogError("PalmField: palm.glb failed"); return; }
        var holder = new GameObject("PalmModel"); holder.SetActive(false); holder.transform.SetParent(transform, false);
        if (!await gltf.InstantiateMainSceneAsync(holder.transform)) return;
        foreach (var mf in holder.GetComponentsInChildren<MeshFilter>(true))
        {
            var mr = mf.GetComponent<MeshRenderer>();
            var l = new Lod { mesh = mf.sharedMesh, mats = Convert(mr.sharedMaterials) };
            if (mf.name.Contains("lod0")) lod0 = l; else if (mf.name.Contains("lod1")) lod1 = l;
        }
        if (lod0 == null || lod1 == null) { Debug.LogError("PalmField: palm LODs missing"); return; }
        Build(json);
        Shader.SetGlobalFloat("_VCHidePalms", 1);
        Ready = true;
    }

    Material[] Convert(Material[] src)
    {
        var sh = Shader.Find("ViceCity/Foliage");
        var outm = new Material[src.Length];
        for (int i = 0; i < src.Length; i++)
        {
            var s = src[i]; var m = new Material(sh) { enableInstancing = true, name = s.name + " (palm)" };
            if (s.HasProperty("baseColorTexture") && s.GetTexture("baseColorTexture")) m.SetTexture("_MainTex", s.GetTexture("baseColorTexture"));
            if (s.HasProperty("baseColorFactor")) m.SetColor("_Color", s.GetColor("baseColorFactor"));
            if (s.HasProperty("normalTexture") && s.GetTexture("normalTexture")) m.SetTexture("_BumpMap", s.GetTexture("normalTexture"));
            bool frond = s.name.Contains("frond") || s.name.Contains("dead");
            m.SetFloat("_Frond", frond ? 1 : 0);
            m.SetFloat("_Cull", frond ? 0 : 2);
            m.SetFloat("_Cutoff", frond ? .45f : 0f);
            m.SetFloat("_Smooth", frond ? .3f : s.name.Contains("nut") ? .45f : .12f);
            outm[i] = m;
        }
        return outm;
    }

    void Build(string json)
    {
        var nums = new List<float>(json.Length / 6);
        int i = 0, n = json.Length;
        while (i < n)
        {
            char c = json[i];
            if (c == '-' || c == '.' || (c >= '0' && c <= '9'))
            {
                int j = i + 1; while (j < n && (json[j] == '.' || json[j] == 'e' || json[j] == 'E' || json[j] == '-' || json[j] == '+' || (json[j] >= '0' && json[j] <= '9'))) j++;
                nums.Add(float.Parse(json.Substring(i, j - i), CultureInfo.InvariantCulture)); i = j;
            }
            else i++;
        }
        var byCell = new Dictionary<long, List<Matrix4x4>>();
        for (int k = 0; k + 4 < nums.Count; k += 5)
        {
            float gx = nums[k], gy = nums[k + 1], gz = nums[k + 2], s = nums[k + 3], rot = nums[k + 4];
            // game -> Unity: x mirrored; the model's trunk leans along its local -X after glTFast's mirroring, which a
            // yaw of +rot turns towards the game's (cos rot, sin rot)
            var p = new Vector3(-gx, gy, gz);
            var mtx = Matrix4x4.TRS(p, Quaternion.Euler(0, rot * Mathf.Rad2Deg, 0), Vector3.one * s);
            long key = ((long)Mathf.FloorToInt(p.x / Cell) << 32) ^ (uint)Mathf.FloorToInt(p.z / Cell);
            if (!byCell.TryGetValue(key, out var l)) byCell[key] = l = new List<Matrix4x4>();
            l.Add(mtx);
        }
        foreach (var l in byCell.Values)
        {
            var b = new Bounds(l[0].GetColumn(3), Vector3.zero);
            var pos = new Vector3[l.Count];
            for (int k = 0; k < l.Count; k++) { pos[k] = l[k].GetColumn(3); b.Encapsulate(pos[k]); }
            b.Expand(new Vector3(14, 0, 14)); b.max += Vector3.up * 12;
            cells.Add(new CellData { bounds = b, m = l.ToArray(), pos = pos });
        }
    }

    void LateUpdate()
    {
        if (!Ready) return;
        var cam = Camera.main; if (!cam) return;
        GeometryUtility.CalculateFrustumPlanes(cam, planes);
        Vector3 c = cam.transform.position;
        int n0 = 0, n1 = 0, n1s = 0;
        foreach (var cell in cells)
        {
            if (cell.bounds.SqrDistance(c) > Far * Far || !GeometryUtility.TestPlanesAABB(planes, cell.bounds)) continue;
            for (int k = 0; k < cell.m.Length; k++)
            {
                float d2 = (cell.pos[k] - c).sqrMagnitude;
                if (d2 > Far * Far) continue;
                if (d2 < Near * Near) { buf0[n0++] = cell.m[k]; if (n0 == buf0.Length) { Draw(lod0, buf0, n0, true); n0 = 0; } }
                else if (d2 < ShadowFar * ShadowFar) { buf1s[n1s++] = cell.m[k]; if (n1s == buf1s.Length) { Draw(lod1, buf1s, n1s, true); n1s = 0; } }
                else { buf1[n1++] = cell.m[k]; if (n1 == buf1.Length) { Draw(lod1, buf1, n1, false); n1 = 0; } }
            }
        }
        if (n0 > 0) Draw(lod0, buf0, n0, true);
        if (n1s > 0) Draw(lod1, buf1s, n1s, true);
        if (n1 > 0) Draw(lod1, buf1, n1, false);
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
