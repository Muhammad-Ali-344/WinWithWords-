using TMPro;
using UnityEngine;

namespace WinWithWords.UI
{
    /// <summary>
    /// Companion uGUI builder for the 4 non-match application screens (Section 13):
    /// Splash / Loading, Main Menu, How to Play, and Settings (with independent Music & SFX sliders).
    /// </summary>
    internal static class GreyboxAppShellBuilder
    {
        public static AppShellController BuildAndAttach(
            GameObject canvasGo,
            Transform contentRoot,
            TMP_FontAsset font,
            Sprite solidWhiteSprite)
        {
            // 1) Splash / Loading Panel
            GameObject splashPanel = BuildSplashPanel(
                contentRoot,
                font,
                solidWhiteSprite,
                out TextMeshProUGUI splashStatus,
                out UnityEngine.UI.Image splashProgressFill,
                out TextMeshProUGUI splashSkillzBranding);

            // 2) Main Menu Panel
            GameObject mainMenuPanel = BuildMainMenuPanel(
                contentRoot,
                font,
                solidWhiteSprite,
                out UnityEngine.UI.Button playButton,
                out UnityEngine.UI.Button howToPlayButton,
                out UnityEngine.UI.Button settingsButton);
            mainMenuPanel.SetActive(false);

            // 3) How to Play Panel
            GameObject howToPlayPanel = BuildHowToPlayPanel(
                contentRoot,
                font,
                solidWhiteSprite,
                out UnityEngine.UI.Button howToPlayBackButton);
            howToPlayPanel.SetActive(false);

            // 4) Settings Panel
            GameObject settingsPanel = BuildSettingsPanel(
                contentRoot,
                font,
                solidWhiteSprite,
                out UnityEngine.UI.Button musicToggleButton,
                out TextMeshProUGUI musicToggleLabel,
                out UnityEngine.UI.Slider musicSlider,
                out TextMeshProUGUI musicVolumeText,
                out UnityEngine.UI.Button sfxToggleButton,
                out TextMeshProUGUI sfxToggleLabel,
                out UnityEngine.UI.Slider sfxSlider,
                out TextMeshProUGUI sfxVolumeText,
                out UnityEngine.UI.Button settingsHowToPlayButton,
                out UnityEngine.UI.Button privacyButton,
                out UnityEngine.UI.Button termsButton,
                out UnityEngine.UI.Button supportButton,
                out TextMeshProUGUI linkStatusText,
                out UnityEngine.UI.Button settingsBackButton);
            settingsPanel.SetActive(false);

            AppShellController controller = canvasGo.AddComponent<AppShellController>();
            controller.Bind(
                splashPanel,
                splashStatus,
                splashProgressFill,
                splashSkillzBranding,
                mainMenuPanel,
                playButton,
                howToPlayButton,
                settingsButton,
                howToPlayPanel,
                howToPlayBackButton,
                settingsPanel,
                musicToggleButton,
                musicToggleLabel,
                musicSlider,
                musicVolumeText,
                sfxToggleButton,
                sfxToggleLabel,
                sfxSlider,
                sfxVolumeText,
                settingsHowToPlayButton,
                privacyButton,
                termsButton,
                supportButton,
                linkStatusText,
                settingsBackButton);

            return controller;
        }

        private static GameObject BuildSplashPanel(
            Transform parent,
            TMP_FontAsset font,
            Sprite whiteSprite,
            out TextMeshProUGUI statusText,
            out UnityEngine.UI.Image progressFill,
            out TextMeshProUGUI skillzBrandingText)
        {
            GameObject panel = CreateVerticalContainer("SplashPanel", parent, 34f);
            StretchFull(panel.GetComponent<RectTransform>());

            AddSpacer(panel.transform, 240f);

            TextMeshProUGUI logo = CreateText(
                "SplashLogo", panel.transform, font, "WIN WITH WORDS", 78f, FontStyles.Bold,
                GreyboxUITheme.AccentGold, TextAlignmentOptions.Center);
            AddLayoutElement(logo.gameObject, preferredHeight: 110f);

            TextMeshProUGUI tagline = CreateText(
                "SplashTagline", panel.transform, font, "REAL-TIME 1V1 WORD BATTLE", 32f, FontStyles.Bold,
                GreyboxUITheme.TextSecondary, TextAlignmentOptions.Center);
            AddLayoutElement(tagline.gameObject, preferredHeight: 48f);

            AddSpacer(panel.transform, 140f);

            // Loading bar
            GameObject track = CreatePanel("LoadingTrack", panel.transform, whiteSprite, GreyboxUITheme.TimerTrackBg);
            AddLayoutElement(track, preferredHeight: 28f);
            GameObject fillGo = new GameObject("LoadingFill", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            fillGo.transform.SetParent(track.transform, false);
            StretchFull(fillGo.GetComponent<RectTransform>());
            progressFill = fillGo.GetComponent<UnityEngine.UI.Image>();
            progressFill.sprite = whiteSprite;
            progressFill.color = GreyboxUITheme.AccentGold;
            progressFill.type = UnityEngine.UI.Image.Type.Filled;
            progressFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            progressFill.fillOrigin = (int)UnityEngine.UI.Image.OriginHorizontal.Left;
            progressFill.fillAmount = 0.2f;
            progressFill.raycastTarget = false;

            statusText = CreateText(
                "SplashStatus", panel.transform, font, "Initializing...", 28f, FontStyles.Normal,
                GreyboxUITheme.TextPrimary, TextAlignmentOptions.Center);
            AddLayoutElement(statusText.gameObject, preferredHeight: 48f);

            AddSpacer(panel.transform, 220f);

            // Mandatory Skillz branding placeholder (Section 13)
            GameObject brandingCard = CreatePanel("SkillzBrandingSlot", panel.transform, whiteSprite, GreyboxUITheme.CardSurface);
            AddLayoutElement(brandingCard, preferredHeight: 120f);
            skillzBrandingText = CreateText(
                "SkillzBrandingText", brandingCard.transform, font,
                "[MOCK SKILLZ] Official Skillz Branding Slot (Pending SDK)",
                26f, FontStyles.Bold, GreyboxUITheme.TextSecondary, TextAlignmentOptions.Center);
            SetWordWrapping(skillzBrandingText, true);
            StretchFull(skillzBrandingText.rectTransform, 24f, 12f);

            return panel;
        }

        private static GameObject BuildMainMenuPanel(
            Transform parent,
            TMP_FontAsset font,
            Sprite whiteSprite,
            out UnityEngine.UI.Button playButton,
            out UnityEngine.UI.Button howToPlayButton,
            out UnityEngine.UI.Button settingsButton)
        {
            GameObject panel = CreateVerticalContainer("MainMenuPanel", parent, 32f);
            StretchFull(panel.GetComponent<RectTransform>());

            AddSpacer(panel.transform, 160f);

            TextMeshProUGUI title = CreateText(
                "MenuTitle", panel.transform, font, "WIN WITH WORDS", 76f, FontStyles.Bold,
                GreyboxUITheme.AccentGold, TextAlignmentOptions.Center);
            AddLayoutElement(title.gameObject, preferredHeight: 105f);

            TextMeshProUGUI subtitle = CreateText(
                "MenuSubtitle", panel.transform, font, "8 Timed Questions • Live 1v1 Word Trivia", 30f, FontStyles.Normal,
                GreyboxUITheme.TextSecondary, TextAlignmentOptions.Center);
            AddLayoutElement(subtitle.gameObject, preferredHeight: 50f);

            AddSpacer(panel.transform, 140f);

            playButton = CreateActionButton(
                "PlayButton", panel.transform, font, whiteSprite,
                "PLAY  (MOCK SKILLZ)", GreyboxUITheme.AccentGold, GreyboxUITheme.TextDark, 132f);

            howToPlayButton = CreateActionButton(
                "HowToPlayButton", panel.transform, font, whiteSprite,
                "HOW TO PLAY", GreyboxUITheme.ButtonDefault, GreyboxUITheme.TextPrimary, 114f);

            settingsButton = CreateActionButton(
                "SettingsButton", panel.transform, font, whiteSprite,
                "SETTINGS", GreyboxUITheme.ButtonDefault, GreyboxUITheme.TextPrimary, 114f);

            AddSpacer(panel.transform, 160f);

            TextMeshProUGUI footer = CreateText(
                "MenuFooter", panel.transform, font,
                "Navigation uses Skillz flow when official SDK is connected",
                24f, FontStyles.Italic, GreyboxUITheme.TextSecondary, TextAlignmentOptions.Center);
            AddLayoutElement(footer.gameObject, preferredHeight: 44f);

            return panel;
        }

        private static GameObject BuildHowToPlayPanel(
            Transform parent,
            TMP_FontAsset font,
            Sprite whiteSprite,
            out UnityEngine.UI.Button backButton)
        {
            GameObject panel = CreateVerticalContainer("HowToPlayPanel", parent, 26f);
            StretchFull(panel.GetComponent<RectTransform>());

            TextMeshProUGUI header = CreateText(
                "HowToPlayHeader", panel.transform, font, "HOW TO PLAY", 62f, FontStyles.Bold,
                GreyboxUITheme.AccentGold, TextAlignmentOptions.Center);
            AddLayoutElement(header.gameObject, preferredHeight: 84f);

            GameObject rulesCard = CreatePanel("RulesCard", panel.transform, whiteSprite, GreyboxUITheme.CardSurface);
            AddLayoutElement(rulesCard, preferredHeight: 920f, flexibleHeight: 1f);

            string rulesBody =
                "<b>1. REAL-TIME 1V1 MATCH</b>\n" +
                "Both players receive the exact same 8 English word trivia questions and 4 answer choices.\n\n" +
                "<b>2. TIMED QUESTIONS</b>\n" +
                "Each question runs on an individual countdown timer (proposed default: 10 seconds). Competitive matches do not pause when minimized.\n\n" +
                "<b>3. INSTANT ANSWER LOCK</b>\n" +
                "Tap one option to lock your answer immediately. You cannot change your answer. Correct answers are revealed after the synchronized round ends.\n\n" +
                "<b>4. SCORING & WINNER</b>\n" +
                "Proposed scoring: 1,000 points per correct answer plus up to 100 speed-bonus points. Wrong or unanswered questions score 0. Highest validated score wins!\n\n" +
                "<b>5. AIRCRAFT RESULTS SEQUENCE</b>\n" +
                "After Question 8, the winning plane shoots down the losing plane on the Results screen. The plane animation is purely cosmetic and never affects your score.";

            TextMeshProUGUI body = CreateText(
                "RulesBody", rulesCard.transform, font, rulesBody, 30f, FontStyles.Normal,
                GreyboxUITheme.TextPrimary, TextAlignmentOptions.TopLeft);
            SetWordWrapping(body, true);
            StretchFull(body.rectTransform, 36f, 32f);

            backButton = CreateActionButton(
                "HowToPlayBackButton", panel.transform, font, whiteSprite,
                "BACK", GreyboxUITheme.AccentGold, GreyboxUITheme.TextDark, 114f);

            return panel;
        }

        private static GameObject BuildSettingsPanel(
            Transform parent,
            TMP_FontAsset font,
            Sprite whiteSprite,
            out UnityEngine.UI.Button musicToggleButton,
            out TextMeshProUGUI musicToggleLabel,
            out UnityEngine.UI.Slider musicSlider,
            out TextMeshProUGUI musicVolumeText,
            out UnityEngine.UI.Button sfxToggleButton,
            out TextMeshProUGUI sfxToggleLabel,
            out UnityEngine.UI.Slider sfxSlider,
            out TextMeshProUGUI sfxVolumeText,
            out UnityEngine.UI.Button howToPlayButton,
            out UnityEngine.UI.Button privacyButton,
            out UnityEngine.UI.Button termsButton,
            out UnityEngine.UI.Button supportButton,
            out TextMeshProUGUI linkStatusText,
            out UnityEngine.UI.Button backButton)
        {
            GameObject panel = CreateVerticalContainer("SettingsPanel", parent, 24f);
            StretchFull(panel.GetComponent<RectTransform>());

            TextMeshProUGUI header = CreateText(
                "SettingsHeader", panel.transform, font, "SETTINGS", 62f, FontStyles.Bold,
                GreyboxUITheme.AccentGold, TextAlignmentOptions.Center);
            AddLayoutElement(header.gameObject, preferredHeight: 84f);

            // Music Control Card
            BuildAudioControlCard(
                "MusicControlCard",
                panel.transform,
                font,
                whiteSprite,
                "MUSIC: ON",
                out musicToggleButton,
                out musicToggleLabel,
                out musicSlider,
                out musicVolumeText);

            // SFX Control Card
            BuildAudioControlCard(
                "SfxControlCard",
                panel.transform,
                font,
                whiteSprite,
                "SFX: ON",
                out sfxToggleButton,
                out sfxToggleLabel,
                out sfxSlider,
                out sfxVolumeText);

            howToPlayButton = CreateActionButton(
                "SettingsHowToPlayButton", panel.transform, font, whiteSprite,
                "HOW TO PLAY", GreyboxUITheme.ButtonDefault, GreyboxUITheme.TextPrimary, 102f);

            // Legal & Support Links (Section 13)
            GameObject linksRow = new GameObject("LegalLinksRow", typeof(RectTransform));
            linksRow.transform.SetParent(panel.transform, false);
            var hLayout = linksRow.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            hLayout.spacing = 16f;
            hLayout.childControlWidth = true;
            hLayout.childControlHeight = true;
            hLayout.childForceExpandWidth = true;
            hLayout.childForceExpandHeight = true;
            AddLayoutElement(linksRow, preferredHeight: 92f);

            privacyButton = CreateActionButton("PrivacyPolicyButton", linksRow.transform, font, whiteSprite, "PRIVACY", GreyboxUITheme.CardSurface, GreyboxUITheme.TextPrimary, 92f, 26f);
            termsButton = CreateActionButton("TermsButton", linksRow.transform, font, whiteSprite, "TERMS", GreyboxUITheme.CardSurface, GreyboxUITheme.TextPrimary, 92f, 26f);
            supportButton = CreateActionButton("SupportButton", linksRow.transform, font, whiteSprite, "SUPPORT", GreyboxUITheme.CardSurface, GreyboxUITheme.TextPrimary, 92f, 26f);

            linkStatusText = CreateText(
                "LinkStatusText", panel.transform, font, string.Empty, 24f, FontStyles.Italic,
                GreyboxUITheme.TextSecondary, TextAlignmentOptions.Center);
            AddLayoutElement(linkStatusText.gameObject, preferredHeight: 42f);

            AddSpacer(panel.transform, 40f);

            backButton = CreateActionButton(
                "SettingsBackButton", panel.transform, font, whiteSprite,
                "BACK", GreyboxUITheme.AccentGold, GreyboxUITheme.TextDark, 114f);

            return panel;
        }

        private static void BuildAudioControlCard(
            string cardName,
            Transform parent,
            TMP_FontAsset font,
            Sprite whiteSprite,
            string initialToggleText,
            out UnityEngine.UI.Button toggleButton,
            out TextMeshProUGUI toggleLabel,
            out UnityEngine.UI.Slider slider,
            out TextMeshProUGUI volumeText)
        {
            GameObject card = CreateVerticalContainer(cardName, parent, 18f, whiteSprite, GreyboxUITheme.CardSurface);
            var layout = card.GetComponent<UnityEngine.UI.VerticalLayoutGroup>();
            layout.padding = new RectOffset(28, 28, 22, 22);
            AddLayoutElement(card, preferredHeight: 220f);

            // Top row: Toggle button + percentage value
            GameObject topRow = new GameObject("TopRow", typeof(RectTransform));
            topRow.transform.SetParent(card.transform, false);
            var hLayout = topRow.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            hLayout.spacing = 20f;
            hLayout.childControlWidth = true;
            hLayout.childControlHeight = true;
            hLayout.childForceExpandWidth = true;
            hLayout.childForceExpandHeight = true;
            AddLayoutElement(topRow, preferredHeight: 78f);

            GameObject toggleGo = CreatePanel("ToggleButton", topRow.transform, whiteSprite, GreyboxUITheme.ButtonCorrect, raycastTarget: true);
            toggleButton = toggleGo.AddComponent<UnityEngine.UI.Button>();
            toggleButton.targetGraphic = toggleGo.GetComponent<UnityEngine.UI.Image>();
            toggleLabel = CreateText("Label", toggleGo.transform, font, initialToggleText, 30f, FontStyles.Bold, GreyboxUITheme.TextPrimary, TextAlignmentOptions.Center);
            StretchFull(toggleLabel.rectTransform);

            volumeText = CreateText("VolumeValue", topRow.transform, font, "80%", 36f, FontStyles.Bold, GreyboxUITheme.AccentGold, TextAlignmentOptions.MidlineRight);

            // Slider
            slider = CreateSlider("VolumeSlider", card.transform, whiteSprite);
            AddLayoutElement(slider.gameObject, preferredHeight: 64f);
        }

        private static UnityEngine.UI.Slider CreateSlider(string name, Transform parent, Sprite whiteSprite)
        {
            var sliderGo = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Slider));
            sliderGo.transform.SetParent(parent, false);
            var slider = sliderGo.GetComponent<UnityEngine.UI.Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 0.75f;
            slider.direction = UnityEngine.UI.Slider.Direction.LeftToRight;

            // Background bar
            GameObject bg = CreatePanel("Background", sliderGo.transform, whiteSprite, GreyboxUITheme.TimerTrackBg);
            RectTransform bgRt = bg.GetComponent<RectTransform>();
            bgRt.anchorMin = new Vector2(0f, 0.35f);
            bgRt.anchorMax = new Vector2(1f, 0.65f);
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;

            // Fill Area + Fill
            var fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(sliderGo.transform, false);
            RectTransform fillAreaRt = fillArea.GetComponent<RectTransform>();
            fillAreaRt.anchorMin = new Vector2(0f, 0.35f);
            fillAreaRt.anchorMax = new Vector2(1f, 0.65f);
            fillAreaRt.offsetMin = new Vector2(12f, 0f);
            fillAreaRt.offsetMax = new Vector2(-12f, 0f);

            GameObject fill = CreatePanel("Fill", fillArea.transform, whiteSprite, GreyboxUITheme.AccentGold);
            StretchFull(fill.GetComponent<RectTransform>());

            // Handle Slide Area + Handle
            var handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(sliderGo.transform, false);
            RectTransform handleAreaRt = handleArea.GetComponent<RectTransform>();
            handleAreaRt.anchorMin = Vector2.zero;
            handleAreaRt.anchorMax = Vector2.one;
            handleAreaRt.offsetMin = new Vector2(24f, 0f);
            handleAreaRt.offsetMax = new Vector2(-24f, 0f);

            GameObject handle = CreatePanel("Handle", handleArea.transform, whiteSprite, GreyboxUITheme.TextPrimary, raycastTarget: true);
            RectTransform handleRt = handle.GetComponent<RectTransform>();
            handleRt.sizeDelta = new Vector2(44f, 44f);

            slider.fillRect = fill.GetComponent<RectTransform>();
            slider.handleRect = handleRt;
            slider.targetGraphic = handle.GetComponent<UnityEngine.UI.Image>();
            return slider;
        }

        private static UnityEngine.UI.Button CreateActionButton(
            string name,
            Transform parent,
            TMP_FontAsset font,
            Sprite whiteSprite,
            string caption,
            Color backgroundColor,
            Color textColor,
            float height,
            float fontSize = 34f)
        {
            GameObject go = CreatePanel(name, parent, whiteSprite, backgroundColor, raycastTarget: true);
            AddLayoutElement(go, preferredHeight: height);
            UnityEngine.UI.Image bg = go.GetComponent<UnityEngine.UI.Image>();
            UnityEngine.UI.Button btn = go.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = bg;

            TextMeshProUGUI label = CreateText("Label", go.transform, font, caption, fontSize, FontStyles.Bold, textColor, TextAlignmentOptions.Center);
            StretchFull(label.rectTransform, 16f, 8f);
            return btn;
        }

        private static GameObject CreatePanel(string name, Transform parent, Sprite whiteSprite, Color color, bool raycastTarget = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            go.transform.SetParent(parent, false);
            UnityEngine.UI.Image img = go.GetComponent<UnityEngine.UI.Image>();
            img.sprite = whiteSprite;
            img.color = color;
            img.raycastTarget = raycastTarget;
            return go;
        }

        private static GameObject CreateVerticalContainer(string name, Transform parent, float spacing, Sprite whiteSprite = null, Color? bgColor = null)
        {
            GameObject go = (bgColor.HasValue && whiteSprite != null)
                ? CreatePanel(name, parent, whiteSprite, bgColor.Value)
                : new GameObject(name, typeof(RectTransform));
            if (!(bgColor.HasValue && whiteSprite != null))
                go.transform.SetParent(parent, false);

            var layout = go.AddComponent<UnityEngine.UI.VerticalLayoutGroup>();
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            return go;
        }

        private static TextMeshProUGUI CreateText(
            string name,
            Transform parent,
            TMP_FontAsset font,
            string content,
            float fontSize,
            FontStyles style,
            Color color,
            TextAlignmentOptions alignment)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var tmp = go.GetComponent<TextMeshProUGUI>();
            if (font != null)
                tmp.font = font;
            tmp.text = content;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static void SetWordWrapping(TextMeshProUGUI tmp, bool enabled)
        {
#if UNITY_6000_0_OR_NEWER
            tmp.textWrappingMode = enabled ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
#else
            tmp.enableWordWrapping = enabled;
#endif
        }

        private static void AddLayoutElement(GameObject go, float preferredHeight = -1f, float flexibleHeight = -1f)
        {
            var le = go.AddComponent<UnityEngine.UI.LayoutElement>();
            if (preferredHeight >= 0f) le.preferredHeight = preferredHeight;
            if (flexibleHeight >= 0f) le.flexibleHeight = flexibleHeight;
        }

        private static void AddSpacer(Transform parent, float height)
        {
            var go = new GameObject("Spacer", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            AddLayoutElement(go, preferredHeight: height);
        }

        private static void StretchFull(RectTransform rt, float horizontalPadding = 0f, float verticalPadding = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(horizontalPadding, verticalPadding);
            rt.offsetMax = new Vector2(-horizontalPadding, -verticalPadding);
        }
    }
}
