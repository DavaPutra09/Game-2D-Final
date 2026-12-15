using UnityEngine;

namespace JungleMathGame.Level
{
    /// <summary>
    /// Creates horizontal parallax motion relative to the main camera and wraps seamlessly across segments.
    /// </summary>
    public class ParallaxBackground : MonoBehaviour
    {
        [SerializeField] private Transform cameraTransform;
        [SerializeField, Range(0f, 1f)] private float parallaxFactor = 0.3f;
        [SerializeField] private float spriteWorldWidth = 14.46f;
        [SerializeField] private bool lockVerticalToCamera = true;
        [SerializeField] private float verticalOffset = 0f;

        private Vector3 lastCameraPos;

        private void Start()
        {
            if (cameraTransform == null && Camera.main != null)
            {
                cameraTransform = Camera.main.transform;
            }

            if (cameraTransform != null)
            {
                lastCameraPos = cameraTransform.position;
            }

            SpriteRenderer sr = GetComponent<SpriteRenderer>();
            if (sr != null && sr.sprite != null && spriteWorldWidth <= 0f)
            {
                spriteWorldWidth = sr.bounds.size.x;
            }
        }

        private void LateUpdate()
        {
            if (cameraTransform == null)
            {
                return;
            }

            Vector3 delta = cameraTransform.position - lastCameraPos;
            transform.position += new Vector3(delta.x * parallaxFactor, 0f, 0f);

            if (lockVerticalToCamera)
            {
                Vector3 pos = transform.position;
                pos.y = cameraTransform.position.y + verticalOffset;
                transform.position = pos;
            }

            lastCameraPos = cameraTransform.position;

            if (spriteWorldWidth > 0.01f)
            {
                float diffX = cameraTransform.position.x - transform.position.x;
                if (Mathf.Abs(diffX) >= spriteWorldWidth)
                {
                    float steps = Mathf.Floor(Mathf.Abs(diffX) / spriteWorldWidth) * Mathf.Sign(diffX);
                    transform.position += new Vector3(steps * spriteWorldWidth, 0f, 0f);
                }
            }
        }
    }
}
