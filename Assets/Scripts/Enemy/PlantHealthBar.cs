using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace JungleMathGame.Enemy
{
    /// <summary>
    /// Displays a segmented 4-bar world-space health indicator above a Carnivorous Plant
    /// with smooth damage flash and bar punch feedback.
    /// </summary>
    public class PlantHealthBar : MonoBehaviour
    {
        [SerializeField] private Image[] barSegments = new Image[4];
        [SerializeField] private Color highHealthColor = new Color(0.24f, 0.85f, 0.34f, 1f);
        [SerializeField] private Color lowHealthColor = new Color(0.96f, 0.62f, 0.16f, 1f);
        [SerializeField] private Color emptyBarColor = new Color(0.18f, 0.18f, 0.2f, 0.85f);

        private int previousHealth = -1;
        private Vector3 baseScale = Vector3.one;
        private Coroutine animRoutine;

        private void Awake()
        {
            baseScale = transform.localScale;
        }

        public void SetHealth(int currentHealth, int maxHealth)
        {
            Color activeColor = currentHealth <= maxHealth * 0.5f ? lowHealthColor : highHealthColor;

            if (previousHealth != -1 && currentHealth < previousHealth && gameObject.activeInHierarchy)
            {
                if (animRoutine != null) StopCoroutine(animRoutine);
                animRoutine = StartCoroutine(AnimateLossRoutine(currentHealth, previousHealth, activeColor));
            }
            else
            {
                ApplyColorsImmediate(currentHealth, activeColor);
            }

            previousHealth = currentHealth;
        }

        private void ApplyColorsImmediate(int currentHealth, Color activeColor)
        {
            for (int i = 0; i < barSegments.Length; i++)
            {
                if (barSegments[i] == null) continue;
                barSegments[i].color = i < currentHealth ? activeColor : emptyBarColor;
                barSegments[i].transform.localScale = Vector3.one;
            }
        }

        private IEnumerator AnimateLossRoutine(int newHealth, int oldHealth, Color activeColor)
        {
            // Highlight lost segments white briefly and punch the bar frame
            for (int i = 0; i < barSegments.Length; i++)
            {
                if (barSegments[i] == null) continue;
                if (i >= newHealth && i < oldHealth)
                {
                    barSegments[i].color = Color.white;
                    barSegments[i].transform.localScale = new Vector3(1.1f, 1.25f, 1f);
                }
                else
                {
                    barSegments[i].color = i < newHealth ? activeColor : emptyBarColor;
                }
            }

            transform.localScale = baseScale * 1.16f;
            float elapsed = 0f;
            const float dur = 0.18f;
            while (elapsed < dur)
            {
                elapsed += Time.deltaTime;
                float p = Mathf.Clamp01(elapsed / dur);
                transform.localScale = Vector3.Lerp(baseScale * 1.16f, baseScale, p);
                for (int i = newHealth; i < oldHealth && i < barSegments.Length; i++)
                {
                    if (barSegments[i] != null)
                    {
                        barSegments[i].color = Color.Lerp(Color.white, emptyBarColor, p);
                        barSegments[i].transform.localScale = Vector3.Lerp(new Vector3(1.1f, 1.25f, 1f), Vector3.one, p);
                    }
                }
                yield return null;
            }

            transform.localScale = baseScale;
            ApplyColorsImmediate(newHealth, activeColor);
            animRoutine = null;
        }
    }
}
