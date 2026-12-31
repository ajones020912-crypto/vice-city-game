using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;

// The realistic look (replaces the browser game's flat stylised lighting):
//  - photographic HDR sky (Poly Haven, CC0) with matching image-based ambient light (spherical harmonics)
//  - a sky reflection probe so glass, wet roads and car paint reflect the sky
//  - world tiles re-shaded with ViceCity/Real: photographic asphalt and concrete detail, puddles, glossy windows
//  - bloom, ACES tone mapping, a light filmic grade and vignette
// Assets live in StreamingAssets/World/real (see tools/unity-export/hdr2real.py).
public class Realism : MonoBehaviour
{
    public static Realism Instance { get; private set; }
    public static bool On = true;
    public bool Ready { get; private set; }

    [Serializable] class SkyInfo { public int w, h; public float[] rgb; public float[] sun; public float skyMeanLum; }

    Texture2D sky, gCol, gNrm, gRgh, wCol, wNrm;
    SkyInfo info;
    Shader real;
    readonly Dictionary<Material, Material> swapped = new Dictionary<Material, Material>();
    readonly List<(GameObject, Dictionary<Material, float>)> pending = new List<(GameObject, Dictionary<Material, float>)>();
    [Serializable] class GExtras { public string citySurface; }
    [Serializable] class GTex { public int index = -1; }
    [Serializable] class GPbr { public float metallicFactor = 1, roughnessFactor = 1; public GTex baseColorTexture; }
    [Serializable] class GMat { public GExtras extras; public bool doubleSided; public GPbr pbrMetallicRoughness; }
    [Serializable] class GRoot { public GMat[] materials; }
    // extras.citySurface -> ViceCity/Real _Surf: 1 asphalt, 2 plaster/concrete, 3 rock/sand, 4 glass (0 = guess)
    static float SurfCode(string s) => s == "asphalt" ? 1 : s == "plaster" || s == "concrete" ? 2 : s == "rock" || s == "sand" ? 3 : s == "glass" ? 4 : 0;
    ReflectionProbe probe;
    float skyScale = 1, yaw;

    string Root => Application.streamingAssetsPath + "/World/real/";

    void Awake() { Instance = this; }

    IEnumerator Start()
    {
        if (!On) yield break;
        real = Shader.Find("ViceCity/Real"); neon = Shader.Find("ViceCity/Neon");
        if (!real) { Debug.LogError("ViceCity/Real shader missing from build"); yield break; }
        yield return Tex("sky_rgbm.png", true, false, t => sky = t);
        yield return Tex("asphalt_col.jpg", false, true, t => gCol = t);
        yield return Tex("asphalt_nrm.jpg", true, true, t => gNrm = t);
        yield return Tex("asphalt_rgh.jpg", true, true, t => gRgh = t);
        yield return Tex("concrete_col.jpg", false, true, t => wCol = t);
        yield return Tex("concrete_nrm.jpg", true, true, t => wNrm = t);
        using (var r = UnityWebRequest.Get(Root + "sky.json"))
        {
            yield return r.SendWebRequest();
            if (r.result == UnityWebRequest.Result.Success) info = JsonUtility.FromJson<SkyInfo>(r.downloadHandler.text);
        }
        if (sky == null || info == null) { Debug.LogError("Realism assets missing"); yield break; }
        // wait for the world's own lighting setup, then take over
        while (WorldLoader.Instance == null || RenderSettings.sun == null) yield return null;
        yield return null;
        SetupLighting();
        Ready = true;
        foreach (var (go, surf) in pending) if (go) Swap(go, surf);
        pending.Clear();
    }

    IEnumerator Tex(string file, bool linear, bool mips, Action<Texture2D> done)
    {
        using (var r = UnityWebRequest.Get(Root + file))
        {
            yield return r.SendWebRequest();
            if (r.result != UnityWebRequest.Result.Success) { Debug.LogError("Realism: " + file + " " + r.error); yield break; }
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, mips, linear);
            t.LoadImage(r.downloadHandler.data, true);
            t.wrapMode = TextureWrapMode.Repeat;
            t.filterMode = mips ? FilterMode.Trilinear : FilterMode.Bilinear;
            t.anisoLevel = mips ? 8 : 0;
            done(t);
        }
    }

    // unity world direction -> the panorama's direction convention (see ViceCitySkyHDRI.shader)
    Vector3 PanoToWorld(Vector3 p)
    {
        float rx = -p.x, rz = p.z, s = Mathf.Sin(yaw), c = Mathf.Cos(yaw);
        return new Vector3(c * rx + s * rz, p.y, -s * rx + c * rz);
    }

    void SetupLighting()
    {
        var sun = RenderSettings.sun;
        Vector3 toSun = -sun.transform.forward;
        // rotate the panorama so its sun's azimuth matches the game's sun
        var hs = new Vector3(info.sun[0], info.sun[1], info.sun[2]);
        yaw = Mathf.Atan2(hs.z, -hs.x) - Mathf.Atan2(toSun.z, toSun.x);

        // radiance table -> ambient SH; the lower hemisphere is replaced by sunlit-ground bounce
        int W = info.w, H = info.h;
        var dirs = new Vector3[W * H]; var rad = new Color[W * H]; var dw = new float[W * H];
        float eUp = 0; Color upperAvg = Color.black; float upperW = 0;
        for (int j = 0; j < H; j++)
            for (int i = 0; i < W; i++)
            {
                int k = j * W + i;
                float u = (i + .5f) / W, v = (j + .5f) / H, phi = (u - .5f) * 2 * Mathf.PI, th = (.5f - v) * Mathf.PI;
                var p = new Vector3(Mathf.Cos(th) * Mathf.Sin(phi), Mathf.Sin(th), Mathf.Cos(th) * Mathf.Cos(phi));
                dirs[k] = PanoToWorld(p);
                dw[k] = (2 * Mathf.PI / W) * (Mathf.PI / H) * Mathf.Cos(th);
                rad[k] = new Color(info.rgb[k * 3], info.rgb[k * 3 + 1], info.rgb[k * 3 + 2]);
                if (p.y > 0) { eUp += (rad[k].r * .2126f + rad[k].g * .7152f + rad[k].b * .0722f) * dw[k] * p.y / Mathf.PI; upperAvg += rad[k] * dw[k]; upperW += dw[k]; }
            }
        upperAvg /= Mathf.Max(1e-4f, upperW);
        const float ambientUp = 0.48f, sunI = 2.5f;
        skyScale = ambientUp / Mathf.Max(1e-4f, eUp);
        var ground = new Color(.27f, .25f, .22f) * (upperAvg.grayscale * skyScale * .55f + sunI * Mathf.Max(0, toSun.y) / Mathf.PI);
        var sh = new SphericalHarmonicsL2();
        for (int k = 0; k < dirs.Length; k++)
        {
            var L = dirs[k].y > 0 ? rad[k] * skyScale : ground;
            sh.AddDirectionalLight(dirs[k], L * (dw[k] / Mathf.PI), 1);
        }
        RenderSettings.ambientMode = AmbientMode.Skybox;
        RenderSettings.ambientProbe = sh;
        baseSH = sh; dayEast = new Vector3(toSun.x, 0, toSun.z).normalized; if (dayEast.sqrMagnitude < .5f) dayEast = Vector3.right;

        sun.intensity = sunI;
        sun.color = new Color(1f, .95f, .87f);
        sun.shadowStrength = .92f;
        QualitySettings.shadowResolution = ShadowResolution.VeryHigh;
        QualitySettings.shadowDistance = 180;
        // crisper near shadows: 4 cascades weighted toward the camera
        QualitySettings.shadowCascades = 4;
        QualitySettings.shadowCascade4Split = new Vector3(.067f, .2f, .467f);

        var skyShader = Shader.Find("ViceCity/SkyHDRI");
        if (skyShader)
        {
            var m = new Material(skyShader);
            m.SetTexture("_Tex", sky);
            m.SetFloat("_Exposure", skyScale);
            m.SetFloat("_Yaw", yaw);
            m.SetVector("_SunDir", toSun);
            m.SetColor("_SunCol", sun.color * 4);
            m.SetColor("_Horizon", upperAvg * skyScale * .55f);
            RenderSettings.skybox = m;
            skyMat = m;
        }
        var horizon = Color.black; float hw = 0;
        for (int k = 0; k < dirs.Length; k++) if (dirs[k].y > 0 && dirs[k].y < .2f) { horizon += rad[k]; hw++; }
        horizon = horizon / Mathf.Max(1, hw) * skyScale;
        RenderSettings.fogColor = horizon; baseFog = horizon;
        RenderSettings.fogStartDistance = 160;
        RenderSettings.fogEndDistance = 2400;

        // sky reflections for glass, puddles and paint
        RenderSettings.reflectionIntensity = 1;
        RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
        var pg = new GameObject("Sky reflection probe");
        pg.transform.SetParent(transform, false);
        probe = pg.AddComponent<ReflectionProbe>();
        probe.mode = ReflectionProbeMode.Realtime;
        probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
        probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
        probe.size = new Vector3(40000, 8000, 40000);
        probe.resolution = 128;
        probe.hdr = true;
        probe.cullingMask = 0;
        probe.clearFlags = ReflectionProbeClearFlags.Skybox;
        probe.importance = 0;
        probe.RenderProbe();

        var cam = Camera.main;
        if (cam)
        {
            var tm = cam.GetComponent<Tonemap>();
            if (tm) { tm.exposure = .82f; tm.bloom = .05f; tm.threshold = 1.2f; tm.grade = 1; tm.vignette = .35f; tm.sharpen = .5f; }
            tonemap = tm;
        }
        lit = true;
    }

    // ---- day / night cycle, driven by the game clock (GameState.clock, one hour = 16.7 s)
    SphericalHarmonicsL2 baseSH; Material skyMat; Tonemap tonemap; Color baseFog; Vector3 dayEast = Vector3.right;
    bool lit; float shT, probeT;
    const float SunI = 2.5f, Tilt = 25f;      // noon sun 65 degrees up
    static float Smooth(float a, float b, float x) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3 - 2 * t); }

    // direction to the sun at an hour: rises along dayEast at 6:00, highest at 12:00, sets opposite at 18:00
    Vector3 SunAt(float hour)
    {
        float th = (hour - 6f) / 12f * Mathf.PI;
        var south = Vector3.Cross(dayEast, Vector3.up).normalized;
        float ti = Tilt * Mathf.Deg2Rad;
        var d = (Mathf.Cos(th) * dayEast + Mathf.Sin(th) * (Mathf.Cos(ti) * Vector3.up + Mathf.Sin(ti) * south)).normalized;
        // GOLDEN_HOUR_V1: through the afternoon the sun swings round to set over the ocean (-z), then eases back overnight
        float hh = hour < 12 ? hour + 24 : hour, sea = Smooth(13, 17.5f, hh) * (1 - Smooth(22, 28, hh));
        var flat = new Vector3(d.x, 0, d.z);
        flat = Vector3.Slerp(flat.sqrMagnitude > 1e-6f ? flat.normalized : Vector3.back, Vector3.back, sea);
        return flat * Mathf.Sqrt(Mathf.Max(0, 1 - d.y * d.y)) + Vector3.up * d.y;
    }

    void Update()
    {
        if (!lit || !On) return;
        var light = RenderSettings.sun; if (!light) return;
        float hour = GameState.clock;
        var sunDir = SunAt(hour);
        float e = sunDir.y;
        float dayF = Smooth(-.1f, .25f, e), sunF = Smooth(-.02f, .15f, e), night = 1 - Smooth(-.2f, .05f, e);
        float dusk = Mathf.Exp(-(e / .14f) * (e / .14f)) * (e > -.3f ? 1 : 0);
        var moonDir = new Vector3(-sunDir.x, Mathf.Max(.55f, Mathf.Abs(sunDir.y)), -sunDir.z).normalized;

        // the one directional light is the sun by day and the moon by night
        if (e > -.04f)
        {
            light.transform.rotation = Quaternion.LookRotation(-sunDir);
            light.intensity = SunI * sunF * (1 - .78f * Weather.Cloud);
            light.color = Color.Lerp(Color.Lerp(new Color(1f, .52f, .28f), Weather.CloudLit, .5f), new Color(1f, .95f, .87f), Smooth(.03f, .4f, e));   // the day's sunset tint (Weather.cs)
        }
        else
        {
            light.transform.rotation = Quaternion.LookRotation(-moonDir);
            light.intensity = .28f * night;
            light.color = new Color(.62f, .72f, 1f);
        }
        light.shadowStrength = Mathf.Lerp(.55f, .92f, dayF) * (1 - .7f * Weather.Cloud);

        // ambient: the sky's light scaled down and tinted orange at dusk, blue at night (refreshed a few times a second)
        shT -= Time.deltaTime;
        if (shT <= 0)
        {
            shT = .25f;
            var tint = Color.Lerp(new Color(.42f, .52f, 1f), Color.white, dayF);
            tint *= Color.Lerp(Color.white, Color.Lerp(new Color(1.15f, .78f, .62f), Weather.DuskA * 1.15f, .4f), Mathf.Clamp01(dusk * Weather.GlowK));
            float k = Mathf.Lerp(.075f, 1f, dayF) * (1 - .38f * Weather.Cloud);
            tint = Color.Lerp(tint, new Color(.85f, .9f, 1f), Weather.Cloud * .6f);
            var sh = baseSH;
            for (int c = 0; c < 3; c++) for (int i = 0; i < 9; i++) sh[c, i] = baseSH[c, i] * tint[c] * k;
            RenderSettings.ambientProbe = sh;
            var nightFog = new Color(.012f, .018f, .036f);
            var dayFog = Color.Lerp(baseFog * Color.Lerp(Color.white, new Color(1.25f, .72f, .55f), dusk), new Color(.42f, .45f, .5f), Mathf.Max(Weather.Cloud * .7f, Weather.Fog));
            RenderSettings.fogColor = Color.Lerp(nightFog, dayFog, dayF);
            RenderSettings.reflectionIntensity = Mathf.Lerp(.25f, 1f, dayF);
            Shader.SetGlobalFloat("_VCNight", night);
            if (WorldLoader.WaterMat)
            {
                WorldLoader.WaterMat.SetFloat("_Night", Mathf.Clamp01(night * 1.1f));
                WorldLoader.WaterMat.SetVector("_SunDir", new Vector3(-sunDir.x, sunDir.y, sunDir.z));   // game axes
            }
        }
        if (skyMat)
        {
            skyMat.SetVector("_SunDir", sunDir);
            skyMat.SetVector("_MoonDir", moonDir);
            skyMat.SetFloat("_Day", dayF); skyMat.SetFloat("_Dusk", dusk); skyMat.SetFloat("_Night", night);
            skyMat.SetColor("_SunCol", light.color * 4 * sunF);
            // keep the panorama's own bright sun region on the sun's side of the sky
            var hs = new Vector3(info.sun[0], info.sun[1], info.sun[2]);
            skyMat.SetFloat("_Yaw", Mathf.Atan2(hs.z, -hs.x) - Mathf.Atan2(sunDir.z, sunDir.x));
        }
        probeT -= Time.deltaTime;
        if (probe && probeT <= 0) { probeT = 1.5f; probe.RenderProbe(); }
        // eyes adjust: brighter exposure and more lamp glow at night
        if (tonemap)
        {
            tonemap.exposure = Mathf.Lerp(1.7f, .82f, dayF);
            tonemap.bloom = Mathf.Lerp(.09f, .04f, dayF);
            tonemap.threshold = Mathf.Lerp(1.05f, 1.3f, dayF);
        }
    }

    // called for every streamed world tile
    public void Apply(GameObject root, GLTFast.GltfImport gltf, string json)
    {
        if (!On) return;
        var surf = new Dictionary<Material, float>();
        try
        {
            var g = JsonUtility.FromJson<GRoot>(json);
            if (g?.materials != null)
                for (int i = 0; i < g.materials.Length && i < gltf.MaterialCount; i++)
                {
                    var m = gltf.GetMaterial(i);
                    if (!m) continue;
                    var gm = g.materials[i]; var pb = gm.pbrMetallicRoughness;
                    // the browser game's double-sided "palm" material (palm fronds): 5, so PalmField can hide them
                    bool palm = gm.doubleSided && pb != null && Mathf.Abs(pb.metallicFactor - .02f) < 1e-4f && Mathf.Abs(pb.roughnessFactor - .6f) < 1e-4f && (pb.baseColorTexture == null || pb.baseColorTexture.index < 0);
                    // the single-sided untextured "plain" scenery material (where the old oaks, pines and cypresses were baked):
                    // 0.25, which every other check treats like 0 (guess), so TreeField can hide those trees and nothing else
                    bool plain = !gm.doubleSided && pb != null && Mathf.Abs(pb.metallicFactor - .02f) < 1e-4f && Mathf.Abs(pb.roughnessFactor - .82f) < 1e-4f && (pb.baseColorTexture == null || pb.baseColorTexture.index < 0);
                    float code = SurfCode(gm.extras?.citySurface);
                    surf[m] = palm ? 5 : plain && code == 0 ? .25f : code;
                }
        }
        catch (Exception e) { Debug.LogWarning("Realism surfaces: " + e.Message); }
        if (!Ready) { pending.Add((root, surf)); return; }
        Swap(root, surf);
    }

    void Swap(GameObject root, Dictionary<Material, float> surf)
    {
        foreach (var r in root.GetComponentsInChildren<MeshRenderer>())
        {
            var mats = r.sharedMaterials; bool changed = false;
            for (int i = 0; i < mats.Length; i++)
            {
                var m = mats[i];
                if (m == null || m.shader == null) continue;
                // NIGHT_LIGHTS_V1: the browser's unlit neon tubes and signs glow in HDR at night
                if (m.shader.name == "glTF/Unlit" && neon && m.renderQueue <= 2450 && !m.IsKeywordEnabled("_ALPHABLEND_ON") && !m.IsKeywordEnabled("_ALPHATEST_ON") && !m.IsKeywordEnabled("_TEXTURE_TRANSFORM"))
                {
                    if (!swapped.TryGetValue(m, out var nn)) swapped[m] = nn = ToNeon(m);
                    mats[i] = nn; changed = true; continue;
                }
                if (m.shader.name != "glTF/PbrMetallicRoughness") continue;
                if (m.IsKeywordEnabled("_ALPHATEST_ON") || m.IsKeywordEnabled("_ALPHABLEND_ON") || m.IsKeywordEnabled("_ALPHAPREMULTIPLY_ON") || m.renderQueue > 2450) continue;
                if (!swapped.TryGetValue(m, out var n)) { swapped[m] = n = Convert(m); n.SetFloat("_Surf", surf.TryGetValue(m, out var sc) ? sc : 0); }
                mats[i] = n; changed = true;
            }
            if (changed) r.sharedMaterials = mats;
        }
    }

    static Shader neon;
    static Material ToNeon(Material m)
    {
        var n = new Material(neon) { name = m.name + " (neon)" };
        if (m.HasProperty("baseColorTexture") && m.GetTexture("baseColorTexture")) n.SetTexture("_MainTex", m.GetTexture("baseColorTexture"));
        if (m.HasProperty("baseColorFactor")) n.SetColor("_Color", m.GetColor("baseColorFactor"));
        return n;
    }

    Material Convert(Material m)
    {
        var n = new Material(real) { name = m.name + " (real)" };
        if (m.HasProperty("baseColorTexture")) n.SetTexture("_MainTex", m.GetTexture("baseColorTexture"));
        n.SetFloat("_HasTex", m.HasProperty("baseColorTexture") && m.GetTexture("baseColorTexture") ? 1 : 0);
        if (m.HasProperty("baseColorFactor")) n.SetColor("_Color", m.GetColor("baseColorFactor"));
        if (m.IsKeywordEnabled("_TEXTURE_TRANSFORM"))
        {
            if (m.HasProperty("baseColorTexture_ST")) n.SetVector("_ST", m.GetVector("baseColorTexture_ST"));
            if (m.HasProperty("baseColorTexture_Rotation")) n.SetVector("_Rot", m.GetVector("baseColorTexture_Rotation"));
        }
        if (m.HasProperty("roughnessFactor")) n.SetFloat("_Rough", m.GetFloat("roughnessFactor"));
        if (m.HasProperty("metallicFactor")) n.SetFloat("_Metal", m.GetFloat("metallicFactor"));
        if (m.HasProperty("emissiveFactor")) n.SetColor("_Emis", m.GetColor("emissiveFactor"));
        if (m.HasProperty("emissiveTexture") && m.GetTexture("emissiveTexture")) n.SetTexture("_EmisTex", m.GetTexture("emissiveTexture"));
        if (m.HasProperty("_CullMode")) n.SetFloat("_Cull", m.GetFloat("_CullMode"));
        n.SetTexture("_GroundCol", gCol); n.SetTexture("_GroundNrm", gNrm); n.SetTexture("_GroundRgh", gRgh);
        n.SetTexture("_WallCol", wCol); n.SetTexture("_WallNrm", wNrm);
        n.enableInstancing = m.enableInstancing;
        return n;
    }
}
