using System.Collections.Generic;
using UnityEngine;

// Spinning pickups dropped in the world (dropPickup / updatePickups): cash, health, armour, ammo.
// Walk within 1.7 m to collect; they vanish after 60 s; at most 40 at a time.
public class Pickups : MonoBehaviour
{
    class Item { public string kind; public float x, z, val, t, life; public GameObject go; }
    static readonly List<Item> items = new List<Item>();
    static Pickups inst;
    static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
    public Transform player;

    void Awake() { inst = this; }

    static Material Mat(string kind)
    {
        if (mats.TryGetValue(kind, out var m)) return m;
        int col = kind == "cash" ? 0x2ee66b : kind == "health" ? 0xff4d6a : kind == "armor" ? 0x4da6ff : 0xffd24a;
        int em = kind == "cash" ? 0x1fa84a : kind == "health" ? 0xff1040 : kind == "armor" ? 0x1060ff : 0xcc9900;
        m = new Material(Shader.Find("Standard"));
        m.color = GameState.Hex(col); m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", GameState.Hex(em) * .8f);
        return mats[kind] = m;
    }

    public static void Drop(string kind, float x, float z, float val)
    {
        if (inst == null) return;
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(go.GetComponent<Collider>());
        go.transform.SetParent(inst.transform, false);
        go.transform.localScale = Vector3.one * .5f;
        go.GetComponent<Renderer>().sharedMaterial = Mat(kind);
        items.Add(new Item { kind = kind, x = x, z = z, val = val, life = 60, go = go });
        if (items.Count > 40) { Destroy(items[0].go); items.RemoveAt(0); }
    }

    void Update()
    {
        float dt = Time.deltaTime, px = player ? -player.position.x : 0, pz = player ? player.position.z : 0;
        bool onFoot = Vehicles.Instance == null || Vehicles.Instance.PlayerCar == null;
        for (int i = items.Count - 1; i >= 0; i--)
        {
            var p = items[i]; p.t += dt; p.life -= dt;
            float gy = CarSim.Surface != null ? CarSim.Surface(p.x, p.z) : 0;
            p.go.transform.position = new Vector3(-p.x, gy + .7f + Mathf.Sin(p.t * 3) * .12f, p.z);
            p.go.transform.rotation = Quaternion.Euler(0, -p.t * 2 * Mathf.Rad2Deg, 0);
            float d = Mathf.Sqrt((p.x - px) * (p.x - px) + (p.z - pz) * (p.z - pz));
            if ((d < 1.7f && onFoot) || p.life < 0)
            {
                if (p.life >= 0)
                {
                    if (p.kind == "cash") { GameState.cash += (int)p.val; GameState.Toast("+$" + (int)p.val, 1200); }
                    else if (p.kind == "health") GameState.hp = Mathf.Min(100, GameState.hp + p.val);
                    else if (p.kind == "armor") GameState.armor = Mathf.Min(100, GameState.armor + p.val);
                    else if (p.kind == "ammo")
                    {
                        string k = GameState.weapon != "fists" ? GameState.weapon : GameState.owned.Contains("smg") ? "smg" : "pistol";
                        GameState.ammo[k] += (int)p.val; GameState.Toast("+" + (int)p.val + " ammo", 1200);
                    }
                }
                Destroy(p.go); items.RemoveAt(i);
            }
        }
    }
}
