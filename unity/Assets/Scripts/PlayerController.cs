using UnityEngine;

// On-foot movement relative to the camera: WASD / arrow keys to move, Shift to run, Space to jump.
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    public float walkSpeed = 3.7f;   // browser game on-foot speeds
    public float runSpeed = 7.6f;
    public float jumpSpeed = 6f;
    public float gravity = 20f;
    public float turnSpeed = 12f;

    CharacterController cc;
    float vy;
    Vector3 knock;                   // knock-back from being hit by a car (decays)
    public float GroundSpeed { get; private set; }
    Vector3 vel;

    void Awake() => cc = GetComponent<CharacterController>();

    public void Knock(Vector3 v) { knock = new Vector3(v.x, 0, v.z); vy = Mathf.Max(vy, v.y); }

    void Update()
    {
        if (WorldLoader.Instance != null && !WorldLoader.Instance.Ready) return; // wait for the world to stream in
        var cam = Camera.main;
        Vector3 fwd = cam ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized : Vector3.forward;
        Vector3 right = Vector3.Cross(Vector3.up, fwd);
        Vector3 input = fwd * (Input.GetAxisRaw("Vertical") + TouchControls.Move.y) + right * (Input.GetAxisRaw("Horizontal") + TouchControls.Move.x);
        if (input.sqrMagnitude > 1f) input.Normalize();
        if (!GameState.alive) input = Vector3.zero;

        bool run = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) || TouchControls.Sprint;
        float speed = run ? runSpeed : walkSpeed;
        var combat = Combat.Instance;
        if (combat && combat.Aiming && !run) speed = 3f;
        if (combat && combat.FaceCamera && cam)   // aiming / shooting: face where the camera looks
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(fwd), Mathf.Min(1, 14 * Time.deltaTime));
        else if (input.sqrMagnitude > .001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(input), turnSpeed * Time.deltaTime);

        if (cc.isGrounded)
        {
            if (vy < 0) vy = -1f;
            if ((Input.GetKeyDown(KeyCode.Space) || TouchControls.JumpDown) && GameState.alive) vy = jumpSpeed;
        }
        vy -= gravity * Time.deltaTime;
        knock *= Mathf.Max(0, 1 - 3 * Time.deltaTime);
        // momentum: speed up and slow down over a few tenths of a second instead of jumping to full speed
        float dt = Time.deltaTime;
        Vector3 want = input * speed;
        float accel = want.sqrMagnitude > vel.sqrMagnitude ? (cc.isGrounded ? 16f : 5f) : (cc.isGrounded ? 22f : 5f);
        vel = Vector3.MoveTowards(vel, want, accel * dt);
        Vector3 move = vel + knock;
        var before = transform.position;
        cc.Move((move + Vector3.up * vy) * dt);
        var delta = transform.position - before; delta.y = 0;
        float actual = dt > 0 ? delta.magnitude / dt : 0;
        if (actual < vel.magnitude * .5f && vel.sqrMagnitude > 1f) vel *= Mathf.Max(0, 1 - 6 * dt);   // pushing into a wall
        // the animation reads a steady speed (per-frame displacement jitters with the controller's collision steps)
        GroundSpeed = Mathf.Lerp(GroundSpeed, Mathf.Min(actual, vel.magnitude + .2f), 1 - Mathf.Exp(-14f * dt));
    }
}
