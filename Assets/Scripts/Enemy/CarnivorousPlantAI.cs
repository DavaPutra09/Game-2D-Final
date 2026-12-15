using System.Collections;
using JungleMathGame.Core;
using JungleMathGame.Player;
using JungleMathGame.UI;
using UnityEngine;

namespace JungleMathGame.Enemy
{
    /// <summary>
    /// Animated Carnivorous Plant AI with sprout-on-spawn animation, living sway,
    /// bite lunge feedback, hit recoil, segmented 4-bar HP sync, and defeat VFX.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public class CarnivorousPlantAI : MonoBehaviour, IDamageableEnemy
    {
        [Header("Health & Reward")]
        [SerializeField] private int maxHealth = 4;
        [SerializeField] private int scoreOnDefeat = 50;
        [SerializeField] private PlantHealthBar healthBar;

        [Header("Detection & Attack")]
        [SerializeField] private float detectionRadius = 4.8f;
        [SerializeField] private float biteRangeX = 1.15f;
        [SerializeField] private float biteRangeY = 1.25f;
        [SerializeField] private Vector2 biteHitboxOffset = new Vector2(0.55f, 0.85f);
        [SerializeField] private float attackCooldown = 1.1f;
        [SerializeField] private LayerMask playerLayer;

        private static readonly int HashIsBiting = Animator.StringToHash("IsBiting");

        private SpriteRenderer spriteRenderer;
        private Animator animator;
        private Collider2D[] colliders;
        private Transform playerTransform;
        private float cooldownTimer;
        private float biteCycleTimer;
        private bool facingRight = true;
        private bool wasBiting;
        private bool isSpawning;
        private int currentHealth;
        private Vector3 baseScale;
        private Vector3 recoilScale = Vector3.one;
        private Coroutine hitFlashCoroutine;

        public bool IsDead { get; private set; }

        private void Awake()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            animator = GetComponentInChildren<Animator>();
            colliders = GetComponents<Collider2D>();
            baseScale = transform.localScale;
            currentHealth = maxHealth;

            if (healthBar != null)
            {
                healthBar.SetHealth(currentHealth, maxHealth);
            }
        }

        private void Start()
        {
            PlayerController pc = FindFirstObjectByType<PlayerController>();
            if (pc != null)
            {
                playerTransform = pc.transform;
            }
        }

        public void PlaySpawnEffect()
        {
            PlaySproutEffect();
        }

        /// <summary>
        /// Plays a springy sprout-out-of-the-ground animation when randomly spawned.
        /// </summary>
        public void PlaySproutEffect()
        {
            StartCoroutine(SproutRoutine());
        }

        private IEnumerator SproutRoutine()
        {
            isSpawning = true;
            VfxHelper.SpawnDust(transform.position, 8);
            float duration = 0.35f;
            float t = 0f;

            while (t < duration)
            {
                t += Time.deltaTime;
                float p = Mathf.Clamp01(t / duration);
                // Elastic overshoot curve
                float yFactor = p < 0.7f
                    ? Mathf.Lerp(0.05f, 1.16f, p / 0.7f)
                    : Mathf.Lerp(1.16f, 1.0f, (p - 0.7f) / 0.3f);
                float xFactor = p < 0.7f
                    ? Mathf.Lerp(1.22f, 0.90f, p / 0.7f)
                    : Mathf.Lerp(0.90f, 1.0f, (p - 0.7f) / 0.3f);

                transform.localScale = new Vector3(baseScale.x * xFactor, baseScale.y * yFactor, baseScale.z);
                yield return null;
            }

            transform.localScale = baseScale;
            isSpawning = false;
        }

        private void Update()
        {
            if (IsDead)
            {
                return;
            }

            if (GameManager.Instance == null || GameManager.Instance.CurrentState != GameState.Playing)
            {
                if (animator != null)
                {
                    animator.SetBool(HashIsBiting, false);
                }
                return;
            }

            if (!isSpawning)
            {
                UpdateLivingAnimationScale();
            }

            if (playerTransform == null)
            {
                return;
            }

            if (cooldownTimer > 0f)
            {
                cooldownTimer -= Time.deltaTime;
            }

            float distance = Vector2.Distance(transform.position, playerTransform.position);
            bool playerInSight = distance <= detectionRadius;

            if (playerInSight)
            {
                facingRight = playerTransform.position.x >= transform.position.x;
                spriteRenderer.flipX = !facingRight;
                biteCycleTimer += Time.deltaTime;

                if (!wasBiting)
                {
                    wasBiting = true;
                    recoilScale = new Vector3(1.14f, 0.88f, 1f);
                }

                if (animator != null)
                {
                    animator.SetBool(HashIsBiting, true);
                }

                float cyclePhase = biteCycleTimer % 0.5f;
                if (cooldownTimer <= 0f && cyclePhase >= 0.15f && cyclePhase <= 0.35f)
                {
                    CheckBiteHitbox();
                }
            }
            else
            {
                wasBiting = false;
                biteCycleTimer = 0f;
                if (animator != null)
                {
                    animator.SetBool(HashIsBiting, false);
                }
            }
        }

        private void UpdateLivingAnimationScale()
        {
            float sway = Mathf.Sin(Time.time * (wasBiting ? 6.5f : 2.8f) + transform.position.x) * (wasBiting ? 0.045f : 0.025f);
            Vector3 target = new Vector3(1f - sway * 0.5f, 1f + sway, 1f);
            recoilScale = Vector3.Lerp(recoilScale, target, Time.deltaTime * 11f);
            transform.localScale = new Vector3(baseScale.x * recoilScale.x, baseScale.y * recoilScale.y, baseScale.z);
        }

        private void CheckBiteHitbox()
        {
            Vector2 center = GetBiteCenter();
            Collider2D hit = Physics2D.OverlapBox(center, new Vector2(biteRangeX, biteRangeY), 0f, playerLayer);
            if (hit != null && hit.GetComponent<PlayerController>() != null)
            {
                recoilScale = new Vector3(1.18f, 0.86f, 1f);
                GameManager.Instance.DamagePlayer(1, transform.position);
                cooldownTimer = attackCooldown;
            }
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            if (IsDead || isSpawning || GameManager.Instance == null || GameManager.Instance.CurrentState != GameState.Playing)
            {
                return;
            }

            if (cooldownTimer <= 0f && other.GetComponent<PlayerController>() != null)
            {
                recoilScale = new Vector3(1.16f, 0.88f, 1f);
                GameManager.Instance.DamagePlayer(1, transform.position);
                cooldownTimer = attackCooldown;
            }
        }

        public void TakeDamage(int amount)
        {
            if (IsDead)
            {
                return;
            }

            currentHealth = Mathf.Max(0, currentHealth - Mathf.Max(1, amount));
            recoilScale = new Vector3(1.22f, 0.78f, 1f);

            if (healthBar != null)
            {
                healthBar.SetHealth(currentHealth, maxHealth);
            }

            if (currentHealth <= 0)
            {
                IsDead = true;
                if (healthBar != null)
                {
                    healthBar.gameObject.SetActive(false);
                }
                if (animator != null)
                {
                    animator.SetBool(HashIsBiting, false);
                }
                foreach (Collider2D c in colliders)
                {
                    if (c != null) c.enabled = false;
                }
                VfxHelper.SpawnEmbers(transform.position + new Vector3(0f, 1.0f, 0f), 0f, 16);
                FloatingText.Spawn(transform.position + new Vector3(0f, 2.2f, 0f), $"+{scoreOnDefeat} Skor!", new Color(1f, 0.9f, 0.3f, 1f), 32);

                if (GameManager.Instance != null)
                {
                    GameManager.Instance.AddScore(scoreOnDefeat, $"Carnivorous Plant kalah! +{scoreOnDefeat} Skor");
                }
                StartCoroutine(DefeatRoutine());
                return;
            }

            if (hitFlashCoroutine != null)
            {
                StopCoroutine(hitFlashCoroutine);
            }
            hitFlashCoroutine = StartCoroutine(HitFlashRoutine());
        }

        private IEnumerator HitFlashRoutine()
        {
            spriteRenderer.color = new Color(1f, 0.38f, 0.25f, 1f);
            yield return new WaitForSeconds(0.14f);
            spriteRenderer.color = Color.white;
            hitFlashCoroutine = null;
        }

        private IEnumerator DefeatRoutine()
        {
            Vector3 startScale = transform.localScale;
            float duration = 0.28f;
            float t = 0f;

            while (t < duration)
            {
                t += Time.deltaTime;
                float progress = Mathf.Clamp01(t / duration);
                transform.localScale = Vector3.Lerp(startScale, new Vector3(startScale.x * 1.25f, 0.04f, startScale.z), progress);
                spriteRenderer.color = new Color(1f, 0.55f, 0.35f, 1f - progress);
                yield return null;
            }

            Destroy(gameObject);
        }

        private Vector2 GetBiteCenter()
        {
            float dir = facingRight ? 1f : -1f;
            return (Vector2)transform.position + new Vector2(biteHitboxOffset.x * dir, biteHitboxOffset.y);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, detectionRadius);

            Gizmos.color = Color.red;
            Gizmos.DrawWireCube(GetBiteCenter(), new Vector2(biteRangeX, biteRangeY));
        }
    }
}
