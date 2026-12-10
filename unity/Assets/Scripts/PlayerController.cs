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

    void Awake() => cc = GetComponent<CharacterController>();

    void Update()
    {
        if (WorldLoader.Instance != null && !WorldLoader.Instance.Ready) return; // wait for the world to stream in
        var cam = Camera.main;
        Vector3 fwd = cam ? Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized : Vector3.forward;
        Vector3 right = Vector3.Cross(Vector3.up, fwd);
        Vector3 input = fwd * Input.GetAxisRaw("Vertical") + right * Input.GetAxisRaw("Horizontal");
        if (input.sqrMagnitude > 1f) input.Normalize();

        float speed = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? runSpeed : walkSpeed;
        if (input.sqrMagnitude > .001f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(input), turnSpeed * Time.deltaTime);

        if (cc.isGrounded)
        {
            vy = -1f;
            if (Input.GetKeyDown(KeyCode.Space)) vy = jumpSpeed;
        }
        vy -= gravity * Time.deltaTime;
        cc.Move((input * speed + Vector3.up * vy) * Time.deltaTime);
    }
}
