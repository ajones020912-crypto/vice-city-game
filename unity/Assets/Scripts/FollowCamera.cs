using UnityEngine;

// Third-person camera matching the browser game's on-foot camera: looks at a point 1.65 m above the
// player's feet, 0.25 m over the right shoulder, 4.4 m back, pulls in when a wall blocks the view and eases
// back out. Mouse orbits (click to lock the cursor, Esc to release), scroll zooms.
public class FollowCamera : MonoBehaviour
{
    public Transform target;
    public float distance = 4.4f;
    public float targetHeight = 1.65f;   // above the feet
    public float feetOffset = -1f;       // target transform is the controller centre, 1 m above the feet
    public float shoulder = 0.25f;
    public float extraHeight = 0.2f;
    public float sensitivity = 3f;
    public float minPitch = -35f, maxPitch = 70f;

    float yaw, pitch = 14f, zoom = 1f, distS;
    bool init;

    void Start()
    {
        if (target) yaw = target.eulerAngles.y;
    }

    // Point the camera the way the target faces (used after the world places the player at the spawn)
    public void SnapBehind() { if (target) yaw = target.eulerAngles.y; init = false; }

    void LateUpdate()
    {
        if (!target) return;
        if (Input.GetMouseButtonDown(0)) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        if (Input.GetKeyDown(KeyCode.Escape)) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        if (Cursor.lockState == CursorLockMode.Locked || Input.GetMouseButton(1))
        {
            yaw += Input.GetAxis("Mouse X") * sensitivity;
            pitch = Mathf.Clamp(pitch - Input.GetAxis("Mouse Y") * sensitivity, minPitch, maxPitch);
        }
        zoom = Mathf.Clamp(zoom - Input.mouseScrollDelta.y * 0.1f, 0.5f, 3f);

        Quaternion rot = Quaternion.Euler(pitch, yaw, 0);
        Vector3 focus = target.position + Vector3.up * (feetOffset + targetHeight) + rot * Vector3.right * shoulder;
        float want = distance * zoom;
        Vector3 back = rot * Vector3.back;
        float ok = want;
        if (Physics.SphereCast(focus, 0.3f, back, out var hit, want, ~0, QueryTriggerInteraction.Ignore) && hit.transform != target)
            ok = Mathf.Max(1f, hit.distance - 0.3f);
        distS = !init || ok < distS ? ok : distS + (ok - distS) * (1 - Mathf.Exp(-Time.deltaTime * 4f));
        init = true;
        transform.position = focus + back * distS + Vector3.up * extraHeight * Mathf.Min(1.5f, zoom) * (distS / want);
        transform.LookAt(focus);
    }
}
