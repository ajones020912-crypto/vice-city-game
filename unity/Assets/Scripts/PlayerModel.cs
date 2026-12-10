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
    }
    void OnDestroy() { GameState.ClothesChanged -= Clothes; }

    void Update()
    {
        if (rig == null) return;
        bool driving = Vehicles.Instance && Vehicles.Instance.PlayerCar;
        if (driving) return;
        float speed = pc ? pc.GroundSpeed : 0;
        var c = Combat.Instance; string w = GameState.weapon == "fists" ? null : GameState.weapon;
        rig.Animate(Mathf.Min(Time.deltaTime, .05f), speed, !GameState.alive, c && c.Aiming, c && c.punchT > 0 ? 1 - c.punchT / .35f : 0, w);
    }
}
