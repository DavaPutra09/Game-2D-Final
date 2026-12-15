using System.Collections;
using JungleMathGame.Core;
using JungleMathGame.Enemy;
using JungleMathGame.Level;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JungleMathGame.Player
{
    /// <summary>
    /// 2D platformer controller for T-Rex featuring smooth acceleration/deceleration,
    /// squash-and-stretch visual animation juice, dust/ember VFX, Mario-style jump arc,
    /// bottom-anchored ducking, and flamethrower attacks.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
    public class PlayerController : MonoBehaviour
    {
        [Header("Movement")]
        [SerializeField] private float walkSpeed = 5.8f;
        [SerializeField] private float runSpeed = 8.4f;
        [SerializeField] private float duckSpeed = 1.9f;
        [SerializeField] private float groundAccel = 52f;
        [SerializeField] private float groundDecel = 62f;
        [SerializeField] private float airAccel = 36f;
        [SerializeField] private float airDecel = 26f;
        [SerializeField] private float jumpForce = 14.0f;
        [SerializeField] private float coyoteTime = 0.12f;
        [SerializeField] private float jumpBufferTime = 0.12f;

        [Header("Jump Arc Gravity")]
        [SerializeField] private float baseGravityScale = 2.8f;
        [SerializeField] private float fallGravityMultiplier = 1.45f;
        [SerializeField] private float lowJumpGravityMultiplier = 1.75f;
        [SerializeField] private float maxFallSpeed = -18f;

        [Header("Visual Juice")]
        [SerializeField] private Transform visualTransform;
        [SerializeField] private float squashReturnSpeed = 12f;
        [SerializeField] private float runDustInterval = 0.22f;

        [Header("Ducking")]
        [SerializeField, Range(0.4f, 0.85f)] private float duckHeightRatio = 0.58f;

        [Header("Ground Check")]
        [SerializeField] private Transform groundCheck;
        [SerializeField] private Vector2 groundCheckSize = new Vector2(0.85f, 0.16f);
        [SerializeField] private LayerMask groundLayer;

        [Header("Flamethrower Attack")]
        [SerializeField] private FlameProjectile flameProjectilePrefab;
        [SerializeField] private Transform muzzlePoint;
        [SerializeField] private Vector2 muzzleLocalOffset = new Vector2(2.41f, 2.54f);
        [SerializeField] private float attackCooldown = 0.38f;
        [SerializeField] private float muzzleSpawnDelay = 0.05f;

        [Header("Combat & Survival")]
        [SerializeField] private float invincibilityDuration = 1.5f;
        [SerializeField] private float knockbackForceX = 6.5f;
        [SerializeField] private float knockbackForceY = 7.5f;
        [SerializeField] private float knockbackLockTime = 0.25f;
        [SerializeField] private float fallDeathY = -8.5f;

        [Header("Map Horizontal Bounds")]
        [SerializeField] private float minX = -5f;
        [SerializeField] private float maxX = 144.5f;

        private static readonly int HashSpeed = Animator.StringToHash("Speed");
        private static readonly int HashVerticalSpeed = Animator.StringToHash("VerticalSpeed");
        private static readonly int HashIsRunning = Animator.StringToHash("IsRunning");
        private static readonly int HashIsGrounded = Animator.StringToHash("IsGrounded");
        private static readonly int HashIsDucking = Animator.StringToHash("IsDucking");
        private static readonly int HashAttack = Animator.StringToHash("Attack");
        private static readonly int HashGetHit = Animator.StringToHash("GetHit");
        private static readonly int HashIsVictorious = Animator.StringToHash("IsVictorious");

        private Rigidbody2D rb;
        private BoxCollider2D bodyCollider;
        private SpriteRenderer spriteRenderer;
        private Animator animator;

        private Vector2 standingColliderSize;
        private Vector2 standingColliderOffset;
        private bool facingRight = true;
        private bool isGrounded;
        private bool wasGrounded;
        private bool isDucking;
        private bool isVictorious;
        private float coyoteCounter;
        private float jumpBufferCounter;
        private float knockbackTimer;
        private float attackCooldownTimer;
        private float runDustTimer;
        private Vector3 lastCheckpointPosition;
        private Vector3 currentVisualScale = Vector3.one;
        private Coroutine invincibilityCoroutine;

        public bool IsInvincible { get; private set; }
        public bool IsDucking => isDucking;
        public bool IsGrounded => isGrounded;
        public bool IsFacingRight => facingRight;
        public float VerticalVelocity => rb != null ? rb.linearVelocity.y : 0f;

        private void Awake()
        {
            rb = GetComponent<Rigidbody2D>();
            bodyCollider = GetComponent<BoxCollider2D>();
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            animator = GetComponentInChildren<Animator>();

            if (visualTransform == null && spriteRenderer != null && spriteRenderer.transform != transform)
            {
                visualTransform = spriteRenderer.transform;
            }

            rb.gravityScale = baseGravityScale;
            standingColliderSize = bodyCollider.size;
            standingColliderOffset = bodyCollider.offset;
            lastCheckpointPosition = transform.position;

            UpdateMuzzlePosition();
        }

        private void Update()
        {
            if (GameManager.Instance == null)
            {
                return;
            }

            if (GameManager.Instance.CurrentState != GameState.Playing)
            {
                if (GameManager.Instance.CurrentState == GameState.Victory && animator != null)
                {
                    animator.SetBool(HashIsVictorious, true);
                    animator.SetFloat(HashSpeed, 0f);
                    animator.SetFloat(HashVerticalSpeed, 0f);
                }
                UpdateVisualJuice();
                return;
            }

            if (transform.position.y < fallDeathY)
            {
                GameManager.Instance.HandlePitFall();
                return;
            }

            if (attackCooldownTimer > 0f)
            {
                attackCooldownTimer -= Time.deltaTime;
            }

            CheckGrounded();
            UpdateCheckpoint();
            ReadInputAndMove();
            ApplyJumpGravityArc();
            HandleAttackInput();
            ClampHorizontalPosition();
            UpdateAnimator();
            UpdateVisualJuice();
        }

        private void CheckGrounded()
        {
            wasGrounded = isGrounded;
            Vector2 checkPos = groundCheck != null
                ? (Vector2)groundCheck.position
                : new Vector2(transform.position.x, bodyCollider.bounds.min.y);

            isGrounded = Physics2D.OverlapBox(checkPos, groundCheckSize, 0f, groundLayer) != null;

            if (isGrounded && !wasGrounded && rb.linearVelocity.y <= 0.1f)
            {
                // Landing squash & dust puff
                ApplySquashStretch(1.18f, 0.82f);
                VfxHelper.SpawnDust(checkPos, 6);
            }

            if (isGrounded)
            {
                coyoteCounter = coyoteTime;
            }
            else
            {
                coyoteCounter -= Time.deltaTime;
            }
        }

        private void ReadInputAndMove()
        {
            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                return;
            }

            if (knockbackTimer > 0f)
            {
                knockbackTimer -= Time.deltaTime;
                return;
            }

            float moveInput = 0f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed)
            {
                moveInput -= 1f;
            }
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed)
            {
                moveInput += 1f;
            }

            bool wantDuck = isGrounded && (kb.sKey.isPressed || kb.downArrowKey.isPressed);
            if (wantDuck)
            {
                SetDucking(true);
            }
            else if (isDucking && CanStandUp())
            {
                SetDucking(false);
            }

            bool jumpJustPressed = kb.spaceKey.wasPressedThisFrame
                                   || kb.wKey.wasPressedThisFrame
                                   || kb.upArrowKey.wasPressedThisFrame;

            if (jumpJustPressed)
            {
                jumpBufferCounter = jumpBufferTime;
            }
            else
            {
                jumpBufferCounter -= Time.deltaTime;
            }

            bool sprintHeld = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            float maxSpeed = isDucking ? duckSpeed : (sprintHeld ? runSpeed : walkSpeed);
            float desiredVx = moveInput * maxSpeed;

            float rate = isGrounded
                ? (Mathf.Abs(desiredVx) > 0.05f ? groundAccel : groundDecel)
                : (Mathf.Abs(desiredVx) > 0.05f ? airAccel : airDecel);

            float nextVx = Mathf.MoveTowards(rb.linearVelocity.x, desiredVx, rate * Time.deltaTime);
            rb.linearVelocity = new Vector2(nextVx, rb.linearVelocity.y);

            if (moveInput > 0.01f && !facingRight)
            {
                Flip(true);
            }
            else if (moveInput < -0.01f && facingRight)
            {
                Flip(false);
            }

            // Footstep dust when moving briskly on ground
            if (isGrounded && !isDucking && Mathf.Abs(nextVx) > walkSpeed * 0.7f)
            {
                runDustTimer -= Time.deltaTime;
                if (runDustTimer <= 0f)
                {
                    runDustTimer = sprintHeld ? runDustInterval * 0.65f : runDustInterval;
                    Vector3 footPos = groundCheck != null ? groundCheck.position : transform.position;
                    VfxHelper.SpawnDust(footPos, 3);
                }
            }

            if (jumpBufferCounter > 0f && coyoteCounter > 0f && !isDucking)
            {
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, jumpForce);
                jumpBufferCounter = 0f;
                coyoteCounter = 0f;
                isGrounded = false;
                ApplySquashStretch(0.84f, 1.18f);
                VfxHelper.SpawnDust(groundCheck != null ? groundCheck.position : transform.position, 6);
            }
        }

        private void ApplyJumpGravityArc()
        {
            Keyboard kb = Keyboard.current;
            bool jumpHeld = kb != null && (kb.spaceKey.isPressed || kb.wKey.isPressed || kb.upArrowKey.isPressed);

            if (rb.linearVelocity.y < -0.1f)
            {
                rb.gravityScale = baseGravityScale * fallGravityMultiplier;
            }
            else if (rb.linearVelocity.y > 0.1f && !jumpHeld)
            {
                rb.gravityScale = baseGravityScale * lowJumpGravityMultiplier;
            }
            else
            {
                rb.gravityScale = baseGravityScale;
            }

            if (rb.linearVelocity.y < maxFallSpeed)
            {
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, maxFallSpeed);
            }
        }

        private void HandleAttackInput()
        {
            Keyboard kb = Keyboard.current;
            Mouse mouse = Mouse.current;

            bool attackPressed = (kb != null && (kb.fKey.wasPressedThisFrame
                                                || kb.jKey.wasPressedThisFrame
                                                || kb.kKey.wasPressedThisFrame
                                                || kb.xKey.wasPressedThisFrame))
                                 || (mouse != null && mouse.leftButton.wasPressedThisFrame);

            if (!attackPressed || attackCooldownTimer > 0f || knockbackTimer > 0f)
            {
                return;
            }

            if (isDucking)
            {
                if (!CanStandUp())
                {
                    return;
                }
                SetDucking(false);
            }

            if (!GameManager.Instance.TryConsumeAmmo(1))
            {
                attackCooldownTimer = 0.25f;
                return;
            }

            attackCooldownTimer = attackCooldown;
            ApplySquashStretch(0.9f, 1.08f);

            // Slight midair hang when firing while falling so jump-shooting feels crisp
            if (!isGrounded && rb.linearVelocity.y < 0f)
            {
                rb.linearVelocity = new Vector2(rb.linearVelocity.x, rb.linearVelocity.y * 0.45f);
            }

            if (animator != null)
            {
                animator.ResetTrigger(HashAttack);
                animator.SetTrigger(HashAttack);
            }

            StartCoroutine(SpawnFlameAfterDelay(facingRight ? 1f : -1f));
        }

        private IEnumerator SpawnFlameAfterDelay(float dir)
        {
            yield return new WaitForSeconds(muzzleSpawnDelay);

            if (GameManager.Instance == null || GameManager.Instance.CurrentState != GameState.Playing)
            {
                yield break;
            }

            if (flameProjectilePrefab == null)
            {
                flameProjectilePrefab = Resources.Load<FlameProjectile>("FlameProjectile");
            }

            if (flameProjectilePrefab == null)
            {
                Debug.LogWarning("[PlayerController] FlameProjectile prefab not assigned!");
                yield break;
            }

            Vector3 spawnPos = muzzlePoint != null
                ? muzzlePoint.position
                : transform.position + new Vector3(dir * 1.15f, 1.3f, 0f);

            // Prevent spawning past a plant standing right in front of T-Rex
            Vector2 bodyCenter = bodyCollider != null ? bodyCollider.bounds.center : (Vector2)transform.position + new Vector2(0f, 1.0f);
            float forwardReach = Mathf.Abs(spawnPos.x - bodyCenter.x);
            if (forwardReach > 0.05f)
            {
                RaycastHit2D[] nearHits = Physics2D.BoxCastAll(bodyCenter, new Vector2(0.4f, 0.9f), 0f, Vector2.right * dir, forwardReach);
                for (int i = 0; i < nearHits.Length; i++)
                {
                    IDamageableEnemy enemy = nearHits[i].collider.GetComponent<IDamageableEnemy>()
                                             ?? nearHits[i].collider.GetComponentInParent<IDamageableEnemy>();
                    if (enemy != null && !enemy.IsDead)
                    {
                        spawnPos.x = Mathf.Lerp(bodyCenter.x, nearHits[i].point.x, 0.5f);
                        break;
                    }
                }
            }

            FlameProjectile proj = Instantiate(flameProjectilePrefab, spawnPos, Quaternion.identity);
            proj.Launch(dir, groundLayer);
            VfxHelper.SpawnEmbers(spawnPos, dir, 8);
            CameraFollow2D.Instance?.Shake(0.05f, 0.08f);
        }

        private void SetDucking(bool duck)
        {
            if (isDucking == duck)
            {
                return;
            }

            isDucking = duck;
            if (duck)
            {
                float reducedHeight = standingColliderSize.y * duckHeightRatio;
                float bottomY = standingColliderOffset.y - standingColliderSize.y * 0.5f;
                bodyCollider.size = new Vector2(standingColliderSize.x, reducedHeight);
                bodyCollider.offset = new Vector2(standingColliderOffset.x, bottomY + reducedHeight * 0.5f);
                ApplySquashStretch(1.1f, 0.9f);
            }
            else
            {
                bodyCollider.size = standingColliderSize;
                bodyCollider.offset = standingColliderOffset;
                ApplySquashStretch(0.94f, 1.08f);
            }
        }

        private bool CanStandUp()
        {
            float reducedHeight = standingColliderSize.y * duckHeightRatio;
            float extraHeight = standingColliderSize.y - reducedHeight;
            if (extraHeight <= 0.05f)
            {
                return true;
            }

            Vector2 worldScale = new Vector2(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.y));
            float checkWidth = standingColliderSize.x * worldScale.x * 0.8f;
            float checkHeight = extraHeight * worldScale.y * 0.85f;
            float checkCenterY = bodyCollider.bounds.max.y + checkHeight * 0.5f + 0.02f;

            return Physics2D.OverlapBox(new Vector2(bodyCollider.bounds.center.x, checkCenterY), new Vector2(checkWidth, checkHeight), 0f, groundLayer) == null;
        }

        private void Flip(bool faceRight)
        {
            facingRight = faceRight;
            if (spriteRenderer != null)
            {
                spriteRenderer.flipX = !faceRight;
            }
            UpdateMuzzlePosition();
        }

        private void UpdateMuzzlePosition()
        {
            if (muzzlePoint != null)
            {
                float x = facingRight ? Mathf.Abs(muzzleLocalOffset.x) : -Mathf.Abs(muzzleLocalOffset.x);
                muzzlePoint.localPosition = new Vector3(x, muzzleLocalOffset.y, 0f);
            }
        }

        private void ClampHorizontalPosition()
        {
            Vector3 pos = transform.position;
            if (pos.x < minX)
            {
                pos.x = minX;
                transform.position = pos;
                if (rb.linearVelocity.x < 0f)
                {
                    rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                }
            }
            else if (pos.x > maxX)
            {
                pos.x = maxX;
                transform.position = pos;
                if (rb.linearVelocity.x > 0f)
                {
                    rb.linearVelocity = new Vector2(0f, rb.linearVelocity.y);
                }
            }
        }

        private void UpdateAnimator()
        {
            if (animator == null)
            {
                return;
            }

            float absVx = Mathf.Abs(rb.linearVelocity.x);
            bool isRunning = absVx > walkSpeed + 0.5f;

            animator.SetFloat(HashSpeed, absVx);
            animator.SetFloat(HashVerticalSpeed, rb.linearVelocity.y);
            animator.SetBool(HashIsRunning, isRunning);
            animator.SetBool(HashIsGrounded, isGrounded);
            animator.SetBool(HashIsDucking, isDucking);
            animator.SetBool(HashIsVictorious, isVictorious);
        }

        private void ApplySquashStretch(float scaleX, float scaleY)
        {
            currentVisualScale = new Vector3(scaleX, scaleY, 1f);
        }

        private void UpdateVisualJuice()
        {
            if (visualTransform == null)
            {
                return;
            }

            Vector3 targetScale = Vector3.one;
            if (isGrounded && !isDucking && Mathf.Abs(rb.linearVelocity.x) < 0.15f)
            {
                // Subtle breathing pulse when standing idle so dino feels alive
                float breath = Mathf.Sin(Time.time * 3.4f) * 0.025f;
                targetScale = new Vector3(1f - breath * 0.6f, 1f + breath, 1f);
            }

            currentVisualScale = Vector3.Lerp(currentVisualScale, targetScale, Time.unscaledDeltaTime * squashReturnSpeed);
            visualTransform.localScale = currentVisualScale;
        }

        private void UpdateCheckpoint()
        {
            if (!isGrounded || isDucking || Mathf.Abs(rb.linearVelocity.y) > 0.05f)
            {
                return;
            }

            if (transform.position.y < -3.2f || transform.position.y > -1.8f)
            {
                return;
            }

            float x = transform.position.x;
            float rayY = transform.position.y + 0.5f;
            RaycastHit2D hitCenter = Physics2D.Raycast(new Vector2(x, rayY), Vector2.down, 1.5f, groundLayer);
            RaycastHit2D hitLeft = Physics2D.Raycast(new Vector2(x - 1.2f, rayY), Vector2.down, 1.5f, groundLayer);
            RaycastHit2D hitRight = Physics2D.Raycast(new Vector2(x + 1.2f, rayY), Vector2.down, 1.5f, groundLayer);

            if (hitCenter.collider == null || hitLeft.collider == null || hitRight.collider == null)
            {
                return;
            }

            if (Mathf.Abs(hitLeft.point.y - hitCenter.point.y) <= 0.1f
                && Mathf.Abs(hitRight.point.y - hitCenter.point.y) <= 0.1f)
            {
                lastCheckpointPosition = new Vector3(x, hitCenter.point.y + 0.05f, transform.position.z);
            }
        }

        public void RespawnAtCheckpoint()
        {
            if (isDucking && CanStandUp())
            {
                SetDucking(false);
            }

            rb.linearVelocity = Vector2.zero;
            knockbackTimer = 0f;
            transform.position = lastCheckpointPosition;

            VfxHelper.SpawnDust(lastCheckpointPosition, 12);
            CameraFollow2D.Instance?.Shake(0.14f, 0.18f);
            if (CameraFollow2D.Instance != null && Vector2.Distance(CameraFollow2D.Instance.transform.position, lastCheckpointPosition) > 12f)
            {
                CameraFollow2D.Instance.SnapToTarget();
            }

            if (invincibilityCoroutine != null)
            {
                StopCoroutine(invincibilityCoroutine);
            }
            invincibilityCoroutine = StartCoroutine(InvincibilityRoutine());
        }

        public void TakeHit(Vector2 sourcePosition, bool applyKnockback)
        {
            ApplySquashStretch(1.2f, 0.8f);
            CameraFollow2D.Instance?.Shake(0.16f, 0.2f);

            if (animator != null)
            {
                animator.SetTrigger(HashGetHit);
            }

            if (applyKnockback)
            {
                float dir = transform.position.x >= sourcePosition.x ? 1f : -1f;
                rb.linearVelocity = new Vector2(dir * knockbackForceX, knockbackForceY);
                knockbackTimer = knockbackLockTime;
                if (isDucking && CanStandUp())
                {
                    SetDucking(false);
                }
            }

            if (invincibilityCoroutine != null)
            {
                StopCoroutine(invincibilityCoroutine);
            }
            invincibilityCoroutine = StartCoroutine(InvincibilityRoutine());
        }

        private IEnumerator InvincibilityRoutine()
        {
            IsInvincible = true;
            float elapsed = 0f;
            const float blinkInterval = 0.1f;

            while (elapsed < invincibilityDuration)
            {
                if (spriteRenderer != null) spriteRenderer.color = new Color(1f, 0.65f, 0.65f, 0.35f);
                yield return new WaitForSeconds(blinkInterval);
                if (spriteRenderer != null) spriteRenderer.color = Color.white;
                yield return new WaitForSeconds(blinkInterval);
                elapsed += blinkInterval * 2f;
            }

            if (spriteRenderer != null) spriteRenderer.color = Color.white;
            IsInvincible = false;
            invincibilityCoroutine = null;
        }

        public void PlayVictory(Vector3? cavePosition = null)
        {
            if (isDucking && CanStandUp())
            {
                SetDucking(false);
            }
            rb.linearVelocity = Vector2.zero;
            rb.gravityScale = 0f;
            if (spriteRenderer != null) spriteRenderer.color = Color.white;

            if (cavePosition.HasValue)
            {
                StartCoroutine(EnterCaveAndCelebrateRoutine(cavePosition.Value.x));
            }
            else
            {
                StartVictoryCelebration();
            }
        }

        private IEnumerator EnterCaveAndCelebrateRoutine(float targetX)
        {
            float dir = targetX >= transform.position.x ? 1f : -1f;
            Flip(dir >= 0f);

            if (animator != null)
            {
                animator.SetBool(HashIsGrounded, true);
                animator.SetBool(HashIsRunning, false);
                animator.SetFloat(HashVerticalSpeed, 0f);
                animator.SetFloat(HashSpeed, walkSpeed);
            }

            float elapsed = 0f;
            while (Mathf.Abs(transform.position.x - targetX) > 0.08f && elapsed < 0.55f)
            {
                elapsed += Time.deltaTime;
                float nextX = Mathf.MoveTowards(transform.position.x, targetX, walkSpeed * Time.deltaTime);
                float nextY = Mathf.MoveTowards(transform.position.y, -2.5f, 6f * Time.deltaTime);
                transform.position = new Vector3(nextX, nextY, transform.position.z);
                yield return null;
            }

            StartVictoryCelebration();
        }

        private void StartVictoryCelebration()
        {
            isVictorious = true;
            VfxHelper.SpawnSparkles(transform.position + new Vector3(0f, 1.8f, 0f), 18);

            if (animator != null)
            {
                animator.SetBool(HashIsVictorious, true);
                animator.SetFloat(HashSpeed, 0f);
                animator.SetFloat(HashVerticalSpeed, 0f);
                animator.SetBool(HashIsGrounded, true);
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (groundCheck != null)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawWireCube(groundCheck.position, groundCheckSize);
            }
            if (muzzlePoint != null)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawWireSphere(muzzlePoint.position, 0.18f);
            }
        }
    }
}
