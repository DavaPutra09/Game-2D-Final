using System.Collections;
using JungleMathGame.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace JungleMathGame.UI
{
    /// <summary>
    /// Controls HUD elements (3 Heart icons, Ammo, Hidden Key status, Stage, Score, Chest count)
    /// and Start / Game Over / Stage Clear / Victory overlays.
    /// </summary>
    public class UIManager : MonoBehaviour
    {
        [Header("HUD")]
        [SerializeField] private Image[] heartIcons = new Image[3];
        [SerializeField] private Sprite heartFullSprite;
        [SerializeField] private Sprite heartEmptySprite;
        [SerializeField] private Color heartFullColor = new Color(0.95f, 0.22f, 0.28f, 1f);
        [SerializeField] private Color heartEmptyColor = new Color(0.28f, 0.28f, 0.28f, 0.55f);
        [SerializeField] private Text stageText;
        [SerializeField] private Text scoreText;
        [SerializeField] private Text chestProgressText;
        [SerializeField] private Image ammoIcon;
        [SerializeField] private Text ammoText;
        [SerializeField] private Color ammoNormalColor = new Color(1f, 0.68f, 0.25f, 1f);
        [SerializeField] private Color ammoEmptyColor = new Color(1f, 0.34f, 0.34f, 1f);
        [SerializeField] private Image keyIcon;
        [SerializeField] private Text keyStatusText;
        [SerializeField] private Color keyMissingColor = new Color(0.65f, 0.68f, 0.65f, 0.8f);
        [SerializeField] private Color keyFoundColor = new Color(1f, 0.9f, 0.28f, 1f);
        [SerializeField] private Text toastText;

        [Header("Overlays")]
        [SerializeField] private GameObject startPanel;
        [SerializeField] private Button startButton;
        [SerializeField] private GameObject gameOverPanel;
        [SerializeField] private Text gameOverSummaryText;
        [SerializeField] private Button restartButton;
        [SerializeField] private GameObject victoryPanel;
        [SerializeField] private Text victoryTitleText;
        [SerializeField] private Text victorySummaryText;
        [SerializeField] private Button playAgainButton;
        [SerializeField] private Text playAgainButtonLabel;

        private Coroutine toastCoroutine;
        private Coroutine ammoBlinkCoroutine;
        private Coroutine keyBlinkCoroutine;
        private int lastHealth = -1;
        private int lastAmmo = -1;
        private bool lastHasKey;
        private bool victoryHasNextStage;

        private void Awake()
        {
            if (startButton != null)
            {
                startButton.onClick.AddListener(() => GameManager.Instance?.StartGame());
            }
            if (restartButton != null)
            {
                restartButton.onClick.AddListener(() => GameManager.Instance?.RetryCurrentStage());
            }
            if (playAgainButton != null)
            {
                playAgainButton.onClick.AddListener(OnVictoryActionClicked);
            }

            if (toastText != null)
            {
                toastText.gameObject.SetActive(false);
            }
        }

        private void OnVictoryActionClicked()
        {
            if (GameManager.Instance == null)
            {
                return;
            }

            if (victoryHasNextStage)
            {
                GameManager.Instance.LoadNextStage();
            }
            else
            {
                GameManager.Instance.RestartGame();
            }
        }

        private void Update()
        {
            if (GameManager.Instance == null || Keyboard.current == null)
            {
                return;
            }

            if (GameManager.Instance.CurrentState == GameState.Start)
            {
                if (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame)
                {
                    GameManager.Instance.StartGame();
                }
            }
            else if (GameManager.Instance.CurrentState == GameState.GameOver)
            {
                if (Keyboard.current.rKey.wasPressedThisFrame)
                {
                    GameManager.Instance.RetryCurrentStage();
                }
            }
            else if (GameManager.Instance.CurrentState == GameState.Victory)
            {
                if (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.spaceKey.wasPressedThisFrame)
                {
                    OnVictoryActionClicked();
                }
                else if (Keyboard.current.rKey.wasPressedThisFrame)
                {
                    GameManager.Instance.RestartGame();
                }
            }
        }

        public void UpdateHUD(
            int currentHealth,
            int maxHealth,
            int score,
            int openedChests,
            int totalChests,
            int currentAmmo = 0,
            bool hasKey = false,
            int stageNumber = 1)
        {
            for (int i = 0; i < heartIcons.Length; i++)
            {
                if (heartIcons[i] == null)
                {
                    continue;
                }

                bool active = i < currentHealth;
                if (heartFullSprite != null && heartEmptySprite != null)
                {
                    heartIcons[i].sprite = active ? heartFullSprite : heartEmptySprite;
                    heartIcons[i].color = active ? Color.white : new Color(1f, 1f, 1f, 0.45f);
                }
                else
                {
                    heartIcons[i].color = active ? heartFullColor : heartEmptyColor;
                }
            }

            if (stageText != null)
            {
                stageText.text = $"Stage {stageNumber}";
            }

            if (scoreText != null)
            {
                scoreText.text = $"Skor: {score}";
            }

            if (chestProgressText != null)
            {
                chestProgressText.text = $"Peti: {openedChests}/{totalChests}";
            }

            if (ammoText != null)
            {
                ammoText.text = $"Peluru: {currentAmmo}";
                ammoText.color = currentAmmo > 0 ? ammoNormalColor : ammoEmptyColor;
                if (lastAmmo != -1 && currentAmmo != lastAmmo)
                {
                    StartCoroutine(PunchTransform(ammoText.rectTransform));
                }
            }

            if (ammoIcon != null)
            {
                ammoIcon.color = currentAmmo > 0 ? Color.white : new Color(1f, 0.45f, 0.45f, 0.65f);
            }

            if (keyStatusText != null)
            {
                keyStatusText.text = hasKey ? "Kunci: 1/1" : "Kunci: 0/1";
                keyStatusText.color = hasKey ? keyFoundColor : keyMissingColor;
                if (!lastHasKey && hasKey)
                {
                    StartCoroutine(PunchTransform(keyStatusText.rectTransform));
                }
            }

            if (keyIcon != null)
            {
                keyIcon.color = hasKey ? Color.white : new Color(0.55f, 0.55f, 0.55f, 0.45f);
                if (!lastHasKey && hasKey)
                {
                    StartCoroutine(PunchTransform(keyIcon.rectTransform));
                }
            }

            if (lastHealth != -1 && currentHealth < lastHealth && currentHealth >= 0 && currentHealth < heartIcons.Length && heartIcons[currentHealth] != null)
            {
                StartCoroutine(PunchTransform(heartIcons[currentHealth].rectTransform));
            }

            lastHealth = currentHealth;
            lastAmmo = currentAmmo;
            lastHasKey = hasKey;
        }

        public void TriggerEmptyAmmoFeedback()
        {
            if (ammoText == null)
            {
                return;
            }

            if (ammoBlinkCoroutine != null)
            {
                StopCoroutine(ammoBlinkCoroutine);
            }
            ammoBlinkCoroutine = StartCoroutine(BlinkWarningRoutine(ammoText, ammoIcon, ammoEmptyColor, () => ammoBlinkCoroutine = null));
        }

        public void TriggerMissingKeyFeedback()
        {
            if (keyStatusText == null)
            {
                return;
            }

            if (keyBlinkCoroutine != null)
            {
                StopCoroutine(keyBlinkCoroutine);
            }
            keyBlinkCoroutine = StartCoroutine(BlinkWarningRoutine(keyStatusText, keyIcon, new Color(1f, 0.34f, 0.34f, 1f), () => keyBlinkCoroutine = null));
        }

        private IEnumerator BlinkWarningRoutine(Text targetText, Image targetIcon, Color alertColor, System.Action onDone)
        {
            Color origText = targetText.color;
            Color origIcon = targetIcon != null ? targetIcon.color : Color.white;

            for (int i = 0; i < 4; i++)
            {
                targetText.color = Color.white;
                if (targetIcon != null) targetIcon.color = alertColor;
                yield return new WaitForSecondsRealtime(0.08f);
                targetText.color = alertColor;
                if (targetIcon != null) targetIcon.color = new Color(1f, 0.45f, 0.45f, 0.4f);
                yield return new WaitForSecondsRealtime(0.08f);
            }

            targetText.color = origText;
            if (targetIcon != null) targetIcon.color = origIcon;
            onDone?.Invoke();
        }

        private IEnumerator PunchTransform(RectTransform target)
        {
            if (target == null) yield break;
            target.localScale = new Vector3(1.26f, 1.26f, 1f);
            float t = 0f;
            while (t < 0.18f)
            {
                t += Time.unscaledDeltaTime;
                float s = Mathf.Lerp(1.26f, 1f, Mathf.Clamp01(t / 0.18f));
                target.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            target.localScale = Vector3.one;
        }

        public void ShowStartScreen()
        {
            HideAllOverlays();
            if (startPanel != null)
            {
                startPanel.SetActive(true);
            }
        }

        public void ShowGameOverScreen(int finalScore, int openedChests, int totalChests, string reason, bool hasKey = false, int stageNumber = 1)
        {
            HideAllOverlays();
            if (gameOverPanel != null)
            {
                gameOverPanel.SetActive(true);
            }
            if (gameOverSummaryText != null)
            {
                string keyInfo = hasKey ? "1/1" : "0/1";
                gameOverSummaryText.text = $"{reason}\nStage {stageNumber}   |   Skor Akhir: {finalScore}   |   Peti: {openedChests}/{totalChests}   |   Kunci: {keyInfo}";
            }
        }

        public void ShowVictoryScreen(int finalScore, int openedChests, int totalChests, int stageNumber = 1, bool hasNextStage = false)
        {
            HideAllOverlays();
            victoryHasNextStage = hasNextStage;

            if (victoryPanel != null)
            {
                victoryPanel.SetActive(true);
            }
            if (victoryTitleText != null)
            {
                victoryTitleText.text = hasNextStage ? $"STAGE {stageNumber} SELESAI!" : "VICTORY! SEMUA STAGE TAMAT!";
            }
            if (victorySummaryText != null)
            {
                string subtitle = hasNextStage
                    ? $"Kunci Stage {stageNumber} berhasil membuka goa menuju Stage {stageNumber + 1}!"
                    : "Hebat! Seluruh stage hutan berhasil ditaklukkan!";
                victorySummaryText.text = $"{subtitle}\nTotal Skor: {finalScore}   |   Peti Terbuka: {openedChests}/{totalChests}";
            }
            if (playAgainButtonLabel != null)
            {
                playAgainButtonLabel.text = hasNextStage ? $"LANJUT STAGE {stageNumber + 1}" : "MAIN LAGI";
            }
        }

        public void HideAllOverlays()
        {
            if (startPanel != null) startPanel.SetActive(false);
            if (gameOverPanel != null) gameOverPanel.SetActive(false);
            if (victoryPanel != null) victoryPanel.SetActive(false);
        }

        public void ShowToast(string message, float duration)
        {
            if (toastText == null)
            {
                return;
            }

            if (toastCoroutine != null)
            {
                StopCoroutine(toastCoroutine);
            }
            toastCoroutine = StartCoroutine(ToastRoutine(message, duration));
        }

        private IEnumerator ToastRoutine(string message, float duration)
        {
            toastText.text = message;
            toastText.gameObject.SetActive(true);
            yield return new WaitForSecondsRealtime(duration);
            toastText.gameObject.SetActive(false);
            toastCoroutine = null;
        }
    }
}
