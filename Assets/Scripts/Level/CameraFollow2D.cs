using JungleMathGame.Player;
using UnityEngine;

namespace JungleMathGame.Level
{
    /// <summary>
    /// Super Mario Bros-style 2D camera follow: keeps the main ground anchored at the bottom
    /// of the screen during walking and ducking, while smoothly following T-Rex upward on jumps
    /// and high platforms and looking ahead horizontally.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class CameraFollow2D : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private Vector3 offset = new Vector3(2.2f, 3.2f, -10f);
        [SerializeField] private float smoothTimeX = 0.15f;
        [SerializeField] private float smoothTimeY = 0.14f;

        [Header("Jump Vertical Tracking")]
        [SerializeField] private float jumpOffsetY = 0.85f;
        [SerializeField] private float jumpVelocityBias = 0.05f;
        [SerializeField] private float stateOffsetSmooth = 7f;
        [SerializeField] private float lookAheadSmooth = 4.5f;

        [Header("World Bounds")]
        [SerializeField] private Vector2 minBounds = new Vector2(-6f, -3.5f);
        [SerializeField] private Vector2 maxBounds = new Vector2(146f, 15f);

        private Camera cam;
        private PlayerController playerTarget;
        private float velX;
        private float velY;
        private float currentLookAheadX;
        private float currentJumpOffsetY;
        private float shakeTimer;
        private float shakeIntensity;

        public static CameraFollow2D Instance { get; private set; }

        private void Awake()
        {
            Instance = this;
            cam = GetComponent<Camera>();
            currentLookAheadX = offset.x;
            CachePlayerComponent();
        }

        public void Shake(float intensity = 0.12f, float duration = 0.16f)
        {
            shakeIntensity = Mathf.Max(shakeIntensity, intensity);
            shakeTimer = Mathf.Max(shakeTimer, duration);
        }

        public void SnapToTarget()
        {
            if (target == null) return;
            velX = 0f;
            velY = 0f;
            float targetX = target.position.x + currentLookAheadX;
            float targetY = target.position.y + offset.y;
            if (cam != null)
            {
                float halfHeight = cam.orthographicSize;
                float halfWidth = halfHeight * cam.aspect;
                float clampMinX = minBounds.x + halfWidth;
                float clampMaxX = maxBounds.x - halfWidth;
                float clampMinY = minBounds.y + halfHeight;
                float clampMaxY = maxBounds.y - halfHeight;
                if (clampMinX <= clampMaxX) targetX = Mathf.Clamp(targetX, clampMinX, clampMaxX);
                if (clampMinY <= clampMaxY) targetY = Mathf.Clamp(targetY, clampMinY, clampMaxY);
            }
            transform.position = new Vector3(targetX, targetY, transform.position.z);
        }

        private void LateUpdate()
        {
            if (target == null)
            {
                return;
            }

            if (playerTarget == null)
            {
                CachePlayerComponent();
            }

            float targetLookX = offset.x;
            float targetJumpOffsetY = 0f;

            if (playerTarget != null)
            {
                targetLookX = playerTarget.IsFacingRight ? Mathf.Abs(offset.x) : -Mathf.Abs(offset.x);

                // Only elevate camera offset when jumping/airborne; ducking keeps camera steady
                if (!playerTarget.IsGrounded)
                {
                    float velBias = Mathf.Clamp(playerTarget.VerticalVelocity * jumpVelocityBias, -0.25f, 0.7f);
                    targetJumpOffsetY = jumpOffsetY + velBias;
                }
            }

            float dt = Time.unscaledDeltaTime;
            currentLookAheadX = Mathf.Lerp(currentLookAheadX, targetLookX, dt * lookAheadSmooth);
            currentJumpOffsetY = Mathf.Lerp(currentJumpOffsetY, targetJumpOffsetY, dt * stateOffsetSmooth);

            float desiredX = target.position.x + currentLookAheadX;
            float desiredY = target.position.y + offset.y + currentJumpOffsetY;

            float smoothedX = Mathf.SmoothDamp(transform.position.x, desiredX, ref velX, smoothTimeX, Mathf.Infinity, dt);
            float smoothedY = Mathf.SmoothDamp(transform.position.y, desiredY, ref velY, smoothTimeY, Mathf.Infinity, dt);

            float halfHeight = cam.orthographicSize;
            float halfWidth = halfHeight * cam.aspect;

            float clampMinX = minBounds.x + halfWidth;
            float clampMaxX = maxBounds.x - halfWidth;
            float clampMinY = minBounds.y + halfHeight;
            float clampMaxY = maxBounds.y - halfHeight;

            if (clampMinX <= clampMaxX)
            {
                smoothedX = Mathf.Clamp(smoothedX, clampMinX, clampMaxX);
            }
            else
            {
                smoothedX = (minBounds.x + maxBounds.x) * 0.5f;
            }

            if (clampMinY <= clampMaxY)
            {
                smoothedY = Mathf.Clamp(smoothedY, clampMinY, clampMaxY);
            }
            else
            {
                smoothedY = (minBounds.y + maxBounds.y) * 0.5f;
            }

            if (shakeTimer > 0f)
            {
                shakeTimer -= dt;
                Vector2 jitter = Random.insideUnitCircle * shakeIntensity;
                smoothedX += jitter.x;
                smoothedY += jitter.y;
                if (shakeTimer <= 0f)
                {
                    shakeIntensity = 0f;
                }
            }

            transform.position = new Vector3(smoothedX, smoothedY, offset.z);
        }

        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
            CachePlayerComponent();
        }

        private void CachePlayerComponent()
        {
            playerTarget = target != null ? target.GetComponent<PlayerController>() : null;
        }
    }
}
