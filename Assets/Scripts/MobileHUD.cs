using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;

namespace LastDays
{
    public sealed class MobileHUD : MonoBehaviour
    {
        public static Vector2 MoveInput { get; private set; }
        public static bool SprintHeld { get; private set; }
        public static bool SneakHeld { get; private set; }
        public static float LookSensitivity { get; private set; } = 0.12f;
        private static Vector2 lookDelta;
        private static Font runtimeUiFont;
        private static readonly string[] DirectionArrows = { "↑", "↗", "→", "↘", "↓", "↙", "←", "↖" };
        private Text statusText;
        private Text objectiveText;
        private Text messageText;
        private Text subtitleText;
        private Text sprintLabel;
        private Text stealthLabel;
        private Text foodLabel;
        private Text waterLabel;
        private Text medkitLabel;
        private Text cameraModeLabel;
        private GUIStyle gameplayButtonStyle;
        private GUIStyle gameplayLabelStyle;
        private GUIStyle gameplayHeadingStyle;
        private GUIStyle gameplayMapTitleStyle;
        private Sprite hudPanelSprite;
        private Texture2D hudPanelTexture;
        private bool menuVisible;
        private bool characterEditorVisible;
        private float nextStatusRefreshAt;
        private bool settingsVisible;
        private string startFailureMessage = "";
        private bool startInProgress;
        private bool minimapVisible = true;
        private bool inventoryVisible;
        private int graphicsPreset = 1;
        private bool graphicsShadows = true;
        private int graphicsFps = 45;
        private int renderScaleIndex = 0;
        private static readonly float[] RenderScales = { 1f, 0.85f, 0.70f };
        private Texture2D menuBackground;
        private string survivorName = "Алекс Морозов";
        private int skinToneIndex = 1;
        private int hairStyleIndex;
        private int hairColorIndex = 1;
        private int jacketColorIndex;
        private int pantsColorIndex;
        private static readonly string[] SkinToneNames = { "СВЕТЛАЯ", "СРЕДНЯЯ", "ТЁМНАЯ", "ОЛИВКОВАЯ" };
        private static readonly string[] HairStyleNames = { "КОРОТКАЯ", "ДЛИННАЯ", "ШАПКА" };
        private static readonly string[] HairColorNames = { "ТЁМНЫЙ", "РУСЫЙ", "РЫЖИЙ", "СЕДОЙ" };
        private static readonly string[] JacketColorNames = { "ОЛИВА", "СИНИЙ", "КОРИЧНЕВЫЙ", "СЕРЫЙ" };
        private static readonly string[] PantsColorNames = { "ТЁМНЫЕ", "ПЕСОЧНЫЕ", "СЕРЫЕ" };
        private static readonly Color[] SkinPreviewColors = {
            new Color(0.78f, 0.62f, 0.50f), new Color(0.56f, 0.43f, 0.34f),
            new Color(0.35f, 0.25f, 0.20f), new Color(0.48f, 0.43f, 0.32f)
        };
        private static readonly Color[] HairPreviewColors = {
            new Color(0.10f, 0.08f, 0.07f), new Color(0.39f, 0.27f, 0.16f),
            new Color(0.49f, 0.22f, 0.10f), new Color(0.53f, 0.53f, 0.48f)
        };
        private static readonly Color[] JacketPreviewColors = {
            new Color(0.28f, 0.34f, 0.20f), new Color(0.15f, 0.25f, 0.34f),
            new Color(0.36f, 0.22f, 0.15f), new Color(0.35f, 0.37f, 0.35f)
        };
        private static Texture2D portraitMaskTexture;
        private GameObject characterPreviewRoot;
        private Camera characterPreviewCamera;
        private RenderTexture characterPreviewTexture;
        private Material[] characterPreviewMaterials;
        private int characterPreviewSignature = int.MinValue;
        private const int CharacterPreviewLayer = 31;
        private Transform canvasRoot;
        private RectTransform gameplaySafeAreaRoot;
        private Rect appliedGameplaySafeArea;
        private int appliedSafeAreaScreenWidth;
        private int appliedSafeAreaScreenHeight;

        public static Vector2 ConsumeLookDelta()
        {
            Vector2 value = lookDelta;
            lookDelta = Vector2.zero;
            return value;
        }

        public static void SetMove(Vector2 value)
        {
            // The joystick is a public input boundary. Never allow malformed
            // pointer coordinates to propagate NaN into CharacterController.Move.
            if (float.IsNaN(value.x) || float.IsInfinity(value.x) ||
                float.IsNaN(value.y) || float.IsInfinity(value.y))
            {
                MoveInput = Vector2.zero;
                return;
            }
            MoveInput = Vector2.ClampMagnitude(value, 1f);
        }
        public static void SetSprint(bool value) { SprintHeld = value; }
        public static void SetSneak(bool value) { SneakHeld = value; if (value) SprintHeld = false; }
        public static void AddLook(Vector2 value)
        {
            // Reject invalid pointer coordinates before they can poison camera yaw/pitch.
            if (float.IsNaN(value.x) || float.IsInfinity(value.x) ||
                float.IsNaN(value.y) || float.IsInfinity(value.y)) return;

            // Multiple drag events may arrive between player updates. Bound the
            // accumulated delta so a delayed UI frame cannot whip the camera.
            lookDelta = Vector2.ClampMagnitude(lookDelta + value, 120f);
        }
        public static void ResetLookInput() { lookDelta = Vector2.zero; }

        private static void ResetTouchInput()
        {
            MoveInput = Vector2.zero;
            SprintHeld = false;
            SneakHeld = false;
            lookDelta = Vector2.zero;
        }

        // Android can suspend the app while a virtual button is held. Clear all
        // shared controls so movement, sprint and sneak never remain latched.
        private void OnApplicationPause(bool paused)
        {
            if (paused) ResetTouchInput();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) ResetTouchInput();
        }

        public void Build()
        {
            menuVisible = true;
            Time.timeScale = 0f;
            // Prefer the clean system UI typefaces, with cross-platform fallbacks.
            if (runtimeUiFont == null) runtimeUiFont = Font.CreateDynamicFontFromOSFont(new[] { "Segoe UI", "Roboto", "Noto Sans", "Arial" }, 28);
            Debug.Log("[LastDays] Mobile HUD initializing; fallback main menu enabled.");
            MoveInput = Vector2.zero;
            SprintHeld = false;
            SneakHeld = false;
            float savedLookSensitivity = PlayerPrefs.GetFloat("LastDays.LookSensitivity", 0.12f);
            LookSensitivity = !float.IsNaN(savedLookSensitivity) && !float.IsInfinity(savedLookSensitivity)
                ? Mathf.Clamp(savedLookSensitivity, 0.04f, 0.30f) : 0.12f;
            float savedVolume = PlayerPrefs.GetFloat("LastDays.Volume", 1f);
            AudioListener.volume = !float.IsNaN(savedVolume) && !float.IsInfinity(savedVolume)
                ? Mathf.Clamp01(savedVolume) : 1f;
            graphicsPreset = Mathf.Clamp(PlayerPrefs.GetInt("LastDays.GraphicsPreset", 1), 0, 2);
            graphicsShadows = PlayerPrefs.GetInt("LastDays.GraphicsShadows", 1) != 0;
            graphicsFps = PlayerPrefs.GetInt("LastDays.GraphicsFPS", 45);
            if (graphicsFps != 30 && graphicsFps != 45 && graphicsFps != 60)
                graphicsFps = 45;
            renderScaleIndex = Mathf.Clamp(PlayerPrefs.GetInt("LastDays.RenderScale", 0), 0, 2);
            LoadCharacterProfile();
            menuBackground = Resources.Load<Texture2D>("LastDays/Menu/menu_background");
            ApplyGraphicsSettings();
            lookDelta = Vector2.zero;
            GameObject canvasObject = new GameObject("Mobile HUD Canvas");
            Canvas canvas = canvasObject.AddComponent<Canvas>();
            canvasRoot = canvas.transform;
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 100;
            canvasObject.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            canvasObject.GetComponent<CanvasScaler>().referenceResolution = new Vector2(1920, 1080);
            canvasObject.GetComponent<CanvasScaler>().matchWidthOrHeight = 0.5f;
            canvasObject.AddComponent<GraphicRaycaster>();
            CreateGameplaySafeAreaRoot(canvas.transform);
            EnsureHudPanelSprite();
            EventSystem eventSystem = FindObjectOfType<EventSystem>();
            if (eventSystem == null)
            {
                GameObject es = new GameObject("EventSystem");
                eventSystem = es.AddComponent<EventSystem>();
            }

            // Always provide an enabled legacy touch module. The project does not
            // include the new Input System package, so this is the reliable Android path.
            StandaloneInputModule touchModule = eventSystem.GetComponent<StandaloneInputModule>();
            if (touchModule == null)
                touchModule = eventSystem.gameObject.AddComponent<StandaloneInputModule>();
            touchModule.enabled = true;

            RectTransform statusPanel = MakePanel(gameplaySafeAreaRoot, "Status Panel", new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(218, -104), new Vector2(436, 196), new Color(0.025f, 0.04f, 0.035f, 0.70f));
            statusPanel.SetAsFirstSibling();
            statusPanel.GetComponent<Image>().raycastTarget = false;
            RectTransform statusAccent = MakePanel(gameplaySafeAreaRoot, "Status Accent", new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(7, -104), new Vector2(5, 192), new Color(0.72f, 0.31f, 0.14f, 0.95f));
            // Keep the accent above its panel background but below the status text.
            statusAccent.GetComponent<Image>().raycastTarget = false;
            statusText = MakeText(gameplaySafeAreaRoot, "STATUS", new Vector2(0, 1), new Vector2(0, 1),
                new Vector2(22, -22), new Vector2(400, 158), 25, TextAnchor.UpperLeft);
            statusText.color = new Color(0.94f, 0.96f, 0.90f, 1f);
            statusText.lineSpacing = 1.04f;
            statusText.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.62f);

            RectTransform objectivePanel = MakePanel(gameplaySafeAreaRoot, "Objective Panel", new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0, -58), new Vector2(840, 96), new Color(0.025f, 0.04f, 0.035f, 0.68f));
            objectivePanel.SetAsFirstSibling();
            objectivePanel.GetComponent<Image>().raycastTarget = false;
            objectiveText = MakeText(gameplaySafeAreaRoot, "OBJECTIVE", new Vector2(0.5f, 1), new Vector2(0.5f, 1),
                new Vector2(0, -16), new Vector2(800, 78), 24, TextAnchor.MiddleCenter);
            objectiveText.color = new Color(0.99f, 0.97f, 0.89f, 1f);
            objectiveText.fontStyle = FontStyle.Bold;

            messageText = MakeText(gameplaySafeAreaRoot, "MESSAGE", new Vector2(0.5f, 0.72f), new Vector2(0.5f, 0.72f), Vector2.zero, new Vector2(960, 78), 30, TextAnchor.MiddleCenter);
            subtitleText = MakeText(gameplaySafeAreaRoot, "CINEMATIC SUBTITLES", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 96), new Vector2(1360, 104), 29, TextAnchor.MiddleCenter);
            subtitleText.color = new Color(1f, 0.96f, 0.84f, 1f);
            subtitleText.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.95f);
            subtitleText.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.9f);
            subtitleText.text = "";

            RectTransform stick = MakePanel(gameplaySafeAreaRoot, "Movement Joystick", new Vector2(0, 0), new Vector2(0, 0),
                new Vector2(154, 154), new Vector2(248, 248), new Color(0.04f, 0.06f, 0.07f, 0.40f));
            VirtualJoystick joystick = stick.gameObject.AddComponent<VirtualJoystick>();
            joystick.Initialize();

            Button sneak = MakeButton(gameplaySafeAreaRoot, "ТИШЕ", new Vector2(1, 0), new Vector2(1, 0),
                new Vector2(-326, 216), new Vector2(146, 76), ToggleSneak, new Color(0.13f, 0.25f, 0.18f, 0.94f), 20);
            stealthLabel = sneak.GetComponentInChildren<Text>();
            Button sprint = MakeButton(gameplaySafeAreaRoot, "БЕГ", new Vector2(1, 0), new Vector2(1, 0),
                new Vector2(-326, 116), new Vector2(146, 86), ToggleSprint, new Color(0.12f, 0.20f, 0.24f, 0.94f), 22);
            sprintLabel = sprint.GetComponentInChildren<Text>();
            Button eat = MakeButton(gameplaySafeAreaRoot, "ЕДА 0", new Vector2(1, 0), new Vector2(1, 0),
                new Vector2(-492, 116), new Vector2(132, 72), Eat, new Color(0.30f, 0.23f, 0.11f, 0.94f), 18);
            foodLabel = eat.GetComponentInChildren<Text>();
            Button drink = MakeButton(gameplaySafeAreaRoot, "ВОДА 0", new Vector2(1, 0), new Vector2(1, 0),
                new Vector2(-636, 116), new Vector2(132, 72), Drink, new Color(0.08f, 0.27f, 0.36f, 0.94f), 18);
            waterLabel = drink.GetComponentInChildren<Text>();
            Button medkit = MakeButton(gameplaySafeAreaRoot, "АПТЕЧКА 0", new Vector2(1, 0), new Vector2(1, 0),
                new Vector2(-784, 116), new Vector2(136, 72), UseMedkit, new Color(0.22f, 0.29f, 0.24f, 0.94f), 17);
            medkitLabel = medkit.GetComponentInChildren<Text>();
            MakeLookPad(gameplaySafeAreaRoot);
            MakeButton(gameplaySafeAreaRoot, "УДАР", new Vector2(1, 0), new Vector2(1, 0),
                new Vector2(-112, 126), new Vector2(184, 112), () => GameBootstrap.Instance?.Player?.Attack(),
                new Color(0.48f, 0.13f, 0.12f, 0.96f), 25);
            SetMessage("РИВЕРТОН • ДЕНЬ 1\nНайди припасы и выйди на связь.");
            BuildMainMenu();
        }

        private void OnDestroy()
        {
            if (portraitMaskTexture != null)
            {
                Destroy(portraitMaskTexture);
                portraitMaskTexture = null;
            }
            if (hudPanelSprite != null)
            {
                Destroy(hudPanelSprite);
                hudPanelSprite = null;
            }
            if (hudPanelTexture != null)
            {
                Destroy(hudPanelTexture);
                hudPanelTexture = null;
            }
            if (characterPreviewCamera != null)
                Destroy(characterPreviewCamera.gameObject);
            if (characterPreviewRoot != null)
                Destroy(characterPreviewRoot);
            if (characterPreviewTexture != null)
            {
                characterPreviewTexture.Release();
                Destroy(characterPreviewTexture);
                characterPreviewTexture = null;
            }
            if (characterPreviewMaterials != null)
            {
                for (int i = 0; i < characterPreviewMaterials.Length; i++)
                    if (characterPreviewMaterials[i] != null) Destroy(characterPreviewMaterials[i]);
                characterPreviewMaterials = null;
            }
        }

        private void Update()
        {
            UpdateGameplaySafeArea();
            if (characterEditorVisible && characterPreviewRoot != null)
                characterPreviewRoot.transform.Rotate(0f, 22f * Mathf.Clamp(Time.unscaledDeltaTime, 0f, 0.1f), 0f, Space.World);

            // Status values and navigation hints do not need a full string rebuild
            // every render frame. Refresh them at 10 Hz while keeping safe-area
            // tracking and the rotating character preview frame-responsive.
            if (Time.unscaledTime < nextStatusRefreshAt) return;
            nextStatusRefreshAt = Time.unscaledTime + 0.1f;

            // Cache Unity-owned scene references once per refresh. A partially built
            // HUD must not throw while the fallback IMGUI menu is still usable.
            GameBootstrap bootstrap = GameBootstrap.Instance;
            if (bootstrap == null) return;

            SurvivalStats stats = bootstrap.PlayerStats;
            if (stats == null) return;

            PlayerController player = bootstrap.Player;
            if (statusText != null)
            {
                statusText.text = $"ЗДОРОВЬЕ  {stats.Health:0}\nГОЛОД  {stats.Hunger:0}\nЖАЖДА  {stats.Thirst:0}\nВЫНОСЛИВОСТЬ  {stats.Stamina:0}\nУБИЙСТВА  {bootstrap.Kills}   •   ПАТРОНЫ  {stats.AmmoBoxes}";
            }

            // Text widgets are optional during recovery from a partial Canvas
            // construction failure; update every surviving widget independently.
            if (objectiveText != null)
            {
                string objective = bootstrap.CurrentObjective ?? "";
                if (bootstrap.RadioUnlocked && player != null)
                {
                    Vector3 toRadio = bootstrap.RadioStationPosition - player.transform.position;
                    toRadio.y = 0f;
                    float angle = (Vector3.SignedAngle(player.transform.forward, toRadio, Vector3.up) + 360f) % 360f;
                    int sector = Mathf.RoundToInt(angle / 45f) % 8;
                    objective += $"\nРАДИОСТАНЦИЯ  {toRadio.magnitude:0} м  {DirectionArrows[sector]}";
                }
                else if (bootstrap.SchoolCampUnlocked && player != null)
                {
                    Vector3 toCamp = bootstrap.SchoolCampPosition - player.transform.position;
                    toCamp.y = 0f;
                    float angle = (Vector3.SignedAngle(player.transform.forward, toCamp, Vector3.up) + 360f) % 360f;
                    int sector = Mathf.RoundToInt(angle / 45f) % 8;
                    objective += $"\nЛАГЕРЬ  {toCamp.magnitude:0} м  {DirectionArrows[sector]}";
                }
                else if (player != null &&
                    bootstrap.TryGetCampObjectiveTarget(out Vector3 missionTarget, out string missionLabel))
                {
                    Vector3 toTarget = missionTarget - player.transform.position;
                    toTarget.y = 0f;
                    float angle = (Vector3.SignedAngle(player.transform.forward, toTarget, Vector3.up) + 360f) % 360f;
                    int sector = Mathf.RoundToInt(angle / 45f) % 8;
                    objective += $"\n{missionLabel}  {toTarget.magnitude:0} м  {DirectionArrows[sector]}";
                }
                objectiveText.text = objective;
            }

            if (sprintLabel != null) sprintLabel.text = SprintHeld ? "БЕГ ВКЛ." : "БЕГ";
            if (stealthLabel != null) stealthLabel.text = SneakHeld ? "СКРЫТНО ✓" : "ТИШЕ";
            if (foodLabel != null) foodLabel.text = $"ЕДА {stats.FoodItems}";
            if (waterLabel != null) waterLabel.text = $"ВОДА {stats.WaterBottles}";
            if (medkitLabel != null) medkitLabel.text = $"АПТЕЧКА {stats.Medkits}";
            if (cameraModeLabel != null && player != null)
                cameraModeLabel.text = player.IsIsometric ? "КАМЕРА: ИЗОМЕТРИЯ" : "КАМЕРА: 3D";
        }

        public void SetSubtitle(string value, float duration = 4f)
        {
            if (subtitleText == null) return;
            subtitleText.text = value ?? "";
            CancelInvoke(nameof(ClearSubtitle));
            if (duration > 0f) Invoke(nameof(ClearSubtitle), duration);
        }
        private void ClearSubtitle() { if (subtitleText != null) subtitleText.text = ""; }

        public void SetMessage(string value)
        {
            if (messageText != null) messageText.text = value;
            CancelInvoke(nameof(ClearMessage));
            Invoke(nameof(ClearMessage), 4f);
        }
        private void ClearMessage() { if (messageText != null) messageText.text = ""; }
        private void ToggleSprint()
        {
            SprintHeld = !SprintHeld;
            if (SprintHeld) SneakHeld = false;
            SetMessage(SprintHeld
                ? "БЕГ СОЗДАЁТ ШУМ — ЗАРАЖЁННЫЕ МОГУТ УСЛЫШАТЬ ТЕБЯ."
                : "Ты сбавил темп и движешься тише.");
        }

        private void ToggleSneak()
        {
            SneakHeld = !SneakHeld;
            if (SneakHeld) SprintHeld = false;
            SetMessage(SneakHeld
                ? "СКРЫТНОСТЬ: двигайся медленно — заражённым труднее тебя заметить."
                : "Ты снова двигаешься обычным шагом.");
        }

        private void ToggleCameraMode()
        {
            GameBootstrap.Instance?.Player?.ToggleCameraMode();
        }

        private void BuildMainMenu()
        {
            // The start screen is drawn with IMGUI so it remains visible even if
            // Canvas construction or mobile UI raycasting fails.
            menuVisible = true;
            Time.timeScale = 0f;
        }

        private void OnGUI()
        {
            bool showGameOver = GameBootstrap.Instance != null && GameBootstrap.Instance.IsGameOver;
            if (!menuVisible && !showGameOver) { DrawGameplayOverlay(); return; }

            Color previousColor = GUI.color;
            int previousDepth = GUI.depth;
            GUI.depth = -100;
            if (runtimeUiFont != null) GUI.skin.font = runtimeUiFont;
            DrawMenuBackground();

            // A new attempt after death must still be able to open the character editor.
            if (characterEditorVisible) DrawCharacterEditor();
            else DrawMainMenu(showGameOver);

            GUI.color = previousColor;
            GUI.depth = previousDepth;
        }

        private void CreateGameplaySafeAreaRoot(Transform parent)
        {
            GameObject safeAreaObject = new GameObject("Gameplay HUD Safe Area", typeof(RectTransform));
            gameplaySafeAreaRoot = safeAreaObject.GetComponent<RectTransform>();
            gameplaySafeAreaRoot.SetParent(parent, false);
            gameplaySafeAreaRoot.pivot = new Vector2(0.5f, 0.5f);
            UpdateGameplaySafeArea(true);
        }

        // All touch controls and gameplay labels share one safe-area container.
        // Anchors are normalized, so the layout also adapts after rotation/resizing.
        private void UpdateGameplaySafeArea(bool force = false)
        {
            if (gameplaySafeAreaRoot == null) return;

            Rect safeArea = GetSafeAreaRect();
            if (!force && appliedSafeAreaScreenWidth == Screen.width &&
                appliedSafeAreaScreenHeight == Screen.height &&
                Mathf.Approximately(appliedGameplaySafeArea.x, safeArea.x) &&
                Mathf.Approximately(appliedGameplaySafeArea.y, safeArea.y) &&
                Mathf.Approximately(appliedGameplaySafeArea.width, safeArea.width) &&
                Mathf.Approximately(appliedGameplaySafeArea.height, safeArea.height))
                return;

            float screenWidth = Mathf.Max(1f, Screen.width);
            float screenHeight = Mathf.Max(1f, Screen.height);
            Vector2 min = new Vector2(
                Mathf.Clamp01(safeArea.xMin / screenWidth),
                Mathf.Clamp01(safeArea.yMin / screenHeight));
            Vector2 max = new Vector2(
                Mathf.Clamp01(safeArea.xMax / screenWidth),
                Mathf.Clamp01(safeArea.yMax / screenHeight));

            // A malformed platform safe-area report must never invert the anchors.
            if (max.x <= min.x || max.y <= min.y)
            {
                min = Vector2.zero;
                max = Vector2.one;
            }

            gameplaySafeAreaRoot.anchorMin = min;
            gameplaySafeAreaRoot.anchorMax = max;
            gameplaySafeAreaRoot.anchoredPosition = Vector2.zero;
            gameplaySafeAreaRoot.sizeDelta = Vector2.zero;
            appliedGameplaySafeArea = safeArea;
            appliedSafeAreaScreenWidth = Screen.width;
            appliedSafeAreaScreenHeight = Screen.height;
        }

        // Keep menu and character-editor controls inside Android cutout and
        // gesture-safe bounds. Fall back to the full display if the platform
        // reports an invalid safe area (for example during early startup).
        private static Rect GetSafeAreaRect()
        {
            float screenWidth = Mathf.Max(1f, Screen.width);
            float screenHeight = Mathf.Max(1f, Screen.height);
            Rect safeArea = Screen.safeArea;

            // Some devices briefly report invalid cutout bounds during startup
            // or rotation. Validate every component before calculating Canvas anchors.
            if (float.IsNaN(safeArea.x) || float.IsInfinity(safeArea.x) ||
                float.IsNaN(safeArea.y) || float.IsInfinity(safeArea.y) ||
                float.IsNaN(safeArea.width) || float.IsInfinity(safeArea.width) ||
                float.IsNaN(safeArea.height) || float.IsInfinity(safeArea.height) ||
                safeArea.width <= 0f || safeArea.height <= 0f)
                return new Rect(0f, 0f, screenWidth, screenHeight);

            // Clamp stale platform rectangles to the current display after rotation
            // or resolution changes, then recover if the intersection is empty.
            float xMin = Mathf.Clamp(safeArea.xMin, 0f, screenWidth);
            float yMin = Mathf.Clamp(safeArea.yMin, 0f, screenHeight);
            float xMax = Mathf.Clamp(safeArea.xMax, 0f, screenWidth);
            float yMax = Mathf.Clamp(safeArea.yMax, 0f, screenHeight);
            if (xMax <= xMin || yMax <= yMin)
                return new Rect(0f, 0f, screenWidth, screenHeight);

            return Rect.MinMaxRect(xMin, yMin, xMax, yMax);
        }

        private void DrawMainMenu(bool showGameOver)
        {
            Rect safeArea = GetSafeAreaRect();
            float scale = Mathf.Clamp(safeArea.height / 900f, 0.55f, 1.15f);
            float panelWidth = Mathf.Min(safeArea.width * 0.49f, 520f * scale);
            float panelHeight = Mathf.Min(safeArea.height * 0.76f, 630f * scale);
            Rect panel = new Rect(safeArea.x + safeArea.width * 0.035f,
                safeArea.y + safeArea.height - panelHeight - safeArea.height * 0.055f,
                panelWidth, panelHeight);

            GUI.color = new Color(0.018f, 0.028f, 0.03f, 0.84f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture);
            GUI.color = new Color(0.72f, 0.31f, 0.14f, 0.92f);
            GUI.DrawTexture(new Rect(panel.x, panel.y, 5f * scale, panel.height), Texture2D.whiteTexture);
            GUI.color = Color.white;

            GUIStyle title = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleLeft,
                fontStyle = FontStyle.Bold,
                fontSize = Mathf.Clamp(Mathf.RoundToInt(43f * scale), 23, 50),
                wordWrap = true
            };
            title.normal.textColor = new Color(0.97f, 0.96f, 0.89f);
            GUIStyle subtitle = new GUIStyle(title)
            {
                fontSize = Mathf.Clamp(Mathf.RoundToInt(18f * scale), 13, 21),
                fontStyle = FontStyle.Normal
            };
            subtitle.normal.textColor = new Color(0.78f, 0.77f, 0.69f);
            GUIStyle buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = Mathf.Clamp(Mathf.RoundToInt(22f * scale), 15, 25),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(22, 12, 4, 4)
            };

            GUI.Label(new Rect(panel.x + 25f * scale, panel.y + 25f * scale,
                panel.width - 45f * scale, 65f * scale),
                showGameOver ? "ТЫ ПОГИБ" : "ПОСЛЕДНИЕ ДНИ", title);
            GUI.Label(new Rect(panel.x + 27f * scale, panel.y + 88f * scale,
                panel.width - 48f * scale, 36f * scale),
                showGameOver ? "РИВЕРТОН НЕ ОТПУСКАЕТ" : "ЭПИДЕМИЯ  •  РИВЕРТОН", subtitle);
            GUI.Label(new Rect(panel.x + 27f * scale, panel.y + 129f * scale,
                panel.width - 48f * scale, 50f * scale),
                "Выживай. Ищи припасы. Не доверяй тишине.", subtitle);

            float buttonHeight = Mathf.Max(44f, 55f * scale);
            float gap = Mathf.Max(7f, 10f * scale);
            float buttonWidth = panel.width - 52f * scale;
            float startY = panel.y + panel.height * 0.36f;

            Rect newRect = new Rect(panel.x + 25f * scale, startY, buttonWidth, buttonHeight);
            Rect continueRect = new Rect(panel.x + 25f * scale, startY + buttonHeight + gap, buttonWidth, buttonHeight);
            Rect freeRect = new Rect(panel.x + 25f * scale, startY + 2f * (buttonHeight + gap), buttonWidth, buttonHeight);
            Rect settingsRect = new Rect(panel.x + 25f * scale, startY + 3f * (buttonHeight + gap), buttonWidth, buttonHeight);

            GUI.color = new Color(0.12f, 0.16f, 0.15f, 0.96f);
            GUI.DrawTexture(newRect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            if (GUI.Button(newRect, showGameOver ? "НОВАЯ ПОПЫТКА" : "НОВАЯ ИГРА", buttonStyle))
            {
                LoadCharacterProfile();
                characterEditorVisible = true;
                settingsVisible = false;
                return;
            }

            bool hasSave = GameBootstrap.Instance != null && GameBootstrap.Instance.HasSavedGame;
            bool oldGuiEnabled = GUI.enabled;
            GUI.enabled = oldGuiEnabled && hasSave;
            GUI.color = hasSave ? new Color(0.10f, 0.13f, 0.13f, 0.94f) : new Color(0.09f, 0.10f, 0.10f, 0.68f);
            GUI.DrawTexture(continueRect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            if (GUI.Button(continueRect, hasSave ? "ПРОДОЛЖИТЬ" : "ПРОДОЛЖИТЬ  •  НЕТ СОХРАНЕНИЯ", buttonStyle))
            {
                ResumeSavedGame();
                GUI.enabled = oldGuiEnabled;
                return;
            }
            GUI.enabled = oldGuiEnabled;

            GUI.color = new Color(0.10f, 0.13f, 0.13f, 0.94f);
            GUI.DrawTexture(freeRect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            if (GUI.Button(freeRect, "ФРИ-РУМ", buttonStyle))
            {
                StartGame(true);
                return;
            }

            GUI.color = new Color(0.10f, 0.13f, 0.13f, 0.94f);
            GUI.DrawTexture(settingsRect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            if (GUI.Button(settingsRect, "НАСТРОЙКИ", buttonStyle))
            {
                settingsVisible = !settingsVisible;
                return;
            }

            GUI.Label(new Rect(panel.x + 26f * scale, panel.y + panel.height - 34f * scale,
                panel.width - 50f * scale, 22f * scale), "МОБИЛЬНАЯ ВЕРСИЯ  •  0.1", subtitle);
            if (settingsVisible) DrawGraphicsSettings();
        }

        private void DrawCharacterEditor()
        {
            Rect safeArea = GetSafeAreaRect();
            float scale = Mathf.Clamp(safeArea.height / 900f, 0.55f, 1.1f);
            float width = Mathf.Min(safeArea.width * 0.95f, 960f * scale);
            float height = Mathf.Min(safeArea.height * 0.92f, 760f * scale);
            Rect panel = new Rect(safeArea.x + (safeArea.width - width) * 0.5f,
                safeArea.y + (safeArea.height - height) * 0.5f, width, height);

            GUI.color = new Color(0f, 0f, 0f, 0.46f);
            GUI.DrawTexture(new Rect(panel.x + 8f * scale, panel.y + 10f * scale,
                panel.width, panel.height), Texture2D.whiteTexture);
            GUI.color = new Color(0.018f, 0.028f, 0.029f, 0.97f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture);
            GUI.color = new Color(0.78f, 0.34f, 0.17f, 1f);
            GUI.DrawTexture(new Rect(panel.x, panel.y, 5f * scale, panel.height), Texture2D.whiteTexture);
            GUI.color = new Color(0.20f, 0.24f, 0.22f, 0.9f);
            GUI.DrawTexture(new Rect(panel.x + 24f * scale, panel.y + 67f * scale,
                width - 48f * scale, Mathf.Max(1f, 1f * scale)), Texture2D.whiteTexture);
            GUI.color = Color.white;

            GUIStyle heading = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Clamp(Mathf.RoundToInt(34f * scale), 19, 38),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            heading.normal.textColor = new Color(0.97f, 0.96f, 0.91f);
            GUIStyle subtitle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Clamp(Mathf.RoundToInt(15f * scale), 10, 17),
                alignment = TextAnchor.MiddleLeft
            };
            subtitle.normal.textColor = new Color(0.66f, 0.72f, 0.68f);
            GUIStyle label = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Clamp(Mathf.RoundToInt(16f * scale), 10, 18),
                alignment = TextAnchor.MiddleLeft
            };
            label.normal.textColor = new Color(0.82f, 0.87f, 0.83f);
            GUIStyle field = new GUIStyle(GUI.skin.textField)
            {
                fontSize = Mathf.Clamp(Mathf.RoundToInt(19f * scale), 13, 21),
                padding = new RectOffset(10, 8, 4, 4)
            };
            GUIStyle action = new GUIStyle(GUI.skin.button)
            {
                fontSize = Mathf.Clamp(Mathf.RoundToInt(16f * scale), 11, 18),
                fontStyle = FontStyle.Bold
            };

            GUI.Label(new Rect(panel.x + 28f * scale, panel.y + 15f * scale,
                width - 56f * scale, 43f * scale), "СОЗДАНИЕ ВЫЖИВШЕГО", heading);
            GUI.Label(new Rect(panel.x + 30f * scale, panel.y + 48f * scale,
                width - 60f * scale, 22f * scale),
                "ВЫБЕРИ ВНЕШНОСТЬ И ПОДГОТОВЬСЯ К ПЕРВОМУ ДНЮ", subtitle);

            float leftX = panel.x + 30f * scale;
            float leftWidth = width * 0.59f;
            GUI.Label(new Rect(leftX, panel.y + 78f * scale,
                leftWidth, 22f * scale), "ИМЯ ВЫЖИВШЕГО", label);
            GUI.SetNextControlName("LastDaysSurvivorName");
            survivorName = GUI.TextField(new Rect(leftX, panel.y + 101f * scale,
                leftWidth - 8f * scale, 38f * scale), survivorName ?? "", 22, field);

            float rowHeight = Mathf.Clamp(42f * scale, 25f, 42f);
            float rowGap = 6f * scale;
            float rowY = panel.y + 153f * scale;
            skinToneIndex = DrawChoiceRow(new Rect(leftX, rowY, leftWidth, rowHeight),
                "ЦВЕТ КОЖИ", SkinToneNames, skinToneIndex, scale, label, action);
            rowY += rowHeight + rowGap;
            hairStyleIndex = DrawChoiceRow(new Rect(leftX, rowY, leftWidth, rowHeight),
                "ПРИЧЁСКА", HairStyleNames, hairStyleIndex, scale, label, action);
            rowY += rowHeight + rowGap;
            hairColorIndex = DrawChoiceRow(new Rect(leftX, rowY, leftWidth, rowHeight),
                "ЦВЕТ ВОЛОС", HairColorNames, hairColorIndex, scale, label, action);
            rowY += rowHeight + rowGap;
            jacketColorIndex = DrawChoiceRow(new Rect(leftX, rowY, leftWidth, rowHeight),
                "КУРТКА", JacketColorNames, jacketColorIndex, scale, label, action);
            rowY += rowHeight + rowGap;
            pantsColorIndex = DrawChoiceRow(new Rect(leftX, rowY, leftWidth, rowHeight),
                "БРЮКИ", PantsColorNames, pantsColorIndex, scale, label, action);

            float separatorX = panel.x + width * 0.64f;
            GUI.color = new Color(0.24f, 0.29f, 0.27f, 0.95f);
            GUI.DrawTexture(new Rect(separatorX, panel.y + 86f * scale,
                Mathf.Max(1f, scale), height * 0.62f), Texture2D.whiteTexture);
            GUI.color = Color.white;

            float previewX = panel.x + width * 0.68f;
            float previewWidth = width * 0.27f;
            float previewY = panel.y + 88f * scale;
            float previewHeight = height * 0.53f;
            DrawCharacterPreview(new Rect(previewX, previewY, previewWidth, previewHeight),
                scale, label);

            Rect randomRect = new Rect(previewX, previewY + previewHeight + 8f * scale,
                previewWidth, Mathf.Max(30f, 38f * scale));
            GUI.color = new Color(0.16f, 0.22f, 0.20f, 1f);
            GUI.DrawTexture(randomRect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            if (GUI.Button(randomRect, "СЛУЧАЙНЫЙ ОБРАЗ", action))
                RandomizeAppearance();

            GUI.Label(new Rect(panel.x + 30f * scale, panel.y + height - 88f * scale,
                width - 60f * scale, 21f * scale),
                "ВНЕШНОСТЬ СОХРАНИТСЯ И БУДЕТ ПРИМЕНЕНА В ИГРЕ", subtitle);
            if (!string.IsNullOrEmpty(startFailureMessage))
            {
                GUIStyle errorStyle = new GUIStyle(label);
                errorStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(13f * scale), 9, 15);
                errorStyle.normal.textColor = new Color(1f, 0.48f, 0.36f, 1f);
                errorStyle.wordWrap = true;
                GUI.Label(new Rect(panel.x + 30f * scale, panel.y + height - 140f * scale,
                    width - 60f * scale, 36f * scale), startFailureMessage, errorStyle);
            }

            float buttonY = panel.y + height - 52f * scale;
            float buttonHeight = Mathf.Max(31f, 40f * scale);
            float backWidth = width * 0.25f;
            float startWidth = width * 0.37f;
            if (GUI.Button(new Rect(panel.x + 28f * scale, buttonY,
                backWidth, buttonHeight), "НАЗАД", action))
            {
                startFailureMessage = "";
                characterEditorVisible = false;
                return;
            }

            Rect startRect = new Rect(panel.x + width - startWidth - 28f * scale,
                buttonY, startWidth, buttonHeight);
            GUI.color = new Color(0.31f, 0.23f, 0.16f, 1f);
            GUI.DrawTexture(startRect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            if (GUI.Button(startRect, startInProgress ? "ПОДГОТОВКА..." : "НАЧАТЬ ВЫЖИВАНИЕ", action))
            {
                // StartGame owns the guarded profile-save operation; avoid an
                // unguarded duplicate save from the IMGUI event handler.
                StartGame(false);
                return;
            }
        }

        private void RandomizeAppearance()
        {
            skinToneIndex = Random.Range(0, SkinToneNames.Length);
            hairStyleIndex = Random.Range(0, HairStyleNames.Length);
            hairColorIndex = Random.Range(0, HairColorNames.Length);
            jacketColorIndex = Random.Range(0, JacketColorNames.Length);
            pantsColorIndex = Random.Range(0, PantsColorNames.Length);
        }

        private int DrawChoiceRow(Rect area, string caption, string[] options, int selected,
            float scale, GUIStyle label, GUIStyle button)
        {
            if (options == null || options.Length == 0) return 0;
            selected = Mathf.Clamp(selected, 0, options.Length - 1);

            GUI.color = new Color(0.07f, 0.10f, 0.10f, 0.86f);
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = Color.white;

            float labelWidth = area.width * 0.38f;
            GUI.Label(new Rect(area.x + 7f * scale, area.y, labelWidth, area.height), caption, label);
            float arrowWidth = Mathf.Max(28f, 38f * scale);
            Rect left = new Rect(area.x + labelWidth + 3f * scale, area.y + 2f * scale,
                arrowWidth, area.height - 4f * scale);
            Rect right = new Rect(area.x + area.width - arrowWidth - 3f * scale,
                left.y, arrowWidth, left.height);
            float valueX = left.xMax + 5f * scale;
            float valueWidth = Mathf.Max(35f, right.x - valueX - 4f * scale);
            if (GUI.Button(left, "‹", button))
                selected = (selected - 1 + options.Length) % options.Length;
            GUI.Label(new Rect(valueX, area.y, valueWidth, area.height), options[selected], label);
            if (GUI.Button(right, "›", button))
                selected = (selected + 1) % options.Length;
            return selected;
        }

        private static Texture2D GetPortraitMaskTexture()
        {
            if (portraitMaskTexture != null) return portraitMaskTexture;
            const int size = 64;
            portraitMaskTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            portraitMaskTexture.name = "LastDays Portrait Shape";
            portraitMaskTexture.hideFlags = HideFlags.HideAndDontSave;
            portraitMaskTexture.wrapMode = TextureWrapMode.Clamp;
            portraitMaskTexture.filterMode = FilterMode.Bilinear;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = ((x + 0.5f) / size) * 2f - 1f;
                    float dy = ((y + 0.5f) / size) * 2f - 1f;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = 1f - Mathf.SmoothStep(0.91f, 1f, distance);
                    portraitMaskTexture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
                }
            }
            portraitMaskTexture.Apply(false, true);
            return portraitMaskTexture;
        }

        private static void DrawPortraitShape(Rect area, Color tint)
        {
            Texture2D mask = GetPortraitMaskTexture();
            GUI.color = tint;
            GUI.DrawTexture(area, mask, ScaleMode.StretchToFill, true);
        }

        private void DrawCharacterPreview(Rect area, float scale, GUIStyle label)
        {
            EnsureCharacterPreview();
            GUI.color = new Color(0.025f, 0.045f, 0.045f, 1f);
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = new Color(0.11f, 0.17f, 0.16f, 1f);
            GUI.DrawTexture(new Rect(area.x + 5f * scale, area.y + 5f * scale,
                area.width - 10f * scale, area.height - 10f * scale), Texture2D.whiteTexture);

            bool previewReady = characterPreviewCamera != null &&
                characterPreviewTexture != null && characterPreviewTexture.IsCreated();
            if (previewReady)
            {
                characterPreviewCamera.targetTexture = characterPreviewTexture;
                if (Event.current.type == EventType.Repaint)
                    characterPreviewCamera.Render();
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(area.x + 8f * scale, area.y + 31f * scale,
                    area.width - 16f * scale, area.height - 62f * scale),
                    characterPreviewTexture, ScaleMode.ScaleToFit, true);
            }
            else
            {
                GUI.color = Color.white;
                GUI.Label(new Rect(area.x + 8f * scale, area.center.y - 12f * scale,
                    area.width - 16f * scale, 24f * scale), "3D-ПРОСМОТР НЕДОСТУПЕН", label);
            }

            GUI.color = Color.white;
            GUI.Label(new Rect(area.x + 8f * scale, area.y + 8f * scale,
                area.width - 16f * scale, 24f * scale), "3D-МОДЕЛЬ • ВРАЩЕНИЕ", label);
            GUI.Label(new Rect(area.x + 8f * scale, area.yMax - 28f * scale,
                area.width - 16f * scale, 20f * scale), survivorName ?? "Алекс Морозов", label);
        }

        private void EnsureCharacterPreview()
        {
            int signature = skinToneIndex;
            signature = signature * 31 + hairStyleIndex;
            signature = signature * 31 + hairColorIndex;
            signature = signature * 31 + jacketColorIndex;
            signature = signature * 31 + pantsColorIndex;
            if (characterPreviewRoot != null && signature == characterPreviewSignature) return;

            if (characterPreviewRoot == null)
            {
                characterPreviewRoot = new GameObject("LastDays Character Preview Model");
                characterPreviewRoot.hideFlags = HideFlags.HideAndDontSave;
                characterPreviewRoot.layer = CharacterPreviewLayer;
                GameObject cameraObject = new GameObject("LastDays Character Preview Camera");
                cameraObject.hideFlags = HideFlags.HideAndDontSave;
                cameraObject.layer = CharacterPreviewLayer;
                characterPreviewCamera = cameraObject.AddComponent<Camera>();
                characterPreviewCamera.enabled = false;
                characterPreviewCamera.clearFlags = CameraClearFlags.SolidColor;
                characterPreviewCamera.backgroundColor = new Color(0.11f, 0.17f, 0.16f, 1f);
                characterPreviewCamera.cullingMask = 1 << CharacterPreviewLayer;
                characterPreviewCamera.orthographic = true;
                characterPreviewCamera.orthographicSize = 1.18f;
                characterPreviewCamera.nearClipPlane = 0.05f;
                characterPreviewCamera.farClipPlane = 12f;
                cameraObject.transform.position = new Vector3(0f, 1.02f, -3.7f);
                cameraObject.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 0.93f, 0f) - cameraObject.transform.position);
                // Some low-end Android GPUs or graphics APIs cannot allocate
                // ARGB render targets. Keep the editor usable and show its fallback
                // label instead of rendering into an invalid texture.
                if (SystemInfo.supportsRenderTextures)
                {
                    RenderTexture previewTexture = new RenderTexture(256, 384, 16, RenderTextureFormat.ARGB32);
                    previewTexture.name = "LastDays Character Preview";
                    previewTexture.hideFlags = HideFlags.HideAndDontSave;
                    previewTexture.antiAliasing = 1;
                    if (previewTexture.Create() && previewTexture.IsCreated())
                    {
                        characterPreviewTexture = previewTexture;
                        characterPreviewCamera.targetTexture = characterPreviewTexture;
                    }
                    else
                    {
                        previewTexture.Release();
                        Destroy(previewTexture);
                        characterPreviewTexture = null;
                    }
                }
                GameObject lightObject = new GameObject("LastDays Character Preview Light");
                lightObject.hideFlags = HideFlags.HideAndDontSave;
                lightObject.layer = CharacterPreviewLayer;
                lightObject.transform.SetParent(cameraObject.transform, false);
                Light previewLight = lightObject.AddComponent<Light>();
                previewLight.type = LightType.Directional;
                previewLight.intensity = 1.15f;
                previewLight.color = new Color(1f, 0.88f, 0.72f);
                previewLight.cullingMask = 1 << CharacterPreviewLayer;
                lightObject.transform.rotation = Quaternion.Euler(32f, -28f, 0f);
            }

            if (characterPreviewRoot.transform.childCount > 0)
            {
                for (int i = characterPreviewRoot.transform.childCount - 1; i >= 0; i--)
                    Destroy(characterPreviewRoot.transform.GetChild(i).gameObject);
            }
            if (characterPreviewMaterials != null)
            {
                for (int i = 0; i < characterPreviewMaterials.Length; i++)
                    if (characterPreviewMaterials[i] != null) Destroy(characterPreviewMaterials[i]);
            }

            Color[] skin = {
                new Color(0.78f, 0.62f, 0.50f), new Color(0.56f, 0.43f, 0.34f),
                new Color(0.35f, 0.25f, 0.20f), new Color(0.48f, 0.43f, 0.32f)
            };
            Color[] hair = {
                new Color(0.10f, 0.08f, 0.07f), new Color(0.39f, 0.27f, 0.16f),
                new Color(0.49f, 0.22f, 0.10f), new Color(0.53f, 0.53f, 0.48f)
            };
            Color[] jacket = {
                new Color(0.28f, 0.34f, 0.20f), new Color(0.15f, 0.25f, 0.34f),
                new Color(0.36f, 0.22f, 0.15f), new Color(0.35f, 0.37f, 0.35f)
            };
            Color[] pants = {
                new Color(0.12f, 0.15f, 0.16f), new Color(0.43f, 0.36f, 0.25f),
                new Color(0.29f, 0.30f, 0.30f)
            };
            characterPreviewMaterials = new Material[5];
            characterPreviewMaterials[0] = CreatePreviewMaterial(skin[Mathf.Clamp(skinToneIndex, 0, skin.Length - 1)]);
            characterPreviewMaterials[1] = CreatePreviewMaterial(hair[Mathf.Clamp(hairColorIndex, 0, hair.Length - 1)]);
            characterPreviewMaterials[2] = CreatePreviewMaterial(jacket[Mathf.Clamp(jacketColorIndex, 0, jacket.Length - 1)]);
            characterPreviewMaterials[3] = CreatePreviewMaterial(pants[Mathf.Clamp(pantsColorIndex, 0, pants.Length - 1)]);
            characterPreviewMaterials[4] = CreatePreviewMaterial(new Color(0.12f, 0.13f, 0.12f));

            CreatePreviewPart(PrimitiveType.Capsule, "Jacket", new Vector3(0f, 0.05f, 0f), new Vector3(0.78f, 0.92f, 0.42f), characterPreviewMaterials[2]);
            CreatePreviewPart(PrimitiveType.Sphere, "Head", new Vector3(0f, 0.83f, 0.02f), new Vector3(0.38f, 0.42f, 0.36f), characterPreviewMaterials[0]);
            CreatePreviewPart(PrimitiveType.Sphere, "Hair", new Vector3(0f, 1.02f, 0.015f), new Vector3(0.39f, 0.16f, 0.37f), characterPreviewMaterials[1]);
            if (hairStyleIndex == 1)
                CreatePreviewPart(PrimitiveType.Capsule, "Long hair", new Vector3(0f, 0.82f, -0.16f), new Vector3(0.35f, 0.34f, 0.25f), characterPreviewMaterials[1]);
            else if (hairStyleIndex == 2)
            {
                CreatePreviewPart(PrimitiveType.Cylinder, "Cap", new Vector3(0f, 1.08f, 0.02f), new Vector3(0.42f, 0.075f, 0.39f), characterPreviewMaterials[1]);
                CreatePreviewPart(PrimitiveType.Cube, "Cap brim", new Vector3(0f, 1.035f, 0.20f), new Vector3(0.38f, 0.035f, 0.18f), characterPreviewMaterials[1]);
            }
            CreatePreviewPart(PrimitiveType.Cube, "Backpack", new Vector3(0f, 0.12f, -0.29f), new Vector3(0.48f, 0.62f, 0.22f), characterPreviewMaterials[4]);
            CreatePreviewPart(PrimitiveType.Cube, "Jacket seam", new Vector3(0f, 0.08f, 0.218f), new Vector3(0.035f, 0.62f, 0.035f), characterPreviewMaterials[4]);
            for (int side = -1; side <= 1; side += 2)
            {
                CreatePreviewPart(PrimitiveType.Capsule, "Arm", new Vector3(side * 0.43f, 0.05f, 0f), new Vector3(0.22f, 0.62f, 0.22f), characterPreviewMaterials[2]);
                CreatePreviewPart(PrimitiveType.Capsule, "Leg", new Vector3(side * 0.19f, -0.56f, 0f), new Vector3(0.25f, 0.66f, 0.27f), characterPreviewMaterials[3]);
                CreatePreviewPart(PrimitiveType.Cube, "Boot", new Vector3(side * 0.19f, -0.88f, 0.08f), new Vector3(0.29f, 0.16f, 0.42f), characterPreviewMaterials[4]);
                CreatePreviewPart(PrimitiveType.Sphere, "Eye", new Vector3(side * 0.09f, 0.86f, 0.195f), new Vector3(0.055f, 0.045f, 0.035f), characterPreviewMaterials[4]);
            }
            characterPreviewSignature = signature;
        }

        private static Material CreatePreviewMaterial(Color color)
        {
            Shader shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            if (shader == null) return null;
            Material material = new Material(shader);
            material.hideFlags = HideFlags.HideAndDontSave;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            else if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            return material;
        }

        private void CreatePreviewPart(PrimitiveType type, string partName,
            Vector3 localPosition, Vector3 localScale, Material material)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = partName;
            part.hideFlags = HideFlags.HideAndDontSave;
            part.layer = CharacterPreviewLayer;
            part.transform.SetParent(characterPreviewRoot.transform, false);
            part.transform.localPosition = localPosition;
            part.transform.localScale = localScale;
            Collider collider = part.GetComponent<Collider>();
            if (collider != null) Destroy(collider);
            Renderer renderer = part.GetComponent<Renderer>();
            if (renderer != null && material != null) renderer.sharedMaterial = material;
        }

        private static string NormalizeSurvivorName(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return "Алекс Морозов";

            char[] safeCharacters = value.ToCharArray();
            for (int i = 0; i < safeCharacters.Length; i++)
            {
                if (char.IsControl(safeCharacters[i]))
                    safeCharacters[i] = ' ';
            }

            string safeName = new string(safeCharacters).Trim();
            while (safeName.Contains("  "))
                safeName = safeName.Replace("  ", " ");
            if (safeName.Length > 22)
                safeName = safeName.Substring(0, 22).Trim();

            return string.IsNullOrWhiteSpace(safeName) ? "Алекс Морозов" : safeName;
        }

        private void LoadCharacterProfile()
        {
            survivorName = NormalizeSurvivorName(
                PlayerPrefs.GetString("LastDays.CharacterName", "Алекс Морозов"));
            skinToneIndex = Mathf.Clamp(PlayerPrefs.GetInt("LastDays.SkinTone", 1), 0, SkinToneNames.Length - 1);
            hairStyleIndex = Mathf.Clamp(PlayerPrefs.GetInt("LastDays.HairStyle", 0), 0, HairStyleNames.Length - 1);
            hairColorIndex = Mathf.Clamp(PlayerPrefs.GetInt("LastDays.HairColor", 1), 0, HairColorNames.Length - 1);
            jacketColorIndex = Mathf.Clamp(PlayerPrefs.GetInt("LastDays.JacketColor", 0), 0, JacketColorNames.Length - 1);
            pantsColorIndex = Mathf.Clamp(PlayerPrefs.GetInt("LastDays.PantsColor", 0), 0, PantsColorNames.Length - 1);
        }

        private void SaveCharacterProfile()
        {
            survivorName = NormalizeSurvivorName(survivorName);
            skinToneIndex = Mathf.Clamp(skinToneIndex, 0, SkinToneNames.Length - 1);
            hairStyleIndex = Mathf.Clamp(hairStyleIndex, 0, HairStyleNames.Length - 1);
            hairColorIndex = Mathf.Clamp(hairColorIndex, 0, HairColorNames.Length - 1);
            jacketColorIndex = Mathf.Clamp(jacketColorIndex, 0, JacketColorNames.Length - 1);
            pantsColorIndex = Mathf.Clamp(pantsColorIndex, 0, PantsColorNames.Length - 1);
            PlayerPrefs.SetString("LastDays.CharacterName", survivorName);
            PlayerPrefs.SetInt("LastDays.SkinTone", skinToneIndex);
            PlayerPrefs.SetInt("LastDays.HairStyle", hairStyleIndex);
            PlayerPrefs.SetInt("LastDays.HairColor", hairColorIndex);
            PlayerPrefs.SetInt("LastDays.JacketColor", jacketColorIndex);
            PlayerPrefs.SetInt("LastDays.PantsColor", pantsColorIndex);
            PlayerPrefs.Save();
        }

        private void ResumeSavedGame()
        {
            if (GameBootstrap.Instance == null || !GameBootstrap.Instance.LoadSavedGame())
            {
                SetMessage("СОХРАНЕНИЕ НЕ НАЙДЕНО");
                return;
            }
            menuVisible = false;
            characterEditorVisible = false;
            settingsVisible = false;
            Time.timeScale = 1f;
            ResetTouchInput();
            SetMessage("СОХРАНЕНИЕ ЗАГРУЖЕНО");
            SetSubtitle("", 0f);
        }

        private void DrawMenuBackground()
        {
            Rect fullScreen = new Rect(0, 0, Screen.width, Screen.height);
            if (menuBackground != null)
            {
                GUI.color = Color.white;
                GUI.DrawTexture(fullScreen, menuBackground, ScaleMode.ScaleAndCrop, true);
                GUI.color = new Color(0.012f, 0.019f, 0.024f, 0.16f);
                GUI.DrawTexture(fullScreen, Texture2D.whiteTexture);
            }
            else
            {
                GUI.color = new Color(0.018f, 0.028f, 0.035f, 1f);
                GUI.DrawTexture(fullScreen, Texture2D.whiteTexture);
                GUI.color = new Color(0.12f, 0.17f, 0.17f, 0.55f);
                GUI.DrawTexture(new Rect(0, Screen.height * 0.52f,
                    Screen.width, Screen.height * 0.48f), Texture2D.whiteTexture);
            }

            // Retain the sunset glow while adding a restrained cinematic grade:
            // a soft horizon haze, lower-frame vignette and dark side falloff.
            float horizonY = Screen.height * 0.56f;
            GUI.color = new Color(0.91f, 0.39f, 0.18f, 0.10f);
            GUI.DrawTexture(new Rect(0f, horizonY - Screen.height * 0.055f,
                Screen.width, Screen.height * 0.11f), Texture2D.whiteTexture);

            const int duskBands = 10;
            for (int i = 0; i < duskBands; i++)
            {
                float t = (i + 1f) / duskBands;
                float bandHeight = Screen.height / (float)duskBands + 1f;
                GUI.color = new Color(0.006f, 0.012f, 0.018f, 0.012f + t * 0.13f);
                GUI.DrawTexture(new Rect(0f, Screen.height - (i + 1) * bandHeight,
                    Screen.width, bandHeight), Texture2D.whiteTexture);
            }

            GUI.color = new Color(0.008f, 0.014f, 0.019f, 0.30f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width * 0.08f, Screen.height), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(Screen.width * 0.92f, 0f,
                Screen.width * 0.08f, Screen.height), Texture2D.whiteTexture);
            GUI.color = new Color(0f, 0f, 0f, 0.22f);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width * 0.50f, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
        }

        private void EnsureHudPanelSprite()
        {
            if (hudPanelSprite != null) return;
            const int size = 64;
            const float radius = 14f;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.name = "LastDays HUD Rounded Panel";
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.filterMode = FilterMode.Bilinear;
            Color[] pixels = new Color[size * size];
            Vector2 half = new Vector2(size * 0.5f, size * 0.5f);
            Vector2 inner = new Vector2(half.x - radius, half.y - radius);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 point = new Vector2(x + 0.5f, y + 0.5f);
                    Vector2 q = new Vector2(Mathf.Abs(point.x - half.x), Mathf.Abs(point.y - half.y)) - inner;
                    float distance = new Vector2(Mathf.Max(0f, q.x), Mathf.Max(0f, q.y)).magnitude
                        + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - radius;
                    float alpha = Mathf.Clamp01(0.5f - distance);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(false, false);
            hudPanelTexture = texture;
            hudPanelSprite = Sprite.Create(texture, new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f), size, 0, SpriteMeshType.FullRect,
                new Vector4(radius, radius, radius, radius));
            hudPanelSprite.name = "LastDays HUD Rounded Panel Sprite";
        }

        private void EnsureGameplayGuiStyles(float scale)
        {
            if (gameplayButtonStyle == null) gameplayButtonStyle = new GUIStyle(GUI.skin.button);
            if (gameplayLabelStyle == null) gameplayLabelStyle = new GUIStyle(GUI.skin.label);
            if (gameplayHeadingStyle == null) gameplayHeadingStyle = new GUIStyle(GUI.skin.label);
            if (gameplayMapTitleStyle == null) gameplayMapTitleStyle = new GUIStyle(GUI.skin.label);

            Font font = runtimeUiFont != null ? runtimeUiFont : GUI.skin.font;
            gameplayButtonStyle.font = font;
            gameplayButtonStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(19f * scale), 15, 21);
            gameplayButtonStyle.fontStyle = FontStyle.Bold;
            gameplayButtonStyle.alignment = TextAnchor.MiddleCenter;
            gameplayButtonStyle.wordWrap = false;
            gameplayButtonStyle.clipping = TextClipping.Clip;
            gameplayButtonStyle.padding = new RectOffset(7, 7, 3, 3);
            gameplayButtonStyle.border = new RectOffset(15, 15, 15, 15);
            gameplayButtonStyle.normal.background = hudPanelTexture;
            gameplayButtonStyle.hover.background = hudPanelTexture;
            gameplayButtonStyle.active.background = hudPanelTexture;
            gameplayButtonStyle.focused.background = hudPanelTexture;
            gameplayButtonStyle.normal.textColor = new Color(0.95f, 0.97f, 0.92f, 1f);
            gameplayButtonStyle.hover.textColor = Color.white;
            gameplayButtonStyle.active.textColor = Color.white;
            gameplayButtonStyle.focused.textColor = Color.white;

            gameplayLabelStyle.font = font;
            gameplayLabelStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(17f * scale), 14, 19);
            gameplayLabelStyle.fontStyle = FontStyle.Normal;
            gameplayLabelStyle.alignment = TextAnchor.MiddleLeft;
            gameplayLabelStyle.wordWrap = true;
            gameplayLabelStyle.normal.textColor = new Color(0.93f, 0.95f, 0.89f, 1f);

            gameplayHeadingStyle.font = font;
            gameplayHeadingStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(22f * scale), 17, 24);
            gameplayHeadingStyle.fontStyle = FontStyle.Bold;
            gameplayHeadingStyle.alignment = TextAnchor.MiddleLeft;
            gameplayHeadingStyle.normal.textColor = new Color(0.99f, 0.97f, 0.89f, 1f);

            gameplayMapTitleStyle.font = font;
            gameplayMapTitleStyle.fontSize = Mathf.Clamp(Mathf.RoundToInt(15f * scale), 12, 17);
            gameplayMapTitleStyle.fontStyle = FontStyle.Bold;
            gameplayMapTitleStyle.alignment = TextAnchor.MiddleLeft;
            gameplayMapTitleStyle.normal.textColor = new Color(0.94f, 0.95f, 0.88f, 1f);
        }

        private void DrawGameplayOverlay()
        {
            GUI.depth = 5;
            Rect safeArea = GetSafeAreaRect();
            float scale = Mathf.Clamp(safeArea.height / 900f, 0.78f, 1.12f);
            EnsureGameplayGuiStyles(scale);

            float safeTop = Screen.height - safeArea.yMax;
            float safeBottom = Screen.height - safeArea.yMin;
            float right = safeArea.xMax - 16f * scale;
            SearchableContainer nearbyContainer = SearchableContainer.Nearby;
            WorldPickup nearbyPickup = WorldPickup.Nearby;

            if (nearbyContainer != null || nearbyPickup != null)
            {
                string hint = nearbyContainer != null
                    ? "ОБЫСКАТЬ: " + nearbyContainer.DisplayName
                    : "РЯДОМ: " + nearbyPickup.DisplayName;
                float hintWidth = Mathf.Min(350f * scale, safeArea.width * 0.48f);
                float hintY = safeBottom - 116f * scale;
                GUI.Label(new Rect(right - hintWidth, hintY, hintWidth, 30f * scale), hint, gameplayLabelStyle);
                if (DrawHudButton(new Rect(right - 164f * scale, safeBottom - 78f * scale,
                    164f * scale, 46f * scale), nearbyContainer != null ? "ОБЫСКАТЬ" : "ПОДОБРАТЬ",
                    new Color(0.17f, 0.30f, 0.25f, 0.98f)))
                {
                    if (nearbyContainer != null) SearchableContainer.TrySearchNearby();
                    else WorldPickup.TryCollectNearby();
                }
            }

            float mapWidth = Mathf.Min(226f * scale, safeArea.width * 0.28f);
            mapWidth = Mathf.Max(174f * scale, mapWidth);
            float mapHeight = mapWidth * 0.68f;
            Rect map = new Rect(right - mapWidth, safeTop + 14f * scale, mapWidth, mapHeight);
            if (minimapVisible && GameBootstrap.Instance != null && GameBootstrap.Instance.Player != null)
            {
                GUI.color = new Color(0.025f, 0.04f, 0.04f, 0.91f);
                GUI.DrawTexture(map, hudPanelTexture);
                GUI.color = new Color(0.52f, 0.59f, 0.52f, 0.92f);
                GUI.DrawTexture(new Rect(map.x + 12f * scale, map.center.y - 1f * scale,
                    map.width - 24f * scale, 2f * scale), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(map.center.x - 1f * scale, map.y + 27f * scale,
                    2f * scale, map.height - 39f * scale), Texture2D.whiteTexture);
                Vector2 dot = WorldToMap(GameBootstrap.Instance.Player.transform.position, map);
                GUI.color = new Color(0.35f, 0.94f, 0.58f, 1f);
                GUI.DrawTexture(new Rect(dot.x - 5f * scale, dot.y - 5f * scale,
                    10f * scale, 10f * scale), Texture2D.whiteTexture);
                Vector2 radio = WorldToMap(GameBootstrap.Instance.RadioStationPosition, map);
                GUI.color = new Color(1f, 0.70f, 0.24f, 1f);
                GUI.DrawTexture(new Rect(radio.x - 4f * scale, radio.y - 4f * scale,
                    8f * scale, 8f * scale), Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(map.x + 12f * scale, map.y + 3f * scale,
                    map.width - 24f * scale, 22f * scale), "РИВЕРТОН", gameplayMapTitleStyle);
            }

            float gap = 7f * scale;
            float inventoryWidth = 104f * scale;
            float mapButtonWidth = 78f * scale;
            float settingsWidth = 86f * scale;
            float cameraWidth = 116f * scale;
            float buttonHeight = 40f * scale;
            float toolbarWidth = inventoryWidth + mapButtonWidth + settingsWidth + cameraWidth + gap * 3f;
            float toolbarY = map.yMax + 9f * scale;
            Rect inventoryButton = new Rect(right - toolbarWidth, toolbarY, inventoryWidth, buttonHeight);
            Rect mapButton = new Rect(inventoryButton.xMax + gap, toolbarY, mapButtonWidth, buttonHeight);
            Rect settingsButton = new Rect(mapButton.xMax + gap, toolbarY, settingsWidth, buttonHeight);
            Rect cameraButton = new Rect(settingsButton.xMax + gap, toolbarY, cameraWidth, buttonHeight);

            if (DrawHudButton(inventoryButton, inventoryVisible ? "ЗАКРЫТЬ" : "РЮКЗАК",
                new Color(0.12f, 0.23f, 0.19f, 0.98f)))
                inventoryVisible = !inventoryVisible;
            if (DrawHudButton(mapButton, "КАРТА", new Color(0.11f, 0.22f, 0.27f, 0.98f)))
                minimapVisible = !minimapVisible;
            if (DrawHudButton(settingsButton, "НАСТР.", new Color(0.18f, 0.20f, 0.19f, 0.98f)))
                settingsVisible = !settingsVisible;
            PlayerController player = GameBootstrap.Instance != null ? GameBootstrap.Instance.Player : null;
            string cameraLabel = player != null && player.IsIsometric ? "ИЗОМЕТРИЯ" : "3D КАМЕРА";
            if (DrawHudButton(cameraButton, cameraLabel, new Color(0.12f, 0.19f, 0.23f, 0.98f)))
                ToggleCameraMode();

            if (inventoryVisible)
            {
                SurvivalStats inventory = GameBootstrap.Instance != null ? GameBootstrap.Instance.PlayerStats : null;
                float panelWidth = Mathf.Min(safeArea.width * 0.84f, 470f * scale);
                float panelHeight = Mathf.Min(safeArea.height * 0.72f, 372f * scale);
                Rect panel = new Rect(safeArea.x + (safeArea.width - panelWidth) * 0.5f,
                    safeTop + (safeArea.height - panelHeight) * 0.5f, panelWidth, panelHeight);
                GUI.color = new Color(0.025f, 0.04f, 0.045f, 0.97f);
                GUI.DrawTexture(panel, hudPanelTexture);
                GUI.color = Color.white;
                GUI.Label(new Rect(panel.x + 26f * scale, panel.y + 16f * scale,
                    panel.width - 52f * scale, 38f * scale), "РЮКЗАК • СНАРЯЖЕНИЕ", gameplayHeadingStyle);
                if (inventory != null)
                {
                    float rowY = panel.y + 72f * scale;
                    string[] inventoryRows =
                    {
                        "Консервы: " + inventory.FoodItems,
                        "Бутылки воды: " + inventory.WaterBottles,
                        "Аптечки: " + inventory.Medkits,
                        "Коробки патронов: " + inventory.AmmoBoxes,
                        "Предметов: " + (inventory.FoodItems + inventory.WaterBottles + inventory.Medkits + inventory.AmmoBoxes)
                    };
                    for (int i = 0; i < inventoryRows.Length; i++)
                        GUI.Label(new Rect(panel.x + 30f * scale, rowY + i * 36f * scale,
                            panel.width - 60f * scale, 30f * scale), inventoryRows[i], gameplayLabelStyle);
                }
                GUI.Label(new Rect(panel.x + 30f * scale, panel.y + panel.height - 72f * scale,
                    panel.width - 60f * scale, 34f * scale),
                    "Предметы можно быстро использовать кнопками внизу экрана.", gameplayLabelStyle);
                if (DrawHudButton(new Rect(panel.center.x - 84f * scale, panel.yMax - 50f * scale,
                    168f * scale, 38f * scale), "ЗАКРЫТЬ", new Color(0.16f, 0.22f, 0.20f, 0.98f)))
                    inventoryVisible = false;
            }

            if (settingsVisible) DrawGraphicsSettings();
            GUI.color = Color.white;
        }

        private bool DrawHudButton(Rect rect, string label, Color backgroundColor)
        {
            Color previous = GUI.backgroundColor;
            GUI.backgroundColor = backgroundColor;
            bool clicked = GUI.Button(rect, label, gameplayButtonStyle);
            GUI.backgroundColor = previous;
            return clicked;
        }

        private void DrawGraphicsSettings()
        {
            // Keep the settings dialog inside the same validated display area as
            // the gameplay HUD so cutouts, rounded corners and gesture insets
            // cannot cover controls or make the close button unreachable.
            Rect safeArea = GetSafeAreaRect();
            float scale = Mathf.Clamp(safeArea.height / 900f, 0.58f, 1f);
            float width = Mathf.Min(safeArea.width * 0.92f, 590f * scale);
            float height = Mathf.Min(safeArea.height * 0.88f, 520f * scale);
            Rect panel = new Rect(
                safeArea.x + (safeArea.width - width) * 0.5f,
                safeArea.y + (safeArea.height - height) * 0.5f,
                width, height);
            GUI.color = new Color(0.018f, 0.03f, 0.035f, 0.98f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUIStyle heading = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(27f * scale), fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            GUIStyle label = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(19f * scale), normal = { textColor = new Color(0.82f, 0.88f, 0.85f) } };
            GUI.Label(new Rect(panel.x + 22f, (panel.y + 15f * scale), width - 44f, 38f), "ГРАФИКА И УПРАВЛЕНИЕ", heading);

            GUI.Label(new Rect(panel.x + 24f, (panel.y + 65f * scale), width - 48f, 28f), "Качество графики", label);
            string[] presets = { "НИЗКОЕ", "СРЕДНЕЕ", "ВЫСОКОЕ" };
            float gap = 8f;
            float buttonWidth = (width - 64f - gap * 2f) / 3f;
            for (int i = 0; i < presets.Length; i++)
            {
                Rect r = new Rect(panel.x + 24f + i * (buttonWidth + gap), (panel.y + 98f * scale), buttonWidth, 43f * scale);
                string caption = graphicsPreset == i ? "✓ " + presets[i] : presets[i];
                if (GUI.Button(r, caption)) { graphicsPreset = i; ApplyGraphicsSettings(); }
            }

            GUI.Label(new Rect(panel.x + 24f, (panel.y + 158f * scale), width - 48f, 28f), "Тени: " + (graphicsShadows && graphicsPreset > 0 ? "ВКЛ" : "ВЫКЛ"), label);
            if (GUI.Button(new Rect(panel.x + width - 180f, (panel.y + 154f * scale), 150f, 38f * scale), graphicsShadows ? "ОТКЛЮЧИТЬ" : "ВКЛЮЧИТЬ"))
            {
                graphicsShadows = !graphicsShadows;
                PlayerPrefs.SetInt("LastDays.GraphicsShadows", graphicsShadows ? 1 : 0);
                ApplyGraphicsSettings();
            }

            GUI.Label(new Rect(panel.x + 24f, panel.y + height * 0.405f, width - 48f, 26f), "Разрешение рендера: " + Mathf.RoundToInt(RenderScales[renderScaleIndex] * 100f) + "%", label);
            if (GUI.Button(new Rect(panel.x + 24f, panel.y + height * 0.455f, width - 48f, 32f * scale), "ИЗМЕНИТЬ 100 / 85 / 70%"))
            {
                renderScaleIndex = (renderScaleIndex + 1) % RenderScales.Length;
                ApplyGraphicsSettings();
            }

            GUI.Label(new Rect(panel.x + 24f, panel.y + height * 0.555f, width - 48f, 26f), "Частота кадров: " + graphicsFps + " FPS", label);
            if (GUI.Button(new Rect(panel.x + 24f, panel.y + height * 0.605f, width - 48f, 32f * scale), "ИЗМЕНИТЬ 30 / 45 / 60"))
            {
                graphicsFps = graphicsFps == 30 ? 45 : graphicsFps == 45 ? 60 : 30;
                ApplyGraphicsSettings();
            }

            GUI.Label(new Rect(panel.x + 24f, panel.y + height * 0.675f, width - 48f, 26f), "Чувствительность камеры", label);
            float sensitivity = GUI.HorizontalSlider(new Rect(panel.x + 24f, panel.y + height * 0.725f, width - 48f, 22f), LookSensitivity, 0.04f, 0.30f);
            if (!Mathf.Approximately(sensitivity, LookSensitivity)) { LookSensitivity = sensitivity; PlayerPrefs.SetFloat("LastDays.LookSensitivity", sensitivity); }

            GUI.Label(new Rect(panel.x + 24f, panel.y + height * 0.775f, width - 48f, 26f), "Громкость", label);
            float volume = GUI.HorizontalSlider(new Rect(panel.x + 24f, panel.y + height * 0.825f, width - 48f, 22f), AudioListener.volume, 0f, 1f);
            AudioListener.volume = volume;
            PlayerPrefs.SetFloat("LastDays.Volume", volume);

            if (GUI.Button(new Rect(panel.center.x - 95f, panel.y + height - 48f * scale, 190f, 36f * scale), "ГОТОВО"))
            {
                PlayerPrefs.Save();
                settingsVisible = false;
            }
        }

        private void ApplyGraphicsSettings()
        {
            graphicsPreset = Mathf.Clamp(graphicsPreset, 0, 2);
            if (graphicsFps != 30 && graphicsFps != 45 && graphicsFps != 60)
                graphicsFps = 45;
            renderScaleIndex = Mathf.Clamp(renderScaleIndex, 0, RenderScales.Length - 1);
            LookSensitivity = !float.IsNaN(LookSensitivity) && !float.IsInfinity(LookSensitivity)
                ? Mathf.Clamp(LookSensitivity, 0.04f, 0.30f) : 0.12f;
            AudioListener.volume = !float.IsNaN(AudioListener.volume) && !float.IsInfinity(AudioListener.volume)
                ? Mathf.Clamp01(AudioListener.volume) : 1f;
            QualitySettings.shadows = graphicsPreset == 0 || !graphicsShadows ? ShadowQuality.Disable : ShadowQuality.HardOnly;
            QualitySettings.shadowResolution = graphicsPreset == 2 ? ShadowResolution.High : ShadowResolution.Low;
            QualitySettings.shadowDistance = graphicsPreset == 2 ? 55f : graphicsPreset == 1 ? 32f : 0f;
            QualitySettings.antiAliasing = graphicsPreset == 2 ? 2 : 0;
            QualitySettings.pixelLightCount = graphicsPreset == 2 ? 2 : 1;
            QualitySettings.lodBias = graphicsPreset == 0 ? 0.65f : graphicsPreset == 1 ? 1f : 1.35f;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = graphicsFps;
            float renderScale = RenderScales[Mathf.Clamp(renderScaleIndex, 0, RenderScales.Length - 1)];
            ScalableBufferManager.ResizeBuffers(renderScale, renderScale);
            Camera[] cameras = Camera.allCameras;
            for (int i = 0; i < cameras.Length; i++) cameras[i].allowDynamicResolution = true;
            PlayerPrefs.SetInt("LastDays.RenderScale", renderScaleIndex);
            PlayerPrefs.SetInt("LastDays.GraphicsPreset", graphicsPreset);
            PlayerPrefs.SetInt("LastDays.GraphicsFPS", graphicsFps);
            PlayerPrefs.SetInt("LastDays.GraphicsShadows", graphicsShadows ? 1 : 0);
            PlayerPrefs.Save();
        }

        private static GUIStyle ShadowStyle(GUIStyle source)
        {
            GUIStyle shadow = new GUIStyle(source);
            shadow.normal.textColor = new Color(0f, 0f, 0f, 0.9f);
            shadow.contentOffset = new Vector2(2f, 3f);
            return shadow;
        }

        private static Vector2 WorldToMap(Vector3 world, Rect map)
        {
            float x = Mathf.InverseLerp(-60f, 60f, world.x); float z = Mathf.InverseLerp(-60f, 60f, world.z);
            return new Vector2(map.x + 8f + x * (map.width - 16f), map.y + map.height - 8f - z * (map.height - 16f));
        }

        private void StartGame(bool freeRoam)
        {
            if (startInProgress) return;

            GameBootstrap bootstrap = GameBootstrap.Instance;
            if (bootstrap == null || !bootstrap.WorldReady)
            {
                string reason = bootstrap == null
                    ? "Контроллер игры не создан."
                    : (string.IsNullOrEmpty(bootstrap.WorldStartupError) ? "Игровой мир ещё не готов." : bootstrap.WorldStartupError);
                startFailureMessage = "ОШИБКА ЗАПУСКА: " + reason;
                SetMessage("НЕ УДАЛОСЬ ЗАПУСТИТЬ ИГРУ\n" + reason);
                Debug.LogError("[LastDays] Start request rejected: " + reason);
                characterEditorVisible = true;
                menuVisible = true;
                Time.timeScale = 0f;
                return;
            }

            try
            {
                SaveCharacterProfile();
                startInProgress = true;
                startFailureMessage = "";
                SetMessage("ПОДГОТОВКА ПЕРСОНАЖА...");
                StartCoroutine(CompleteStartGame(bootstrap, freeRoam));
            }
            catch (System.Exception exception)
            {
                startInProgress = false;
                ShowStartFailure(exception, "подготовка запуска");
            }
        }

        private System.Collections.IEnumerator CompleteStartGame(GameBootstrap bootstrap, bool freeRoam)
        {
            System.Exception failure = null;
            try
            {
                // Finish rebuilding the survivor rig before resetting the world
                // and starting the prologue. Previously both operations ran in
                // parallel and could invalidate the player's cached animation rig.
                bootstrap.ApplyCharacterAppearance();
            }
            catch (System.Exception exception)
            {
                failure = exception;
            }

            if (failure != null)
            {
                startInProgress = false;
                ShowStartFailure(failure, "применение внешности");
                yield break;
            }

            int waitFrames = 0;
            while (bootstrap != null && bootstrap.AppearanceRebuildPending && waitFrames < 120)
            {
                waitFrames++;
                yield return null;
            }

            try
            {
                if (bootstrap == null)
                    throw new System.InvalidOperationException("Контроллер игры был удалён во время запуска.");

                if (bootstrap.AppearanceRebuildPending)
                    throw new System.TimeoutException("Не удалось подготовить модель персонажа за отведённое время.");

                if (!string.IsNullOrEmpty(bootstrap.AppearanceRebuildFailure))
                    throw new System.InvalidOperationException(
                        "Не удалось применить внешность: " + bootstrap.AppearanceRebuildFailure);

                if (GameBootstrap.Instance != bootstrap || !bootstrap.WorldReady)
                    throw new System.InvalidOperationException("Игровой мир перестал быть доступен во время запуска.");

                bootstrap.StartNewGame(freeRoam);

                startInProgress = false;
                startFailureMessage = "";
                ResetTouchInput();
                menuVisible = false;
                characterEditorVisible = false;
                settingsVisible = false;
                Time.timeScale = 1f;
                SetMessage(freeRoam ? "СВОБОДНЫЙ РЕЖИМ\nИсследуй Ривертон и выживай." : "РИВЕРТОН • ДЕНЬ 1\nНайди припасы и выйди на связь.");
                if (freeRoam) SetSubtitle("", 0f);
                else SetSubtitle("АЛЕКС: Ривертон молчит уже сутки. Нужно найти припасы и понять, кто ещё выжил.", 6f);
            }
            catch (System.Exception exception)
            {
                startInProgress = false;
                string failureStage = bootstrap != null && !string.IsNullOrEmpty(bootstrap.LastSessionStartStage)
                    ? bootstrap.LastSessionStartStage
                    : "создание новой сессии";
                ShowStartFailure(exception, failureStage);
            }
        }

        private void ShowStartFailure(System.Exception exception, string stage)
        {
            if (exception == null)
                exception = new System.InvalidOperationException("Неизвестная ошибка запуска.");

            startFailureMessage = "ОШИБКА ЗАПУСКА • " + stage + ": " +
                exception.GetType().Name + " — " + exception.Message;
            Debug.LogError("[LastDays] New game startup failed during '" + stage + "': " + exception);
            Debug.LogException(exception);
            characterEditorVisible = true;
            menuVisible = true;
            Time.timeScale = 0f;
            SetMessage(startFailureMessage);
        }

        private void Eat()
        {
            SurvivalStats stats = GameBootstrap.Instance != null ? GameBootstrap.Instance.PlayerStats : null;
            SetMessage(stats != null && stats.TryEat()
                ? "Ты поел. Голод немного отступил."
                : "Еды нет или ты пока не голоден.");
        }

        private void Drink()
        {
            SurvivalStats stats = GameBootstrap.Instance != null ? GameBootstrap.Instance.PlayerStats : null;
            SetMessage(stats != null && stats.TryDrink()
                ? "Ты сделал несколько глотков воды."
                : "Воды нет или жажда пока не мучает.");
        }

        private void UseMedkit()
        {
            SurvivalStats stats = GameBootstrap.Instance != null ? GameBootstrap.Instance.PlayerStats : null;
            SetMessage(stats != null && stats.TryUseMedkit()
                ? "Аптечка использована. Здоровье восстановлено."
                : "Аптечки нет или здоровье уже в норме.");
        }

        private static Text MakeText(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size, int fontSize, TextAnchor alignment)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax; rt.pivot = new Vector2(anchorMin.x == 0.5f ? 0.5f : anchorMin.x, 1f);
            rt.anchoredPosition = position; rt.sizeDelta = size;
            Text text = go.AddComponent<Text>();
            text.font = runtimeUiFont != null ? runtimeUiFont : Resources.GetBuiltinResource<Font>("Arial.ttf");
            text.fontSize = fontSize; text.color = Color.white; text.alignment = alignment;
            text.fontStyle = FontStyle.Normal; text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = Mathf.Max(12, fontSize - 5);
            text.resizeTextMaxSize = fontSize;
            return text;
        }

        private RectTransform MakePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size, Color color)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            RectTransform rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin; rt.anchorMax = anchorMax; rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = position; rt.sizeDelta = size;
            Image image = go.AddComponent<Image>();
            image.sprite = hudPanelSprite;
            image.type = Image.Type.Sliced;
            image.color = color;
            return rt;
        }

        private Button MakeButton(Transform parent, string label, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, Vector2 size, UnityEngine.Events.UnityAction action, Color color, int fontSize)
        {
            RectTransform rt = MakePanel(parent, label + " Button", anchorMin, anchorMax, position, size, color);
            Button button = rt.gameObject.AddComponent<Button>();
            button.onClick.AddListener(action);
            GameObject textObject = new GameObject("Label");
            textObject.transform.SetParent(rt, false);
            RectTransform textRt = textObject.AddComponent<RectTransform>();
            textRt.anchorMin = Vector2.zero; textRt.anchorMax = Vector2.one; textRt.offsetMin = Vector2.zero; textRt.offsetMax = Vector2.zero;
            Text text = textObject.AddComponent<Text>();
            text.font = runtimeUiFont != null ? runtimeUiFont : Resources.GetBuiltinResource<Font>("Arial.ttf"); text.text = label;
            text.fontSize = fontSize; text.fontStyle = FontStyle.Bold; text.alignment = TextAnchor.MiddleCenter; text.color = Color.white;
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = Mathf.Max(10, fontSize - 4);
            text.resizeTextMaxSize = fontSize;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
            text.raycastTarget = false;
            text.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.48f);
            button.transition = Selectable.Transition.ColorTint;
            ColorBlock tint = button.colors;
            tint.normalColor = Color.white;
            tint.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
            tint.pressedColor = new Color(0.76f, 0.80f, 0.78f, 1f);
            tint.selectedColor = Color.white;
            tint.fadeDuration = 0.08f;
            button.colors = tint;
            return button;
        }

        private void MakeLookPad(Transform parent)
        {
            RectTransform rt = MakePanel(parent, "Camera Look Pad", new Vector2(0.5f, 0), new Vector2(1, 1), new Vector2(0, 0), Vector2.zero, new Color(1, 1, 1, 0.001f));
            rt.SetAsFirstSibling();
            rt.offsetMin = new Vector2(0, 0); rt.offsetMax = new Vector2(0, 0);
            rt.gameObject.AddComponent<LookPad>();
        }
    }

    public sealed class VirtualJoystick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private Texture2D circleTexture;
        private Sprite circleSprite;
        private RectTransform background;
        private RectTransform knob;
        private int activePointerId = int.MinValue;
        public void Initialize()
        {
            background = GetComponent<RectTransform>();
            GameObject knobObject = new GameObject("Knob");
            knobObject.transform.SetParent(transform, false);
            knob = knobObject.AddComponent<RectTransform>();
            knob.sizeDelta = new Vector2(86, 86);
            knob.anchorMin = knob.anchorMax = new Vector2(0.5f, 0.5f);
            Image image = knobObject.AddComponent<Image>();
            EnsureCircleSprite();
            image.sprite = circleSprite;
            image.type = Image.Type.Simple;
            image.preserveAspect = true;
            image.color = new Color(0.82f, 0.88f, 0.88f, 0.82f);
            // The background owns pointer events; the knob is visual only.
            image.raycastTarget = false;
            Image backgroundImage = GetComponent<Image>();
            if (backgroundImage != null)
            {
                backgroundImage.sprite = circleSprite;
                backgroundImage.type = Image.Type.Simple;
                backgroundImage.preserveAspect = true;
                backgroundImage.color = new Color(0.035f, 0.065f, 0.07f, 0.58f);
                backgroundImage.raycastTarget = true;
            }
        }

        private void EnsureCircleSprite()
        {
            if (circleSprite != null) return;
            const int size = 128;
            const float radius = 60f;
            circleTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            circleTexture.name = "LastDays Joystick Circle";
            circleTexture.wrapMode = TextureWrapMode.Clamp;
            circleTexture.filterMode = FilterMode.Bilinear;
            Color[] pixels = new Color[size * size];
            Vector2 center = new Vector2(size * 0.5f, size * 0.5f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center) - radius;
                    float alpha = Mathf.Clamp01(0.5f - distance);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }
            circleTexture.SetPixels(pixels);
            circleTexture.Apply(false, false);
            circleSprite = Sprite.Create(circleTexture, new Rect(0f, 0f, size, size),
                new Vector2(0.5f, 0.5f), size, 0, SpriteMeshType.FullRect);
            circleSprite.name = "LastDays Joystick Circle Sprite";
        }

        private void OnDestroy()
        {
            if (circleSprite != null) Destroy(circleSprite);
            if (circleTexture != null) Destroy(circleTexture);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (activePointerId != int.MinValue) return;
            activePointerId = eventData.pointerId;
            OnDrag(eventData);
        }
        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != activePointerId) return;
            ApplyScreenPosition(eventData.position, eventData.pressEventCamera);
        }

        private void Update()
        {
            if (background == null || knob == null) return;

            // Do not depend on EventSystem.OnPointerDown: acquire a finger directly
            // when it begins inside the joystick, then keep polling that same finger.
            if (activePointerId == int.MinValue)
            {
                for (int i = 0; i < Input.touchCount; i++)
                {
                    Touch touch = Input.GetTouch(i);
                    if (touch.phase != TouchPhase.Began) continue;
                    if (!RectTransformUtility.RectangleContainsScreenPoint(background, touch.position, null)) continue;
                    activePointerId = touch.fingerId;
                    ApplyScreenPosition(touch.position, null);
                    return;
                }
                return;
            }

            // Negative pointer IDs are mouse pointers; let EventSystem drive them
            // in the Editor instead of clearing them through the touch-only poller.
            if (activePointerId < 0) return;

            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);
                if (touch.fingerId != activePointerId) continue;
                if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                {
                    ResetPointer();
                    return;
                }
                ApplyScreenPosition(touch.position, null);
                return;
            }

            // The finger disappeared without an Ended callback (for example after
            // an app focus change). Release the stick rather than leaving movement stuck.
            ResetPointer();
        }

        private void ApplyScreenPosition(Vector2 screenPosition, Camera eventCamera)
        {
            if (background == null || knob == null) return;
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(background, screenPosition, eventCamera, out local))
                return;
            float radius = Mathf.Min(background.rect.width, background.rect.height) * 0.36f;
            Vector2 clamped = Vector2.ClampMagnitude(local, radius);
            knob.anchoredPosition = clamped;
            MobileHUD.SetMove(clamped / Mathf.Max(1f, radius));
        }
        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId != activePointerId) return;
            activePointerId = int.MinValue;
            if (knob != null) knob.anchoredPosition = Vector2.zero;
            MobileHUD.SetMove(Vector2.zero);
        }

        private void OnDisable()
        {
            ResetPointer();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) ResetPointer();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) ResetPointer();
        }

        private void ResetPointer()
        {
            activePointerId = int.MinValue;
            if (knob != null) knob.anchoredPosition = Vector2.zero;
            MobileHUD.SetMove(Vector2.zero);
        }
    }

    public sealed class LookPad : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private Vector2 last;
        private int activePointerId = int.MinValue;
        public void OnPointerDown(PointerEventData eventData)
        {
            if (activePointerId != int.MinValue) return;
            activePointerId = eventData.pointerId;
            last = eventData.position;
        }
        public void OnDrag(PointerEventData eventData)
        {
            if (eventData.pointerId != activePointerId) return;
            Vector2 current = eventData.position;
            MobileHUD.AddLook(Vector2.ClampMagnitude(current - last, 120f));
            last = current;
        }
        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId == activePointerId)
                ResetPointer();
        }

        private void Update()
        {
            // Recover if Android drops PointerUp when a finger disappears or the
            // system briefly interrupts touch delivery. Keep mouse input in Editor.
            if (activePointerId < 0) return;
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch touch = Input.GetTouch(i);
                if (touch.fingerId != activePointerId) continue;
                if (touch.phase == TouchPhase.Ended || touch.phase == TouchPhase.Canceled)
                    ResetPointer();
                return;
            }
            ResetPointer();
        }

        private void OnDisable() { ResetPointer(); }

        private void OnApplicationPause(bool paused)
        {
            if (paused) ResetPointer();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) ResetPointer();
        }

        private void ResetPointer()
        {
            activePointerId = int.MinValue;
            last = Vector2.zero;
            MobileHUD.ResetLookInput();
        }
    }
}
