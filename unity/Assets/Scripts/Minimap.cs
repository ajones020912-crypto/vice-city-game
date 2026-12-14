using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

// The local map (drawMini): north-up (north = game -x), zooms out with speed, the player arrow in the middle and the
// district name underneath. The map picture is the game's own radar drawing (background, buildings, roads,
// expressways) exported as 1024 px tiles (World/ai/map/<row>_<col>.png, 1.46 m per pixel) over a coarse whole-world
// image (mapfar.png); tiles near the player are loaded on demand.
public class Minimap : MonoBehaviour
{
    [Serializable] class Info { public float x0, z1, res, size, tile; }
    [Serializable] class MapFile { public Info near, far; }

    public Transform player;
    MapFile info;
    Texture2D far, arrow, bg, white;
    readonly Dictionary<string, Texture2D> tiles = new Dictionary<string, Texture2D>();
    readonly HashSet<string> loading = new HashSet<string>();
    float range = 125;
    GUIStyle head, foot, footR;

    void Start()
    {
        StartCoroutine(LoadInfo());
        white = Texture2D.whiteTexture;
        arrow = MakeArrow();
    }

    System.Collections.IEnumerator LoadInfo()
    {
        string root = Application.streamingAssetsPath + "/World/ai/";
        using (var r = UnityWebRequest.Get(root + "map.json"))
        {
            yield return r.SendWebRequest();
            if (r.result != UnityWebRequest.Result.Success) yield break;
            info = JsonUtility.FromJson<MapFile>(r.downloadHandler.text);
        }
        using (var r = UnityWebRequestTexture.GetTexture(root + "mapfar.png", true))
        {
            yield return r.SendWebRequest();
            if (r.result == UnityWebRequest.Result.Success) { far = DownloadHandlerTexture.GetContent(r); far.wrapMode = TextureWrapMode.Clamp; }
        }
    }

    System.Collections.IEnumerator LoadTile(int row, int col)
    {
        string key = row + "_" + col; loading.Add(key);
        using (var r = UnityWebRequestTexture.GetTexture(Application.streamingAssetsPath + "/World/ai/map/" + key + ".png", true))
        {
            yield return r.SendWebRequest();
            if (r.result == UnityWebRequest.Result.Success) { var t = DownloadHandlerTexture.GetContent(r); t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Bilinear; tiles[key] = t; }
        }
        loading.Remove(key);
    }

    static Texture2D MakeArrow()
    {
        int S = 64; var t = new Texture2D(S, S, TextureFormat.RGBA32, false);
        var px = new Color[S * S];
        // arrow pointing up: tip (0,-11), wings (±7,8), notch (0,4); scaled x2.6 around the centre
        Vector2[] poly = { new Vector2(0, -11), new Vector2(7, 8), new Vector2(0, 4), new Vector2(-7, 8) };
        var fill = new Color(.894f, 1f, .984f); var stroke = new Color(.33f, .87f, .79f); var outline = new Color(.04f, .11f, .17f);
        for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                var p = new Vector2((x + .5f - S / 2f) / 2.6f, -(y + .5f - S / 2f) / 2.6f);
                float d = SignedDist(p, poly);
                Color c = d < -.5f ? fill : d < 0 ? stroke : d < 1.6f ? outline : new Color(0, 0, 0, 0);
                if (d >= 1.6f && d < 2.6f) c = new Color(0, 0, 0, .35f * (2.6f - d));
                px[y * S + x] = c;
            }
        t.SetPixels(px); t.Apply(); return t;
    }
    static float SignedDist(Vector2 p, Vector2[] poly)
    {
        float d = float.MaxValue; bool inside = false;
        for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
        {
            Vector2 a = poly[j], b = poly[i], e = b - a, w = p - a;
            float t = Mathf.Clamp01(Vector2.Dot(w, e) / e.sqrMagnitude);
            d = Mathf.Min(d, (w - e * t).magnitude);
            if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
        }
        return inside ? -d : d;
    }

    static Color C(string hex) { ColorUtility.TryParseHtmlString(hex, out var c); return c; }

    public void Draw(Rect R, float ax, float az, float heading, float speed, bool inCar, bool bare = false, float fixedRange = -1)
    {
        if (head == null)
        {
            head = new GUIStyle(GUI.skin.label) { fontSize = 10, fontStyle = FontStyle.Bold, padding = new RectOffset() }; head.normal.textColor = C("#a6bac7");
            foot = new GUIStyle(head); foot.normal.textColor = C("#e7f1f6");
            footR = new GUIStyle(head) { alignment = TextAnchor.UpperRight, fontStyle = FontStyle.Normal }; footR.normal.textColor = C("#9db3c1");
        }
        float target = inCar ? 185 + Mathf.Min(100, speed * 2) : 125;
        if (fixedRange > 0) range = fixedRange;
        else range += (target - range) * (1 - Mathf.Exp(-Mathf.Min(.05f, Time.deltaTime) * 4));
        float top = bare ? 0 : 29, bottom = bare ? R.height : 190;
        float Wd = R.width, cx = Wd / 2, cy = (top + bottom) / 2, scale = Wd / (range * 2);

        if (!bare)
        {
            if (Event.current.type == EventType.Repaint) { GUI.color = C("#0c1824"); GUI.DrawTexture(R, white); GUI.color = Color.white; }
            GUI.Label(new Rect(R.x + 12, R.y + 9, 150, 14), GameState.wanted > 0 ? "WANTED " + GameState.wanted : "LOCAL MAP", head);
            GUI.Label(new Rect(R.x + Wd - 112, R.y + 9, 100, 14), "N ^", new GUIStyle(head) { alignment = TextAnchor.UpperRight, normal = { textColor = C("#e7f3f4") } });
        }

        GUI.BeginGroup(new Rect(R.x, R.y + top, Wd, bottom - top));
        if (Event.current.type == EventType.Repaint)
        {
            GUI.color = C("#183a4f"); GUI.DrawTexture(new Rect(0, 0, Wd, bottom - top), white); GUI.color = Color.white;
            float ocy = cy - top;
            // screen position of a world point: (cx - (z - az)*scale, cy + (x - ax)*scale)
            Rect Img(Info f, float c0, float r0, float n)
            {
                float zL = f.z1 - c0 * f.res, xT = f.x0 + r0 * f.res;
                return new Rect(cx - (zL - az) * scale, ocy + (xT - ax) * scale, n * f.res * scale, n * f.res * scale);
            }
            if (info != null)
            {
                if (far) GUI.DrawTexture(Img(info.far, 0, 0, info.far.size), far);
                var nf = info.near; int T = (int)nf.tile, nTiles = range > 420 ? 0 : (int)(nf.size / T);   // zoomed out: the world image only
                float colC = (nf.z1 - az) / nf.res, rowC = (ax - nf.x0) / nf.res, span = (range + 40) / nf.res;
                for (int row = Mathf.FloorToInt((rowC - span) / T); row <= Mathf.FloorToInt((rowC + span) / T); row++)
                    for (int col = Mathf.FloorToInt((colC - span) / T); col <= Mathf.FloorToInt((colC + span) / T); col++)
                    {
                        if (row < 0 || col < 0 || row >= nTiles || col >= nTiles) continue;
                        string key = row + "_" + col;
                        if (tiles.TryGetValue(key, out var tex)) GUI.DrawTexture(Img(nf, col * T, row * T, T), tex);
                        else if (!loading.Contains(key)) StartCoroutine(LoadTile(row, col));
                    }
            }
            // blips: shop doors (small, their marker colour), mission givers (yellow), current objective (pink, pinned to the edge)
            Vector2 Pt(float x, float z) => new Vector2(cx - (z - az) * scale, ocy + (x - ax) * scale);
            void Blip(float x, float z, Color c, float sz, bool edge)
            {
                var q = Pt(x, z);
                if (edge) { q.x = Mathf.Clamp(q.x, sz, Wd - sz); q.y = Mathf.Clamp(q.y, sz, bottom - top - sz); }
                else if (q.x < -sz || q.y < -sz || q.x > Wd + sz || q.y > bottom - top + sz) return;
                GUI.color = new Color(0, 0, 0, .6f); GUI.DrawTexture(new Rect(q.x - sz / 2 - 1, q.y - sz / 2 - 1, sz + 2, sz + 2), white);
                GUI.color = c; GUI.DrawTexture(new Rect(q.x - sz / 2, q.y - sz / 2, sz, sz), white);
            }
            var I = Interiors.Instance;
            if (I != null && I.Ready) foreach (var d in I.doors) { ColorUtility.TryParseHtmlString(d.col, out var dc); Blip(d.x, d.z, dc, 5, false); }
            var M = Missions.Instance;
            if (M != null)
            {
                foreach (var g in M.GiverSpots) Blip(g.x, g.y, C("#ffe17a"), 8, false);
                if (M.Target.HasValue) Blip(M.Target.Value.x, M.Target.Value.y, C("#ff4f9a"), 9, true);
            }
            GUI.color = Color.white;
            // player arrow: canvas rotation -(h) - PI/2 applied to an arrow pointing up
            var pivot = new Vector2(cx, ocy);
            var m = GUI.matrix;
            GUIUtility.RotateAroundPivot((-heading - Mathf.PI / 2) * Mathf.Rad2Deg, pivot);
            GUI.DrawTexture(new Rect(cx - 12.3f, ocy - 12.3f, 24.6f, 24.6f), arrow);
            GUI.matrix = m;
        }
        GUI.EndGroup();
        if (!bare && Event.current.type == EventType.Repaint)
        {
            GUI.color = C("#d9edf61a");
            GUI.DrawTexture(new Rect(R.x, R.y + top - 1, Wd, 1), white); GUI.DrawTexture(new Rect(R.x, R.y + bottom, Wd, 1), white);
            GUI.color = Color.white;
        }
        if (!bare) GUI.Label(new Rect(R.x + 12, R.y + 201, 170, 14), RoadNet.ZoneName(ax, az), foot);
        // unload tiles that are far away
        if (tiles.Count > 12 && info != null)
        {
            var nf = info.near; int T = (int)nf.tile; float colC = (nf.z1 - az) / nf.res / T, rowC = (ax - nf.x0) / nf.res / T;
            string drop = null;
            foreach (var k in tiles.Keys) { var p = k.Split('_'); if (Mathf.Abs(int.Parse(p[0]) + .5f - rowC) > 2.5f || Mathf.Abs(int.Parse(p[1]) + .5f - colC) > 2.5f) { drop = k; break; } }
            if (drop != null) { Destroy(tiles[drop]); tiles.Remove(drop); }
        }
    }
}
