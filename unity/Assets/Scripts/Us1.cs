using UnityEngine;
using UnityEngine.Networking;

// US 1: the two downtown highways' palm median, route shields, new signal poles and the western extension's road
// surface, from StreamingAssets/World/ai/us1.json (tools/unity-export/run-us1.js). Game coordinates in the file
// (Unity x = -game x). The median palms are in real/palms.json with the other palms.
public class Us1 : MonoBehaviour
{
    [System.Serializable] class Data { public float[] boxes, signs; }

    // kerb, grass, asphalt, white paint, yellow paint, signal pole, signal head
    static readonly int[] Colours = { 0xb8b8ad, 0x33612a, 0x2f3438, 0xe9ece4, 0xf0c864, 0x1f4a30, 0xe6940f };

    System.Collections.IEnumerator Start()
    {
        using (var r = UnityWebRequest.Get(Application.streamingAssetsPath + "/World/ai/us1.json"))
        {
            yield return r.SendWebRequest();
            if (r.result != UnityWebRequest.Result.Success) { Debug.LogError("us1.json missing"); yield break; }
            var d = JsonUtility.FromJson<Data>(r.downloadHandler.text);
            BuildBoxes(d.boxes);
            BuildSigns(d.signs);
        }
    }

    static Material Mat(int hex, Texture tex = null)
    {
        var m = new Material(Shader.Find("Standard")) { enableInstancing = true };
        m.color = tex ? Color.white : GameState.Hex(hex); m.SetFloat("_Glossiness", .15f);
        if (tex) m.mainTexture = tex;
        return m;
    }

    GameObject Cube(Mesh cube, Material mat, Vector3 pos, Vector3 size, float yaw)
    {
        var go = new GameObject("us1"); go.transform.SetParent(transform, false);
        go.transform.position = pos; go.transform.localScale = size;
        go.transform.rotation = Quaternion.Euler(0, -yaw * Mathf.Rad2Deg, 0);   // mirrored X turns the game's rotation.y around
        go.AddComponent<MeshFilter>().sharedMesh = cube;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    static Mesh CubeMesh()
    {
        var p = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var m = p.GetComponent<MeshFilter>().sharedMesh; Destroy(p);
        return m;
    }

    void BuildBoxes(float[] b)
    {
        var cube = CubeMesh();
        var mats = new Material[Colours.Length];
        for (int i = 0; i < mats.Length; i++) mats[i] = Mat(Colours[i]);
        for (int i = 0; i + 7 < b.Length; i += 8)
            Cube(cube, mats[(int)b[i + 6]], new Vector3(-b[i], b[i + 1], b[i + 2]), new Vector3(b[i + 3], b[i + 4], b[i + 5]), b[i + 7]);
        StaticBatchingUtility.Combine(gameObject);
    }

    // a black plate with a white US route shield and a "1" drawn from blocks
    static Texture2D Shield()
    {
        const int N = 64;
        var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float u = (x + .5f) / N, v = (y + .5f) / N, side = Mathf.Abs(u - .5f);
                bool white = v > .1f && v < .88f && side < (v > .46f ? .36f : .36f * Mathf.Sqrt(Mathf.Clamp01((v - .1f) / .36f)));
                bool one = (side < .06f && v > .25f && v < .72f) || (u > .34f && u < .5f && v > .6f && v < .72f) || (side < .14f && v > .22f && v < .29f);
                t.SetPixel(x, y, white && !one ? Color.white : Color.black);
            }
        t.Apply();
        return t;
    }

    void BuildSigns(float[] s)
    {
        var cube = CubeMesh();
        var face = Mat(0, Shield()); var metal = Mat(0x8b9296);
        var signs = new GameObject("us1-signs"); signs.transform.SetParent(transform, false);
        for (int i = 0; i + 2 < s.Length; i += 3)
        {
            var at = new Vector3(-s[i], 0, s[i + 1]);
            Cube(cube, metal, at + Vector3.up * 1.5f, new Vector3(.14f, 3, .14f), s[i + 2]).transform.SetParent(signs.transform, true);
            Cube(cube, face, at + Vector3.up * 3.5f, new Vector3(1.5f, 1.5f, .06f), s[i + 2]).transform.SetParent(signs.transform, true);
        }
    }
}
