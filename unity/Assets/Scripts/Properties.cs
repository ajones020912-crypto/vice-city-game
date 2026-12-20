using System;
using System.Collections.Generic;
using UnityEngine;

// Property you can buy. Businesses (a nightclub, a lounge, a seafood place, a garage, a jeweller) stand outside their
// shops as green "for sale" markers: walk up and press E to buy, and from then on they pay out every morning at 6:00.
// Each safehouse can get a garage: a glowing bay at the kerb. Leave a car in the bay and it stays there, saved,
// until you drive it off. Owned property and stored cars live in their own save slot (PlayerPrefs).
public class Properties : MonoBehaviour
{
    public static Properties Instance { get; private set; }
    public static string Prompt;

    public class Prop
    {
        public string id, name, doorKind, blurb; public Vector2 near; public int price, income; public bool garage;
        [NonSerialized] public Vector2 pos, pad, outDir; [NonSerialized] public bool owned, placed;
        [NonSerialized] public GameObject marker, padGo; [NonSerialized] public Renderer[] markerR;
        [NonSerialized] public CarController stored;
    }

    public readonly List<Prop> props = new List<Prop>
    {
        new Prop { id = "bigwave",   name = "Big Wave Seafood",       doorKind = "bigwave",   near = new Vector2(630, 169),   price = 5000,  income = 300,  blurb = "a busy seafood shack" },
        new Prop { id = "pelican",   name = "The Blue Pelican Lounge", doorKind = "bar",       near = new Vector2(621, 49),    price = 8000,  income = 450,  blurb = "a late-night lounge" },
        new Prop { id = "wrench",    name = "Wrench Works",           doorKind = "repair",    near = new Vector2(330, 289),   price = 10000, income = 550,  blurb = "a repair garage" },
        new Prop { id = "golden",    name = "Golden Hour Jewelers",   doorKind = "jewelry",   near = new Vector2(321, -229),  price = 14000, income = 750,  blurb = "a jewellery store" },
        new Prop { id = "afterglow", name = "The Afterglow",          doorKind = "nightclub", near = new Vector2(218, -344),  price = 20000, income = 1100, blurb = "the bayside nightclub" },
        new Prop { id = "g_mid",     name = "Midtown Garage",         doorKind = "safe", near = new Vector2(150, 49),    price = 2500, garage = true },
        new Prop { id = "g_south",   name = "Southside Garage",       doorKind = "safe", near = new Vector2(-150, -251), price = 2500, garage = true },
        new Prop { id = "g_north",   name = "Northside Garage",       doorKind = "safe", near = new Vector2(39, 649),    price = 2500, garage = true },
    };

    const string KEY = "vc_unity_props_v1";
    [Serializable] class Car { public string id, tk; public int color; public float hp, h; }
    [Serializable] class Data { public List<string> owned = new List<string>(); public List<Car> cars = new List<Car>(); }
    Data data = new Data();
    bool ready; float prevClock = -1; Material green, pink, beamMat;

    void Awake() { Instance = this; }

    void Start()
    {
        try { if (PlayerPrefs.HasKey(KEY)) data = JsonUtility.FromJson<Data>(PlayerPrefs.GetString(KEY)) ?? new Data(); } catch { data = new Data(); }
        var lamp = Shader.Find("ViceCity/Lamp"); var fx = Shader.Find("ViceCity/FX");
        green = new Material(lamp ?? Shader.Find("Standard")) { color = new Color(.35f, 1f, .55f) };
        pink = new Material(lamp ?? Shader.Find("Standard")) { color = new Color(1f, .45f, .75f) };
        beamMat = new Material(fx ?? Shader.Find("Standard")) { color = new Color(.35f, 1f, .55f, .16f) };
    }

    void Save()
    {
        data.owned.Clear(); foreach (var p in props) if (p.owned) data.owned.Add(p.id);
        try { PlayerPrefs.SetString(KEY, JsonUtility.ToJson(data)); PlayerPrefs.Save(); } catch (Exception e) { Debug.LogWarning("props save: " + e.Message); }
    }

    // place every property next to its shop door, once the doors are loaded
    void Place()
    {
        var I = Interiors.Instance;
        foreach (var p in props)
        {
            Interiors.Door best = null; float bd = 40;
            foreach (var d in I.doors) { if (d.kind != p.doorKind) continue; float dd = Vector2.Distance(new Vector2(d.x, d.z), p.near); if (dd < bd) { bd = dd; best = d; } }
            if (best == null) continue;
            var door = new Vector2(best.x, best.z); var o = new Vector2(best.rx - best.x, best.rz - best.z);
            p.outDir = o.sqrMagnitude > 1e-4f ? o.normalized : Vector2.up;
            var side = new Vector2(p.outDir.y, -p.outDir.x);
            p.pos = door + p.outDir * 3.5f + side * 4.6f;
            p.pad = door + p.outDir * 9.5f - side * 4f;
            p.owned = data.owned.Contains(p.id);
            p.placed = true;
            BuildMarker(p);
        }
        ready = true;
        // park the stored cars back in their bays
        foreach (var c in data.cars)
        {
            var p = props.Find(q => q.id == c.id);
            if (p == null || !p.placed || !p.owned || Vehicles.Instance == null) continue;
            var car = Vehicles.Instance.Spawn(c.tk, c.color, p.pad.x, 0, p.pad.y, c.h, "parked");
            if (car != null) { car.hp = c.hp > 0 ? c.hp : car.hp; car.keep = true; p.stored = car; }
        }
    }

    static float Ground(Vector2 v) => CarSim.Surface != null ? CarSim.Surface(v.x, v.y) : 0;

    void BuildMarker(Prop p)
    {
        if (p.marker) Destroy(p.marker);
        var root = new GameObject("Property " + p.id); root.transform.SetParent(transform, false);
        root.transform.position = new Vector3(-p.pos.x, Ground(p.pos), p.pos.y);
        var mat = p.owned ? pink : green;
        // a slim sign post with a board and a slowly spinning token above it
        Prim(PrimitiveType.Cylinder, root.transform, new Vector3(0, .9f, 0), new Vector3(.08f, .9f, .08f), mat);
        Prim(PrimitiveType.Cube, root.transform, new Vector3(0, 1.9f, 0), new Vector3(1.1f, .6f, .06f), mat);
        var tok = Prim(PrimitiveType.Cylinder, root.transform, new Vector3(0, 3f, 0), new Vector3(.7f, .04f, .7f), mat);
        tok.transform.localRotation = Quaternion.Euler(90, 0, 0); tok.name = "token";
        if (!p.owned)
        {
            var beam = Prim(PrimitiveType.Cylinder, root.transform, new Vector3(0, 6, 0), new Vector3(.9f, 6, .9f), beamMat);
            beam.name = "beam";
        }
        p.marker = root;
        if (p.garage)
        {
            if (p.padGo) Destroy(p.padGo);
            if (p.owned)
            {
                var pad = new GameObject("Garage bay " + p.id); pad.transform.SetParent(transform, false);
                pad.transform.position = new Vector3(-p.pad.x, Ground(p.pad) + .04f, p.pad.y);
                float yaw = Mathf.Atan2(p.outDir.x, p.outDir.y) * Mathf.Rad2Deg;
                pad.transform.rotation = Quaternion.Euler(0, -yaw, 0);
                foreach (var sx in new[] { -1.6f, 1.6f }) Prim(PrimitiveType.Cube, pad.transform, new Vector3(sx, 0, 0), new Vector3(.12f, .03f, 5.4f), pink);
                foreach (var sz in new[] { -2.7f, 2.7f }) Prim(PrimitiveType.Cube, pad.transform, new Vector3(0, 0, sz), new Vector3(3.3f, .03f, .12f), pink);
                p.padGo = pad;
            }
        }
    }

    static GameObject Prim(PrimitiveType t, Transform parent, Vector3 lp, Vector3 ls, Material m)
    {
        var g = GameObject.CreatePrimitive(t); Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false); g.transform.localPosition = lp; g.transform.localScale = ls;
        g.GetComponent<Renderer>().sharedMaterial = m; return g;
    }

    void Update()
    {
        Prompt = null;
        var I = Interiors.Instance; var V = Vehicles.Instance;
        if (!ready)
        {
            if (I != null && I.Ready && V != null && WorldLoader.Instance != null && WorldLoader.Instance.Ready && CarSim.Surface != null) Place();
            return;
        }
        foreach (var p in props) if (p.marker) { var t = p.marker.transform.Find("token"); if (t) t.Rotate(0, 0, 90 * Time.deltaTime, Space.Self); }
        Income();
        if (V == null || !V.player) return;
        bool inCar = V.PlayerCar != null;
        var pp = inCar ? new Vector2(V.PlayerCar.sim.x, V.PlayerCar.sim.z) : new Vector2(-V.player.position.x, V.player.position.z);

        // garages: a car left in an owned bay is kept; driving it off frees the bay
        foreach (var p in props)
        {
            if (!p.garage || !p.owned || !p.placed) continue;
            if (p.stored != null && (p.stored.dead || Vector2.Distance(new Vector2(p.stored.sim.x, p.stored.sim.z), p.pad) > 7))
            { p.stored = null; data.cars.RemoveAll(c => c.id == p.id); Save(); }
            var oc = V.OwnedCar;
            if (p.stored == null && !inCar && oc != null && !oc.dead && !oc.sim.t.aircraft && !oc.sim.t.boat && oc.sim.Speed < 1
                && Vector2.Distance(new Vector2(oc.sim.x, oc.sim.z), p.pad) < 3.2f)
            {
                p.stored = oc; oc.keep = true;
                data.cars.RemoveAll(c => c.id == p.id);
                data.cars.Add(new Car { id = p.id, tk = oc.tk, color = oc.color, hp = oc.hp, h = oc.sim.h });
                Save(); GameState.Toast($"{oc.sim.t.name} stored in {p.name}");
            }
            if (inCar && p.stored == null && Vector2.Distance(pp, p.pad) < 4 && V.PlayerCar.sim.Speed < 3) Prompt = $"{p.name}: stop here and get out to keep this car";
        }

        if (inCar || Shops.Instance && Shops.Instance.Open) return;
        foreach (var p in props)
        {
            if (!p.placed || Vector2.Distance(pp, p.pos) > 2.6f) continue;
            if (p.owned) { Prompt = p.garage ? $"{p.name} · yours · park in the pink bay to keep a car" : $"{p.name} · yours · earns ${p.income:N0} every morning"; break; }
            Prompt = p.garage ? $"[E] Buy {p.name} — ${p.price:N0} (keeps one car)" : $"[E] Buy {p.name} — ${p.price:N0} (earns ${p.income:N0}/day)";
            if ((Input.GetKeyDown(KeyCode.E) || TouchControls.EnterDown) && string.IsNullOrEmpty(Interiors.Prompt) && V.NearCar == null) Buy(p);
            break;
        }
    }

    void Buy(Prop p)
    {
        if (GameState.cash < p.price) { GameState.Toast($"You need ${p.price - GameState.cash:N0} more"); return; }
        GameState.cash -= p.price; p.owned = true; Save(); BuildMarker(p);
        GameState.ShowBanner("PROPERTY ACQUIRED", p.garage ? p.name + " — leave a car in the pink bay to keep it" : p.name + $" — earns ${p.income:N0} every morning", new Color(1, .45f, .75f));
        SaveGame.Save(false);
    }

    void Income()
    {
        float c = GameState.clock;
        if (prevClock >= 0)
        {
            bool crossed = (prevClock < 6 && c >= 6) || (prevClock > c && c >= 6);
            if (crossed)
            {
                int sum = 0; foreach (var p in props) if (p.owned && !p.garage) sum += p.income;
                if (sum > 0) { GameState.cash += sum; GameState.ShowBanner("BUSINESS INCOME", $"+${sum:N0} from your properties", new Color(.35f, 1f, .55f)); }
            }
        }
        prevClock = c;
    }

    // minimap: green for sale, pink owned
    public IEnumerable<(Vector2 pos, bool owned)> Blips()
    {
        foreach (var p in props) if (p.placed) yield return (p.pos, p.owned);
    }
}
