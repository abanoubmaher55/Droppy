using UnityEngine;
using UnityEngine.EventSystems;

namespace SaveWaterEG
{
    // Orbitable third-person follow camera: starts north-up and lets the player
    // rotate 360 in 3D (drag on screen, drag on minimap, mouse scroll zoom, or Q/E)
    // even while standing still to inspect the whole city.
    public class FollowCamera : MonoBehaviour
    {
        public Transform target;
        public Vector3 offset = new Vector3(0, 12f, -9.5f);
        public float smooth = 10f;

        [Header("3D Orbit / Behind Player")]
        public bool canOrbit = false;
        public bool followTargetYaw = true;
        public float yaw = 0f;
        public float pitch = 14f;
        public float distance = 6.0f;
        public float focusHeight = 2.0f;
        public float yawSmooth = 8f;
        public float minPitch = 10f;
        public float maxPitch = 80f;
        public float minDistance = 3.5f;
        public float maxDistance = 45f;
        public float mouseSensitivity = 0.28f;
        public float touchSensitivity = 0.22f;
        public float keyRotateSpeed = 95f;

        bool _mouseDragging;
        Vector3 _lastMouse;
        int _orbitFingerId = -1;

        public void AddOrbit(float deltaYaw, float deltaPitch)
        {
            if (!canOrbit) return;
            yaw = Mathf.Repeat(yaw + deltaYaw, 360f);
            pitch = Mathf.Clamp(pitch + deltaPitch, minPitch, maxPitch);
        }

        static bool IsOverUI(int pointerId)
        {
            if (EventSystem.current == null) return false;
            return pointerId < 0
                ? EventSystem.current.IsPointerOverGameObject()
                : EventSystem.current.IsPointerOverGameObject(pointerId);
        }

        void Update()
        {
            if (!canOrbit)
            {
                _mouseDragging = false;
                _orbitFingerId = -1;
                return;
            }

            // Keyboard rotation (Q / E)
            if (Input.GetKey(KeyCode.Q)) AddOrbit(-keyRotateSpeed * Time.deltaTime, 0f);
            if (Input.GetKey(KeyCode.E)) AddOrbit(keyRotateSpeed * Time.deltaTime, 0f);

            // Mouse wheel zoom
            float scroll = Input.mouseScrollDelta.y;
            if (Mathf.Abs(scroll) > 0.01f)
                distance = Mathf.Clamp(distance - scroll * 2f, minDistance, maxDistance);

            // Touch drag (multi-touch friendly: ignores touches on joystick/buttons)
            if (Input.touchCount > 0)
            {
                bool foundActive = false;
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch t = Input.GetTouch(i);
                    if (_orbitFingerId == -1 && t.phase == TouchPhase.Began && !IsOverUI(t.fingerId))
                    {
                        _orbitFingerId = t.fingerId;
                    }
                    if (t.fingerId == _orbitFingerId)
                    {
                        foundActive = true;
                        if (t.phase == TouchPhase.Moved)
                        {
                            AddOrbit(t.deltaPosition.x * touchSensitivity, -t.deltaPosition.y * touchSensitivity);
                        }
                        else if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
                        {
                            _orbitFingerId = -1;
                        }
                        break;
                    }
                }
                if (!foundActive) _orbitFingerId = -1;
                return;
            }

            // Mouse drag: right/middle anywhere, or left-click outside UI
            if (Input.GetMouseButtonDown(1) || Input.GetMouseButtonDown(2) ||
                (Input.GetMouseButtonDown(0) && !IsOverUI(-1)))
            {
                _mouseDragging = true;
                _lastMouse = Input.mousePosition;
            }
            if (Input.GetMouseButtonUp(0) && !Input.GetMouseButton(1) && !Input.GetMouseButton(2))
                _mouseDragging = false;
            if (!Input.GetMouseButton(0) && !Input.GetMouseButton(1) && !Input.GetMouseButton(2))
                _mouseDragging = false;

            if (_mouseDragging)
            {
                Vector3 delta = Input.mousePosition - _lastMouse;
                _lastMouse = Input.mousePosition;
                AddOrbit(delta.x * mouseSensitivity, -delta.y * mouseSensitivity);
            }
        }

        public void SnapToTarget()
        {
            if (target == null) return;
            if (followTargetYaw) yaw = target.eulerAngles.y;
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 focus = target.position + Vector3.up * focusHeight;
            transform.position = focus - (rot * Vector3.forward) * distance;
            transform.rotation = rot;
        }

        void LateUpdate()
        {
            if (target == null) return;
            if (followTargetYaw)
            {
                float targetYaw = target.eulerAngles.y;
                yaw = Mathf.LerpAngle(yaw, targetYaw, 1f - Mathf.Exp(-yawSmooth * Time.deltaTime));
            }
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 focus = target.position + Vector3.up * focusHeight;
            Vector3 backDir = -(rot * Vector3.forward);
            float dist = distance;
            RaycastHit hit;
            if (Physics.SphereCast(focus, 0.28f, backDir, out hit, distance, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.transform != target && !hit.transform.IsChildOf(target))
                    dist = Mathf.Max(1.6f, hit.distance - 0.2f);
            }
            Vector3 want = focus + backDir * dist;
            transform.position = Vector3.Lerp(transform.position, want, 1f - Mathf.Exp(-smooth * Time.deltaTime));
            transform.rotation = rot;
        }
    }
}
