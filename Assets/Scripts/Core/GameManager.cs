using System.Collections;
using System.Collections.Generic;
using JungleMathGame.Interactables;
using JungleMathGame.Player;
using JungleMathGame.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

namespace JungleMathGame.Core
{
    /// <summary>
    /// Persists cumulative score across stage transitions within a single run.
    /// </summary>
    public static class GameSessionData
    {
        public static int CarriedScore;
        public static int CarriedAmmo;
        public static bool IsAdvancingStage;

        public static void Reset()
        {
            CarriedScore = 0;
            CarriedAmmo = 0;
            IsAdvancingStage = false;
        }
    }

    /// <summary>
    /// Central coordinator for game state, HP, score, ammo, hidden stage key,
    /// treasure chest progress, and multi-stage scene flow.
    /// </summary>
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Header("Stage Configuration")]
        [SerializeField] private int stageNumber = 1;
        [SerializeField] private string nextStageSceneName = "JungleStage2";

        [Header("Game Rules")]
        [SerializeField] private int maxHealth = 3;
        [SerializeField] private int startingAmmo = 0;
        [SerializeField] private int ammoPerChest = 3;
        [SerializeField] private int pointsPerChest = 100;
        [SerializeField] private int finishBonusPoints = 150;
        [SerializeField] private float victoryPanelDelay = 1.6f;

        [Header("Scene References")]
        [SerializeField] private PlayerController player;
        [SerializeField] private UIManager uiManager;
        [SerializeField] private MathQuizUI mathQuizUI;

        public GameState CurrentState { get; private set; } = GameState.Start;
        public int StageNumber => stageNumber;
        public bool HasNextStage => !string.IsNullOrEmpty(nextStageSceneName);
        public int CurrentHealth { get; private set; }
        public int MaxHealth => maxHealth;
        public int CurrentAmmo { get; private set; }
        public int AmmoPerChest => ammoPerChest;
        public int Score { get; private set; }
        public int TotalChests { get; private set; }
        public int OpenedChests { get; private set; }
        public bool HasKey { get; private set; }

        private TreasureChest activeChest;
        private FinishGate finishGate;
        private bool finishBonusAwarded;
        private bool healthCashbackClaimedInStage;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            InitializeRun();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
            Time.timeScale = 1f;
        }

        public void InitializeRun()
        {
            CurrentHealth = maxHealth;
            HasKey = false;
            OpenedChests = 0;
            finishBonusAwarded = false;
            healthCashbackClaimedInStage = false;

            if (GameSessionData.IsAdvancingStage)
            {
                Score = GameSessionData.CarriedScore;
                CurrentAmmo = GameSessionData.CarriedAmmo;
            }
            else
            {
                Score = 0;
                CurrentAmmo = startingAmmo;
            }

            TreasureChest[] chests = FindObjectsByType<TreasureChest>(FindObjectsSortMode.None);
            TotalChests = chests.Length;
            AssignSpecialChests(chests);

            finishGate = FindFirstObjectByType<FinishGate>();
            if (finishGate != null)
            {
                finishGate.RefreshKeyState(false);
            }

            if (player == null) player = FindFirstObjectByType<PlayerController>();
            if (uiManager == null) uiManager = FindFirstObjectByType<UIManager>();
            if (mathQuizUI == null) mathQuizUI = FindFirstObjectByType<MathQuizUI>();

            RefreshHUD();

            if (GameSessionData.IsAdvancingStage)
            {
                GameSessionData.IsAdvancingStage = false;
                CurrentState = GameState.Playing;
                Time.timeScale = 1f;
                if (uiManager != null)
                {
                    uiManager.HideAllOverlays();
                    uiManager.ShowToast($"STAGE {stageNumber}! Temukan 1 kunci tersembunyi di dalam peti!", 3.2f);
                }
            }
            else
            {
                CurrentState = GameState.Start;
                Time.timeScale = 0f;
                if (uiManager != null)
                {
                    uiManager.ShowStartScreen();
                }
            }
        }

        private void AssignSpecialChests(TreasureChest[] chests)
        {
            if (chests == null || chests.Length == 0)
            {
                return;
            }

            List<TreasureChest> sorted = new List<TreasureChest>(chests);
            sorted.Sort((a, b) => a.transform.position.x.CompareTo(b.transform.position.x));

            for (int i = 0; i < sorted.Count; i++)
            {
                sorted[i].SetContainsKey(false);
                sorted[i].SetContainsHealthCashback(false);
            }

            int keyIndex = Random.Range(0, sorted.Count);
            sorted[keyIndex].SetContainsKey(true);

            // Exactly 1 chest per stage (distinct from the key chest) grants a +1 HP cashback (max 1 HP per stage)
            if (sorted.Count > 1)
            {
                int hpIndex = Random.Range(0, sorted.Count - 1);
                if (hpIndex >= keyIndex)
                {
                    hpIndex++;
                }
                sorted[hpIndex].SetContainsHealthCashback(true);
            }
        }

        public void StartGame()
        {
            if (CurrentState != GameState.Start)
            {
                return;
            }

            CurrentState = GameState.Playing;
            Time.timeScale = 1f;
            if (EventSystem.current != null)
            {
                EventSystem.current.SetSelectedGameObject(null);
            }
            if (uiManager != null)
            {
                uiManager.HideAllOverlays();
                uiManager.ShowToast($"Stage {stageNumber}: Cari 1 kunci tersembunyi di peti lalu masuk ke goa!", 3.0f);
            }
        }

        public void OpenChestQuiz(TreasureChest chest)
        {
            if (CurrentState != GameState.Playing || chest == null || chest.IsOpened)
            {
                return;
            }

            activeChest = chest;
            CurrentState = GameState.Quiz;
            Time.timeScale = 0f;

            if (mathQuizUI != null)
            {
                bool hasHpCashback = chest.ContainsHealthCashback && !healthCashbackClaimedInStage;
                mathQuizUI.ShowQuiz(OnQuizCompleted, chest.ContainsKey, hasHpCashback);
            }
            else
            {
                OnQuizCompleted(true);
            }
        }

        private void OnQuizCompleted(bool isCorrect)
        {
            if (isCorrect)
            {
                bool foundKeyNow = false;
                bool gotHealthCashback = false;
                bool healedPlayer = false;
                if (activeChest != null && !activeChest.IsOpened)
                {
                    foundKeyNow = activeChest.ContainsKey;
                    gotHealthCashback = activeChest.ContainsHealthCashback && !healthCashbackClaimedInStage;
                    activeChest.MarkOpened();
                    OpenedChests++;
                    Score += pointsPerChest;
                    CurrentAmmo += ammoPerChest;

                    if (gotHealthCashback)
                    {
                        healthCashbackClaimedInStage = true;
                        int prevHealth = CurrentHealth;
                        CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + 1);
                        healedPlayer = CurrentHealth > prevHealth;
                    }

                    if (foundKeyNow && !HasKey)
                    {
                        HasKey = true;
                        if (finishGate != null)
                        {
                            finishGate.RefreshKeyState(true);
                        }
                    }
                }

                activeChest = null;
                RefreshHUD();
                if (uiManager != null)
                {
                    if (foundKeyNow)
                    {
                        uiManager.ShowToast("KUNCI DITEMUKAN! Pergi ke goa untuk membuka stage berikutnya!", 3.5f);
                    }
                    else if (gotHealthCashback)
                    {
                        string hpMsg = healedPlayer
                            ? $"CASHBACK +1 HP! Hati dipulihkan ({CurrentHealth}/{maxHealth}) | +{pointsPerChest} Skor & +{ammoPerChest} Peluru!"
                            : $"Peti Cashback HP! (HP sudah penuh {CurrentHealth}/{maxHealth}) | +{pointsPerChest} Skor & +{ammoPerChest} Peluru!";
                        uiManager.ShowToast(hpMsg, 3.2f);
                    }
                    else if (!HasKey)
                    {
                        uiManager.ShowToast($"+{pointsPerChest} Skor & +{ammoPerChest} Peluru! (Belum ada kunci, cek peti lain!)", 2.5f);
                    }
                    else
                    {
                        uiManager.ShowToast($"Peti Terbuka! +{pointsPerChest} Skor & +{ammoPerChest} Peluru!", 2.2f);
                    }
                }

                CurrentState = GameState.Playing;
                Time.timeScale = 1f;
                if (EventSystem.current != null)
                {
                    EventSystem.current.SetSelectedGameObject(null);
                }
            }
            else
            {
                if (activeChest != null)
                {
                    activeChest.SetRetryCooldown(1.2f);
                }
                activeChest = null;

                ApplyDamageInternal(1, Vector2.zero, applyKnockback: false);

                if (CurrentState != GameState.GameOver)
                {
                    CurrentState = GameState.Playing;
                    Time.timeScale = 1f;
                    if (EventSystem.current != null)
                    {
                        EventSystem.current.SetSelectedGameObject(null);
                    }
                    if (uiManager != null)
                    {
                        uiManager.ShowToast("Jawaban salah! Hati berkurang 1.", 2f);
                    }
                }
            }
        }

        public bool TryConsumeAmmo(int amount = 1)
        {
            if (CurrentState != GameState.Playing)
            {
                return false;
            }

            if (CurrentAmmo < amount)
            {
                if (uiManager != null)
                {
                    uiManager.TriggerEmptyAmmoFeedback();
                    uiManager.ShowToast("Peluru habis! Buka peti matematika untuk isi ulang!", 1.8f);
                }
                return false;
            }

            CurrentAmmo -= amount;
            RefreshHUD();
            return true;
        }

        public void AddScore(int amount, string toastMessage = null)
        {
            Score += Mathf.Max(0, amount);
            RefreshHUD();
            if (!string.IsNullOrEmpty(toastMessage) && uiManager != null)
            {
                uiManager.ShowToast(toastMessage, 1.8f);
            }
        }

        public void NotifyLockedCave()
        {
            if (uiManager != null)
            {
                uiManager.TriggerMissingKeyFeedback();
                uiManager.ShowToast("Goa terkunci! Temukan 1 Kunci tersembunyi di dalam peti!", 2.4f);
            }
        }

        private void RefreshHUD()
        {
            if (uiManager != null)
            {
                uiManager.UpdateHUD(CurrentHealth, maxHealth, Score, OpenedChests, TotalChests, CurrentAmmo, HasKey, stageNumber);
            }
        }

        public void DamagePlayer(int amount, Vector2 sourcePosition)
        {
            if (CurrentState != GameState.Playing)
            {
                return;
            }
            if (player != null && player.IsInvincible)
            {
                return;
            }

            ApplyDamageInternal(amount, sourcePosition, applyKnockback: true);
        }

        public void HandlePitFall()
        {
            if (CurrentState != GameState.Playing)
            {
                return;
            }

            CurrentHealth = Mathf.Max(0, CurrentHealth - 1);
            RefreshHUD();

            if (CurrentHealth > 0)
            {
                if (player != null)
                {
                    player.RespawnAtCheckpoint();
                }
                if (uiManager != null)
                {
                    uiManager.ShowToast($"Terjatuh ke jurang! -1 Hati, kembali ke checkpoint Stage {stageNumber}!", 2.5f);
                }
            }
            else
            {
                TriggerGameOver($"HP Habis! T-Rex terjatuh ke jurang di Stage {stageNumber}.");
            }
        }

        private void ApplyDamageInternal(int amount, Vector2 sourcePosition, bool applyKnockback)
        {
            CurrentHealth = Mathf.Max(0, CurrentHealth - Mathf.Max(1, amount));
            RefreshHUD();

            if (CurrentHealth <= 0)
            {
                TriggerGameOver("HP Habis! T-Rex kehabisan tenaga.");
                return;
            }

            if (player != null)
            {
                player.TakeHit(sourcePosition, applyKnockback);
            }
        }

        public void TriggerGameOver(string reason = "T-Rex terjatuh ke jurang!")
        {
            if (CurrentState == GameState.GameOver || CurrentState == GameState.Victory)
            {
                return;
            }

            CurrentState = GameState.GameOver;
            Time.timeScale = 0f;

            if (uiManager != null)
            {
                uiManager.ShowGameOverScreen(Score, OpenedChests, TotalChests, reason, HasKey, stageNumber);
            }
        }

        public void TriggerVictory(bool reachedFinishGate, Vector3? cavePosition = null)
        {
            if (CurrentState == GameState.Victory || CurrentState == GameState.GameOver)
            {
                return;
            }

            if (reachedFinishGate && !finishBonusAwarded)
            {
                finishBonusAwarded = true;
                Score += finishBonusPoints;
            }

            CurrentState = GameState.Victory;
            Time.timeScale = 1f;

            RefreshHUD();

            if (player != null)
            {
                player.PlayVictory(cavePosition);
            }

            StartCoroutine(ShowVictoryDelayedCoroutine());
        }

        private IEnumerator ShowVictoryDelayedCoroutine()
        {
            yield return new WaitForSecondsRealtime(victoryPanelDelay);
            if (uiManager != null)
            {
                uiManager.ShowVictoryScreen(Score, OpenedChests, TotalChests, stageNumber, HasNextStage);
            }
        }

        public void LoadNextStage()
        {
            if (!HasNextStage)
            {
                RestartGame();
                return;
            }

            GameSessionData.CarriedScore = Score;
            GameSessionData.CarriedAmmo = CurrentAmmo;
            GameSessionData.IsAdvancingStage = true;
            Time.timeScale = 1f;
            SceneManager.LoadScene(nextStageSceneName);
        }

        public void RestartGame()
        {
            GameSessionData.Reset();
            Time.timeScale = 1f;
            SceneManager.LoadScene(0);
        }

        public void RetryCurrentStage()
        {
            GameSessionData.IsAdvancingStage = stageNumber > 1;
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
