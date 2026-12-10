using UnityEngine;

// Builds the starter scene in code when the game starts, so the project needs no hand-made scene files yet:
// a sunny ground plane, a sun, a small grid of city blocks with pastel buildings and palm-like trees along the
// streets, a player you can walk with WASD (Shift to run, Space to jump) and a camera that follows behind.
// Everything here is placeholder content to prove the Unity pipeline; the real city comes later.
public static class ViceCityBootstrap
{
    static readonly Color[] Pastels =
    {
        new Color(1f, .56f, .78f), new Color(.36f, .88f, .9f), new Color(.61f, .91f, .77f),
        new Color(.77f, .64f, 1f), new Color(1f, .77f, .61f), new Color(.97f, .97f, .95f),
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Build()
    {
        if (Object.FindFirstObjectByType<PlayerController>() != null) return; // already built (e.g. scene reload)

        // Sky and light: warm Miami afternoon
        RenderSettings.ambientLight = new Color(.62f, .64f, .7f);
        RenderSettings.fog = true;
        RenderSettings.fogColor = new Color(.78f, .86f, .95f);
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 120f;
        RenderSettings.fogEndDistance = 600f;
        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, .95f, .86f);
        sun.intensity = 1.15f;
        sun.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        // Ground and streets
        var ground = Box("Ground", new Vector3(0, -.5f, 0), new Vector3(1200, 1, 1200), new Color(.42f, .6f, .38f));
        ground.isStatic = true;
        const int blocks = 6; const float block = 60f, street = 14f;
        float half = blocks * block / 2f;
        for (int i = 0; i <= blocks; i++)
        {
            float p = -half + i * block;
            Box("Street", new Vector3(p, .02f, 0), new Vector3(street, .04f, blocks * block + street), new Color(.17f, .18f, .2f));
            Box("Street", new Vector3(0, .02f, p), new Vector3(blocks * block + street, .04f, street), new Color(.17f, .18f, .2f));
        }

        // Pastel buildings on each block, palms along the kerbs
        var rnd = new System.Random(1986);
        for (int bx = 0; bx < blocks; bx++)
        for (int bz = 0; bz < blocks; bz++)
        {
            float cx = -half + bx * block + block / 2f, cz = -half + bz * block + block / 2f;
            if (bx == blocks / 2 && bz == blocks / 2) continue; // open plaza in the middle for the player to start
            for (int k = 0; k < 4; k++)
            {
                float ox = (k % 2 == 0 ? -1 : 1) * 12f, oz = (k < 2 ? -1 : 1) * 12f;
                float h = 8f + (float)rnd.NextDouble() * (Mathf.Abs(cx) + Mathf.Abs(cz) < 120 ? 60f : 22f);
                var b = Box("Building", new Vector3(cx + ox, h / 2f, cz + oz), new Vector3(18f, h, 18f), Pastels[rnd.Next(Pastels.Length)]);
                b.isStatic = true;
            }
            for (int t = 0; t < 4; t++) Palm(new Vector3(cx - block / 2f + 10f + t * 14f, 0, cz - block / 2f + 9f), rnd);
        }

        // Player and camera
        var player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        player.name = "Player";
        Object.Destroy(player.GetComponent<Collider>());
        player.transform.position = new Vector3(0, 1.1f, 0);
        Tint(player, new Color(.95f, .95f, .93f));
        var cc = player.AddComponent<CharacterController>();
        cc.height = 2f; cc.radius = .4f;
        player.AddComponent<PlayerController>();

        var cam = Camera.main != null ? Camera.main : new GameObject("Main Camera").AddComponent<Camera>();
        cam.tag = "MainCamera";
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(.55f, .78f, .97f);
        cam.farClipPlane = 900f;
        cam.gameObject.AddComponent<FollowCamera>().target = player.transform;
        if (Object.FindFirstObjectByType<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();
    }

    static GameObject Box(string name, Vector3 pos, Vector3 size, Color col)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.transform.position = pos;
        g.transform.localScale = size;
        Tint(g, col);
        return g;
    }

    static void Palm(Vector3 at, System.Random rnd)
    {
        float h = 6f + (float)rnd.NextDouble() * 3f;
        var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        trunk.name = "Palm";
        trunk.transform.position = at + new Vector3(0, h / 2f, 0);
        trunk.transform.localScale = new Vector3(.35f, h / 2f, .35f);
        Tint(trunk, new Color(.55f, .42f, .3f));
        var top = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        top.name = "PalmTop";
        Object.Destroy(top.GetComponent<Collider>());
        top.transform.position = at + new Vector3(0, h, 0);
        top.transform.localScale = new Vector3(3.6f, 1.1f, 3.6f);
        Tint(top, new Color(.27f, .6f, .3f));
    }

    // Built-in primitives carry the default material, which is always included in builds (Shader.Find is not).
    static void Tint(GameObject g, Color c) => g.GetComponent<Renderer>().material.color = c;
}
