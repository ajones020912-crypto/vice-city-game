using GLTFast;
using UnityEngine;

// Loads the player character exported from the browser game (StreamingAssets/World/player.glb) onto the
// player object, replacing the placeholder capsule once it arrives. Pose is static for now (Stage 1).
public class PlayerModel : MonoBehaviour
{
    public Renderer placeholder;
    public bool Loaded { get; private set; }

    async void Start()
    {
        var gltf = new GltfImport();
        if (!await gltf.Load(Application.streamingAssetsPath + "/World/player.glb")) return;
        if (this == null) return;
        var holder = new GameObject("Model").transform;
        holder.SetParent(transform, false);
        holder.localPosition = new Vector3(0, -1f, 0); // controller centre is 1 m above the feet
        if (await gltf.InstantiateMainSceneAsync(holder)) { Loaded = true; if (placeholder) placeholder.enabled = false; }
        if (Vehicles.Instance && Vehicles.Instance.PlayerCar) foreach (var r in holder.GetComponentsInChildren<Renderer>()) r.enabled = false;
        foreach (var r in holder.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
    }
}
