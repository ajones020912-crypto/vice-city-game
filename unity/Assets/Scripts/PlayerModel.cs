using UnityEngine;

// Loads the player character exported from the browser game (StreamingAssets/World/ai/humans/player.glb, the game's
// own player model with its rig joints named) onto the player object, replacing the placeholder capsule, and animates
// it with the game's walk / run / idle cycle (HumanRig, a port of animHuman).
public class PlayerModel : MonoBehaviour
{
    public Renderer placeholder;
    public bool Loaded { get; private set; }
    HumanRig rig;
    PlayerController pc;
    Transform holder;

    async void Start()
    {
        pc = GetComponent<PlayerController>();
        holder = new GameObject("PlayerRig").transform;
        holder.SetParent(transform, false);
        holder.localPosition = new Vector3(0, -1f, 0); // controller centre is 1 m above the feet
        rig = await HumanModels.Spawn("player", holder);
        if (rig == null || this == null) return;
        Loaded = true; if (placeholder) placeholder.enabled = false;
        GameState.ClothesChanged += Clothes; Clothes();
        bool hidden = Vehicles.Instance && Vehicles.Instance.PlayerCar;
        foreach (var r in holder.GetComponentsInChildren<Renderer>()) r.enabled = !hidden;
    }

    // clothes shop: shirt / pants bought in Pastel Threads (-1 keeps the character's own outfit)
    void Clothes()
    {
        if (rig == null) return;
        if (GameState.shirt >= 0) rig.SetColor("shirt", GameState.shirt);
        if (GameState.pants >= 0) rig.SetColor("pants", GameState.pants);
        if (GameState.hair >= 0) rig.SetColor("hair", GameState.hair);
        BuildAccessories();
    }

    // ---- hats and sunglasses: simple solids that follow the head (placed in world space every frame, so they don't
    // depend on how a model's head bone is oriented)
    Transform hatT, shadesT; float headTop = -1;
    static Material AccMat(Color c, float metal = 0, float smooth = .4f)
    {
        var m = new Material(Shader.Find("Standard")) { color = c }; m.SetFloat("_Metallic", metal); m.SetFloat("_Glossiness", smooth); return m;
    }
    static Transform Part(PrimitiveType t, Transform parent, Vector3 lp, Vector3 ls, Material m, Vector3 rot = default)
    {
        var g = GameObject.CreatePrimitive(t); Destroy(g.GetComponent<Collider>());
        g.transform.SetParent(parent, false); g.transform.localPosition = lp; g.transform.localScale = ls; g.transform.localEulerAngles = rot;
        var r = g.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; return g.transform;
    }
    void BuildAccessories()
    {
        if (hatT) Destroy(hatT.gameObject); if (shadesT) Destroy(shadesT.gameObject); hatT = shadesT = null;
        if (GameState.hat > 0)
        {
            hatT = new GameObject("Hat").transform; hatT.SetParent(transform, false);
            switch (GameState.hat)
            {
                case 1: { var m = AccMat(new Color(.95f, .3f, .6f)); Part(PrimitiveType.Sphere, hatT, new Vector3(0, .0f, -.01f), new Vector3(.215f, .15f, .235f), m);
                          Part(PrimitiveType.Cube, hatT, new Vector3(0, -.035f, .14f), new Vector3(.19f, .015f, .13f), m); break; }
                case 2: { var m = AccMat(new Color(.93f, .88f, .74f), 0, .2f); Part(PrimitiveType.Cylinder, hatT, new Vector3(0, -.02f, 0), new Vector3(.4f, .006f, .4f), m);
                          Part(PrimitiveType.Cylinder, hatT, new Vector3(0, .04f, 0), new Vector3(.2f, .055f, .215f), m);
                          Part(PrimitiveType.Cylinder, hatT, new Vector3(0, .005f, 0), new Vector3(.205f, .012f, .22f), AccMat(new Color(.12f, .1f, .09f))); break; }
                case 3: { var m = AccMat(new Color(.12f, .55f, .6f), 0, .1f); Part(PrimitiveType.Sphere, hatT, new Vector3(0, -.01f, -.01f), new Vector3(.215f, .17f, .23f), m); break; }
                default: { var m = AccMat(new Color(.85f, .82f, .7f), 0, .1f); Part(PrimitiveType.Cylinder, hatT, new Vector3(0, -.035f, 0), new Vector3(.31f, .02f, .31f), m);
                          Part(PrimitiveType.Sphere, hatT, new Vector3(0, .0f, -.005f), new Vector3(.21f, .14f, .22f), m); break; }
            }
        }
        if (GameState.glasses > 0)
        {
            shadesT = new GameObject("Shades").transform; shadesT.SetParent(transform, false);
            var lens = AccMat(GameState.glasses == 1 ? new Color(.25f, .18f, .08f) : new Color(.05f, .05f, .06f), .6f, .95f);
            var frame = AccMat(GameState.glasses == 1 ? new Color(.85f, .7f, .35f) : new Color(1f, .3f, .65f), GameState.glasses == 1 ? 1 : 0, .7f);
            foreach (var x in new[] { -.034f, .034f }) Part(PrimitiveType.Sphere, shadesT, new Vector3(x, 0, 0), new Vector3(.052f, .04f, .012f), lens);
            Part(PrimitiveType.Cube, shadesT, new Vector3(0, .016f, 0), new Vector3(.125f, .008f, .01f), frame);
            foreach (var x in new[] { -.064f, .064f }) Part(PrimitiveType.Cube, shadesT, new Vector3(x, .012f, -.05f), new Vector3(.006f, .006f, .1f), frame);
        }
        PlaceAccessories();
    }
    void PlaceAccessories()
    {
        if (rig == null || rig.Head == null || (!hatT && !shadesT)) return;
        if (headTop < 0)
        {
            // the top of the head above the head bone, measured once from the model's mesh bounds
            float top = -1e9f; foreach (var r in holder.GetComponentsInChildren<Renderer>()) if (r.transform != hatT && !r.transform.IsChildOf(transform.Find("Hat") ?? transform)) top = Mathf.Max(top, r.bounds.max.y);
            headTop = Mathf.Clamp(top - rig.Head.position.y, .12f, .32f);
        }
        var head = rig.Head.position; var up = transform.up; var fwd = transform.forward;
        if (hatT) hatT.SetPositionAndRotation(head + up * (headTop - .05f), transform.rotation);
        if (shadesT) shadesT.SetPositionAndRotation(head + up * (headTop - .165f) + fwd * .1f, transform.rotation);
        bool show = holder.GetComponentInChildren<Renderer>() && holder.GetComponentInChildren<Renderer>().enabled;
        if (hatT) foreach (var r in hatT.GetComponentsInChildren<Renderer>()) r.enabled = show;
        if (shadesT) foreach (var r in shadesT.GetComponentsInChildren<Renderer>()) r.enabled = show;
    }
    void OnDestroy() { GameState.ClothesChanged -= Clothes; }

    // on a motorbike the rider sits on the seat, leaning and lifting with the bike (the car is placed in Update)
    void LateUpdate()
    {
        var car = Vehicles.Instance ? Vehicles.Instance.PlayerCar : null;
        if (car == null || !(car.sim.t.bike || car.sim.t.jetski) || rig == null) { PlaceAccessories(); return; }
        var t = car.sim.t;
        transform.SetPositionAndRotation(car.transform.TransformPoint(new Vector3(0, t.seatH + .17f - 1f + 1f, t.seatZ)), car.transform.rotation);
        foreach (var r in holder.GetComponentsInChildren<Renderer>()) if (!r.enabled) r.enabled = true;
        PlaceAccessories();
    }

    void Update()
    {
        if (rig == null) return;
        var car = Vehicles.Instance ? Vehicles.Instance.PlayerCar : null;
        if (car != null)
        {
            if (car.sim.t.bike || car.sim.t.jetski) rig.Ride(Mathf.Min(Time.deltaTime, .05f), car.sim.t.bikeStyle, car.Lean);
            return;
        }
        float speed = pc ? pc.GroundSpeed : 0;
        var c = Combat.Instance; string w = GameState.weapon == "fists" ? null : GameState.weapon;
        rig.Animate(Mathf.Min(Time.deltaTime, .05f), speed, !GameState.alive, c && c.Aiming, c && c.punchT > 0 ? 1 - c.punchT / .35f : 0, w);
    }
}
