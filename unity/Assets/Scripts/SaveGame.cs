using System;
using System.Collections.Generic;
using UnityEngine;

// saveGame / applySave from index.html: progress goes to PlayerPrefs (browser storage on WebGL).
// Saved from the safehouse menu and after every mission; loaded once the world and missions are ready.
// Like the browser game, the player respawns where they were (outside, if saved indoors) and the last
// car they drove is parked back where it stood.
public static class SaveGame
{
    const string KEY = "vc_unity_save_v1";

    [Serializable] class Car { public string tk; public int color; public float x, z, h, hp; }
    [Serializable] class Data
    {
        public int v = 1, cash, rep, medkits, shirt, pants, hat, glasses, hair = -1;
        public float clock, x, z, h, hp, armor, crime;
        public string weapon;
        public List<string> owned = new List<string>(), missions = new List<string>(), jewelry = new List<string>();
        public int[] ammo = new int[4];
        public Car car;
    }
    static readonly string[] GUNS = { "pistol", "smg", "shot", "rifle" };

    public static bool Has => PlayerPrefs.HasKey(KEY);

    public static void Save(bool manual)
    {
        try
        {
            var V = Vehicles.Instance; var I = Interiors.Instance;
            var d = new Data
            {
                cash = GameState.cash, rep = GameState.rep, medkits = GameState.medkits, shirt = GameState.shirt, pants = GameState.pants, hat = GameState.hat, glasses = GameState.glasses, hair = GameState.hair,
                clock = GameState.clock, hp = GameState.hp, armor = GameState.armor, crime = GameState.crime, weapon = GameState.weapon,
                owned = new List<string>(GameState.owned), missions = new List<string>(GameState.missionsDone), jewelry = new List<string>(GameState.jewelry),
            };
            for (int i = 0; i < 4; i++) d.ammo[i] = GameState.ammo[GUNS[i]];
            if (I != null && I.InsideDoor != null) { d.x = I.InsideDoor.rx; d.z = I.InsideDoor.rz; d.h = 0; }
            else if (V != null && V.player) { d.x = -V.player.position.x; d.z = V.player.position.z; d.h = -V.player.eulerAngles.y * Mathf.Deg2Rad; }
            var c = V != null ? V.OwnedCar : null;
            if (c != null && !c.dead) d.car = new Car { tk = c.tk, color = c.color, x = c.sim.x, z = c.sim.z, h = c.sim.h, hp = c.hp };
            PlayerPrefs.SetString(KEY, JsonUtility.ToJson(d));
            PlayerPrefs.Save();
            if (manual) GameState.Toast("Game saved");
        }
        catch (Exception e) { Debug.LogWarning("save failed: " + e.Message); if (manual) GameState.Toast("Save failed"); }
    }

    // applySave
    public static bool Load()
    {
        if (!Has) return false;
        Data d;
        try { d = JsonUtility.FromJson<Data>(PlayerPrefs.GetString(KEY)); } catch { return false; }
        if (d == null || d.v != 1) return false;
        GameState.cash = d.cash; GameState.rep = d.rep; GameState.medkits = d.medkits; GameState.shirt = d.shirt; GameState.pants = d.pants;
        GameState.hat = d.hat; GameState.glasses = d.glasses; GameState.hair = d.hair;
        GameState.clock = d.clock; GameState.hp = Mathf.Max(1, d.hp); GameState.armor = d.armor; GameState.crime = 0; GameState.wanted = 0;
        GameState.owned.Clear(); GameState.owned.Add("fists"); foreach (var w in d.owned) if (GameState.WEAP.ContainsKey(w)) GameState.owned.Add(w);
        GameState.weapon = GameState.owned.Contains(d.weapon) ? d.weapon : "fists";
        for (int i = 0; i < 4 && d.ammo != null && i < d.ammo.Length; i++) GameState.ammo[GUNS[i]] = d.ammo[i];
        GameState.missionsDone.Clear(); foreach (var m in d.missions) GameState.missionsDone.Add(m);
        GameState.jewelry.Clear(); GameState.jewelry.AddRange(d.jewelry);
        GameState.ClothesChanged?.Invoke();

        var V = Vehicles.Instance;
        if (V != null && V.player)
        {
            var p = V.player; var cc = p.GetComponent<CharacterController>();
            if (cc) cc.enabled = false;
            float y = CarSim.Surface != null ? CarSim.Surface(d.x, d.z) : 0;
            p.position = new Vector3(-d.x, y + 1.05f, d.z);
            p.rotation = Quaternion.Euler(0, -d.h * Mathf.Rad2Deg, 0);
            if (cc) cc.enabled = true;
            if (d.car != null && !string.IsNullOrEmpty(d.car.tk))
            {
                var c = V.Spawn(d.car.tk, d.car.color, d.car.x, 0, d.car.z, d.car.h, "parked");
                if (c != null) { c.hp = d.car.hp; c.keep = true; V.OwnedCar = c; }
            }
        }
        return true;
    }
}
