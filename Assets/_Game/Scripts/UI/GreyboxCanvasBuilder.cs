using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace WinWithWords.UI
{
    public sealed class GreyboxUIRoot
    {
        public Canvas Canvas { get; }
        public AppShellController AppShell { get; }
        public GameplayUIController GameplayUI { get; }
        public ResultsController ResultsUI { get; }

        public GreyboxUIRoot(
            Canvas canvas,
            AppShellController appShell,
            GameplayUIController gameplayUI,
            ResultsController resultsUI)
        {
            Canvas = canvas;
            AppShell = appShell;
            GameplayUI = gameplayUI;
            ResultsUI = resultsUI;
        }
    }

    /// <summary>
    /// Constructs a clean, responsive Portrait (1080x1920) uGUI greybox hierarchy at runtime.
    /// Ensures EventSystem + InputSystemUIInputModule, GraphicRaycaster, SafeAreaFitter,
    /// readable high-contrast TMP text, and clear [MOCK] labeling.
    /// </summary>
    public static class GreyboxCanvasBuilder
    {
        private static Sprite _solidWhiteSprite;

        public static GreyboxUIRoot Build(Transform parent = null)
        {
            EnsureEventSystem();
            TMP_FontAsset font = GreyboxUITheme.ResolveFontAsset();

            var canvasGo = new GameObject("GreyboxMatchCanvas");
            if (parent != null)
                canvasGo.transform.SetParent(parent, false);

            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 0;

            var scaler = canvasGo.AddComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            canvasGo.AddComponent<UnityEngine.UI.GraphicRaycaster>();

            // Full-screen solid background (non-interactive)
            GameObject bg = CreatePanel("Background", canvasGo.transform, GreyboxUITheme.BackgroundNavy);
            StretchFull(bg.GetComponent<RectTransform>());

            // Safe area container
            GameObject safeRoot = new GameObject("SafeAreaRoot", typeof(RectTransform), typeof(SafeAreaFitter));
            safeRoot.transform.SetParent(canvasGo.transform, false);
            StretchFull(safeRoot.GetComponent<RectTransform>());

            // Top persistent [MOCK] environment banner
            GameObject mockBanner = CreatePanel("MockEnvironmentBanner", safeRoot.transform, GreyboxUITheme.MockBannerBg);
            RectTransform bannerRt = mockBanner.GetComponent<RectTransform>();
            bannerRt.anchorMin = new Vector2(0f, 1f);
            bannerRt.anchorMax = new Vector2(1f, 1f);
            bannerRt.pivot = new Vector2(0.5f, 1f);
            bannerRt.sizeDelta = new Vector2(0f, 64f);
            bannerRt.anchoredPosition = Vector2.zero;

            TextMeshProUGUI bannerText = CreateText(
                "MockBannerText",
                mockBanner.transform,
                font,
                "[MOCK SKILLZ • LOCAL SIMULATED 1V1 — NOT REAL ONLINE MULTIPLAYER]",
                24f,
                FontStyles.Bold,
                GreyboxUITheme.AccentGold,
                TextAlignmentOptions.Center);
            StretchFull(bannerText.rectTransform, 16f, 0f);

            // Content area below banner
            GameObject contentRoot = new GameObject("ContentRoot", typeof(RectTransform));
            contentRoot.transform.SetParent(safeRoot.transform, false);
            RectTransform contentRt = contentRoot.GetComponent<RectTransform>();
            contentRt.anchorMin = Vector2.zero;
            contentRt.anchorMax = Vector2.one;
            contentRt.offsetMin = new Vector2(40f, 40f);
            contentRt.offsetMax = new Vector2(-40f, -90f);

            // 0) App Shell Panels (Splash, Main Menu, How to Play, Settings)
            AppShellController appShellController = GreyboxAppShellBuilder.BuildAndAttach(
                canvasGo,
                contentRoot.transform,
                font,
                GetSolidWhiteSprite());

            // 1) Mock Lobby Panel (shown when entering / returning to Mock Skillz)
            GameObject lobbyPanel = BuildMockLobbyPanel(
                contentRoot.transform,
                font,
                out UnityEngine.UI.Button startMockMatchButton,
                out UnityEngine.UI.Button backToMainMenuButton);
            lobbyPanel.SetActive(false);

            // 2) Versus & Countdown Panel
            GameObject versusPanel = BuildVersusPanel(
                contentRoot.transform,
                font,
                out TextMeshProUGUI vsLocalName,
                out TextMeshProUGUI vsOpponentName,
                out TextMeshProUGUI vsCountdown);
            versusPanel.SetActive(false);

            // 3) Gameplay Panel
            GameObject gameplayPanel = BuildGameplayPanel(
                contentRoot.transform,
                font,
                out TextMeshProUGUI localNameLabel,
                out TextMeshProUGUI localScoreText,
                out TextMeshProUGUI opponentNameLabel,
                out TextMeshProUGUI opponentScoreText,
                out TextMeshProUGUI questionProgressText,
                out TextMeshProUGUI questionMetaText,
                out TextMeshProUGUI timerValueText,
                out UnityEngine.UI.Image timerFillImage,
                out TextMeshProUGUI questionBodyText,
                out TextMeshProUGUI feedbackBannerText,
                out UnityEngine.UI.Button[] optionButtons,
                out UnityEngine.UI.Image[] optionBackgrounds,
                out TextMeshProUGUI[] optionLabels);
            gameplayPanel.SetActive(false);

            // 4) Final Results Panel
            GameObject resultsPanel = BuildResultsPanel(
                contentRoot.transform,
                font,
                out TextMeshProUGUI outcomeHeader,
                out TextMeshProUGUI outcomeSubtitle,
                out TextMeshProUGUI localSummary,
                out TextMeshProUGUI opponentSummary,
                out TextMeshProUGUI submissionStatus,
                out UnityEngine.UI.Button playAgainButton,
                out UnityEngine.UI.Button returnSkillzButton,
                out PlaceholderResultsAnimator animator);
            resultsPanel.SetActive(false);

            GameplayUIController gameplayController = canvasGo.AddComponent<GameplayUIController>();
            gameplayController.Bind(
                lobbyPanel,
                versusPanel,
                gameplayPanel,
                bannerText,
                vsLocalName,
                vsOpponentName,
                vsCountdown,
                localNameLabel,
                localScoreText,
                opponentNameLabel,
                opponentScoreText,
                questionProgressText,
                questionMetaText,
                timerValueText,
                timerFillImage,
                questionBodyText,
                feedbackBannerText,
                optionButtons,
                optionBackgrounds,
                optionLabels,
                startMockMatchButton,
                backToMainMenuButton);

            ResultsController resultsController = canvasGo.AddComponent<ResultsController>();
            resultsController.Bind(
                resultsPanel,
                outcomeHeader,
                outcomeSubtitle,
                localSummary,
                opponentSummary,
                submissionStatus,
                playAgainButton,
                returnSkillzButton,
                animator);

            return new GreyboxUIRoot(canvas, appShellController, gameplayController, resultsController);
        }

        private static GameObject BuildMockLobbyPanel(
            Transform parent,
            TMP_FontAsset font,
            out UnityEngine.UI.Button startButton,
            out UnityEngine.UI.Button backToMainMenuButton)
        {
            GameObject panel = CreateVerticalContainer("MockLobbyPanel", parent, 32f);
            StretchFull(panel.GetComponent<RectTransform>());

            AddSpacer(panel.transform, 140f);

            TextMeshProUGUI title = CreateText(
                "LobbyTitle", panel.transform, font, "WIN WITH WORDS", 68f, FontStyles.Bold,
                GreyboxUITheme.AccentGold, TextAlignmentOptions.Center);
            AddLayoutElement(title.gameObject, preferredHeight: 90f);

            TextMeshProUGUI subtitle = CreateText(
                "LobbySubtitle", panel.transform, font,
                "[MOCK SKILLZ LOBBY]\nPractice Word Battle • 8 Timed Questions • Non-Cash Dev Simulation",
                30f, FontStyles.Normal, GreyboxUITheme.TextSecondary, TextAlignmentOptions.Center);
            AddLayoutElement(subtitle.gameObject, preferredHeight: 110f);

            AddSpacer(panel.transform, 70f);

            startButton = CreateActionButton(
                "StartMockMatchButton", panel.transform, font,
                "START NEW [MOCK] 1V1 MATCH", GreyboxUITheme.AccentGold, GreyboxUITheme.TextDark, 120f);

            backToMainMenuButton = CreateActionButton(
                "BackToMainMenuButton", panel.transform, font,
                "BACK TO MAIN MENU", GreyboxUITheme.ButtonDefault, GreyboxUITheme.TextPrimary, 104f);

            AddSpacer(panel.transform, 160f);
            return panel;
        }

        private static GameObject BuildVersusPanel(
            Transform parent,
            TMP_FontAsset font,
            out TextMeshProUGUI localName,
            out TextMeshProUGUI opponentName,
            out TextMeshProUGUI countdownText)
        {
            GameObject panel = CreateVerticalContainer("VersusPanel", parent, 36f);
            StretchFull(panel.GetComponent<RectTransform>());

            AddSpacer(panel.transform, 120f);

            TextMeshProUGUI title = CreateText(
                "Title", panel.transform, font, "WIN WITH WORDS", 62f, FontStyles.Bold,
                GreyboxUITheme.TextPrimary, TextAlignmentOptions.Center);
            AddLayoutElement(title.gameObject, preferredHeight: 84f);

            GameObject localCard = CreatePanel("LocalPlayerCard", panel.transform, GreyboxUITheme.PlayerBlue);
            AddLayoutElement(localCard, preferredHeight: 150f);
            localName = CreateText(
                "LocalPlayerName", localCard.transform, font, "[MOCK] SkyPilot_You", 40f, FontStyles.Bold,
                GreyboxUITheme.TextPrimary, TextAlignmentOptions.Center);
            StretchFull(localName.rectTransform, 24f, 16f);

            TextMeshProUGUI vsText = CreateText(
                "VsBadge", panel.transform, font, "VS", 72f, FontStyles.Bold,
                GreyboxUITheme.AccentGold, TextAlignmentOptions.Center);
            AddLayoutElement(vsText.gameObject, preferredHeight: 96f);

            GameObject oppCard = CreatePanel("OpponentPlayerCard", panel.transform, GreyboxUITheme.OpponentCoral);
            AddLayoutElement(oppCard, preferredHeight: 150f);
            opponentName = CreateText(
                "OpponentPlayerName", oppCard.transform, font, "[MOCK] AceRival_Sim", 40f, FontStyles.Bold,
                GreyboxUITheme.TextPrimary, TextAlignmentOptions.Center);
            StretchFull(opponentName.rectTransform, 24f, 16f);

            AddSpacer(panel.transform, 60f);

            countdownText = CreateText(
                "CountdownText", panel.transform, font, "STARTING IN 3", 52f, FontStyles.Bold,
                GreyboxUITheme.AccentGold, TextAlignmentOptions.Center);
            AddLayoutElement(countdownText.gameObject, preferredHeight: 90f);

            AddSpacer(panel.transform, 120f);
            return panel;
        }

        private static GameObject BuildGameplayPanel(
            Transform parent,
            TMP_FontAsset font,
            out TextMeshProUGUI localNameLabel,
            out TextMeshProUGUI localScoreText,
            out TextMeshProUGUI opponentNameLabel,
            out TextMeshProUGUI opponentScoreText,
            out TextMeshProUGUI questionProgressText,
            out TextMeshProUGUI questionMetaText,
            out TextMeshProUGUI timerValueText,
            out UnityEngine.UI.Image timerFillImage,
            out TextMeshProUGUI questionBodyText,
            out TextMeshProUGUI feedbackBannerText,
            out UnityEngine.UI.Button[] optionButtons,
            out UnityEngine.UI.Image[] optionBackgrounds,
            out TextMeshProUGUI[] optionLabels)
        {
            GameObject panel = CreateVerticalContainer("GameplayPanel", parent, 24f);
            StretchFull(panel.GetComponent<RectTransform>());

            // Header Title
            TextMeshProUGUI header = CreateText(
                "HeaderTitle", panel.transform, font, "WIN WITH WORDS", 42f, FontStyles.Bold,
                GreyboxUITheme.TextPrimary, TextAlignmentOptions.Center);
            AddLayoutElement(header.gameObject, preferredHeight: 58f);

            // Score Cards Row
            GameObject scoreRow = CreateHorizontalContainer("ScoreRow", panel.transform, 24f);
            AddLayoutElement(scoreRow, preferredHeight: 150f);

            GameObject localCard = CreateVerticalContainer("LocalScoreCard", scoreRow.transform, 6f, GreyboxUITheme.PlayerBlue);
            localNameLabel = CreateText("LocalName", localCard.transform, font, "YOU", 24f, FontStyles.Bold, GreyboxUITheme.TextPrimary, TextAlignmentOptions.Center);
            localScoreText = CreateText("LocalScore", localCard.transform, font, "0", 52f, FontStyles.Bold, GreyboxUITheme.TextPrimary, TextAlignmentOptions.Center);
            AddLayoutElement(localNameLabel.gameObject, preferredHeight: 40f);
            AddLayoutElement(localScoreText.gameObject, preferredHeight: 74f);

            GameObject oppCard = CreateVerticalContainer("OpponentScoreCard", scoreRow.transform, 6f, GreyboxUITheme.OpponentCoral);
            opponentNameLabel = CreateText("OpponentName", oppCard.transform, font, "[MOCK] OPPONENT", 24f, FontStyles.Bold, GreyboxUITheme.TextPrimary, TextAlignmentOptions.Center);
            opponentScoreText = CreateText("OpponentScore", oppCard.transform, font, "0", 52f, FontStyles.Bold, GreyboxUITheme.TextPrimary, TextAlignmentOptions.Center);
            AddLayoutElement(opponentNameLabel.gameObject, preferredHeight: 40f);
            AddLayoutElement(opponentScoreText.gameObject, preferredHeight: 74f);

            // Question Progress & Meta
            questionProgressText = CreateText(
                "QuestionProgress", panel.transform, font, "QUESTION 1 OF 8", 32f, FontStyles.Bold,
                GreyboxUITheme.TextPrimary, TextAlignmentOptions.Center);
            AddLayoutElement(questionProgressText.gameObject, preferredHeight: 44f);

            questionMetaText = CreateText(
                "QuestionMeta", panel.transform, font, "VOCABULARY • EASY", 24f, FontStyles.Normal,
                GreyboxUITheme.TextSecondary, TextAlignmentOptions.Center);
            AddLayoutElement(questionMetaText.gameObject, preferredHeight: 34f);

            // Timer Number
            GameObject timerBox = CreatePanel("TimerBadge", panel.transform, GreyboxUITheme.CardSurface);
            AddLayoutElement(timerBox, preferredHeight: 84f);
            timerValueText = CreateText(
                "TimerValue", timerBox.transform, font, "10", 52f, FontStyles.Bold,
                GreyboxUITheme.AccentGold, TextAlignmentOptions.Center);
            StretchFull(timerValueText.rectTransform);

            // Timer Progress Bar
            GameObject timerTrack = CreatePanel("TimerTrack", panel.transform, GreyboxUITheme.TimerTrackBg);
            AddLayoutElement(timerTrack, preferredHeight: 24f);
            GameObject timerFillGo = new GameObject("TimerFill", typeof(RectTransform), typeof(UnityEngine.UI.Image));
            timerFillGo.transform.SetParent(timerTrack.transform, false);
            StretchFull(timerFillGo.GetComponent<RectTransform>());
            timerFillImage = timerFillGo.GetComponent<UnityEngine.UI.Image>();
            timerFillImage.sprite = GetSolidWhiteSprite();
            timerFillImage.color = GreyboxUITheme.TimerNormalFill;
            timerFillImage.type = UnityEngine.UI.Image.Type.Filled;
            timerFillImage.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            timerFillImage.fillOrigin = (int)UnityEngine.UI.Image.OriginHorizontal.Left;
            timerFillImage.fillAmount = 1f;
            timerFillImage.raycastTarget = false;

            // Question Card
            GameObject questionCard = CreatePanel("QuestionCard", panel.transform, GreyboxUITheme.CardSurface);
            AddLayoutElement(questionCard, preferredHeight: 260f, flexibleHeight: 1f);
            questionBodyText = CreateText(
                "QuestionBody", questionCard.transform, font, "Loading question...", 38f, FontStyles.Bold,
                GreyboxUITheme.TextPrimary, TextAlignmentOptions.Center);
            SetWordWrapping(questionBodyText, true);
            StretchFull(questionBodyText.rectTransform, 32f, 24f);

            // Feedback Status Banner
            feedbackBannerText = CreateText(
                "FeedbackBanner", panel.transform, font, "Tap one answer — locks immediately", 30f, FontStyles.Bold,
                GreyboxUITheme.TextSecondary, TextAlignmentOptions.Center);
            AddLayoutElement(feedbackBannerText.gameObject, preferredHeight: 52f);

            // 4 Answer Option Buttons
            optionButtons = new UnityEngine.UI.Button[4];
            optionBackgrounds = new UnityEngine.UI.Image[4];
            optionLabels = new TextMeshProUGUI[4];

            for (int i = 0; i < 4; i++)
            {
                GameObject btnGo = CreatePanel($"OptionButton_{i}", panel.transform, GreyboxUITheme.ButtonDefault, raycastTarget: true);
                AddLayoutElement(btnGo, preferredHeight: 126f);

                UnityEngine.UI.Image bgImg = btnGo.GetComponent<UnityEngine.UI.Image>();
                UnityEngine.UI.Button btn = btnGo.AddComponent<UnityEngine.UI.Button>();
                btn.targetGraphic = bgImg;

                TextMeshProUGUI label = CreateText(
                    "Label", btnGo.transform, font, $"Option {i + 1}", 34f, FontStyles.Bold,
                    GreyboxUITheme.TextPrimary, TextAlignmentOptions.MidlineLeft);
                SetWordWrapping(label, true);
                StretchFull(label.rectTransform, 36f, 12f);

                optionButtons[i] = btn;
                optionBackgrounds[i] = bgImg;
                optionLabels[i] = label;
            }

            return panel;
        }

        private static GameObject BuildResultsPanel(
            Transform parent,
            TMP_FontAsset font,
            out TextMeshProUGUI outcomeHeader,
            out TextMeshProUGUI outcomeSubtitle,
            out TextMeshProUGUI localSummary,
            out TextMeshProUGUI opponentSummary,
            out TextMeshProUGUI submissionStatus,
            out UnityEngine.UI.Button playAgainButton,
            out UnityEngine.UI.Button returnSkillzButton,
            out PlaceholderResultsAnimator animator)
        {
            GameObject panel = CreateVerticalContainer("ResultsPanel", parent, 26f);
            StretchFull(panel.GetComponent<RectTransform>());

            outcomeHeader = CreateText(
                "OutcomeHeader", panel.transform, font, "VICTORY!", 76f, FontStyles.Bold,
                GreyboxUITheme.AccentGold, TextAlignmentOptions.Center);
            AddLayoutElement(outcomeHeader.gameObject, preferredHeight: 96f);

            outcomeSubtitle = CreateText(
                "OutcomeSubtitle", panel.transform, font, "[MOCK LOCAL 1V1]", 28f, FontStyles.Normal,
                GreyboxUITheme.TextSecondary, TextAlignmentOptions.Center);
            AddLayoutElement(outcomeSubtitle.gameObject, preferredHeight: 42f);

            // Placeholder 2D Plane Battle Stage (explicitly placeholder geometry)
            GameObject stage = CreatePanel("PlaceholderPlaneStage", panel.transform, GreyboxUITheme.CardSurface);
            AddLayoutElement(stage, preferredHeight: 360f);

            GameObject localCraft = CreatePanel("LocalCraftPlaceholder", stage.transform, GreyboxUITheme.PlayerBlue);
            RectTransform localRt = localCraft.GetComponent<RectTransform>();
            localRt.sizeDelta = new Vector2(140f, 54f);
            TextMeshProUGUI localTag = CreateText("Tag", localCraft.transform, font, "YOU ▶", 24f, FontStyles.Bold, GreyboxUITheme.TextPrimary, TextAlignmentOptions.Center);
            StretchFull(localTag.rectTransform);

            GameObject oppCraft = CreatePanel("OpponentCraftPlaceholder", stage.transform, GreyboxUITheme.OpponentCoral);
            RectTransform oppRt = oppCraft.GetComponent<RectTransform>();
            oppRt.sizeDelta = new Vector2(150f, 54f);
            TextMeshProUGUI oppTag = CreateText("Tag", oppCraft.transform, font, "◀ MOCK", 24f, FontStyles.Bold, GreyboxUITheme.TextPrimary, TextAlignmentOptions.Center);
            StretchFull(oppTag.rectTransform);

            GameObject projectile = CreatePanel("ProjectilePlaceholder", stage.transform, GreyboxUITheme.AccentGold);
            RectTransform projRt = projectile.GetComponent<RectTransform>();
            projRt.sizeDelta = new Vector2(48f, 14f);

            GameObject burst = CreatePanel("BurstPlaceholder", stage.transform, GreyboxUITheme.TimerWarningFill);
            RectTransform burstRt = burst.GetComponent<RectTransform>();
            burstRt.sizeDelta = new Vector2(90f, 90f);
            TextMeshProUGUI burstTag = CreateText("Tag", burst.transform, font, "HIT!", 24f, FontStyles.Bold, GreyboxUITheme.TextPrimary, TextAlignmentOptions.Center);
            StretchFull(burstTag.rectTransform);

            TextMeshProUGUI animCaption = CreateText(
                "AnimCaption", stage.transform, font, "[PLACEHOLDER ANIMATION]", 22f, FontStyles.Italic,
                GreyboxUITheme.TextSecondary, TextAlignmentOptions.Bottom);
            StretchFull(animCaption.rectTransform, 16f, 14f);

            animator = stage.AddComponent<PlaceholderResultsAnimator>();
            animator.Bind(localRt, oppRt, projRt, burstRt, animCaption);

            // Final Score Cards
            GameObject scoreRow = CreateHorizontalContainer("FinalScoreRow", panel.transform, 24f);
            AddLayoutElement(scoreRow, preferredHeight: 200f);

            GameObject localCard = CreatePanel("FinalLocalCard", scoreRow.transform, GreyboxUITheme.PlayerBlue);
            localSummary = CreateText("LocalSummary", localCard.transform, font, "YOU\n0\n0 / 8 Correct", 28f, FontStyles.Bold, GreyboxUITheme.TextPrimary, TextAlignmentOptions.Center);
            StretchFull(localSummary.rectTransform, 16f, 16f);

            GameObject oppCard = CreatePanel("FinalOpponentCard", scoreRow.transform, GreyboxUITheme.OpponentCoral);
            opponentSummary = CreateText("OpponentSummary", oppCard.transform, font, "OPPONENT\n0\n0 / 8 Correct", 28f, FontStyles.Bold, GreyboxUITheme.TextPrimary, TextAlignmentOptions.Center);
            StretchFull(opponentSummary.rectTransform, 16f, 16f);

            // Mock Skillz Score Submission Status
            submissionStatus = CreateText(
                "SubmissionStatus", panel.transform, font, "[MOCK SKILLZ] Score submitted", 26f, FontStyles.Normal,
                GreyboxUITheme.TextSecondary, TextAlignmentOptions.Center);
            SetWordWrapping(submissionStatus, true);
            AddLayoutElement(submissionStatus.gameObject, preferredHeight: 80f);

            // Action Buttons
            playAgainButton = CreateActionButton(
                "PlayAgainButton", panel.transform, font,
                "PLAY AGAIN (MOCK 1V1)", GreyboxUITheme.AccentGold, GreyboxUITheme.TextDark, 114f);

            returnSkillzButton = CreateActionButton(
                "ReturnToSkillzButton", panel.transform, font,
                "RETURN TO [MOCK] SKILLZ", GreyboxUITheme.ButtonDefault, GreyboxUITheme.TextPrimary, 104f);

            return panel;
        }

        private static UnityEngine.UI.Button CreateActionButton(
            string name,
            Transform parent,
            TMP_FontAsset font,
            string caption,
            Color backgroundColor,
            Color textColor,
            float height)
        {
            GameObject go = CreatePanel(name, parent, backgroundColor, raycastTarget: true);
            AddLayoutElement(go, preferredHeight: height);
            UnityEngine.UI.Image bg = go.GetComponent<UnityEngine.UI.Image>();
            UnityEngine.UI.Button btn = go.AddComponent<UnityEngine.UI.Button>();
            btn.targetGraphic = bg;

            TextMeshProUGUI label = CreateText("Label", go.transform, font, caption, 34f, FontStyles.Bold, textColor, TextAlignmentOptions.Center);
            StretchFull(label.rectTransform, 20f, 10f);
            return btn;
        }

        private static GameObject CreatePanel(string name, Transform parent, Color color, bool raycastTarget = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(UnityEngine.UI.Image));
            go.transform.SetParent(parent, false);
            UnityEngine.UI.Image img = go.GetComponent<UnityEngine.UI.Image>();
            img.sprite = GetSolidWhiteSprite();
            img.color = color;
            img.raycastTarget = raycastTarget;
            return go;
        }

        private static GameObject CreateVerticalContainer(string name, Transform parent, float spacing, Color? bgColor = null)
        {
            GameObject go = bgColor.HasValue
                ? CreatePanel(name, parent, bgColor.Value)
                : new GameObject(name, typeof(RectTransform));
            if (!bgColor.HasValue)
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

        private static GameObject CreateHorizontalContainer(string name, Transform parent, float spacing)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);

            var layout = go.AddComponent<UnityEngine.UI.HorizontalLayoutGroup>();
            layout.spacing = spacing;
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = true;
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

        private static void EnsureEventSystem()
        {
            if (Object.FindAnyObjectByType<EventSystem>() != null)
                return;

            var esGo = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            esGo.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }

        private static void SetWordWrapping(TextMeshProUGUI tmp, bool enabled)
        {
#if UNITY_6000_0_OR_NEWER
            tmp.textWrappingMode = enabled ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
#else
            tmp.enableWordWrapping = enabled;
#endif
        }

        private static Sprite GetSolidWhiteSprite()
        {
            if (_solidWhiteSprite == null)
            {
                Texture2D tex = Texture2D.whiteTexture;
                _solidWhiteSprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            }
            return _solidWhiteSprite;
        }
    }
}
