using System.Collections.Generic;
using UnityEngine;

// Builds the starter scene in code when the game starts, so the project needs no hand-made scene files yet:
// a Miami-style sky and sun, a grid of city blocks with art-deco pastel buildings (window bands, roof trim),
// sidewalks, palm trees, a beach and ocean on the east side, a player you can walk with WASD (Shift to run,
// Space to jump) and a camera that follows behind. Placeholder content until the real city is ported.
public static class ViceCityBootstrap
{
    static readonly Color[] Pastels =
    {
        new Color(.96f, .55f, .70f), new Color(.38f, .78f, .82f), new Color(.55f, .82f, .68f),
        new Color(.70f, .60f, .90f), new Color(.98f, .72f, .52f), new Color(.95f, .90f, .78f),
        new Color(.98f, .85f, .55f),
    };
    static readonly Color Glass = new Color(.16f, .28f, .40f);
    static readonly Color Trim = new Color(.97f, .96f, .92f);
    static readonly Color Asphalt = new Color(.20f, .21f, .23f);
    static readonly Color Sidewalk = new Color(.72f, .70f, .66f);
    static readonly Color Grass = new Color(.36f, .55f, .30f);
    static readonly Color Sand = new Color(.93f, .84f, .64f);

    static readonly Dictionary<Color, Material> Mats = new Dictionary<Color, Material>();
    static Shader standard;
    static Transform staticRoot;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Build()
    {
        if (Object.FindFirstObjectByType<PlayerController>() != null) return; // already built (e.g. scene reload)
        standard = Shader.Find("Standard");
        staticRoot = new GameObject("City").transform;

        // Sun, sky and soft ambient light: warm Miami afternoon, not blown out
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, .93f, .82f);
        sun.intensity = 1.05f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = .65f;
        sun.transform.rotation = Quaternion.Euler(42f, -35f, 0f);
        RenderSettings.sun = sun;

        var skyShader = Shader.Find("Skybox/Procedural");
        if (skyShader != null)
        {
            var sky = new Material(skyShader);
            sky.SetFloat("_SunSize", .04f);
            sky.SetFloat("_AtmosphereThickness", .85f);
            sky.SetColor("_SkyTint", new Color(.45f, .62f, .95f));
            sky.SetColor("_GroundColor", new Color(.55f, .6f, .65f));
            sky.SetFloat("_Exposure", 1.1f);
            RenderSettings.skybox = sky;
        }
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(.42f, .50f, .62f);
        RenderSettings.ambientEquatorColor = new Color(.40f, .40f, .40f);
        RenderSettings.ambientGroundColor = new Color(.20f, .19f, .17f);
        RenderSettings.fog = true;
        RenderSettings.fogColor = new Color(.70f, .80f, .90f);
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 150f;
        RenderSettings.fogEndDistance = 700f;

        // Ground, beach and ocean (east = +x)
        const int blocks = 6; const float block = 60f, street = 14f;
        float half = blocks * block / 2f;
        Box("Ground", new Vector3(-210, -.5f, 0), new Vector3(860, 1, 1200), Grass, .05f);
        Box("Beach", new Vector3(half + 70, -.45f, 0), new Vector3(100, 1, 1200), Sand, .05f);
        Box("Ocean", new Vector3(half + 520, -.9f, 0), new Vector3(800, 1, 1200), new Color(.10f, .45f, .62f), .9f);

        // Streets with sidewalks
        for (int i = 0; i <= blocks; i++)
        {
            float p = -half + i * block;
            float len = blocks * block + street;
            Box("Street", new Vector3(p, .02f, 0), new Vector3(street, .04f, len), Asphalt, .15f);
            Box("Street", new Vector3(0, .02f, p), new Vector3(len, .04f, street), Asphalt, .15f);
            Box("Line", new Vector3(p, .05f, 0), new Vector3(.25f, .02f, len), new Color(.9f, .8f, .3f), .1f);
            Box("Line", new Vector3(0, .05f, p), new Vector3(len, .02f, .25f), new Color(.9f, .8f, .3f), .1f);
        }

        // Blocks: raised sidewalk pad, 4 art-deco buildings, palms along the kerb
        var rnd = new System.Random(1986);
        for (int bx = 0; bx < blocks; bx++)
        for (int bz = 0; bz < blocks; bz++)
        {
            float cx = -half + bx * block + block / 2f, cz = -half + bz * block + block / 2f;
            float pad = block - street;
            Box("Sidewalk", new Vector3(cx, .1f, cz), new Vector3(pad, .2f, pad), Sidewalk, .1f);
            if (bx == blocks / 2 && bz == blocks / 2)
            {
                Box("Plaza", new Vector3(cx, .21f, cz), new Vector3(pad - 8, .02f, pad - 8), new Color(.85f, .78f, .68f), .2f);
                Box("Fountain", new Vector3(cx + 10, .6f, cz + 10), new Vector3(6, .8f, 6), Trim, .3f);
                Box("FountainWater", new Vector3(cx + 10, 1.0f, cz + 10), new Vector3(5, .05f, 5), new Color(.3f, .7f, .85f), .9f);
                continue; // open plaza in the middle for the player to start
            }
            bool downtown = Mathf.Abs(cx) + Mathf.Abs(cz) < 120;
            for (int k = 0; k < 4; k++)
            {
                float w = 11f + (float)rnd.NextDouble() * 4f, d = 11f + (float)rnd.NextDouble() * 4f;
                float ox = (k % 2 == 0 ? -1 : 1) * 11.5f, oz = (k < 2 ? -1 : 1) * 11.5f;
                float h = downtown ? 18f + (float)rnd.NextDouble() * 50f : 7f + (float)rnd.NextDouble() * 14f;
                Building(new Vector3(cx + ox, .2f, cz + oz), w, d, h, Pastels[rnd.Next(Pastels.Length)], rnd);
            }
            for (int t = 0; t < 3; t++)
            {
                float o = -pad / 2f + 8f + t * 14f;
                Palm(new Vector3(cx + o, .2f, cz - pad / 2f + 1.5f), rnd);
                Palm(new Vector3(cx - pad / 2f + 1.5f, .2f, cz + o), rnd);
            }
        }
        // Palms along the beach
        for (float z = -half; z <= half; z += 18f) Palm(new Vector3(half + 30 + (float)rnd.NextDouble() * 10f, 0f, z), rnd);
        StaticBatchingUtility.Combine(staticRoot.gameObject);

        // Player and camera
        var player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        player.name = "Player";
        Object.Destroy(player.GetComponent<Collider>());
        player.transform.position = new Vector3(0, 1.3f, 0);
        player.GetComponent<Renderer>().sharedMaterial = Mat(new Color(.95f, .95f, .93f), .2f);
        var cc = player.AddComponent<CharacterController>();
        cc.height = 2f; cc.radius = .4f;
        player.AddComponent<PlayerController>();

        var cam = Camera.main != null ? Camera.main : new GameObject("Main Camera").AddComponent<Camera>();
        cam.tag = "MainCamera";
        cam.clearFlags = RenderSettings.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(.55f, .75f, .95f);
        cam.farClipPlane = 1200f;
        cam.fieldOfView = 55f;
        var follow = cam.gameObject.AddComponent<FollowCamera>();
        follow.target = player.transform;
        follow.distance = 9f;
        follow.height = 2f;
        if (Object.FindFirstObjectByType<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();
    }

    // Art-deco block: pastel body, dark glass window bands wrapping all four sides, white roof trim and a roof box.
    static void Building(Vector3 basePos, float w, float d, float h, Color col, System.Random rnd)
    {
        Box("Building", basePos + new Vector3(0, h / 2f, 0), new Vector3(w, h, d), col, .12f);
        for (float y = 2.2f; y < h - 1.8f; y += 3.4f)
            Box("Windows", basePos + new Vector3(0, y + .8f, 0), new Vector3(w + .12f, 1.5f, d + .12f), Glass, .75f);
        Box("Trim", basePos + new Vector3(0, h + .25f, 0), new Vector3(w + .6f, .5f, d + .6f), Trim, .2f);
        Box("Base", basePos + new Vector3(0, .6f, 0), new Vector3(w + .3f, 1.2f, d + .3f), Trim, .2f);
        if (rnd.NextDouble() < .6)
            Box("Roof", basePos + new Vector3(0, h + 1.5f, 0), new Vector3(w * .4f, 2.5f, d * .4f), col * .9f, .12f);
    }

    static void Palm(Vector3 at, System.Random rnd)
    {
        float h = 7f + (float)rnd.NextDouble() * 4f;
        float lean = (float)rnd.NextDouble() * 8f - 4f;
        var palm = new GameObject("Palm").transform;
        palm.SetParent(staticRoot);
        palm.position = at;
        palm.rotation = Quaternion.Euler(lean, (float)rnd.NextDouble() * 360f, 0);
        Part(PrimitiveType.Cylinder, palm, new Vector3(0, h / 2f, 0), new Vector3(.32f, h / 2f, .32f), Quaternion.identity, new Color(.52f, .42f, .32f));
        int fronds = 8;
        for (int f = 0; f < fronds; f++)
        {
            var rot = Quaternion.Euler(0, f * 360f / fronds, 0) * Quaternion.Euler(28f, 0, 0);
            var leaf = Part(PrimitiveType.Cube, palm, new Vector3(0, h, 0) + rot * new Vector3(0, 0, 2.1f), new Vector3(.9f, .08f, 4.4f), rot,
                new Color(.22f, .52f, .25f));
            Object.Destroy(leaf.GetComponent<Collider>());
        }
    }

    static GameObject Part(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 scale, Quaternion localRot, Color col)
    {
        var g = GameObject.CreatePrimitive(type);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = localPos;
        g.transform.localRotation = localRot;
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = Mat(col, .1f);
        g.isStatic = true;
        return g;
    }

    static GameObject Box(string name, Vector3 pos, Vector3 size, Color col, float gloss)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.transform.SetParent(staticRoot, false);
        g.transform.position = pos;
        g.transform.localScale = size;
        g.GetComponent<Renderer>().sharedMaterial = Mat(col, gloss);
        g.isStatic = true;
        return g;
    }

    // One shared material per colour (Standard is force-included in builds by BuildScript).
    static Material Mat(Color c, float gloss)
    {
        c.a = gloss; // key on colour + gloss together
        if (Mats.TryGetValue(c, out var m)) return m;
        m = new Material(standard);
        m.color = new Color(c.r, c.g, c.b, 1f);
        m.SetFloat("_Glossiness", gloss);
        m.SetFloat("_Metallic", 0f);
        Mats[c] = m;
        return m;
    }
}
