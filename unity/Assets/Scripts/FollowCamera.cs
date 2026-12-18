using UnityEngine;

// Third-person camera matching the browser game (updateCamera in index.html).
// On foot: looks at a point 1.65 m above the feet, 0.25 m over the right shoulder, 4.4 m back, and swings round
// behind you (with a lag) while you run and leave the mouse alone.
// In a car: 9.6 m back + 0.05 m per m/s, 3.6 m up, aims 1.2 m above the car, FOV widens with speed
// (70 + up to 22 degrees) and swings back behind the car after 1.4 s without mouse movement.
// Both pull in when a wall blocks the view and ease back out. Click locks the cursor, Esc releases it.
public class FollowCamera : MonoBehaviour
{
    public Transform target;
    public float sensitivity = 3f;
    public float minPitch = -35f, maxPitch = 70f;

    CarController car;
    PlayerController pc;
    Camera cam;
    float yaw, pitch = 14f, zoom = 1f, distS, mouseIdle = 99f;
    bool init;

    void Start()
    {
        cam = GetComponent<Camera>();
        if (target) yaw = target.eulerAngles.y;
    }

    // Point the camera the way the target faces (used after the world places the player at the spawn)
    public void SnapBehind() { if (target) yaw = target.eulerAngles.y; init = false; }

    public void Drive(CarController c) { car = c; mouseIdle = 99f; }
    public void Walk(float yawDeg) { car = null; yaw = yawDeg; init = false; if (cam) cam.fieldOfView = 70f; }

    void LateUpdate()
    {
        if (!target) return;
        float dt = Time.deltaTime;
        if (Input.GetMouseButtonDown(0)) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        if (Input.GetKeyDown(KeyCode.Escape)) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        bool locked = Cursor.lockState == CursorLockMode.Locked;
        float mx = Input.GetAxis("Mouse X") + TouchControls.Look.x, my = Input.GetAxis("Mouse Y") + TouchControls.Look.y;
        if ((locked || Input.GetMouseButton(1) || TouchControls.Active) && !Radio.WheelOpen)
        {
            yaw += mx * sensitivity;
            pitch = Mathf.Clamp(pitch - my * sensitivity, minPitch, maxPitch);
        }
        mouseIdle = Mathf.Abs(mx) + Mathf.Abs(my) > .01f ? 0f : mouseIdle + dt;
        if (car != null) zoom = Mathf.Clamp(zoom - Input.mouseScrollDelta.y * 0.1f, 0.5f, 3f);   // on foot the wheel switches weapons

        Vector3 focus; float want, height;
        if (car != null)
        {
            var s = car.sim; float sp = s.Speed;
            if (mouseIdle > 1.4f || !locked)
            {
                float targetYaw = -s.h * Mathf.Rad2Deg; // view along the car's heading
                float rate = sp > 2f ? (s.vf >= -1f ? 3.2f : 1.2f) : 0f;
                yaw += Mathf.DeltaAngle(yaw, targetYaw) * (1f - Mathf.Exp(-rate * dt));
                pitch = Mathf.Lerp(pitch, 11.5f, dt * .8f);
            }
            float big = s.t.aircraft ? Mathf.Max(1, s.t.L / 9f) : 1;   // airliners need the camera far back
            want = (9.6f + sp * .05f) * zoom * big;
            height = 3.6f * Mathf.Min(1.5f, zoom) * Mathf.Sqrt(big);
            focus = car.transform.position + Vector3.up * (1.2f * Mathf.Sqrt(big));
            if (cam) cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, 70f + Mathf.Min(22f, sp * .7f), .1f);
        }
        else
        {
            // delayed follow: while you run and leave the mouse alone, the camera swings round behind you, so a
            // turn first shows your side (turning right shows the left side) and then catches up
            if (!pc) pc = target.GetComponent<PlayerController>();
            bool aiming = Combat.Instance && (Combat.Instance.Aiming || Combat.Instance.FaceCamera);
            float gs = pc ? pc.GroundSpeed : 0f;
            if (!aiming && mouseIdle > .35f && gs > .6f)
            {
                float rate = Mathf.Lerp(.9f, 2.4f, Mathf.InverseLerp(1f, 7.5f, gs));
                yaw += Mathf.DeltaAngle(yaw, target.eulerAngles.y) * (1f - Mathf.Exp(-rate * dt));
                pitch = Mathf.Lerp(pitch, 12f, dt * .6f);
            }
            Quaternion r0 = Quaternion.Euler(0, yaw, 0);
            want = (Combat.Instance && Combat.Instance.Aiming ? 2.6f : 4.4f) * zoom;
            height = .2f * Mathf.Min(1.5f, zoom);
            focus = target.position + Vector3.up * .65f + r0 * Vector3.right * .25f; // controller centre is 1 m above the feet
        }

        Quaternion rot = Quaternion.Euler(pitch, yaw, 0);
        Vector3 back = rot * Vector3.back;
        float ok = want;
        if (Physics.SphereCast(focus, 0.3f, back, out var hit, want, ~0, QueryTriggerInteraction.Ignore)
            && hit.transform != target && (car == null || hit.transform != car.transform))
            ok = Mathf.Max(1f, hit.distance - 0.3f);
        distS = !init || ok < distS ? ok : distS + (ok - distS) * (1 - Mathf.Exp(-dt * 4f));
        init = true;
        transform.position = focus + back * distS + Vector3.up * height * (distS / want);
        transform.LookAt(focus);
        float sh = GameState.shake;   // G.shake: crashes, explosions, gunfire
        if (sh > 0) transform.position += new Vector3(Random.value - .5f, Random.value - .5f, Random.value - .5f) * sh * .5f;
    }
}
