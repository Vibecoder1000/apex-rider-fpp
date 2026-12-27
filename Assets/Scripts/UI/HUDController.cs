using ApexRider.Core.Simulation;
using UnityEngine;
using UnityEngine.UI;

namespace ApexRider.UI
{
    /// <summary>
    /// Minimal FPP outer HUD: score, combo badge, distance, biome tag, Nitro bar,
    /// oncoming traffic chevron warning, near-miss popup, pause and crash overlays.
    /// </summary>
    public sealed class HUDController : MonoBehaviour
    {
        [Header("Live HUD")]
        public Text scoreText;
        public Text comboText;
        public Text distanceText;
        public Text speedText;
        public Text biomeText;
        public Text modeText;
        public Image nitroFillBar;
        public GameObject oncomingWarningObject;
        public Text nearMissPopupText;

        [Header("Overlays")]
        public GameObject pauseOverlay;
        public GameObject crashOverlay;
        public Text crashSummaryText;

        private float _popupTimer;

        public void SetModeLabel(string label)
        {
            if (modeText != null) modeText.text = label;
        }

        public void UpdateHUD(
            ScoreCalculator score,
            float speedKmh,
            bool nitroActive,
            bool inOncoming,
            bool oncomingThreatAhead,
            string biomeName)
        {
            if (scoreText != null)
            {
                scoreText.text = $"{Mathf.RoundToInt(score.TotalScore):N0}";
            }

            if (comboText != null)
            {
                if (score.ComboMultiplier > 1)
                {
                    comboText.text = $"x{score.ComboMultiplier}" + (inOncoming ? "  2X LANE" : "");
                    comboText.color = nitroActive ? new Color(0.25f, 0.92f, 1f) : new Color(1f, 0.80f, 0.20f);
                }
                else
                {
                    comboText.text = inOncoming ? "WRONG WAY 2X" : "";
                    comboText.color = new Color(1f, 0.45f, 0.25f);
                }
            }

            if (distanceText != null)
            {
                distanceText.text = $"{score.DistanceMeters:0} m";
            }

            if (speedText != null)
            {
                speedText.text = $"{Mathf.RoundToInt(speedKmh)} km/h";
                speedText.color = nitroActive ? new Color(0.22f, 0.92f, 1f) : Color.white;
            }

            if (biomeText != null)
            {
                biomeText.text = biomeName.ToUpperInvariant();
            }

            if (nitroFillBar != null)
            {
                nitroFillBar.fillAmount = Mathf.Clamp01(score.NitroCharge);
                nitroFillBar.color = nitroActive
                    ? new Color(1f, 0.92f, 0.32f)
                    : (score.CanActivateNitro ? new Color(0.18f, 0.86f, 1f) : new Color(0.35f, 0.48f, 0.62f));
            }

            if (oncomingWarningObject != null)
            {
                bool pulse = oncomingThreatAhead && (Mathf.Sin(Time.unscaledTime * 16f) > -0.25f);
                oncomingWarningObject.SetActive(pulse);
            }

            if (_popupTimer > 0f && nearMissPopupText != null)
            {
                _popupTimer -= Time.unscaledDeltaTime;
                Color c = nearMissPopupText.color;
                c.a = Mathf.Clamp01(_popupTimer / 0.9f);
                nearMissPopupText.color = c;
                if (_popupTimer <= 0f) nearMissPopupText.gameObject.SetActive(false);
            }
        }

        public void ShowNearMissPopup(string text)
        {
            if (nearMissPopupText == null) return;
            nearMissPopupText.text = text;
            nearMissPopupText.color = new Color(1f, 0.88f, 0.25f, 1f);
            nearMissPopupText.gameObject.SetActive(true);
            _popupTimer = 1.0f;
        }

        public void ShowPauseOverlay()
        {
            if (pauseOverlay != null) pauseOverlay.SetActive(true);
        }

        public void HidePauseOverlay()
        {
            if (pauseOverlay != null) pauseOverlay.SetActive(false);
        }

        public void ShowCrashOverlay(
            int finalScore,
            float distanceMeters,
            int nearMisses,
            int maxCombo,
            int creditsEarned,
            int bestScore,
            int totalCredits,
            bool isNewBest)
        {
            if (crashOverlay != null) crashOverlay.SetActive(true);
            if (crashSummaryText != null)
            {
                string badge = isNewBest ? "★ NEW BEST!\n" : "";
                crashSummaryText.text =
                    $"{badge}" +
                    $"SCORE: {finalScore:N0}   (BEST: {bestScore:N0})\n" +
                    $"DISTANCE: {distanceMeters:0} m\n" +
                    $"NEAR MISSES: {nearMisses}   •   MAX COMBO: x{maxCombo}\n" +
                    $"CREDITS: +{creditsEarned}   (BANK: {totalCredits:N0})\n\n" +
                    "PRESS [R] / [SPACE] TO RIDE AGAIN";
            }
        }

        public void HideCrashOverlay()
        {
            if (crashOverlay != null) crashOverlay.SetActive(false);
        }
    }
}
