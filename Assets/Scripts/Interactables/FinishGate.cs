using JungleMathGame.Core;
using JungleMathGame.Level;
using JungleMathGame.Player;
using JungleMathGame.UI;
using UnityEngine;
using UnityEngine.UI;

namespace JungleMathGame.Interactables
{
    /// <summary>
    /// End-of-level jungle cave doorway. Requires the stage's hidden key to unlock;
    /// triggers stage clear / Victory once T-Rex walks inside with the key.
    /// </summary>
    [RequireComponent(typeof(Collider2D))]
    public class FinishGate : MonoBehaviour
    {
        [SerializeField] private Text statusLabel;
        [SerializeField] private string lockedText = "TERKUNCI (Butuh 1 Kunci)";
        [SerializeField] private string unlockedText = "GOA TERBUKA! MASUK!";

        private bool triggered;
        private float lockedWarnCooldown;

        private void Update()
        {
            if (lockedWarnCooldown > 0f)
            {
                lockedWarnCooldown -= Time.deltaTime;
            }
        }

        public void RefreshKeyState(bool hasKey)
        {
            if (statusLabel == null)
            {
                return;
            }

            if (hasKey)
            {
                statusLabel.text = unlockedText;
                statusLabel.color = new Color(0.55f, 1f, 0.55f, 1f);
            }
            else
            {
                statusLabel.text = lockedText;
                statusLabel.color = new Color(1f, 0.58f, 0.42f, 1f);
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (triggered || GameManager.Instance == null || GameManager.Instance.CurrentState != GameState.Playing)
            {
                return;
            }

            if (other.GetComponent<PlayerController>() == null)
            {
                return;
            }

            if (!GameManager.Instance.HasKey)
            {
                if (lockedWarnCooldown <= 0f)
                {
                    lockedWarnCooldown = 1.6f;
                    GameManager.Instance.NotifyLockedCave();
                    FloatingText.Spawn(transform.position + new Vector3(0f, 2.2f, 0f), "Butuh 1 Kunci!", new Color(1f, 0.45f, 0.35f, 1f), 30);
                    CameraFollow2D.Instance?.Shake(0.08f, 0.1f);
                }
                return;
            }

            triggered = true;
            VfxHelper.SpawnSparkles(transform.position + new Vector3(0f, 0.4f, 0f), 18);
            GameManager.Instance.TriggerVictory(reachedFinishGate: true, cavePosition: transform.position);
        }
    }
}
