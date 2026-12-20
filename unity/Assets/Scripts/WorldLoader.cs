using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using GLTFast;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;

// Loads the Vice City world exported from the browser game (StreamingAssets/World):
//   env.json        sky, sun, hemisphere light, fog, camera and spawn values read from the running game
//   colliders.json  the game's building collision boxes; heights.bin its terrain height field (ground collider)
//   tiles/*.gltf    the game's actual rendered geometry, merged per 1 km tile (Draco), streamed around the player
//   waterdepth.png / clouds.png  data for the ported water and sky shaders
// The browser game uses right-handed axes; glTF import flips X, so game (x, y, z) is Unity (-x, y, z) everywhere.
public class WorldLoader : MonoBehaviour
{
    public static Material WaterMat;   // the sea, so the day/night cycle (Realism) can darken it
    [Serializable] class Env
    {
        public float[] skyTop, skyHor, sunDir, fogColor, hemiSky, hemiGround, sunColor, sunLightDir, spawn;
        public float night, tw, fogNear, fogFar, waterFogNear, waterFogFar, exposure, hemiIntensity, sunIntensity;
        public float fov, near, far, spawnYaw, waterLevel, worldHalf;
    }
    [Serializable] class Cols { public int N, boxStride; public float WS, scale, lo, hi; public float[] boxes; }
    [Serializable] class TileInfo { public string k; public float[] min, max; }
    [Serializable] class TileIndex { public float tileSize, origin; public TileInfo[] tiles; }

    class Tile { public TileInfo info; public GameObject go; public GltfImport import; public bool loading; public Vector2 centre; }

    public static WorldLoader Instance { get; private set; }
    public float loadRadius = 1900f, unloadRadius = 2600f;
    public int maxConcurrentLoads = 3;
    public bool Ready { get; private set; }

    public Transform player;
    public Camera cam;

    string root;
    Env env;
    readonly List<Tile> tiles = new List<Tile>();
    int loadingCount;
    Transform tileRoot;

    public static Vector3 GameToUnity(float x, float y, float z) => new Vector3(-x, y, z);
    static Color Lin(float[] c, float mul = 1f) => new Color(c[0] * mul, c[1] * mul, c[2] * mul).gamma; // raw linear value -> Unity colour field
    static Vector4 Vec(float[] c) => new Vector4(c[0], c[1], c[2], 0);

    void Awake()
    {
        Instance = this;
        root = Application.streamingAssetsPath + "/World/";
        tileRoot = new GameObject("WorldTiles").transform;
    }

    IEnumerator Start()
    {
        string envText = null, colText = null, idxText = null; byte[] heights = null, depthPng = null, cloudPng = null;
        yield return Get("env.json", r => envText = r.downloadHandler.text);
        yield return Get("colliders.json", r => colText = r.downloadHandler.text);
        yield return Get("heights.bin", r => heights = r.downloadHandler.data);
        yield return Get("index.json", r => idxText = r.downloadHandler.text);
        yield return Get("waterdepth.png", r => depthPng = r.downloadHandler.data);
        yield return Get("clouds.png", r => cloudPng = r.downloadHandler.data);
        if (envText == null || colText == null || heights == null || idxText == null) { Debug.LogError("World data missing"); yield break; }

        env = JsonUtility.FromJson<Env>(envText);
        SetupLighting();
        SetupSkyAndWater(depthPng, cloudPng);
        var cols = JsonUtility.FromJson<Cols>(colText);
        BuildGround(cols, heights);
        CarSim.Surface = (gx, gz) => GroundHeight(-gx, gz);
        CarSim.WaterLevel = env.waterLevel;
        CarSim.WorldHalf = env.worldHalf;
        yield return null;
        BuildBoxes(cols);
        yield return null;

        var idx = JsonUtility.FromJson<TileIndex>(idxText);
        foreach (var t in idx.tiles)
            tiles.Add(new Tile { info = t, centre = new Vector2(-(t.min[0] + t.max[0]) / 2f, (t.min[2] + t.max[2]) / 2f) });

        // Place the player at the game's spawn and load the tiles around it before letting them move
        var s = GameToUnity(env.spawn[0], env.spawn[1], env.spawn[2]);
        float gy = GroundHeight(s.x, s.z);
        if (player)
        {
            var cc = player.GetComponent<CharacterController>();
            if (cc) cc.enabled = false;
            player.position = new Vector3(s.x, Mathf.Max(gy, s.y) + 1.05f, s.z);
            player.rotation = Quaternion.Euler(0, -env.spawnYaw * Mathf.Rad2Deg, 0);
            if (cc) cc.enabled = true;
            var fc = cam ? cam.GetComponent<FollowCamera>() : null;
            if (fc) fc.SnapBehind();
        }
        StartCoroutine(Stream());
        float t0 = Time.realtimeSinceStartup;
        while (Time.realtimeSinceStartup - t0 < 25f && PendingNear(player ? player.position : Vector3.zero, 700f)) yield return null;
        Ready = true;
        Vehicles.Instance?.SpawnParked();
        LoadingScreen.Hide();
    }

    IEnumerator Get(string file, Action<UnityWebRequest> ok)
    {
        using (var r = UnityWebRequest.Get(root + file))
        {
            yield return r.SendWebRequest();
            if (r.result == UnityWebRequest.Result.Success) ok(r);
            else Debug.LogError($"Failed to load {file}: {r.error}");
        }
    }

    void SetupLighting()
    {
        GraphicsSettings.lightsUseLinearIntensity = true;
        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = Lin(env.sunColor);
        sun.intensity = env.sunIntensity;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 1f;
        sun.shadowBias = 0.05f;
        sun.shadowNormalBias = 0.4f;
        var toSun = GameToUnity(env.sunLightDir[0], env.sunLightDir[1], env.sunLightDir[2]).normalized;
        sunGo.transform.rotation = Quaternion.LookRotation(-toSun);
        RenderSettings.sun = sun;

        // three.js HemisphereLight == trilight ambient (sky above, average at the horizon, ground below)
        RenderSettings.ambientMode = AmbientMode.Trilight;
        float hi = env.hemiIntensity;
        RenderSettings.ambientSkyColor = Lin(env.hemiSky, hi);
        RenderSettings.ambientGroundColor = Lin(env.hemiGround, hi);
        RenderSettings.ambientEquatorColor = Lin(new[] { (env.hemiSky[0] + env.hemiGround[0]) / 2f, (env.hemiSky[1] + env.hemiGround[1]) / 2f, (env.hemiSky[2] + env.hemiGround[2]) / 2f }, hi);
        RenderSettings.reflectionIntensity = 0f; // the browser game has no environment reflections

        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = Lin(env.fogColor);
        RenderSettings.fogStartDistance = env.fogNear;
        RenderSettings.fogEndDistance = env.fogFar;

        QualitySettings.shadows = ShadowQuality.All;
        QualitySettings.shadowResolution = ShadowResolution.High;
        QualitySettings.shadowDistance = 220f;
        QualitySettings.shadowCascades = 2;
        QualitySettings.pixelLightCount = 2;
        QualitySettings.antiAliasing = 4;

        if (cam)
        {
            cam.fieldOfView = env.fov;
            cam.nearClipPlane = env.near;
            cam.farClipPlane = env.far;
            cam.allowHDR = true;
            cam.clearFlags = CameraClearFlags.Skybox;
            var tm = cam.GetComponent<Tonemap>();
            if (tm == null) tm = cam.gameObject.AddComponent<Tonemap>();
            tm.exposure = env.exposure;
        }
    }

    void SetupSkyAndWater(byte[] depthPng, byte[] cloudPng)
    {
        var skyShader = Shader.Find("ViceCity/Sky");
        if (skyShader)
        {
            var sky = new Material(skyShader);
            if (cloudPng != null)
            {
                var ct = new Texture2D(2, 2, TextureFormat.RGBA32, true, true);
                ct.LoadImage(cloudPng);
                ct.wrapModeU = TextureWrapMode.Repeat; ct.wrapModeV = TextureWrapMode.Clamp;
                ct.filterMode = FilterMode.Trilinear;
                sky.SetTexture("_CloudTex", ct);
            }
            sky.SetVector("_Top", Vec(env.skyTop));
            sky.SetVector("_Hor", Vec(env.skyHor));
            sky.SetVector("_SunDir", Vec(env.sunDir));
            sky.SetFloat("_Night", env.night);
            sky.SetFloat("_Tw", env.tw);
            RenderSettings.skybox = sky;
        }
        else Debug.LogError("ViceCity/Sky shader missing from build");

        var waterShader = Shader.Find("ViceCity/Water");
        if (!waterShader) { Debug.LogError("ViceCity/Water shader missing from build"); return; }
        var wm = new Material(waterShader) { renderQueue = 3002 };
        if (depthPng != null)
        {
            var dt = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            dt.LoadImage(depthPng);
            dt.wrapMode = TextureWrapMode.Clamp; dt.filterMode = FilterMode.Bilinear;
            wm.SetTexture("_DepthTex", dt);
        }
        wm.SetVector("_SkyTop", Vec(env.skyTop));
        wm.SetVector("_SkyHor", Vec(env.skyHor));
        wm.SetVector("_SunDir", Vec(env.sunDir));
        wm.SetVector("_FogColor", Vec(env.fogColor));
        wm.SetFloat("_FogNear", env.waterFogNear);
        wm.SetFloat("_FogFar", env.waterFogFar);
        wm.SetFloat("_WS", env.worldHalf);
        wm.SetFloat("_Night", env.night);
        WaterMat = wm;

        // Same 10 km plane at the game's water level
        var mesh = new Mesh { name = "Water" };
        const float h = 5000f;
        mesh.vertices = new[] { new Vector3(-h, 0, -h), new Vector3(h, 0, -h), new Vector3(-h, 0, h), new Vector3(h, 0, h) };
        mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
        mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
        mesh.bounds = new Bounds(Vector3.zero, new Vector3(2 * h, 10, 2 * h));
        var water = new GameObject("Water");
        water.layer = PlanarReflection.WaterLayer;   // REFLECTIONS_V1: the mirror camera skips the water itself
        water.transform.position = new Vector3(0, env.waterLevel, 0);
        water.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = water.AddComponent<MeshRenderer>();
        mr.sharedMaterial = wm;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    // ---- ground: the game's height field as a TerrainCollider (not rendered; the exported terrain mesh is) ----
    TerrainData groundData;
    Vector3 groundOrigin;

    void BuildGround(Cols c, byte[] raw)
    {
        int n = c.N;
        float lo = c.lo - 1f, hi = c.hi + 1f, range = hi - lo;
        var h = new float[n, n];
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
            {
                int src = j * n + (n - 1 - i); // Unity x runs opposite to game x
                short v = (short)(raw[src * 2] | (raw[src * 2 + 1] << 8));
                h[j, i] = (v * c.scale - lo) / range;
            }
        groundData = new TerrainData { heightmapResolution = n };
        groundData.size = new Vector3(c.WS * 2f, range, c.WS * 2f);
        groundData.SetHeights(0, 0, h);
        var go = new GameObject("GroundCollider");
        groundOrigin = new Vector3(-c.WS, lo, -c.WS);
        go.transform.position = groundOrigin;
        go.AddComponent<TerrainCollider>().terrainData = groundData;
    }

    public float GroundHeight(float ux, float uz)
    {
        if (groundData == null) return 0f;
        return groundOrigin.y + groundData.GetInterpolatedHeight((ux - groundOrigin.x) / groundData.size.x, (uz - groundOrigin.z) / groundData.size.z);
    }

    void BuildBoxes(Cols c)
    {
        var parent = new GameObject("BuildingColliders").transform;
        int s = c.boxStride;
        for (int i = 0; i + s <= c.boxes.Length; i += s)
        {
            float x0 = c.boxes[i], z0 = c.boxes[i + 1], x1 = c.boxes[i + 2], z1 = c.boxes[i + 3], height = c.boxes[i + 4], gy = c.boxes[i + 5];
            WorldColliders.Add(new WorldColliders.Box { x0 = x0, z0 = z0, x1 = x1, z1 = z1, h = height, gy = gy });
            if (height <= 0.05f || x1 - x0 < 0.05f || z1 - z0 < 0.05f) continue;
            var go = new GameObject("Col");
            go.transform.SetParent(parent, false);
            float bottom = gy - 2f, top = gy + height;
            go.transform.position = new Vector3(-(x0 + x1) / 2f, (bottom + top) / 2f, (z0 + z1) / 2f);
            var bc = go.AddComponent<BoxCollider>();
            bc.size = new Vector3(x1 - x0, top - bottom, z1 - z0);
            go.isStatic = true;
        }
    }

    // ---- tile streaming ----
    bool PendingNear(Vector3 p, float r)
    {
        var p2 = new Vector2(p.x, p.z);
        foreach (var t in tiles) if (DistToTile(t, p2) < r && (t.loading || t.go == null)) return true;
        return false;
    }

    static float DistToTile(Tile t, Vector2 p)
    {
        // tile AABB in Unity coords: x is flipped
        float minX = -t.info.max[0], maxX = -t.info.min[0], minZ = t.info.min[2], maxZ = t.info.max[2];
        float dx = Mathf.Max(minX - p.x, 0, p.x - maxX), dz = Mathf.Max(minZ - p.y, 0, p.y - maxZ);
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    IEnumerator Stream()
    {
        var wait = new WaitForSeconds(0.25f);
        while (true)
        {
            var focus = cam ? cam.transform.position : (player ? player.position : Vector3.zero);
            var p2 = new Vector2(focus.x, focus.z);
            tiles.Sort((a, b) => DistToTile(a, p2).CompareTo(DistToTile(b, p2)));
            foreach (var t in tiles)
            {
                float d = DistToTile(t, p2);
                if (d < loadRadius && t.go == null && !t.loading && loadingCount < maxConcurrentLoads) _ = LoadTile(t);
                else if (d > unloadRadius && t.go != null && !t.loading) Unload(t);
            }
            yield return wait;
        }
    }

    async Task LoadTile(Tile t)
    {
        t.loading = true; loadingCount++;
        try
        {
            var gltf = new GltfImport();
            string url = root + "tiles/tile_" + t.info.k + ".gltf", json = null;
            // the JSON is fetched first so the realistic shading can read each material's surface tag (extras.citySurface)
            using (var req = UnityWebRequest.Get(url))
            {
                var op = req.SendWebRequest();
                while (!op.isDone) await Task.Yield();
                if (req.result == UnityWebRequest.Result.Success) json = req.downloadHandler.text;
            }
            if (json == null || this == null) { gltf.Dispose(); return; }
            bool ok = await gltf.LoadGltfJson(json, new Uri(url), new ImportSettings { GenerateMipMaps = true, AnisotropicFilterLevel = 4 });
            if (!ok || this == null) { gltf.Dispose(); return; }
            var go = new GameObject("Tile " + t.info.k);
            go.transform.SetParent(tileRoot, false);
            if (!await gltf.InstantiateMainSceneAsync(go.transform)) { Destroy(go); gltf.Dispose(); return; }
            await ShareTextures(go, gltf, json);
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>())
            {
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
                // the baked expressways (old layout, no driving surface): Expressways builds the live ones
                bool expressway = r.sharedMaterials.Length > 0;
                foreach (var m in r.sharedMaterials) if (!Expressways.IsBakedExpressway(m)) { expressway = false; break; }
                if (expressway) r.enabled = false;
            }
            if (Realism.Instance) Realism.Instance.Apply(go, gltf, json);
            // GLTFAST_KEEP_MESH_DATA (needed so cars can dent) keeps a CPU copy of every mesh; world tiles never
            // change, so hand theirs to the GPU and free the copy: this roughly halves the game's memory on phones
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                if (mf.sharedMesh && mf.sharedMesh.isReadable) mf.sharedMesh.UploadMeshData(true);
            if (GameState.Lite) foreach (var r in go.GetComponentsInChildren<MeshRenderer>()) { r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; }
            t.go = go; t.import = gltf;
        }
        catch (Exception e) { Debug.LogError($"Tile {t.info.k}: {e}"); }
        finally { t.loading = false; loadingCount--; }
    }

    // ---- one shared copy of each world texture. Every tile's glTF lists the same ~120 images (World/tex), and
    // glTFast decodes them again for each tile: with 10-25 tiles loaded that was most of the game's memory. After a
    // tile loads, its materials are pointed at a shared GPU-only copy (loaded once) and the tile's own copies are
    // destroyed. (Destroying them early is safe: the import's Dispose skips objects that are already gone.)
    [Serializable] class GTex { public int source = -1; }
    [Serializable] class GImg { public string uri; }
    [Serializable] class GImages { public GTex[] textures; public GImg[] images; }
    static readonly Dictionary<string, Texture2D> sharedTex = new Dictionary<string, Texture2D>();
    static readonly Dictionary<string, Task<Texture2D>> sharedLoads = new Dictionary<string, Task<Texture2D>>();
    static readonly string[] TexProps = { "baseColorTexture", "normalTexture", "metallicRoughnessTexture", "emissiveTexture", "occlusionTexture" };

    Task<Texture2D> Shared(string uri)
    {
        if (sharedLoads.TryGetValue(uri, out var t)) return t;
        return sharedLoads[uri] = LoadShared(uri);
    }
    async Task<Texture2D> LoadShared(string uri)
    {
        using (var r = UnityWebRequestTexture.GetTexture(root + "tiles/" + uri, true))
        {
            var op = r.SendWebRequest();
            while (!op.isDone) await Task.Yield();
            if (r.result != UnityWebRequest.Result.Success) return null;
            var tex = DownloadHandlerTexture.GetContent(r);
            tex.wrapMode = TextureWrapMode.Repeat; tex.filterMode = FilterMode.Trilinear; tex.anisoLevel = GameState.Lite ? 1 : 4;
            tex.name = uri;
            sharedTex[uri] = tex;
            return tex;
        }
    }

    async Task ShareTextures(GameObject go, GltfImport gltf, string json)
    {
        GImages g;
        try { g = JsonUtility.FromJson<GImages>(json); } catch { return; }
        if (g?.textures == null || g.images == null) return;
        var byTex = new Dictionary<Texture, string>();
        for (int i = 0; i < g.textures.Length && i < gltf.TextureCount; i++)
        {
            int src = g.textures[i].source; var tex = gltf.GetTexture(i);
            if (tex == null || src < 0 || src >= g.images.Length || string.IsNullOrEmpty(g.images[src].uri)) continue;
            byTex[tex] = g.images[src].uri;
        }
        if (byTex.Count == 0) return;
        var need = new HashSet<string>(byTex.Values); var loads = new List<Task<Texture2D>>();
        foreach (var u in need) loads.Add(Shared(u));
        await Task.WhenAll(loads);
        if (go == null) return;
        foreach (var r in go.GetComponentsInChildren<Renderer>())
            foreach (var m in r.sharedMaterials)
            {
                if (!m) continue;
                foreach (var p in TexProps)
                {
                    if (!m.HasProperty(p)) continue;
                    var cur = m.GetTexture(p);
                    if (cur != null && byTex.TryGetValue(cur, out var uri) && sharedTex.TryGetValue(uri, out var sh) && sh) m.SetTexture(p, sh);
                }
            }
        foreach (var kv in byTex) if (kv.Key) Destroy(kv.Key);
    }

    void Unload(Tile t)
    {
        Destroy(t.go); t.go = null;
        t.import?.Dispose(); t.import = null;
    }
}
