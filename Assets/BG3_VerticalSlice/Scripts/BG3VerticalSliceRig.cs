using UnityEngine;
using UnityEngine.InputSystem;

namespace BG3VerticalSlice
{
    /// <summary>
    /// Baldur's Gate 3-style isometric & orbital showcase camera using Unity's New Input System.
    /// - WASD / Arrow Keys / Right-Mouse Drag: Pan across the 80m x 80m wilderness slice
    /// - Q / E / Middle-Mouse Drag: Smooth 360-degree camera orbit
    /// - Mouse Scroll Wheel: Zoom smoothly from tactical CRPG view (26m) down to close-up (6.5m)
    /// - Keys 1 / 2 / 3: Jump to curated showcase framing presets
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class BG3ShowcaseCamera : MonoBehaviour
    {
        [Header("Focus & Bounds")]
        [SerializeField] private Vector3 focusPoint = new Vector3(0f, 1.8f, 2f);
        [SerializeField] private Vector2 boundsXZ = new Vector2(32f, 32f);

        [Header("Orbit & Zoom (CRPG to Close-Up)")]
        [SerializeField] private float distance = 22f;
        [SerializeField] private float minDistance = 6.5f;
        [SerializeField] private float maxDistance = 34f;
        [SerializeField] private float yaw = -36f;
        [SerializeField] private float minPitch = 22f;
        [SerializeField] private float maxPitch = 48f;

        [Header("Responsiveness")]
        [SerializeField] private float panSpeed = 16f;
        [SerializeField] private float orbitSpeed = 75f;
        [SerializeField] private float zoomSpeed = 2.6f;
        [SerializeField] private float smooth = 10f;

        private Vector3 _targetFocus;
        private float _targetDistance;
        private float _targetYaw;

        private void Awake()
        {
            _targetFocus = focusPoint;
            _targetDistance = Mathf.Clamp(distance, minDistance, maxDistance);
            _targetYaw = yaw;
            ApplyCameraTransform(1f);
        }

        private void LateUpdate()
        {
            HandleKeyboard();
            HandleMouse();
            ApplyCameraTransform(1f - Mathf.Exp(-smooth * Time.deltaTime));
        }

        private void HandleKeyboard()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null) return;

            // Curated showcase presets (1 = Full Outpost Overview, 2 = Stream & Stone Bridge, 3 = Courtyard & Campfire)
            if (kb.digit1Key.wasPressedThisFrame)
            {
                _targetFocus = new Vector3(0f, 1.8f, 2f);
                _targetDistance = 24f;
                _targetYaw = -36f;
            }
            else if (kb.digit2Key.wasPressedThisFrame)
            {
                _targetFocus = new Vector3(-3.5f, 0.4f, -4.5f);
                _targetDistance = 12.5f;
                _targetYaw = 28f;
            }
            else if (kb.digit3Key.wasPressedThisFrame)
            {
                _targetFocus = new Vector3(5.5f, 2.8f, 6.5f);
                _targetDistance = 11.5f;
                _targetYaw = -52f;
            }

            Vector2 move = Vector2.zero;
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.y += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.y -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1f;

            if (move.sqrMagnitude > 0.001f)
            {
                Quaternion yawRot = Quaternion.Euler(0f, _targetYaw, 0f);
                Vector3 fwd = yawRot * Vector3.forward;
                Vector3 right = yawRot * Vector3.right;
                float speedScale = Mathf.Lerp(0.55f, 1.4f, Mathf.InverseLerp(minDistance, maxDistance, _targetDistance));
                _targetFocus += (fwd * move.y + right * move.x).normalized * (panSpeed * speedScale * Time.deltaTime);
                ClampFocus();
            }

            if (kb.qKey.isPressed) _targetYaw -= orbitSpeed * Time.deltaTime;
            if (kb.eKey.isPressed) _targetYaw += orbitSpeed * Time.deltaTime;
        }

        private void HandleMouse()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null) return;

            float scrollY = mouse.scroll.ReadValue().y;
            if (Mathf.Abs(scrollY) > 0.01f)
            {
                _targetDistance = Mathf.Clamp(_targetDistance - Mathf.Sign(scrollY) * zoomSpeed, minDistance, maxDistance);
            }

            Vector2 delta = mouse.delta.ReadValue();
            if (mouse.middleButton.isPressed)
            {
                _targetYaw += delta.x * 0.25f;
            }
            else if (mouse.rightButton.isPressed)
            {
                Quaternion yawRot = Quaternion.Euler(0f, _targetYaw, 0f);
                float dragScale = _targetDistance * 0.0018f;
                _targetFocus -= (yawRot * Vector3.right * delta.x + yawRot * Vector3.forward * delta.y) * dragScale;
                ClampFocus();
            }
        }

        private void ClampFocus()
        {
            _targetFocus.x = Mathf.Clamp(_targetFocus.x, -boundsXZ.x, boundsXZ.x);
            _targetFocus.z = Mathf.Clamp(_targetFocus.z, -boundsXZ.y, boundsXZ.y);
        }

        private void ApplyCameraTransform(float t)
        {
            focusPoint = Vector3.Lerp(focusPoint, _targetFocus, t);
            distance = Mathf.Lerp(distance, _targetDistance, t);
            yaw = Mathf.LerpAngle(yaw, _targetYaw, t);

            float zoomFrac = Mathf.InverseLerp(minDistance, maxDistance, distance);
            float pitch = Mathf.Lerp(minPitch, maxPitch, Mathf.SmoothStep(0f, 1f, zoomFrac));

            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            transform.position = focusPoint - (rot * Vector3.forward) * distance;
            transform.rotation = rot;
        }
    }

    /// <summary>
    /// Subtle warm organic Perlin-noise flicker for medieval campfires, braziers, and hanging lanterns.
    /// </summary>
    [RequireComponent(typeof(Light))]
    public class BG3TorchFlicker : MonoBehaviour
    {
        [SerializeField] private float baseIntensity = 8f;
        [SerializeField] private float flickerAmount = 1.6f;
        [SerializeField] private float flickerSpeed = 6.5f;
        [SerializeField] private float seedOffset = 0f;

        private Light _light;
        private Vector3 _basePos;

        public void Configure(float intensity, float amount, float speed, float seed)
        {
            baseIntensity = intensity;
            flickerAmount = amount;
            flickerSpeed = speed;
            seedOffset = seed;
        }

        private void Awake()
        {
            _light = GetComponent<Light>();
            _basePos = transform.localPosition;
            if (Mathf.Approximately(seedOffset, 0f))
            {
                seedOffset = (transform.position.x * 3.17f + transform.position.z * 5.73f) % 100f;
            }
        }

        private void Update()
        {
            if (_light == null) return;
            float t = Time.time * flickerSpeed + seedOffset;
            float n1 = Mathf.PerlinNoise(t, seedOffset) - 0.5f;
            float n2 = Mathf.PerlinNoise(t * 2.3f, seedOffset + 19.7f) - 0.5f;
            _light.intensity = Mathf.Max(0.5f, baseIntensity + (n1 * 0.7f + n2 * 0.3f) * 2f * flickerAmount);
            transform.localPosition = _basePos + new Vector3(n1 * 0.04f, n2 * 0.05f, -n1 * 0.03f);
        }
    }
}
