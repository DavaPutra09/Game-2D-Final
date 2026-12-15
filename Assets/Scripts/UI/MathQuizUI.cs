using System;
using System.Collections;
using JungleMathGame.Quiz;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace JungleMathGame.UI
{
    /// <summary>
    /// Popup modal displaying a randomized math quiz with 4 multiple-choice buttons (plus 1-4 hotkeys).
    /// </summary>
    public class MathQuizUI : MonoBehaviour
    {
        [Header("UI References")]
        [SerializeField] private GameObject panelRoot;
        [SerializeField] private Text titleText;
        [SerializeField] private Text questionText;
        [SerializeField] private Text feedbackText;
        [SerializeField] private Button[] optionButtons = new Button[4];
        [SerializeField] private Text[] optionLabels = new Text[4];

        [Header("Colors")]
        [SerializeField] private Color defaultButtonColor = new Color(0.95f, 0.96f, 0.92f, 1f);
        [SerializeField] private Color correctColor = new Color(0.24f, 0.75f, 0.36f, 1f);
        [SerializeField] private Color wrongColor = new Color(0.86f, 0.25f, 0.25f, 1f);

        private MathQuestion currentQuestion;
        private Action<bool> onCompleted;
        private bool isResolving;
        private bool currentChestHasKey;
        private bool currentChestHasHealthCashback;

        private void Awake()
        {
            for (int i = 0; i < optionButtons.Length; i++)
            {
                int capturedIndex = i;
                if (optionButtons[i] != null)
                {
                    optionButtons[i].onClick.AddListener(() => SelectOption(capturedIndex));
                }
            }

            if (panelRoot != null)
            {
                panelRoot.SetActive(false);
            }
        }

        private void Update()
        {
            if (panelRoot == null || !panelRoot.activeSelf || isResolving)
            {
                return;
            }

            Keyboard kb = Keyboard.current;
            if (kb == null)
            {
                return;
            }

            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) SelectOption(0);
            else if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) SelectOption(1);
            else if (kb.digit3Key.wasPressedThisFrame || kb.numpad3Key.wasPressedThisFrame) SelectOption(2);
            else if (kb.digit4Key.wasPressedThisFrame || kb.numpad4Key.wasPressedThisFrame) SelectOption(3);
        }

        public void ShowQuiz(Action<bool> callback, bool chestHasKey = false, bool chestHasHealthCashback = false)
        {
            onCompleted = callback;
            currentChestHasKey = chestHasKey;
            currentChestHasHealthCashback = chestHasHealthCashback;
            isResolving = false;
            currentQuestion = MathQuestionGenerator.Generate();

            if (panelRoot != null)
            {
                panelRoot.SetActive(true);
            }
            if (titleText != null)
            {
                titleText.text = "KUIS PETI HARTA KARUN";
            }
            if (questionText != null)
            {
                questionText.text = currentQuestion.Prompt;
            }
            if (feedbackText != null)
            {
                feedbackText.text = "Pilih jawaban yang benar (atau tekan 1-4):";
                feedbackText.color = new Color(0.95f, 0.92f, 0.78f, 1f);
            }

            string[] prefixes = { "A", "B", "C", "D" };
            for (int i = 0; i < optionButtons.Length; i++)
            {
                if (optionButtons[i] != null)
                {
                    optionButtons[i].interactable = true;
                    Image img = optionButtons[i].GetComponent<Image>();
                    if (img != null)
                    {
                        img.color = defaultButtonColor;
                    }
                }
                if (optionLabels[i] != null && i < currentQuestion.Options.Length)
                {
                    optionLabels[i].text = $"{prefixes[i]}.  {currentQuestion.Options[i]}";
                }
            }
        }

        private void SelectOption(int index)
        {
            if (isResolving || index < 0 || index >= currentQuestion.Options.Length)
            {
                return;
            }

            isResolving = true;
            bool isCorrect = currentQuestion.Options[index] == currentQuestion.CorrectAnswer;

            for (int i = 0; i < optionButtons.Length; i++)
            {
                if (optionButtons[i] != null)
                {
                    optionButtons[i].interactable = false;
                }
            }

            Image selectedImg = optionButtons[index] != null ? optionButtons[index].GetComponent<Image>() : null;
            if (selectedImg != null)
            {
                selectedImg.color = isCorrect ? correctColor : wrongColor;
            }

            if (!isCorrect)
            {
                for (int i = 0; i < currentQuestion.Options.Length; i++)
                {
                    if (currentQuestion.Options[i] == currentQuestion.CorrectAnswer && optionButtons[i] != null)
                    {
                        Image correctImg = optionButtons[i].GetComponent<Image>();
                        if (correctImg != null)
                        {
                            correctImg.color = correctColor;
                        }
                    }
                }
            }

            if (feedbackText != null)
            {
                if (isCorrect)
                {
                    if (currentChestHasKey)
                    {
                        feedbackText.text = "BENAR! KUNCI DITEMUKAN! (+100 Skor & +3 Peluru)";
                        feedbackText.color = new Color(1f, 0.92f, 0.32f, 1f);
                    }
                    else if (currentChestHasHealthCashback)
                    {
                        feedbackText.text = "BENAR! CASHBACK +1 HP! (+100 Skor & +3 Peluru)";
                        feedbackText.color = new Color(1f, 0.52f, 0.68f, 1f);
                    }
                    else
                    {
                        feedbackText.text = "BENAR! (+100 Skor & +3 Peluru | Kunci bukan di peti ini)";
                        feedbackText.color = new Color(0.55f, 1f, 0.62f, 1f);
                    }
                }
                else
                {
                    feedbackText.text = $"SALAH! Jawaban benar: {currentQuestion.CorrectAnswer} (-1 Hati)";
                    feedbackText.color = new Color(1f, 0.55f, 0.55f, 1f);
                }
            }

            StartCoroutine(CloseAfterFeedback(isCorrect));
        }

        private IEnumerator CloseAfterFeedback(bool isCorrect)
        {
            yield return new WaitForSecondsRealtime(1.1f);

            if (panelRoot != null)
            {
                panelRoot.SetActive(false);
            }

            Action<bool> callback = onCompleted;
            onCompleted = null;
            callback?.Invoke(isCorrect);
        }
    }
}
