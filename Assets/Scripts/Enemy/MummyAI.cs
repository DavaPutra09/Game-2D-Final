using System.Collections;
using JungleMathGame.Core;
using JungleMathGame.Player;
using JungleMathGame.UI;
using UnityEngine;

namespace JungleMathGame.Enemy
{
    /// <summary>
    /// Desert Mummy enemy AI for Stage 2: patrols ground/platforms without walking off ledges,
    /// chases T-Rex when spotted, performs melee/special attacks, reacts with Hit animation,
    /// displays a 4-bar HP indicator, and plays a 6-frame Death collapse when defeated.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer), typeof(BoxCollider2D))]
    public class MummyAI : MonoBehaviour, IDamageableEnemy
    {
        [Header("Health & Reward")]
        [SerializeField] private int maxHealth = 4;
        [SerializeField] private int scoreOnDefeat = 75;
        [SerializeField] private PlantHealthBar healthBar;

        [Header("Movement & Patrol")]
        [SerializeField] private float patrolSpeed = 2.0f;
        [SerializeField] private float chaseSpeed = 3.3f;
        [SerializeField] private float patrolRadius = 3.5f;
        [SerializeField] private LayerMask groundLayer;

        [Header("Detection & Attack")]
        [SerializeField] private float chaseRadius = 6.2f;
        [SerializeField] private float attackRange = 1.55f;
        [SerializeField] private float attackCooldown = 1.15f;
        [SerializeField] private Vector2 attackHitboxSize = new Vector2(1.3f, 1.4f);
        [SerializeField] private Vector2 attackHitboxOffset = new Vector2(0.85f, 1.0f);
        [SerializeField] private LayerMask playerLayer;

        private static readonly int HashIsMoving = Animator.StringToHash("IsMoving");
        private static readonly int HashAttack = Animator.StringToHash("Attack");
        private static readonly int HashSpecialAttack = Animator.StringToHash("SpecialAttack");
        private static readonly int HashHit = Animator.StringToHash("Hit");
        private static readonly int HashDeath = Animator.StringToHash("Death");

        private SpriteRenderer spriteRenderer;
        private Animator animator;
        private Collider2D[] colliders;
        private Transform playerTransform;

        private Vector3 spawnOrigin;
        private Vector3 baseScale;
        private int currentHealth;
        private bool facingRight = true;
        private float cooldownTimer;
        private float hitStunTimer;
        private float attackAnimTimer;
        private int attackCount;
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
            spawnOrigin = transform.position;
            PlayerController pc = FindFirstObjectByType<PlayerController>();
            if (pc != null)
            {
                playerTransform = pc.transform;
            }
        }

        public void PlaySpawnEffect()
        {
            StartCoroutine(RiseFromSandRoutine());
        }

        private IEnumerator RiseFromSandRoutine()
        {
            VfxHelper.SpawnDust(transform.position, 10);
            float dur = 0.32f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                float p = Mathf.Clamp01(t / dur);
                float yScale = Mathf.Lerp(0.15f, 1f, p);
                transform.localScale = new Vector3(baseScale.x, baseScale.y * yScale, baseScale.z);
                yield return null;
            }
            transform.localScale = baseScale;
        }

        private void Update()
        {
            if (IsDead)
            {
                return;
            }

            if (GameManager.Instance == null || GameManager.Instance.CurrentState != GameState.Playing)
            {
                if (animator != null) animator.SetBool(HashIsMoving, false);
                return;
            }

            if (cooldownTimer > 0f) cooldownTimer -= Time.deltaTime;
            if (hitStunTimer > 0f)
            {
                hitStunTimer -= Time.deltaTime;
                if (animator != null) animator.SetBool(HashIsMoving, false);
                return;
            }

            if (attackAnimTimer > 0f)
            {
                attackAnimTimer -= Time.deltaTime;
                if (animator != null) animator.SetBool(HashIsMoving, false);
                return;
            }

            if (playerTransform == null)
            {
                Patrol();
                return;
            }

            float dx = playerTransform.position.x - transform.position.x;
            float dy = Mathf.Abs(playerTransform.position.y - transform.position.y);
            float absDx = Mathf.Abs(dx);

            if (absDx <= attackRange && dy <= 1.8f)
            {
                SetFacing(dx >= 0f);
                if (animator != null) animator.SetBool(HashIsMoving, false);

                if (cooldownTimer <= 0f)
                {
                    PerformAttack();
                }
            }
            else if (absDx <= chaseRadius && dy <= 2.4f)
            {
                ChasePlayer(dx);
            }
            else
            {
                Patrol();
            }
        }

        private void Patrol()
        {
            float dir = facingRight ? 1f : -1f;
            if ((facingRight && transform.position.x >= spawnOrigin.x + patrolRadius)
                || (!facingRight && transform.position.x <= spawnOrigin.x - patrolRadius)
                || !HasGroundAhead(dir))
            {
                SetFacing(!facingRight);
                dir = -dir;
            }

            if (HasGroundAhead(dir))
            {
                transform.position += new Vector3(dir * patrolSpeed * Time.deltaTime, 0f, 0f);
                if (animator != null) animator.SetBool(HashIsMoving, true);
            }
            else
            {
                if (animator != null) animator.SetBool(HashIsMoving, false);
            }
        }

        private void ChasePlayer(float dx)
        {
            bool wantRight = dx >= 0f;
            SetFacing(wantRight);
            float dir = wantRight ? 1f : -1f;

            if (HasGroundAhead(dir))
            {
                transform.position += new Vector3(dir * chaseSpeed * Time.deltaTime, 0f, 0f);
                if (animator != null) animator.SetBool(HashIsMoving, true);
            }
            else
            {
                if (animator != null) animator.SetBool(HashIsMoving, false);
            }
        }

        private bool HasGroundAhead(float dir)
        {
            Vector2 probe = new Vector2(transform.position.x + dir * 0.65f, transform.position.y + 0.35f);
            return Physics2D.Raycast(probe, Vector2.down, 0.9f, groundLayer).collider != null;
        }

        private void PerformAttack()
        {
            cooldownTimer = attackCooldown;
            attackAnimTimer = 0.42f;
            attackCount++;

            if (animator != null)
            {
                bool useSpecial = (attackCount % 3 == 0);
                animator.SetTrigger(useSpecial ? HashSpecialAttack : HashAttack);
            }

            StartCoroutine(StrikeHitboxRoutine());
        }

        private IEnumerator StrikeHitboxRoutine()
        {
            yield return new WaitForSeconds(0.18f);
            if (IsDead || GameManager.Instance == null || GameManager.Instance.CurrentState != GameState.Playing)
            {
                yield break;
            }

            Vector2 center = GetAttackCenter();
            Collider2D hit = Physics2D.OverlapBox(center, attackHitboxSize, 0f, playerLayer);
            if (hit != null && hit.GetComponent<PlayerController>() != null)
            {
                GameManager.Instance.DamagePlayer(1, transform.position);
            }
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            if (IsDead || GameManager.Instance == null || GameManager.Instance.CurrentState != GameState.Playing)
            {
                return;
            }

            if (cooldownTimer <= 0f && other.GetComponent<PlayerController>() != null)
            {
                cooldownTimer = attackCooldown;
                GameManager.Instance.DamagePlayer(1, transform.position);
            }
        }

        public void TakeDamage(int amount)
        {
            if (IsDead)
            {
                return;
            }

            currentHealth = Mathf.Max(0, currentHealth - Mathf.Max(1, amount));
            if (healthBar != null)
            {
                healthBar.SetHealth(currentHealth, maxHealth);
            }

            if (currentHealth <= 0)
            {
                IsDead = true;
                if (healthBar != null) healthBar.gameObject.SetActive(false);
                if (animator != null)
                {
                    animator.SetBool(HashIsMoving, false);
                    animator.SetTrigger(HashDeath);
                }
                foreach (Collider2D c in colliders)
                {
                    if (c != null) c.enabled = false;
                }

                VfxHelper.SpawnEmbers(transform.position + new Vector3(0f, 1.0f, 0f), 0f,16);
                FloatingText.Spawn(transform.position + new Vector3(0f, 2.2f, 0f), $"+{scoreOnDefeat} Skor!", new Color(1f, 0.9f, 0.3f, 1f), 32);

                if (GameManager.Instance != null)
                {
                    GameManager.Instance.AddScore(scoreOnDefeat, $"Mummy kalah! +{scoreOnDefeat} Skor");
                }
                StartCoroutine(DeathFadeRoutine());
                return;
            }

            hitStunTimer = 0.22f;
            if (animator != null) animator.SetTrigger(HashHit);
            if (hitFlashCoroutine != null) StopCoroutine(hitFlashCoroutine);
            hitFlashCoroutine = StartCoroutine(HitFlashRoutine());
        }

        private IEnumerator HitFlashRoutine()
        {
            spriteRenderer.color = new Color(1f, 0.42f, 0.28f, 1f);
            yield return new WaitForSeconds(0.14f);
            spriteRenderer.color = Color.white;
            hitFlashCoroutine = null;
        }

        private IEnumerator DeathFadeRoutine()
        {
            yield return new WaitForSeconds(0.65f);
            float dur = 0.35f;
            float t = 0f;
            while (t < dur)
            {
                t += Time.deltaTime;
                spriteRenderer.color = new Color(1f, 1f, 1f, 1f - Mathf.Clamp01(t / dur));
                yield return null;
            }
            Destroy(gameObject);
        }

        private void SetFacing(bool right)
        {
            facingRight = right;
            if (spriteRenderer != null) spriteRenderer.flipX = !right;
        }

        private Vector2 GetAttackCenter()
        {
            float dir = facingRight ? 1f : -1f;
            return (Vector2)transform.position + new Vector2(attackHitboxOffset.x * dir, attackHitboxOffset.y);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.yellow;
            Gizmos.DrawWireSphere(transform.position, chaseRadius);
            Gizmos.color = Color.red;
            Gizmos.DrawWireCube(GetAttackCenter(), attackHitboxSize);
        }
    }
}
