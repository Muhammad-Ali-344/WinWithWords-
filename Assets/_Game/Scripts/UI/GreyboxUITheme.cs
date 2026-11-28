using TMPro;
using UnityEngine;

namespace WinWithWords.UI
{
    /// <summary>
    /// High-contrast greybox palette aligned with Developer Specification Section 15 conceptual wireframes.
    /// Placeholder visual styling only — final art & theme require Phase 2 approval.
    /// </summary>
    public static class GreyboxUITheme
    {
        public static readonly Color BackgroundNavy = new Color(0.06f, 0.11f, 0.18f, 1f);
        public static readonly Color CardSurface = new Color(0.11f, 0.18f, 0.29f, 1f);
        public static readonly Color ButtonDefault = new Color(0.15f, 0.24f, 0.37f, 1f);
        public static readonly Color ButtonLocked = new Color(0.82f, 0.52f, 0.08f, 1f);
        public static readonly Color ButtonCorrect = new Color(0.11f, 0.58f, 0.31f, 1f);
        public static readonly Color ButtonWrong = new Color(0.78f, 0.18f, 0.22f, 1f);
        public static readonly Color ButtonMuted = new Color(0.11f, 0.16f, 0.24f, 0.75f);

        public static readonly Color PlayerBlue = new Color(0.20f, 0.45f, 0.78f, 1f);
        public static readonly Color OpponentCoral = new Color(0.75f, 0.29f, 0.36f, 1f);
        public static readonly Color AccentGold = new Color(0.96f, 0.78f, 0.26f, 1f);
        public static readonly Color MockBannerBg = new Color(0.45f, 0.28f, 0.04f, 1f);
        public static readonly Color TimerTrackBg = new Color(0.18f, 0.26f, 0.38f, 1f);
        public static readonly Color TimerNormalFill = new Color(0.96f, 0.78f, 0.26f, 1f);
        public static readonly Color TimerWarningFill = new Color(0.88f, 0.24f, 0.24f, 1f);

        public static readonly Color TextPrimary = new Color(0.96f, 0.98f, 1f, 1f);
        public static readonly Color TextSecondary = new Color(0.72f, 0.80f, 0.90f, 1f);
        public static readonly Color TextDark = new Color(0.07f, 0.11f, 0.18f, 1f);

        private static TMP_FontAsset _cachedFallbackFont;

        /// <summary>
        /// Resolves TMP default font asset if TMP Essentials are imported, or creates a crisp dynamic
        /// SDF font asset from Unity's built-in LegacyRuntime font so greybox UI always renders cleanly.
        /// </summary>
        public static TMP_FontAsset ResolveFontAsset()
        {
            TMP_Settings settings = TMP_Settings.LoadDefaultSettings();
            if (settings != null)
            {
                TMP_FontAsset configured = TMP_Settings.GetFontAsset();
                if (configured != null)
                    return configured;
            }

            if (_cachedFallbackFont == null)
            {
                Font builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (builtin != null)
                {
                    _cachedFallbackFont = TMP_FontAsset.CreateFontAsset(builtin);
                    if (_cachedFallbackFont != null)
                        _cachedFallbackFont.name = "GreyboxRuntimeFallbackSDF";
                }
            }

            return _cachedFallbackFont;
        }
    }
}
