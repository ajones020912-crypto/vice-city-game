using UnityEngine;

// Builds the scene in code when the game starts: camera, player and the WorldLoader that streams in the
// Vice City world exported from the browser game (see WorldLoader). WASD to walk, Shift to run, Space to jump.
public static class ViceCityBootstrap
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Build()
    {
        if (Object.FindFirstObjectByType<PlayerController>() != null) return; // already built (e.g. scene reload)
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) Object.Destroy(l.gameObject); // default scene light
        LoadingScreen.Show();

        // Player: controller + placeholder capsule until the exported character model loads
        var player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        player.name = "Player";
        Object.Destroy(player.GetComponent<Collider>());
        var cc = player.AddComponent<CharacterController>();
        cc.height = 2f; cc.radius = .35f; cc.stepOffset = .45f;
        player.AddComponent<PlayerController>();
        player.AddComponent<PlayerModel>().placeholder = player.GetComponent<Renderer>();

        var cam = Camera.main != null ? Camera.main : new GameObject("Main Camera").AddComponent<Camera>();
        cam.tag = "MainCamera";
        cam.gameObject.AddComponent<FollowCamera>().target = player.transform;
        if (Object.FindFirstObjectByType<AudioListener>() == null) cam.gameObject.AddComponent<AudioListener>();

        var world = new GameObject("World").AddComponent<WorldLoader>();
        world.player = player.transform;
        world.cam = cam;
    }
}
