using UnityEngine;

namespace SaveWaterEG
{
    // Third-person movement on a CharacterController: joystick (touch/mouse)
    // or WASD/arrows. Rotates the character toward movement, applies gravity,
    // clamps to the city bounds. Buildings block via their BoxColliders.
    [RequireComponent(typeof(CharacterController))]
    public class PlayerController3D : MonoBehaviour
    {
        public static bool SpeedButtonHeld { get; set; }
        public static bool SpeedControlledByTimer { get; set; }

        public float speed = 5.5f;
        public float runMultiplier = 1.85f;
        public KeyCode runKey = KeyCode.Space;
        public float turnSpeed = 12f;
        public bool steerWithCameraBehind = true;
        public float steerSpeed = 135f;
        public float bound = 68f;
        public Vector3 center = Vector3.zero;

        CharacterController _cc;
        CharacterRig _rig;
        float _vy;

        void Awake()
        {
            _cc = GetComponent<CharacterController>();
            _rig = GetComponentInChildren<CharacterRig>();
        }

        void OnDisable()
        {
            SpeedButtonHeld = false;
        }

        public void SetRig(CharacterRig rig) { _rig = rig; }

        void Update()
        {
            Vector2 input = new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
            if (input.sqrMagnitude < 0.01f) input = JoystickUI.Direction;

            Vector3 dir;
            bool isRunning;

            if (steerWithCameraBehind)
            {
                float turn = Mathf.Clamp(input.x, -1f, 1f);
                if (Mathf.Abs(turn) > 0.05f)
                    transform.Rotate(0f, turn * steerSpeed * Time.deltaTime, 0f);

                float forwardAmt = input.y;
                if (forwardAmt >= -0.05f)
                    forwardAmt = Mathf.Max(forwardAmt, Mathf.Abs(turn) * 0.85f);
                forwardAmt = Mathf.Clamp(forwardAmt, -0.7f, 1f);

                dir = transform.forward * forwardAmt;
                bool moving = Mathf.Abs(forwardAmt) > 0.05f;
                bool wantSprint = SpeedControlledByTimer ? SpeedButtonHeld : (Input.GetKey(runKey) || SpeedButtonHeld);
                isRunning = moving && forwardAmt > 0f && wantSprint;
            }
            else
            {
                Camera cam = Camera.main;
                if (cam != null)
                {
                    Vector3 fwd = cam.transform.forward;
                    fwd.y = 0f;
                    if (fwd.sqrMagnitude < 0.0001f) fwd = Vector3.forward;
                    fwd.Normalize();
                    Vector3 right = cam.transform.right;
                    right.y = 0f;
                    if (right.sqrMagnitude < 0.0001f) right = Vector3.right;
                    right.Normalize();
                    dir = right * input.x + fwd * input.y;
                }
                else
                {
                    dir = new Vector3(input.x, 0, input.y);
                }
                if (dir.sqrMagnitude > 1f) dir.Normalize();

                if (dir.sqrMagnitude > 0.001f)
                {
                    var look = Quaternion.LookRotation(dir);
                    transform.rotation = Quaternion.Slerp(transform.rotation, look, turnSpeed * Time.deltaTime);
                }

                bool wantSprint = SpeedControlledByTimer ? SpeedButtonHeld : (Input.GetKey(runKey) || SpeedButtonHeld);
                isRunning = dir.sqrMagnitude > 0.001f && wantSprint;
            }

            float moveSpeed = isRunning ? speed * runMultiplier : speed;

            _vy += Physics.gravity.y * Time.deltaTime;
            Vector3 vel = dir * moveSpeed + Vector3.up * _vy;
            var flags = _cc.Move(vel * Time.deltaTime);
            if ((flags & CollisionFlags.Below) != 0) _vy = -0.5f;

            var p = transform.position;
            p.x = Mathf.Clamp(p.x, center.x - bound, center.x + bound);
            p.z = Mathf.Clamp(p.z, center.z - bound, center.z + bound);
            transform.position = p;

            float planar = new Vector2(vel.x, vel.z).magnitude;
            if (_rig != null) _rig.SetSpeed(planar);
        }
    }
}
