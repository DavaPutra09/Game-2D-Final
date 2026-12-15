using UnityEngine;
using UnityEngine.UI;

namespace JungleMathGame.UI
{
    /// <summary>
    /// Lightweight world-space floating combat/reward text that drifts upward and fades out.
    /// </summary>
    public class FloatingText : MonoBehaviour
    {
        private Text label;
        private float elapsed;
        private float duration = 0.85f;
        private float riseSpeed = 1.45f;
        private Color baseColor;

        public static void Spawn(Vector3 worldPos, string message, Color color, int fontSize = 30)
        {
            GameObject go = new GameObject("FloatingText");
            go.transform.position = worldPos;
            go.transform.localScale = new Vector3(0.022f, 0.022f, 1f);

            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 40;

            RectTransform cr = go.GetComponent<RectTransform>();
            cr.sizeDelta = new Vector2(360f, 80f);

            GameObject txtObj = new GameObject("Label");
            txtObj.transform.SetParent(go.transform, false);
            RectTransform tr = txtObj.AddComponent<RectTransform>();
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = Vector2.zero;
            tr.offsetMax = Vector2.zero;

            Text txt = txtObj.AddComponent<Text>();
            Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (font == null) font = Font.CreateDynamicFontFromOSFont("Arial", 24);
            txt.font = font;
            txt.text = message;
            txt.fontSize = fontSize;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = color;
            txt.horizontalOverflow = HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;

            Outline outline = txtObj.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            outline.effectDistance = new Vector2(2f, -2f);

            FloatingText ft = go.AddComponent<FloatingText>();
            ft.label = txt;
            ft.baseColor = color;
        }

        private void Update()
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);

            transform.position += new Vector3(0f, riseSpeed * Time.unscaledDeltaTime * (1f - t * 0.5f), 0f);

            // Pop scale at start then settle
            float scaleMult = t < 0.2f
                ? Mathf.Lerp(0.65f, 1.18f, t / 0.2f)
                : Mathf.Lerp(1.18f, 0.95f, (t - 0.2f) / 0.8f);
            transform.localScale = new Vector3(0.022f * scaleMult, 0.022f * scaleMult, 1f);

            if (label != null)
            {
                Color c = baseColor;
                c.a = t > 0.55f ? Mathf.Lerp(1f, 0f, (t - 0.55f) / 0.45f) : 1f;
                label.color = c;
            }

            if (elapsed >= duration)
            {
                Destroy(gameObject);
            }
        }
    }
}
