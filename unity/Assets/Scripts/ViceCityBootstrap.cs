using UnityEngine;

// Builds the scene in code when the game starts: camera, player and the WorldLoader that streams in the
// Vice City world exported from the browser game (see WorldLoader), cars and traffic (Vehicles, TrafficAI),
// pedestrians and police (Peds), traffic lights (Signals), pickups, weapons / wanted level / death (Combat), effects (FX)
// and the HUD.
// On foot: WASD walk, Shift run, Space jump, E get in a car, left mouse punch / shoot, right mouse aim, 1-5 or wheel weapons. Driving: W/S, A/D, Space handbrake, E get out.
public static class ViceCityBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Build()
    {
        if (Object.FindFirstObjectByType<PlayerController>() != null) return; // already built (e.g. scene reload)
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) Object.Destroy(l.gameObject); // default scene light
        LoadingScreen.Show();
        GameState.Lite = GameState.DetectLite();
        if (GameState.Lite)
        {
            Realism.On = false;                                     // no PBR swap, HDR sky, ground/wall textures, palm meshes
            GameState.quality = 0;                                  // fewest cars and people
            QualitySettings.shadows = ShadowQuality.Disable; QualitySettings.pixelLightCount = 1; QualitySettings.lodBias = .6f;
            Application.targetFrameRate = 30;
        }

        // Player: controller + placeholder capsule until the exported character model loads
        var player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        player.name = "Player";
        Object.Destroy(player.GetComponent<Collider>());
        player.AddComponent<MemLog>();
        var cc = player.AddComponent<CharacterController>();
        cc.height = 2f; cc.radius = .35f; cc.stepOffset = .45f;
        player.AddComponent<PlayerController>();
        player.AddComponent<PlayerModel>().placeholder = player.GetComponent<Renderer>();

        var cam = Camera.main != null ? Camera.main : new GameObject("Main Camera").AddComponent<Camera>();
        cam.tag = "MainCamera";
        var follow = cam.gameObject.AddComponent<FollowCamera>();
        if (!GameState.Lite) cam.gameObject.AddComponent<PlanarReflection>();   // REFLECTIONS_V1: city in the sea and wet streets
        follow.target = player.transform;

        var vehicles = new GameObject("Vehicles").AddComponent<Vehicles>();
        vehicles.player = player.transform;
        vehicles.follow = follow;
        vehicles.gameObject.AddComponent<Hud>().player = player.transform;
        var peds = new GameObject("People").AddComponent<Peds>();
        peds.player = player.transform;
        vehicles.gameObject.AddComponent<Pickups>().player = player.transform;
        vehicles.gameObject.AddComponent<Signals>().player = player.transform;
        var combat = vehicles.gameObject.AddComponent<Combat>();
        combat.player = player.transform; combat.follow = follow;
        vehicles.gameObject.AddComponent<FX>();
        new GameObject("Realism").AddComponent<Realism>();
        if (Realism.On) new GameObject("Palms").AddComponent<PalmField>();
        if (Realism.On) new GameObject("Trees").AddComponent<TreeField>();
        new GameObject("Grass").AddComponent<GrassField>();
        new GameObject("Expressways").AddComponent<Expressways>();
        new GameObject("US1").AddComponent<Us1>();
        new GameObject("Weather").AddComponent<Weather>();
        new GameObject("PoliceChase").AddComponent<PoliceChase>();
        new GameObject("SideJobs").AddComponent<SideJobs>();
        new GameObject("Radio").AddComponent<Radio>();
        new GameObject("AirTraffic").AddComponent<AirTraffic>();
        new GameObject("AvenueTraffic").AddComponent<AvenueTraffic>();
        new GameObject("BuildingDetail").AddComponent<BuildingDetail>();   // parapets, ledges, balconies, roof gear
        var fronts = new GameObject("Storefronts").AddComponent<BuildingDetail>();   // shop fronts at every store door
        fronts.file = "storefronts.bin"; fronts.yOffset = 5;
        new GameObject("NightLights").AddComponent<NightLights>();         // halos, roofline neon, streetlight lights
        new GameObject("Properties").AddComponent<Properties>();
        new GameObject("Cutscene").AddComponent<Cutscene>();
        new GameObject("Phone").AddComponent<Phone>();
        new GameObject("TouchControls").AddComponent<TouchControls>();
        new GameObject("Terminal").AddComponent<Terminal>();
        new GameObject("Multiplayer").AddComponent<Multiplayer>();   // the page sends to this object by name
        var interiors = new GameObject("Interiors").AddComponent<Interiors>();
        interiors.player = player.transform; interiors.follow = follow;
        interiors.gameObject.AddComponent<Shops>();
        interiors.gameObject.AddComponent<Missions>().player = player.transform;
        if (Object.FindFirstObjectByType<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();

        var world = new GameObject("World").AddComponent<WorldLoader>();
        if (GameState.Lite) { world.loadRadius = 1000f; world.unloadRadius = 1400f; }   // keep fewer world tiles in memory
        world.player = player.transform;
        world.cam = cam;
    }
}
