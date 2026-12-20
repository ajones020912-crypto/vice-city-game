using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;

// The local map: turns with the camera (the full map stays north-up, north = game -x), zooms out with speed, the
// player arrow near the middle. Drawn into a render texture so the rotated map clips cleanly to its frame. The map
// picture (land / water from the terrain, buildings, roads, gold highways; tools/unity-export/run-map.js) is
// exported as 1024 px tiles (World/ai/map/<row>_<col>.png, 0.73 m per pixel) over a coarse whole-world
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
    float range = 165;
    Vector2? northAt; GUIStyle northStyle;
    GUIStyle head, foot, footR, evadeStyle;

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
            if (r.result == UnityWebRequest.Result.Success) { var t = DownloadHandlerTexture.GetContent(r); t.wrapMode = TextureWrapMode.Clamp; t.filterMode = FilterMode.Trilinear; t.anisoLevel = 4; tiles[key] = t; }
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

    RenderTexture rt; Texture2D dot, zoneFill, zoneRing;
    static Texture2D Disc(int S, bool hollow)
    {
        var t = new Texture2D(S, S, TextureFormat.RGBA32, false); var px = new Color[S * S]; float c = (S - 1) / 2f, R = S / 2f - 1;
        for (int y = 0; y < S; y++) for (int x = 0; x < S; x++)
        {
            float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
            float a = Mathf.Clamp01(R - d + .5f); if (hollow) a *= Mathf.Clamp01(d - (R - 3) + .5f);
            px[y * S + x] = new Color(1, 1, 1, a);
        }
        t.SetPixels(px); t.Apply(); return t;
    }

    // rotate: heading-up (the map turns with the camera, the GTA way) instead of north-up
    public void Draw(Rect R, float ax, float az, float heading, float speed, bool inCar, bool bare = false, float fixedRange = -1, bool rotate = false)
    {
        if (head == null)
        {
            head = new GUIStyle(GUI.skin.label) { fontSize = 10, fontStyle = FontStyle.Bold, padding = new RectOffset() }; head.normal.textColor = C("#a6bac7");
            foot = new GUIStyle(head); foot.normal.textColor = C("#e7f1f6");
            footR = new GUIStyle(head) { alignment = TextAnchor.UpperRight, fontStyle = FontStyle.Normal }; footR.normal.textColor = C("#9db3c1");
            dot = Disc(32, false); zoneFill = Disc(128, false); zoneRing = Disc(128, true);
        }
        float target = inCar ? 230 + Mathf.Min(170, speed * 3.2f) : 165;
        if (fixedRange > 0) range = fixedRange;
        else range += (target - range) * (1 - Mathf.Exp(-Mathf.Min(.05f, Time.deltaTime) * 4));
        float top = bare ? 0 : 29, bottom = bare ? R.height : 190;
        float Wd = R.width, Hd = bottom - top, cx = Wd / 2, ocy = Hd / 2 + (rotate ? Hd * .12f : 0), scale = Wd / (range * 2);

        // map rotation (degrees, clockwise on screen): camera forward points up
        float rot = 0;
        if (rotate && Camera.main)
        {
            var f = Camera.main.transform.forward; float gx = -f.x, gz = f.z;       // game axes (x mirrored)
            var fs = new Vector2(-gz, gx);                                           // its direction on the north-up map
            if (fs.sqrMagnitude > 1e-4f) rot = -90f - Mathf.Atan2(fs.y, fs.x) * Mathf.Rad2Deg;
        }
        float cr = Mathf.Cos(rot * Mathf.Deg2Rad), sr = Mathf.Sin(rot * Mathf.Deg2Rad);
        Vector2 Pt(float x, float z) { float u = -(z - az) * scale, v = (x - ax) * scale; return new Vector2(cx + u * cr - v * sr, ocy + u * sr + v * cr); }

        if (!bare)
        {
            if (Event.current.type == EventType.Repaint) { GUI.color = C("#0c1824"); GUI.DrawTexture(R, white); GUI.color = Color.white; }
            GUI.Label(new Rect(R.x + 12, R.y + 9, 150, 14), GameState.wanted > 0 ? "WANTED " + GameState.wanted : "LOCAL MAP", head);
            // evade bar: yellow inside the search zone, green once you're out of it
            if (GameState.wanted > 0 && GameState.lastSeen.HasValue && GameState.sightT >= 2.5f && Event.current.type == EventType.Repaint)
            {
                float k = Mathf.Clamp01(GameState.sightT / Mathf.Max(1, GameState.evadeNeed)); var bar = new Rect(R.x + 84, R.y + 9, 120, 12);
                GUI.color = new Color(1, 1, 1, .11f); GUI.DrawTexture(bar, white);
                GUI.color = GameState.evadeOut ? C("#6be38f") : C("#ffcf5a"); GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * k, bar.height), white);
                GUI.color = Color.white;
                GUI.Label(bar, GameState.evadeOut ? "EVADING" : "SEARCH ZONE", evadeStyle ?? (evadeStyle = new GUIStyle(head) { alignment = TextAnchor.MiddleCenter, fontSize = 9, normal = { textColor = Color.white } }));
            }
        }
        if (Event.current.type != EventType.Repaint) return;

        // the map is drawn into a render texture (rotation + clean clipping), then shown in the frame
        float dpr = Mathf.Max(1, GUI.matrix.m00);
        // rendered at 1.5x and filtered down: sharper roads and text-free edges when the map turns
        int tw = Mathf.CeilToInt(Wd * dpr * 1.5f), th = Mathf.CeilToInt(Hd * dpr * 1.5f);
        if (rt == null || rt.width != tw || rt.height != th)
        {
            if (rt) rt.Release();
            rt = new RenderTexture(tw, th, 0, RenderTextureFormat.ARGB32) { name = "Minimap", filterMode = FilterMode.Bilinear, useMipMap = true, autoGenerateMips = true };
        }
        var prevRT = RenderTexture.active; var prevGui = GUI.matrix;
        GUI.matrix = Matrix4x4.identity;   // the HUD's screen scaling would otherwise apply inside the texture too
        RenderTexture.active = rt;
        GL.PushMatrix();
        GL.LoadPixelMatrix(0, Wd, Hd, 0);
        GL.Clear(false, true, new Color(.114f, .263f, .376f, 1));
        var M = Matrix4x4.Translate(new Vector3(cx, ocy, 0)) * Matrix4x4.Rotate(Quaternion.Euler(0, 0, rot)) * Matrix4x4.Translate(new Vector3(-cx, -ocy, 0));
        GL.MultMatrix(M);
        Rect Img(Info f, float c0, float r0, float n)
        {
            float zL = f.z1 - c0 * f.res, xT = f.x0 + r0 * f.res;
            return new Rect(cx - (zL - az) * scale, ocy + (xT - ax) * scale, n * f.res * scale, n * f.res * scale);
        }
        if (info != null)
        {
            if (far) Graphics.DrawTexture(Img(info.far, 0, 0, info.far.size), far);
            var nf = info.near; int T = (int)nf.tile, nTiles = range > 520 ? 0 : (int)(nf.size / T);   // zoomed out: the world image only
            float colC = (nf.z1 - az) / nf.res, rowC = (ax - nf.x0) / nf.res, span = (range * 1.5f + 40) / nf.res;
            for (int row = Mathf.FloorToInt((rowC - span) / T); row <= Mathf.FloorToInt((rowC + span) / T); row++)
                for (int col = Mathf.FloorToInt((colC - span) / T); col <= Mathf.FloorToInt((colC + span) / T); col++)
                {
                    if (row < 0 || col < 0 || row >= nTiles || col >= nTiles) continue;
                    string key = row + "_" + col;
                    if (tiles.TryGetValue(key, out var tex)) Graphics.DrawTexture(Img(nf, col * T, row * T, T), tex);
                    else if (!loading.Contains(key)) StartCoroutine(LoadTile(row, col));
                }
        }
        GL.PopMatrix();
        GL.PushMatrix();
        GL.LoadPixelMatrix(0, Wd, Hd, 0);
        // blips: round, with a dark rim; shop doors small, mission givers yellow, the objective pink (pinned to the edge)
        void Blip(float x, float z, Color c, float sz, bool edge)
        {
            var q = Pt(x, z);
            if (edge) { q.x = Mathf.Clamp(q.x, sz, Wd - sz); q.y = Mathf.Clamp(q.y, sz, Hd - sz); }
            else if (q.x < -sz || q.y < -sz || q.x > Wd + sz || q.y > Hd + sz) return;
            Graphics.DrawTexture(new Rect(q.x - sz / 2 - 1.5f, q.y - sz / 2 - 1.5f, sz + 3, sz + 3), dot, new Rect(0, 0, 1, 1), 0, 0, 0, 0, new Color(0, 0, 0, .35f));
            Graphics.DrawTexture(new Rect(q.x - sz / 2, q.y - sz / 2, sz, sz), dot, new Rect(0, 0, 1, 1), 0, 0, 0, 0, c * .5f);
        }
        // POLICE_CHASE_V2: the search zone round your last sighting; dashed-looking blink red/blue while they've lost you
        if (GameState.wanted > 0 && GameState.lastSeen.HasValue)
        {
            var zq = Pt(GameState.lastSeen.Value.x, GameState.lastSeen.Value.y); float zr = PoliceChase.Zone(GameState.wanted) * scale;
            bool zHidden = GameState.sightT >= 2.5f, zBlink = Mathf.FloorToInt(Time.time * 2.5f) % 2 == 0;
            var zr0 = new Rect(zq.x - zr, zq.y - zr, zr * 2, zr * 2);
            Graphics.DrawTexture(zr0, zoneFill, new Rect(0, 0, 1, 1), 0, 0, 0, 0, new Color(1, .23f, .3f, zHidden ? .16f : .1f) * .5f);
            Graphics.DrawTexture(zr0, zoneRing, new Rect(0, 0, 1, 1), 0, 0, 0, 0, (zHidden ? (zBlink ? new Color(1, .35f, .42f, .85f) : new Color(.35f, .55f, 1, .85f)) : new Color(.98f, .53f, .58f, .45f)) * .5f);
        }
        var I = Interiors.Instance;
        if (I != null && I.Ready) foreach (var d in I.doors) { ColorUtility.TryParseHtmlString(d.col, out var dc); Blip(d.x, d.z, dc, 6, false); }
        var Ms = Missions.Instance;
        if (Ms != null)
        {
            foreach (var g in Ms.GiverSpots) Blip(g.x, g.y, C("#ffe17a"), 10, false);
            if (Ms.Target.HasValue) Blip(Ms.Target.Value.x, Ms.Target.Value.y, C("#ff4f9a"), 11, true);
        }
        var J = SideJobs.Instance;
        if (J != null)
        {
            foreach (var r in J.RaceStarts) Blip(r.x, r.y, C("#4ff2ff"), 9, false);
            if (J.Target.HasValue) Blip(J.Target.Value.x, J.Target.Value.y, J.TargetColor, 11, true);
        }
        if (Phone.Waypoint.HasValue) Blip(Phone.Waypoint.Value.x, Phone.Waypoint.Value.y, C("#c77dff"), 11, true);
        if (Properties.Instance != null) foreach (var b in Properties.Instance.Blips()) Blip(b.pos.x, b.pos.y, b.owned ? C("#ff73bf") : C("#5cff8f"), 8, false);
        // north marker on the rim
        if (rotate)
        {
            var n = new Vector2(sr, -cr);          // screen direction of north (game -x) after rotation
            float k = Mathf.Min((Wd / 2 - 9) / Mathf.Max(.001f, Mathf.Abs(n.x)), (Hd / 2 - 9) / Mathf.Max(.001f, Mathf.Abs(n.y)));
            var np = new Vector2(Wd / 2, Hd / 2) + n * k;
            Graphics.DrawTexture(new Rect(np.x - 8, np.y - 8, 16, 16), dot, new Rect(0, 0, 1, 1), 0, 0, 0, 0, new Color(.05f, .09f, .13f, .45f));
            northAt = np;
        }
        // player arrow
        float arrowDeg = (-heading - Mathf.PI / 2) * Mathf.Rad2Deg + rot;
        var AM = Matrix4x4.Translate(new Vector3(cx, ocy, 0)) * Matrix4x4.Rotate(Quaternion.Euler(0, 0, arrowDeg)) * Matrix4x4.Translate(new Vector3(-cx, -ocy, 0));
        GL.MultMatrix(AM);
        Graphics.DrawTexture(new Rect(cx - 13, ocy - 13, 26, 26), arrow);
        GL.PopMatrix();
        RenderTexture.active = prevRT;
        GUI.matrix = prevGui;

        GUI.DrawTexture(new Rect(R.x, R.y + top, Wd, Hd), rt, ScaleMode.StretchToFill, false);
        if (rotate && northAt.HasValue)
        {
            var np = northAt.Value;
            GUI.Label(new Rect(R.x + np.x - 8, R.y + top + np.y - 8, 16, 16), "N", northStyle ?? (northStyle = new GUIStyle(head) { alignment = TextAnchor.MiddleCenter, fontSize = 10, normal = { textColor = Color.white } }));
        }
        if (!bare)
        {
            GUI.color = C("#d9edf61a");
            GUI.DrawTexture(new Rect(R.x, R.y + top - 1, Wd, 1), white); GUI.DrawTexture(new Rect(R.x, R.y + bottom, Wd, 1), white);
            GUI.color = Color.white;
            GUI.Label(new Rect(R.x + 12, R.y + 201, 170, 14), RoadNet.ZoneName(ax, az), foot);
        }
        // unload tiles that are far away
        if (tiles.Count > (GameState.Lite ? 9 : 28) && info != null)
        {
            var nf = info.near; int T = (int)nf.tile; float colC = (nf.z1 - az) / nf.res / T, rowC = (ax - nf.x0) / nf.res / T;
            string drop = null;
            foreach (var k in tiles.Keys) { var p = k.Split('_'); if (Mathf.Abs(int.Parse(p[0]) + .5f - rowC) > 3.5f || Mathf.Abs(int.Parse(p[1]) + .5f - colC) > 3.5f) { drop = k; break; } }
            if (drop != null) { Destroy(tiles[drop]); tiles.Remove(drop); }
        }
    }
}
