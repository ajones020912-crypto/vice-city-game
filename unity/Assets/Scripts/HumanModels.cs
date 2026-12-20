using System.Collections.Generic;
using System.Threading.Tasks;
using GLTFast;
using UnityEngine;

// Loads each character design once (StreamingAssets/World/ai/humans/<design>.glb) and makes animated copies.
// Also holds the browser game's pedestrian wardrobe (randomHumanOpts / designForOpts / setHumanLook).
public static class HumanModels
{
    static readonly Dictionary<string, Task<GltfImport>> cache = new Dictionary<string, Task<GltfImport>>();

    // Realistic people (Microsoft Rocketbox, MIT, converted to the game's rig by tools/unity-export/rb2glb.py):
    // StreamingAssets/World/ai/real/<name>.glb. Each game design maps to a few look-alikes picked at random.
    static readonly Dictionary<string, string[]> Real = new Dictionary<string, string[]>
    {
        ["player"] = new[] { "Lead_Player" },
        ["jasonC"] = new[] { "Lead_M" },
        ["luciaC"] = new[] { "Lead_F" },
        ["tourist"] = new[] { "Male_Adult_01", "Female_Adult_17", "Male_Adult_16", "Male_Adult_09" },
        ["jogger"] = new[] { "Female_Adult_01", "Female_Adult_05", "Female_Adult_03", "Female_Party_02", "Female_Adult_11" },
        ["office"] = new[] { "Business_Male_01", "Business_Male_06", "Business_Female_01", "Business_Female_03" },
        ["fisherman"] = new[] { "Male_Adult_08", "Male_Adult_11", "Male_Adult_14", "Male_Adult_06" },
        ["officer"] = new[] { "Police_Male_01", "Police_Male_06", "Police_Male_07" },
        ["harbor"] = new[] { "Male_Adult_04", "Male_Adult_10", "Male_Adult_17", "Male_Adult_12" },
    };

    static Task<GltfImport> Get(string file)
    {
        if (!cache.TryGetValue(file, out var t)) cache[file] = t = Load(file);
        return t;
    }
    static async Task<GltfImport> Load(string file)
    {
        var g = new GltfImport();
        if (await g.Load(Application.streamingAssetsPath + "/World/ai/" + file + ".glb")) return g;
        Debug.LogError("Character model failed: " + file); return null;
    }

    // The old models carry the weapons (node "gun" under the right forearm); one hidden copy is kept as a template
    // and cloned onto each realistic character's right forearm.
    static Task<Transform> gunTask;
    static Task<Transform> GunTemplate() => gunTask ?? (gunTask = MakeGunTemplate());
    static async Task<Transform> MakeGunTemplate()
    {
        var g = await Get("humans/player");
        if (g == null) return null;
        var tmp = new GameObject("GunSource"); tmp.SetActive(false); Object.DontDestroyOnLoad(tmp);
        if (!await g.InstantiateMainSceneAsync(tmp.transform)) return null;
        Transform gun = null;
        foreach (var t in tmp.GetComponentsInChildren<Transform>(true)) if (t.name == "gun") { gun = t; break; }
        if (gun == null) return null;
        var keep = new GameObject("GunTemplate"); keep.SetActive(false); Object.DontDestroyOnLoad(keep);
        gun.SetParent(keep.transform, false);
        Object.Destroy(tmp);
        return gun;
    }

    // Builds the model under parent (feet at the parent's origin) and returns its rig.
    public static async Task<HumanRig> Spawn(string design, Transform parent)
    {
        string[] variants = null; bool real = Realism.On && Real.TryGetValue(design, out variants);
        string file = real ? "real/" + variants[Random.Range(0, variants.Length)] : "humans/" + design;
        var g = await Get(file);
        if (g == null && real) { real = false; g = await Get(file = "humans/" + design); }
        Transform gunT = real ? await GunTemplate() : null;
        if (g == null || parent == null) return null;
        var holder = new GameObject("Model " + design).transform;
        holder.SetParent(parent, false);
        if (!await g.InstantiateMainSceneAsync(holder)) return null;
        if (parent == null) return null;
        var rig = parent.gameObject.GetComponent<HumanRig>() ?? parent.gameObject.AddComponent<HumanRig>();
        rig.design = design; rig.lead = design == "jasonC" || design == "luciaC" || design == "player";
        if (real)
        {
            foreach (var t in holder.GetComponentsInChildren<Transform>(true))
                if (t.name == "elR" && gunT) { Object.Instantiate(gunT.gameObject, t, false).name = "gun"; break; }
            foreach (var sk in holder.GetComponentsInChildren<SkinnedMeshRenderer>(true)) sk.updateWhenOffscreen = false;
        }
        rig.realistic = real;
        rig.female = real && (file.Contains("Female") || file.EndsWith("Lead_F"));
        rig.Bind(holder);
        if (real) rig.UseMocap();
        return rig;
    }

    // ---- wardrobe
    public class Look { public int skin, shirt, pants, hair, shoe, cap; public bool longHair, glasses; public string style = "casual", role = "resident", design; }

    static readonly int[] SKIN = { 0xf1c27d, 0xe0ac69, 0xc68642, 0x8d5524, 0x5c3a21, 0xffdbac };
    static readonly int[] HAIR = { 0x1d1410, 0x3b2314, 0x7a4f27, 0xd8b45a, 0x888888, 0x9c1c1c };
    static readonly int[] SHIRTS = { 0xe94e68, 0x2e9cda, 0xf0c44d, 0xf2f2f2, 0x5dc28a, 0xb77be5, 0xff8a3d, 0x2a2f3a, 0x20b6a4, 0xff6ec7 };
    static readonly int[] PANTS = { 0x26344f, 0x3b3b44, 0x8a7a62, 0xd9d2c3, 0x2f4a63, 0x5a3b3b };
    static readonly Dictionary<string, (int[] shirts, int[] pants, string role)> Palettes = new Dictionary<string, (int[], int[], string)>
    {
        ["VICE CITY"] = (new[] { 0xff6b8a, 0x20b6a4, 0xf0c44d, 0xf2f2f2, 0x2e9cda, 0xff8a3d }, new[] { 0xd9d2c3, 0x8a7a62, 0x26344f, 0x3b3b44 }, "beachgoer"),
        ["KESTREL KEYS"] = (new[] { 0xf2f2f2, 0x20b6a4, 0x2e9cda, 0xff8a3d, 0xf0c44d }, new[] { 0xd9d2c3, 0x8a7a62, 0x26344f }, "island local"),
        ["PORT CALUSA"] = (new[] { 0x202936, 0x6a2fb3, 0xe94e68, 0x2e9cda, 0x20b6a4, 0x3b4654 }, new[] { 0x20242c, 0x26344f, 0x3b3b44, 0x5a3b3b }, "city local"),
        ["SOUTH HIGHWAY"] = (new[] { 0x26344f, 0xf2f2f2, 0x52677c, 0x8b9aa6, 0x2a2f3a }, new[] { 0x20242c, 0x3b3b44, 0x26344f }, "commuter"),
        ["PALMETTO GROVE"] = (new[] { 0x5dc28a, 0xf0c44d, 0x2e9cda, 0xf2f2f2, 0x2a2f3a }, new[] { 0x26344f, 0x8a7a62, 0x3b3b44 }, "suburban"),
        ["GRASSRUN BAYOU"] = (new[] { 0x5dc28a, 0x8a7a62, 0x2a2f3a, 0xf0c44d, 0x3b654b }, new[] { 0x3b3b44, 0x8a7a62, 0x26344f }, "outdoors local"),
        ["MOUNT ORRIN"] = (new[] { 0x52677c, 0x5dc28a, 0xf2f2f2, 0x2a2f3a, 0x8a7a62 }, new[] { 0x26344f, 0x3b3b44, 0x8a7a62 }, "mountain local"),
        ["PORT VICE CITY"] = (new[] { 0x263b4b, 0xe2e6e8, 0x397b9d, 0xe0a64c, 0x53616a }, new[] { 0x20242c, 0x26344f, 0x3b3b44 }, "port worker"),
        ["CORAL RIDGE"] = (new[] { 0x5dc28a, 0xff6b8a, 0x2e9cda, 0xf2f2f2, 0xf0c44d }, new[] { 0x26344f, 0x8a7a62, 0xd9d2c3 }, "suburban"),
        ["WEST OUTSKIRTS"] = (new[] { 0x5dc28a, 0xf0c44d, 0x2e9cda, 0x8a7a62, 0xf2f2f2 }, new[] { 0x26344f, 0x3b3b44, 0x8a7a62 }, "local"),
    };
    static int P(int[] a) => a[Random.Range(0, a.Length)];
    static T P<T>(T[] a) => a[Random.Range(0, a.Length)];

    public static Look RandomLook(float x, float z)
    {
        var district = RoadNet.ZoneName(x, z);
        var p = Palettes.TryGetValue(district, out var pal) ? pal : (SHIRTS, PANTS, "resident");
        var o = new Look { skin = P(SKIN), hair = P(HAIR), shoe = P(new[] { 0x202020, 0xf2f2f2, 0x5a3b25, 0x343b48 }), shirt = P(p.Item1), pants = P(p.Item2), role = p.Item3, glasses = Random.value < .2f };
        float roll = Random.value;
        if (roll < .24f) { o.style = "beach"; o.shirt = P(new[] { 0xff6b8a, 0x20b6a4, 0xf0c44d, 0x2e9cda }); o.pants = P(new[] { 0xd9d2c3, 0xffffff, 0x8a7a62 }); o.role = "beachgoer"; o.cap = Random.value < .25f ? 0xf2f2f2 : 0; }
        else if (roll < .43f) { o.style = "female"; o.shirt = P(new[] { 0xff6ec7, 0xe94e68, 0xf2f2f2, 0x20b6a4 }); o.pants = P(new[] { 0xffffff, 0xd9d2c3, 0x26344f }); o.longHair = true; o.glasses = Random.value < .25f; o.role = "resident"; }
        else if (roll < .57f) { o.style = "business"; o.shirt = P(new[] { 0xbfc5ce, 0xe5e5e5, 0x8d9aaa }); o.pants = P(new[] { 0x252a33, 0x343b48 }); o.glasses = true; o.role = "businessperson"; }
        else if (roll < .76f) { o.style = "casual"; o.shirt = P(new[] { 0x20b6a4, 0x2e9cda, 0xf0c44d, 0xf2f2f2, 0x6a2fb3 }); o.pants = P(new[] { 0x26344f, 0x8a7a62, 0x3b3b44 }); o.role = "local"; }
        o.longHair = o.longHair || Random.value < .22f;
        if (o.cap == 0 && Random.value < .1f) o.cap = P(p.Item1);
        o.design = DesignFor(o.style);
        return o;
    }

    // copOpts / gangOpts (Harbor Kings, Port Calusa)
    public static Look CopLook() => new Look { skin = P(SKIN), shirt = 0x1b2a4d, pants = 0x141a2a, hair = 0x1d1410, cap = 0x101830, shoe = 0x101010, style = "police", role = "police officer", design = "officer" };
    public static Look GangLook() => new Look { skin = P(SKIN), shirt = 0x6a2fb3, pants = 0x1a1a22, hair = 0x1d1410, cap = 0x6a2fb3, glasses = Random.value < .6f, shoe = 0x101010, style = "gang", role = "gang member", design = "harbor" };

    // the Tidewater cast (StoryMissions.cs), matching the browser game's designs in js/story.js as closely as the ped models allow
    public static Look StoryLook(string who)
    {
        switch (who)
        {
            case "Marisol": return new Look { skin = 0xa8704a, shirt = 0xff5fa2, pants = 0xf1ece4, hair = 0x1a0f0a, shoe = 0xf6f6f6, style = "female", longHair = true, glasses = true, role = "crew boss", design = "jogger" };
            case "Deke": return new Look { skin = 0x6b4226, shirt = 0x34506e, pants = 0x4a4a3c, hair = 0x120c08, shoe = 0x4b3a2a, style = "casual", role = "getaway driver", design = "fisherman" };
            case "Pim": return new Look { skin = 0xf0c8a0, shirt = 0x2f4a28, pants = 0x2b2f3a, hair = 0x8a3b22, shoe = 0x9be35a, style = "casual", role = "hacker", design = "tourist" };
            case "Silas Crane": return new Look { skin = 0xe6c2a0, shirt = 0xf4f1ea, pants = 0xf4f1ea, hair = 0xd8d8d8, shoe = 0xd9c6a0, style = "business", glasses = true, role = "syndicate boss", design = "office" };
        }
        return null;
    }

    static readonly Dictionary<string, string> PedDesigns = new Dictionary<string, string> { ["beach"] = "tourist", ["female"] = "jogger", ["business"] = "office", ["police"] = "officer", ["gang"] = "harbor" };
    public static string DesignFor(string style) => PedDesigns.TryGetValue(style, out var d) ? d : P(new[] { "tourist", "office", "jogger", "fisherman" });

    // setHumanLook for designed characters
    public static void Apply(HumanRig rig, Look o)
    {
        if (rig == null) return;
        string d = rig.design;
        rig.SetColor("skin", o.skin);
        if (d != "officer" && d != "harbor") { rig.SetColor("shirt", o.shirt); rig.SetColor("pants", o.pants); }
        if (d != "fisherman") rig.SetColor("hair", o.hair);
    }
}
