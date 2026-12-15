using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public sealed class BowlingUI : MonoBehaviour
{
    [SerializeField] Color panelColor = new Color(0.025f, 0.055f, 0.085f, 0.94f);
    [SerializeField] Color accentColor = new Color(0.12f, 0.82f, 0.78f, 1f);
    [SerializeField] Color goldColor = new Color(1f, 0.72f, 0.32f, 1f);
    [SerializeField] Color mutedColor = new Color(0.66f, 0.75f, 0.82f, 1f);

    sealed class FrameDisplay
    {
        public Image Background;
        public TMP_Text Number;
        public TMP_Text Rolls;
        public TMP_Text Total;
    }

    BowlingGameFlow gameFlow;
    BowlingScoreManager scores;
    Canvas canvas;
    GameObject gameplayHud;
    GameObject titlePanel;
    GameObject pausePanel;
    GameObject completePanel;
    readonly FrameDisplay[] frameDisplays = new FrameDisplay[10];
    TMP_Text frameText;
    TMP_Text completeTitleText;
    TMP_Text completeCaptionText;
    TMP_Text completeScoreText;
    TMP_Text totalScoreText;
    TMP_Text scoreCaptionText;
    TMP_Text aimText;
    RectTransform aimTrackRect;
    RectTransform aimMarkerRect;
    Slider powerSlider;
    TMP_Text powerText;
    TMP_Text ballsRemainingText;
    TMP_Text roundPinfallText;
    readonly Image[] ballIndicators = new Image[3];
    Image rollResultPanel;
    TMP_Text rollResultText;
    [SerializeField] TMP_Text overheadScoreboardText;
    float rollResultTimer;
    int lastRollBallNumber;
    int lastRollPinfall;
    TMP_FontAsset interfaceFont;
    bool initialized;

    internal TMP_Text OverheadScoreboardText => overheadScoreboardText;

    public void Initialize(InputActionAsset actionsAsset, BowlingGameFlow flow)
    {
        gameFlow = flow;
        if (initialized)
            return;

        if (Resources.Load<TMP_Settings>("TMP Settings") == null)
        {
            Debug.LogError("Import TMP Essential Resources from Window > TextMeshPro before starting the game.", this);
            return;
        }

        interfaceFont = TMP_Settings.defaultFontAsset;
        if (interfaceFont == null)
            interfaceFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        if (interfaceFont == null)
        {
            Debug.LogError("TextMeshPro has no default font asset. Import TMP Essential Resources from Window > TextMeshPro.", this);
            return;
        }

        CreateEventSystem(actionsAsset);
        CreateCanvas();
        CreateHud();
        CreateTitlePanel();
        CreatePausePanel();
        CreateCompletePanel();
        initialized = true;
    }

    public void SetState(BowlingGameFlow.GameState state)
    {
        if (!initialized)
            return;

        gameplayHud.SetActive(state != BowlingGameFlow.GameState.Title);
        titlePanel.SetActive(state == BowlingGameFlow.GameState.Title);
        pausePanel.SetActive(state == BowlingGameFlow.GameState.Paused);
        completePanel.SetActive(state == BowlingGameFlow.GameState.Complete);
    }

    public void UpdateRoundStatus(int round, int ballsRemaining, int roundPins, int standingPins, int totalPins)
    {
        if (!initialized)
            return;

        ballsRemaining = Mathf.Clamp(ballsRemaining, 0, ballIndicators.Length);
        frameText.text = "ROUND " + round.ToString("00") + "   " + roundPins + "/8 PINS";
        scoreCaptionText.text = "TOTAL PINFALL";
        totalScoreText.text = totalPins.ToString("000");
        ballsRemainingText.text = ballsRemaining.ToString();
        roundPinfallText.text = "ROUND PINS   " + roundPins + "/8     |     STANDING   " + standingPins;
        for (int i = 0; i < ballIndicators.Length; i++)
            ballIndicators[i].color = i < ballsRemaining
                ? accentColor
                : new Color(1f, 1f, 1f, 0.12f);
        if (overheadScoreboardText != null)
        {
            string lastRoll = lastRollBallNumber == 0
                ? "--"
                : "BALL " + lastRollBallNumber + "  +" + lastRollPinfall;
            overheadScoreboardText.text = "STRIKE ZONE  /  LANE 01\n" +
                                          "BALLS " + ballsRemaining + "/3   PINS " + standingPins + "/8\n" +
                                          "LAST " + lastRoll + "   SCORE " + totalPins.ToString("000");
        }
    }

    public void ResetScoreboard()
    {
        lastRollBallNumber = 0;
        lastRollPinfall = 0;
    }

    public void SetAimAndPower(float targetOffsetMeters, float power, float minimumPower, float maximumPower,
        float maximumTargetOffsetMeters, bool ballHeld, bool ballInPickupRange, bool ballInFlight)
    {
        if (!initialized)
            return;

        string aimLabel = Mathf.Abs(targetOffsetMeters) < 0.005f
            ? "CENTER"
            : (targetOffsetMeters > 0f ? "RIGHT " : "LEFT ") +
              Mathf.Abs(targetOffsetMeters).ToString("0.00") + " m";
        aimText.text = ballHeld
            ? "TARGET   " + aimLabel
            : ballInPickupRange ? "E   PICK UP BALL"
            : ballInFlight ? "BALL IN PLAY"
            : gameFlow != null && gameFlow.BallsRemaining == 0 ? "GAME OVER"
            : "WALK TO BALL RETURN";
        float aimNormalized = maximumTargetOffsetMeters > 0f
            ? Mathf.Clamp(targetOffsetMeters / maximumTargetOffsetMeters, -1f, 1f)
            : 0f;
        if (aimMarkerRect != null && aimTrackRect != null)
            aimMarkerRect.anchoredPosition = new Vector2(aimNormalized * aimTrackRect.rect.width * 0.5f, 0f);
        if (aimTrackRect != null)
            aimTrackRect.gameObject.SetActive(ballHeld);
        int powerPercent = Mathf.RoundToInt(Mathf.InverseLerp(minimumPower, maximumPower, power) * 100f);
        powerText.text = ballHeld
            ? "POWER   " + powerPercent.ToString("00") + "%   |   MOUSE UP: CHARGE"
            : "THROW POWER   --%";
        powerSlider.value = Mathf.InverseLerp(minimumPower, maximumPower, power);
    }

    public void ShowRollingHint()
    {
        if (initialized && gameFlow != null && gameFlow.CanControl)
        {
            rollResultText.text = "E: PICK UP / DROP     TURN TO AIM ALONG THE DOTTED GUIDE     LEFT CLICK: THROW";
            rollResultPanel.gameObject.SetActive(true);
            rollResultTimer = 2.4f;
        }
    }

    public void ShowRollResult(int ballNumber, int pinsKnockedDown, int roundPinfall)
    {
        if (!initialized)
            return;

        lastRollBallNumber = ballNumber;
        lastRollPinfall = pinsKnockedDown;
        string pinText = pinsKnockedDown == 1 ? " PIN" : " PINS";
        rollResultText.text = roundPinfall == 8
            ? "ALL 8 PINS DOWN"
            : "BALL " + ballNumber + "   |   " + pinsKnockedDown + pinText +
              "   |   ROUND " + roundPinfall + "/8";

        rollResultPanel.gameObject.SetActive(true);
        rollResultTimer = 2.4f;
    }

    public void ShowGameResult(bool clearedRack, int totalPinfall, int throwsUsed, int pinsRemaining)
    {
        if (!initialized)
            return;

        completeTitleText.text = clearedRack ? "RACK CLEARED!" : "OUT OF THROWS";
        completeTitleText.color = clearedRack ? accentColor : goldColor;
        completeCaptionText.text = clearedRack
            ? "ALL EIGHT PINS DOWN IN " + throwsUsed + (throwsUsed == 1 ? " THROW" : " THROWS")
            : pinsRemaining + (pinsRemaining == 1 ? " PIN LEFT" : " PINS LEFT") +
              " AFTER " + throwsUsed + " THROWS";
        completeScoreText.text = totalPinfall.ToString("00") + " / 8";
    }

    void Update()
    {
        if (!initialized || rollResultTimer <= 0f)
            return;

        rollResultTimer -= Time.unscaledDeltaTime;
        if (rollResultTimer <= 0f)
            rollResultPanel.gameObject.SetActive(false);
    }

    void CreateEventSystem(InputActionAsset actionsAsset)
    {
        EventSystem eventSystem = FindAnyObjectByType<EventSystem>();
        if (eventSystem == null)
        {
            GameObject eventObject = new GameObject("EventSystem");
            eventObject.transform.SetParent(transform, false);
            eventSystem = eventObject.AddComponent<EventSystem>();
        }

        InputSystemUIInputModule module = eventSystem.GetComponent<InputSystemUIInputModule>();
        if (module == null)
            module = eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();

        if (actionsAsset == null)
            return;

        module.point = CreateActionReference(actionsAsset, "UI/Point");
        module.leftClick = CreateActionReference(actionsAsset, "UI/Click");
        module.rightClick = CreateActionReference(actionsAsset, "UI/RightClick");
        module.middleClick = CreateActionReference(actionsAsset, "UI/MiddleClick");
        module.scrollWheel = CreateActionReference(actionsAsset, "UI/ScrollWheel");
        module.move = CreateActionReference(actionsAsset, "UI/Navigate");
        module.submit = CreateActionReference(actionsAsset, "UI/Submit");
        module.cancel = CreateActionReference(actionsAsset, "UI/Cancel");
    }

    static InputActionReference CreateActionReference(InputActionAsset asset, string actionName)
    {
        InputAction action = asset.FindAction(actionName, false);
        if (action == null)
        {
            Debug.LogError("The input asset is missing the required UI action: " + actionName + ".");
            return null;
        }
        return InputActionReference.Create(action);
    }

    void CreateCanvas()
    {
        GameObject canvasObject = new GameObject("StrikeZone_UI");
        canvasObject.transform.SetParent(transform, false);
        canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 20;
        CanvasScaler scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasObject.AddComponent<GraphicRaycaster>();
        gameplayHud = new GameObject("Gameplay_HUD", typeof(RectTransform));
        gameplayHud.transform.SetParent(canvas.transform, false);
        RectTransform hudRect = gameplayHud.GetComponent<RectTransform>();
        hudRect.anchorMin = Vector2.zero;
        hudRect.anchorMax = Vector2.one;
        hudRect.offsetMin = Vector2.zero;
        hudRect.offsetMax = Vector2.zero;
    }

    void CreateHud()
    {
        Image topBar = CreatePanel("Top_Bar", gameplayHud.transform, new Vector2(0f, 1f), Vector2.one,
            new Vector2(0f, 1f), new Vector2(0f, -62f), new Vector2(0f, 0f), panelColor);
        CreateText("Brand", topBar.transform, "STRIKE ZONE", 25, Color.white,
            TextAnchor.MiddleLeft, new Vector2(34f, 12f), new Vector2(360f, -8f));
        CreateText("Lane_Label", topBar.transform, "LANE 01    /    OPEN PLAY", 12, mutedColor,
            TextAnchor.MiddleLeft, new Vector2(36f, -22f), new Vector2(360f, -48f));
        CreateText("Pause_Hint", topBar.transform, "ESC   PAUSE", 14, goldColor,
            TextAnchor.MiddleCenter, new Vector2(-190f, -12f), new Vector2(-34f, -48f));

        Image inventoryPanel = CreatePanel("Ball_Inventory", gameplayHud.transform,
            new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f),
            new Vector2(28f, -170f), new Vector2(-28f, -68f), new Color(0.018f, 0.035f, 0.055f, 0.88f));
        CreateText("Balls_Left_Label", inventoryPanel.transform, "BALLS LEFT", 13, goldColor,
            TextAnchor.MiddleLeft, new Vector2(24f, 12f), new Vector2(180f, -12f));
        ballsRemainingText = CreateText("Balls_Remaining", inventoryPanel.transform, "3", 35, Color.white,
            TextAnchor.MiddleCenter, new Vector2(184f, 4f), new Vector2(236f, -4f));
        for (int i = 0; i < ballIndicators.Length; i++)
        {
            float left = 270f + i * 48f;
            ballIndicators[i] = CreatePanel("Ball_Indicator_" + (i + 1), inventoryPanel.transform,
                new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(left, -12f), new Vector2(left + 24f, 12f), accentColor);
        }
        roundPinfallText = CreateText("Round_Pinfall", inventoryPanel.transform, "ROUND PINS   0/8",
            15, Color.white, TextAnchor.MiddleRight, new Vector2(-470f, 8f), new Vector2(-24f, -8f));

        Image frameCard = CreatePanel("Current_Frame_Card", gameplayHud.transform,
            Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(32f, 34f), new Vector2(350f, 150f), panelColor);
        CreateText("Frame_Caption", frameCard.transform, "CURRENT ROUND", 12, goldColor,
            TextAnchor.MiddleLeft, new Vector2(18f, 78f), new Vector2(-18f, -4f));
        frameText = CreateText("Current_Frame", frameCard.transform, "ROUND 01   0/8 PINS", 23, Color.white,
            TextAnchor.MiddleLeft, new Vector2(18f, 42f), new Vector2(-18f, -34f));
        scoreCaptionText = CreateText("Score_Caption", frameCard.transform, "TOTAL PINFALL", 11, mutedColor,
            TextAnchor.MiddleLeft, new Vector2(18f, 12f), new Vector2(160f, -68f));
        totalScoreText = CreateText("Score_Value", frameCard.transform, "000", 23, accentColor,
            TextAnchor.MiddleRight, new Vector2(160f, 8f), new Vector2(-18f, -64f));
        rollResultPanel = CreatePanel("Roll_Result_Banner", gameplayHud.transform,
            new Vector2(0.5f, 0.72f), new Vector2(0.5f, 0.72f), new Vector2(0.5f, 0.5f),
            new Vector2(-220f, -38f), new Vector2(220f, 38f), new Color(0.018f, 0.045f, 0.065f, 0.9f));
        rollResultText = CreateText("Roll_Result_Text", rollResultPanel.transform, string.Empty, 25, goldColor,
            TextAnchor.MiddleCenter, new Vector2(10f, 4f), new Vector2(-10f, -4f));
        rollResultPanel.gameObject.SetActive(false);

        Image powerCard = CreatePanel("Throw_HUD", gameplayHud.transform,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
            new Vector2(-230f, 34f), new Vector2(230f, 150f), panelColor);
        aimText = CreateText("Aim_Readout", powerCard.transform, "AIM   CENTER", 14, Color.white,
            TextAnchor.MiddleLeft, new Vector2(18f, 77f), new Vector2(-18f, -3f));
        CreateAimIndicator(powerCard.transform);
        powerText = CreateText("Power_Readout", powerCard.transform, "THROW POWER     30%", 12, goldColor,
            TextAnchor.MiddleLeft, new Vector2(18f, 35f), new Vector2(-18f, -43f));
        GameObject sliderObject = new GameObject("Power_Indicator", typeof(RectTransform), typeof(Slider));
        sliderObject.transform.SetParent(powerCard.transform, false);
        RectTransform sliderRect = sliderObject.GetComponent<RectTransform>();
        sliderRect.anchorMin = new Vector2(0f, 0f);
        sliderRect.anchorMax = new Vector2(1f, 0f);
        sliderRect.pivot = new Vector2(0.5f, 0f);
        sliderRect.offsetMin = new Vector2(18f, 14f);
        sliderRect.offsetMax = new Vector2(-18f, 26f);
        powerSlider = sliderObject.GetComponent<Slider>();
        GameObject trackObject = CreatePanel("Track", sliderObject.transform, Vector2.zero, Vector2.one,
            Vector2.zero, Vector2.zero, Vector2.zero, new Color(1f, 1f, 1f, 0.1f)).gameObject;
        GameObject fillObject = CreatePanel("Fill", sliderObject.transform, Vector2.zero, Vector2.one,
            Vector2.zero, Vector2.zero, Vector2.zero, accentColor).gameObject;
        RectTransform fillRect = fillObject.GetComponent<RectTransform>();
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;
        powerSlider.fillRect = fillRect;
        powerSlider.targetGraphic = trackObject.GetComponent<Image>();
        powerSlider.interactable = false;
        powerSlider.minValue = 0f;
        powerSlider.maxValue = 1f;
        powerSlider.value = 0.4f;

        Image controlsCard = CreatePanel("Controls_Card", gameplayHud.transform,
            new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f),
            new Vector2(-392f, 34f), new Vector2(-32f, 150f), panelColor);
        CreateText("Controls_Caption", controlsCard.transform, "QUICK CONTROLS", 12, goldColor,
            TextAnchor.MiddleLeft, new Vector2(18f, 86f), new Vector2(-18f, -4f));
        CreateText("Controls_First_Row", controlsCard.transform, "WASD MOVE    /    MOUSE LOOK", 12, Color.white,
            TextAnchor.MiddleLeft, new Vector2(18f, 60f), new Vector2(-18f, -30f));
        CreateText("Controls_Second_Row", controlsCard.transform, "E PICK UP   /   MOUSE TURN TO AIM", 12, Color.white,
            TextAnchor.MiddleLeft, new Vector2(18f, 34f), new Vector2(-18f, -56f));
        CreateText("Controls_Third_Row", controlsCard.transform, "LEFT CLICK THROW    /    ESC PAUSE", 11, mutedColor,
            TextAnchor.MiddleLeft, new Vector2(18f, 8f), new Vector2(-18f, -82f));

        CreateCrosshair(gameplayHud.transform);
    }

    void CreateAimIndicator(Transform parent)
    {
        Image track = CreatePanel("Aim_Indicator_Track", parent,
            new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
            new Vector2(18f, 57f), new Vector2(-18f, 65f), new Color(1f, 1f, 1f, 0.16f));
        aimTrackRect = track.rectTransform;
        CreatePanel("Aim_Center_Tick", track.transform,
            new Vector2(0.5f, 0f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f),
            new Vector2(-1f, 0f), new Vector2(1f, 0f), new Color(1f, 1f, 1f, 0.8f));
        Image marker = CreatePanel("Aim_Marker", track.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-4f, -7f), new Vector2(4f, 7f), accentColor);
        aimMarkerRect = marker.rectTransform;
        track.gameObject.SetActive(false);
    }

    FrameDisplay CreateScoreCell(Transform parent, int index)
    {
        float min = index / 10f;
        float max = (index + 1) / 10f;
        Image background = CreatePanel("Frame_" + (index + 1).ToString("00"), parent,
            new Vector2(min, 0f), new Vector2(max, 1f), new Vector2(0.5f, 0.5f),
            new Vector2(2f, 2f), new Vector2(-2f, -2f), new Color(1f, 1f, 1f, 0.035f));
        TMP_Text number = CreateText("Frame_Number", background.transform, (index + 1).ToString("00"),
            12, mutedColor, TextAnchor.MiddleLeft, new Vector2(8f, 62f), new Vector2(-8f, -2f));
        TMP_Text rolls = CreateText("Frame_Rolls", background.transform, "- -",
            18, Color.white, TextAnchor.MiddleCenter, new Vector2(4f, 30f), new Vector2(-4f, -28f));
        TMP_Text total = CreateText("Frame_Total", background.transform, "--",
            16, accentColor, TextAnchor.MiddleRight, new Vector2(4f, 3f), new Vector2(-8f, -52f));
        return new FrameDisplay { Background = background, Number = number, Rolls = rolls, Total = total };
    }

    void CreateCrosshair(Transform parent)
    {
        Color reticle = new Color(1f, 1f, 1f, 0.82f);
        CreatePanel("Reticle_Horizontal", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(-12f, -1f), new Vector2(12f, 1f), reticle);
        CreatePanel("Reticle_Vertical", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(-1f, -12f), new Vector2(1f, 12f), reticle);
        CreatePanel("Reticle_Center", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(-2f, -2f), new Vector2(2f, 2f), accentColor);
    }

    void CreateTitlePanel()
    {
        titlePanel = CreateOverlay("Title_Panel", new Color(0.006f, 0.018f, 0.035f, 0.68f));
        Image card = CreatePanel("Title_Card", titlePanel.transform,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-390f, -310f), new Vector2(390f, 310f), new Color(0.012f, 0.03f, 0.05f, 0.97f));
        CreatePanel("Title_Accent", card.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0f, 1f), new Vector2(0f, -5f), Vector2.zero, goldColor);
        CreateText("Game_Title", card.transform, "STRIKE ZONE", 58, Color.white,
            TextAnchor.MiddleCenter, new Vector2(20f, 205f), new Vector2(-20f, 280f));
        CreateText("Game_Subtitle", card.transform, "CLEAR ALL 8 PINS  /  3 THROWS",
            15, accentColor, TextAnchor.MiddleCenter, new Vector2(20f, 172f), new Vector2(-20f, 206f));
        CreateText("Game_Pitch", card.transform, "STEP UP. PICK UP A BALL. CLEAR THE RACK.",
            18, mutedColor, TextAnchor.MiddleCenter, new Vector2(24f, 112f), new Vector2(-24f, 154f));
        CreateButton(card.transform, "Start_Game", "START BOWLING", new Vector2(0f, 48f), new Vector2(340f, 70f),
            () => gameFlow.StartGame());
        CreateKeyCard(card.transform, "W A S D", "MOVE", new Vector2(-230f, -90f));
        CreateKeyCard(card.transform, "MOUSE", "LOOK / AIM", new Vector2(0f, -90f));
        CreateKeyCard(card.transform, "E", "PICK UP / DROP", new Vector2(230f, -90f));
        CreateText("Throw_Instructions", card.transform,
            "CLEAR THE RACK TO WIN  /  THREE THROWS MAXIMUM",
            13, mutedColor, TextAnchor.MiddleCenter, new Vector2(20f, -202f), new Vector2(-20f, -160f));
    }

    void CreatePausePanel()
    {
        pausePanel = CreateOverlay("Pause_Panel", new Color(0.006f, 0.018f, 0.035f, 0.76f));
        pausePanel.SetActive(false);
        Image card = CreateModalCard(pausePanel.transform);
        CreateText("Paused_Title", card.transform, "PAUSED", 48, Color.white,
            TextAnchor.MiddleCenter, new Vector2(20f, 126f), new Vector2(-20f, 206f));
        CreateText("Paused_Subtitle", card.transform, "YOUR GAME IS ON HOLD", 13, mutedColor,
            TextAnchor.MiddleCenter, new Vector2(20f, 96f), new Vector2(-20f, 130f));
        CreateButton(card.transform, "Resume", "RESUME GAME", new Vector2(0f, 38f), new Vector2(300f, 62f),
            () => gameFlow.StartGame());
        CreateButton(card.transform, "Restart", "RESTART GAME", new Vector2(0f, -38f), new Vector2(300f, 58f),
            () => gameFlow.RestartGame());
        CreateButton(card.transform, "Return_To_Title", "BACK TO TITLE", new Vector2(0f, -108f),
            new Vector2(300f, 58f), () => gameFlow.ReturnToTitle());
    }

    void CreateCompletePanel()
    {
        completePanel = CreateOverlay("Complete_Panel", new Color(0.006f, 0.018f, 0.035f, 0.78f));
        completePanel.SetActive(false);
        Image card = CreateModalCard(completePanel.transform);
        completeTitleText = CreateText("Complete_Title", card.transform, "RACK CLEARED!", 42, Color.white,
            TextAnchor.MiddleCenter, new Vector2(20f, 144f), new Vector2(-20f, 214f));
        completeCaptionText = CreateText("Complete_Caption", card.transform, "ALL EIGHT PINS DOWN",
            13, mutedColor,
            TextAnchor.MiddleCenter, new Vector2(20f, 78f), new Vector2(-20f, 112f));
        completeScoreText = CreateText("Complete_Score", card.transform, "08 / 8", 52, goldColor,
            TextAnchor.MiddleCenter, new Vector2(20f, 16f), new Vector2(-20f, 82f));
        CreateButton(card.transform, "Play_Again", "PLAY AGAIN", new Vector2(0f, -62f),
            new Vector2(300f, 62f), () => gameFlow.RestartGame());
        CreateButton(card.transform, "Back_To_Title", "BACK TO TITLE", new Vector2(0f, -140f),
            new Vector2(300f, 58f), () => gameFlow.ReturnToTitle());
    }

    Image CreateModalCard(Transform parent)
    {
        Image card = CreatePanel("Modal_Card", parent, new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(-250f, -250f), new Vector2(250f, 250f), new Color(0.012f, 0.03f, 0.05f, 0.98f));
        CreatePanel("Modal_Accent", card.transform, new Vector2(0f, 1f), new Vector2(1f, 1f),
            new Vector2(0f, 1f), new Vector2(0f, -5f), Vector2.zero, accentColor);
        return card;
    }

    void CreateKeyCard(Transform parent, string key, string action, Vector2 position)
    {
        Image card = CreatePanel("Key_" + key.Replace(" ", string.Empty), parent,
            new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            position - new Vector2(100f, 39f), position + new Vector2(100f, 39f),
            new Color(1f, 1f, 1f, 0.045f));
        CreateText("Key_Label", card.transform, key, 18, goldColor, TextAnchor.MiddleCenter,
            new Vector2(8f, 24f), new Vector2(-8f, -2f));
        CreateText("Action_Label", card.transform, action, 11, mutedColor, TextAnchor.MiddleCenter,
            new Vector2(6f, 3f), new Vector2(-6f, -20f));
    }

    GameObject CreateOverlay(string name, Color color)
    {
        Image image = CreatePanel(name, canvas.transform, Vector2.zero, Vector2.one,
            new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, color);
        image.raycastTarget = true;
        return image.gameObject;
    }

    Button CreateButton(Transform parent, string name, string label, Vector2 anchoredPosition,
        Vector2 size, UnityEngine.Events.UnityAction onClick)
    {
        Image image = CreatePanel(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(0.5f, 0.5f), anchoredPosition - size * 0.5f, anchoredPosition + size * 0.5f,
            new Color(0.025f, 0.11f, 0.15f, 0.96f));
        image.raycastTarget = true;
        Button button = image.gameObject.AddComponent<Button>();
        ColorBlock colors = button.colors;
        colors.normalColor = new Color(0.035f, 0.24f, 0.28f, 1f);
        colors.highlightedColor = new Color(0.07f, 0.54f, 0.55f, 1f);
        colors.pressedColor = accentColor;
        button.colors = colors;
        button.onClick.AddListener(onClick);
        CreateText(name + "_Label", image.transform, label, 22, Color.white, TextAnchor.MiddleCenter,
            new Vector2(8f, 4f), new Vector2(-8f, -4f));
        return button;
    }

    Image CreatePanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax,
        Vector2 pivot, Vector2 offsetMin, Vector2 offsetMax, Color color)
    {
        GameObject panel = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        panel.transform.SetParent(parent, false);
        RectTransform rect = panel.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
        Image image = panel.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    TMP_Text CreateText(string name, Transform parent, string value, int size, Color color, TextAnchor alignment,
        Vector2 offsetMin, Vector2 offsetMax)
    {
        GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = offsetMin;
        rect.offsetMax = offsetMax;
        TMP_Text text = textObject.GetComponent<TMP_Text>();
        text.text = value;
        text.font = interfaceFont;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment == TextAnchor.MiddleLeft
            ? TextAlignmentOptions.MidlineLeft
            : TextAlignmentOptions.Center;
        text.fontStyle = size >= 20 ? FontStyles.Bold : FontStyles.Normal;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Overflow;
        text.raycastTarget = false;
        return text;
    }

    static string FormatTenthRoll(BowlingFrame frame, int roll)
    {
        int pins = frame.Rolls[roll];
        if (pins == 10)
            return "X";
        if (roll == 1 && frame.Rolls[0] < 10 && frame.Rolls[0] + pins == 10)
            return "/";
        if (roll == 2 && frame.Rolls[0] == 10 && frame.Rolls[1] < 10 &&
            frame.Rolls[1] + pins == 10)
            return "/";
        return FormatPins(pins);
    }

    static string FormatFrameRolls(BowlingFrame frame, bool tenthFrame)
    {
        if (!tenthFrame && frame.IsStrike)
            return "X";

        StringBuilder text = new StringBuilder(8);
        int rollCount = tenthFrame ? 3 : 2;
        for (int roll = 0; roll < rollCount; roll++)
        {
            if (roll > 0)
                text.Append("  ");
            if (roll >= frame.Rolls.Count)
            {
                text.Append("-");
                continue;
            }

            if (tenthFrame)
                text.Append(FormatTenthRoll(frame, roll));
            else if (roll == 0 && frame.Rolls[0] == 10)
                text.Append("X");
            else if (roll == 1 && frame.IsSpare)
                text.Append("/");
            else
                text.Append(FormatPins(frame.Rolls[roll]));
        }
        return text.ToString();
    }

    static string FormatPins(int pins)
    {
        return pins == 0 ? "-" : pins.ToString();
    }
}
