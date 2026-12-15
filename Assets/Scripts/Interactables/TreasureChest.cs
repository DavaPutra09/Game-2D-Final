using System.Collections;
using JungleMathGame.Core;
using JungleMathGame.Player;
using JungleMathGame.UI;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JungleMathGame.Interactables
{
    /// <summary>
    /// Treasure chest collectible with floating bob, proximity pulse, sparkle burst on open,
    /// and math quiz trigger.
    /// </summary>
    [RequireComponent(typeof(Collider2D), typeof(SpriteRenderer))]
    public class TreasureChest : MonoBehaviour
    {
        [Header("Visual Feedback")]
        [SerializeField] private Color closedColor = Color.white;
        [SerializeField] private Color openedColor = new Color(0.75f, 0.75f, 0.75f, 0.65f);
        [SerializeField] private float bobAmplitude = 0.08f;
        [SerializeField] private float bobSpeed = 2.6f;
        [SerializeField] private GameObject interactPrompt;

        public bool IsOpened { get; private set; }
        public bool ContainsKey { get; private set; }
        public bool ContainsHealthCashback { get; private set; }

        private SpriteRenderer spriteRenderer;
        private Vector3 basePosition;
        private Vector3 baseScale;
        private bool playerInRange;
        private float retryCooldown;

        private void Awake()
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            basePosition = transform.position;
            baseScale = transform.localScale;
            spriteRenderer.color = closedColor;

            if (interactPrompt != null)
            {
                interactPrompt.SetActive(false);
            }
        }

        private void Update()
        {
            if (retryCooldown > 0f)
            {
                retryCooldown -= Time.deltaTime;
            }

            if (!IsOpened)
            {
                float offsetY = Mathf.Sin(Time.time * bobSpeed) * bobAmplitude;
                transform.position = basePosition + new Vector3(0f, offsetY, 0f);
                float pulse = playerInRange ? 1f + Mathf.Sin(Time.time * 6f) * 0.05f : 1f;
                transform.localScale = baseScale * pulse;
            }

            if (GameManager.Instance == null || GameManager.Instance.CurrentState != GameState.Playing)
            {
                return;
            }

            if (playerInRange && !IsOpened && Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame)
            {
                GameManager.Instance.OpenChestQuiz(this);
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other.GetComponent<PlayerController>() == null)
            {
                return;
            }

            playerInRange = true;
            UpdatePromptVisibility();

            if (!IsOpened && retryCooldown <= 0f && GameManager.Instance != null)
            {
                GameManager.Instance.OpenChestQuiz(this);
            }
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            if (other.GetComponent<PlayerController>() == null)
            {
                return;
            }

            playerInRange = false;
            UpdatePromptVisibility();
        }

        /// <summary>
        /// Marks the chest as permanently opened after a correct math quiz answer.
        /// </summary>
        public void SetContainsKey(bool hasKey)
        {
            ContainsKey = hasKey;
        }

        public void SetContainsHealthCashback(bool hasHealthCashback)
        {
            ContainsHealthCashback = hasHealthCashback;
        }

        public void MarkOpened()
        {
            IsOpened = true;
            transform.position = basePosition;
            spriteRenderer.color = openedColor;
            UpdatePromptVisibility();
            int sparkleCount = (ContainsKey || ContainsHealthCashback) ? 24 : 14;
            VfxHelper.SpawnSparkles(basePosition + new Vector3(0f, 0.5f, 0f), sparkleCount);

            string msg;
            Color msgColor;
            int fontSize;
            if (ContainsKey)
            {
                msg = "KUNCI STAGE DITEMUKAN!";
                msgColor = new Color(1f, 0.96f, 0.35f, 1f);
                fontSize = 32;
            }
            else if (ContainsHealthCashback)
            {
                msg = "CASHBACK +1 HP!  +100 Skor  +3 Peluru!";
                msgColor = new Color(1f, 0.48f, 0.64f, 1f);
                fontSize = 30;
            }
            else
            {
                msg = "+100 Skor  +3 Peluru!";
                msgColor = new Color(0.75f, 1f, 0.65f, 1f);
                fontSize = 28;
            }

            FloatingText.Spawn(basePosition + new Vector3(0f, 1.35f, 0f), msg, msgColor, fontSize);
            StartCoroutine(OpenPopRoutine());
        }

        private IEnumerator OpenPopRoutine()
        {
            Vector3 popScale = baseScale * 1.28f;
            Vector3 endScale = baseScale * 1.05f;
            float t = 0f;
            while (t < 0.22f)
            {
                t += Time.unscaledDeltaTime;
                transform.localScale = Vector3.Lerp(popScale, endScale, Mathf.Clamp01(t / 0.22f));
                yield return null;
            }
            transform.localScale = endScale;
        }

        /// <summary>
        /// Prevents instant re-triggering on the exact frame after a wrong answer.
        /// </summary>
        public void SetRetryCooldown(float seconds)
        {
            retryCooldown = seconds;
        }

        private void UpdatePromptVisibility()
        {
            if (interactPrompt != null)
            {
                interactPrompt.SetActive(playerInRange && !IsOpened);
            }
        }
    }
}
