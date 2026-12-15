using JungleMathGame.Core;
using JungleMathGame.Enemy;
using JungleMathGame.Level;
using JungleMathGame.UI;
using UnityEngine;

namespace JungleMathGame.Player
{
    /// <summary>
    /// Animated fireball projectile spawned from T-Rex's flamethrower muzzle.
    /// Travels up to a maximum firing range, sweeps Physics2D hits reliably every frame,
    /// and reduces Carnivorous Plant HP by 2 bars per hit.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer), typeof(BoxCollider2D), typeof(Rigidbody2D))]
    public class FlameProjectile : MonoBehaviour
    {
        [Header("Projectile Settings")]
        [SerializeField] private float speed = 13.5f;
        [SerializeField] private float maxRange = 7.5f;
        [SerializeField] private int damage = 2;
        [SerializeField] private LayerMask obstacleLayer;

        private SpriteRenderer spriteRenderer;
        private BoxCollider2D boxCollider;
        private Rigidbody2D rb;
        private float direction = 1f;
        private float distanceTraveled;
        private bool hasHit;
        private Vector3 baseScale;
        private Camera mainCam;

        private void Awake()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            boxCollider = GetComponent<BoxCollider2D>();
            rb = GetComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.useFullKinematicContacts = true;
            baseScale = transform.localScale;
            mainCam = Camera.main;
        }

        public void Launch(float dir, LayerMask groundMask)
        {
            direction = dir >= 0f ? 1f : -1f;
            obstacleLayer = groundMask;
            if (spriteRenderer != null)
            {
                spriteRenderer.flipX = direction < 0f;
                spriteRenderer.color = Color.white;
            }
            transform.localScale = baseScale;
            distanceTraveled = 0f;
            hasHit = false;

            // Catch point-blank enemies overlapping at the muzzle immediately
            CheckOverlapHits();
        }

        private void Update()
        {
            if (hasHit)
            {
                return;
            }

            if (GameManager.Instance != null && GameManager.Instance.CurrentState != GameState.Playing)
            {
                return;
            }

            float remaining = Mathf.Max(0f, maxRange - distanceTraveled);
            float step = Mathf.Min(speed * Time.deltaTime, remaining);

            if (step > 0f && CheckSweepHits(step))
            {
                return;
            }

            transform.position += new Vector3(direction * step, 0f, 0f);
            distanceTraveled += step;

            // Fade slightly in the last 20% of firing range
            float rangeRatio = maxRange > 0.01f ? distanceTraveled / maxRange : 1f;
            if (rangeRatio > 0.8f && spriteRenderer != null)
            {
                float fade = 1f - Mathf.InverseLerp(0.8f, 1f, rangeRatio);
                spriteRenderer.color = new Color(1f, 1f, 1f, fade);
                transform.localScale = baseScale * Mathf.Lerp(1f, 0.7f, 1f - fade);
            }

            if (distanceTraveled >= maxRange || IsOutsideCameraView())
            {
                Destroy(gameObject);
            }
        }

        private void CheckOverlapHits()
        {
            GetWorldBox(out Vector2 center, out Vector2 size);
            Collider2D[] hits = Physics2D.OverlapBoxAll(center, size, 0f);
            ProcessHitColliders(hits);
        }

        private bool CheckSweepHits(float stepDistance)
        {
            GetWorldBox(out Vector2 center, out Vector2 size);
            RaycastHit2D[] hits = Physics2D.BoxCastAll(center, size, 0f, Vector2.right * direction, stepDistance);
            for (int i = 0; i < hits.Length; i++)
            {
                if (TryConsumeHit(hits[i].collider))
                {
                    return true;
                }
            }
            return false;
        }

        private void ProcessHitColliders(Collider2D[] hits)
        {
            for (int i = 0; i < hits.Length; i++)
            {
                if (TryConsumeHit(hits[i]))
                {
                    return;
                }
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            TryConsumeHit(other);
        }

        private bool TryConsumeHit(Collider2D other)
        {
            if (hasHit || other == null)
            {
                return false;
            }

            if (other.GetComponent<PlayerController>() != null || other.GetComponent<FlameProjectile>() != null)
            {
                return false;
            }

            IDamageableEnemy enemy = other.GetComponent<IDamageableEnemy>() ?? other.GetComponentInParent<IDamageableEnemy>();
            if (enemy != null && !enemy.IsDead)
            {
                hasHit = true;
                enemy.TakeDamage(damage);
                VfxHelper.SpawnEmbers(transform.position, -direction, 12);
                FloatingText.Spawn(other.transform.position + new Vector3(0f, 1.9f, 0f), $"-{damage}", new Color(1f, 0.52f, 0.22f, 1f), 32);
                CameraFollow2D.Instance?.Shake(0.08f, 0.1f);
                Destroy(gameObject);
                return true;
            }

            if (!other.isTrigger && ((1 << other.gameObject.layer) & obstacleLayer) != 0)
            {
                hasHit = true;
                VfxHelper.SpawnEmbers(transform.position, -direction, 6);
                Destroy(gameObject);
                return true;
            }

            return false;
        }

        private void GetWorldBox(out Vector2 center, out Vector2 size)
        {
            Vector2 lossy = new Vector2(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y));
            if (boxCollider != null)
            {
                center = (Vector2)transform.position + Vector2.Scale(boxCollider.offset, lossy);
                size = Vector2.Scale(boxCollider.size, lossy);
            }
            else
            {
                center = transform.position;
                size = new Vector2(1.4f, 0.7f);
            }
        }

        private bool IsOutsideCameraView()
        {
            if (mainCam == null)
            {
                return false;
            }
            Vector3 vp = mainCam.WorldToViewportPoint(transform.position);
            return vp.x < -0.15f || vp.x > 1.15f;
        }
    }
}
