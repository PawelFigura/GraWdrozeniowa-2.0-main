using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class PlayerHudController : MonoBehaviour
{
    private static readonly Color AccentColor = new Color(0.86f, 0.43f, 0.18f, 1f);
    private static readonly Color AccentPressedColor = new Color(0.68f, 0.29f, 0.11f, 1f);
    private static readonly Color PanelOverlay = new Color(0.03f, 0.02f, 0.02f, 0.9f);
    private static readonly Color CardColor = new Color(0.28f, 0.23f, 0.18f, 0.95f);
    private static readonly Color TextColor = new Color(0.97f, 0.91f, 0.82f, 1f);

    private struct LoadoutSlot
    {
        public Image Icon;
        public TextMeshProUGUI Label;
        public GameObject Root;
    }

    private Canvas canvas;
    private TextMeshProUGUI levelText;
    private TextMeshProUGUI timerText;
    private TextMeshProUGUI coinsValueText;
    private RectTransform hpFillRect;
    private RectTransform xpFillRect;
    private Button[] levelUpButtons;
    private TextMeshProUGUI[] levelUpOptions;
    private GameObject levelUpPanel;
    private GameObject gameOverPanel;
    private TextMeshProUGUI gameOverText;
    private GameObject chestPanel;
    private TextMeshProUGUI chestText;
    private GameObject pausePanel;
    private TextMeshProUGUI pauseHeaderText;
    private LoadoutSlot[] weaponSlots;
    private LoadoutSlot[] passiveSlots;
    private bool initialized;
    [SerializeField] private Sprite pauseIconSprite;
    [SerializeField] private Sprite coinHudSprite;

    public void Initialize()
    {
        if (initialized)
        {
            return;
        }

        TryAssignEditorAssets();
        EnsureCanvas();
        BuildHud();
        BuildLevelUpPanel();
        BuildChestPanel();
        BuildGameOverPanel();
        BuildPausePanel();
        initialized = true;
    }

    private void OnEnable()
    {
        if (this == null || gameObject == null) return;
        TryAssignEditorAssets();
        Initialize();

        if (!Application.isPlaying)
        {
            SetLevel(1);
            SetHp(5, 5);
            SetXp(0f, 1f);
            SetRunTime(0f);
            SetCoins(0);
            SetWeapons(new[] { "Hunter Bow Lv.1" });
            SetPassives(new string[0]);
            HidePauseMenu();
            HideLevelUp();
            HideChestReward();
        }
    }

    private void OnDisable()
    {
        initialized = false;
    }

    public void SetScore(int score)
    {
    }

    public void SetCoins(int coins)
    {
        if (coinsValueText != null)
        {
            coinsValueText.text = Mathf.Max(0, coins).ToString();
        }
    }

    public void SetLevel(int level)
    {
        if (levelText != null)
        {
            levelText.text = "Level " + level;
        }

        if (pauseHeaderText != null)
        {
            pauseHeaderText.text = "Paused";
        }
    }

    public void SetHp(int currentHp, int maxHp)
    {
        SetBarFill(hpFillRect, maxHp <= 0 ? 0f : (float)currentHp / maxHp);
    }

    public void SetXp(float currentXp, float requiredXp)
    {
        SetBarFill(xpFillRect, requiredXp <= 0f ? 0f : currentXp / requiredXp);
    }

    public void SetRunTime(float runTime)
    {
        int totalSeconds = Mathf.FloorToInt(runTime);
        int minutes = totalSeconds / 60;
        int seconds = totalSeconds % 60;
        string formatted = minutes.ToString("00") + ":" + seconds.ToString("00");

        if (timerText != null)
        {
            timerText.text = formatted;
        }
    }

    public void SetWeapons(string[] weapons)
    {
        UpdateLoadoutSlots(weaponSlots, weapons, true);
    }

    public void SetPassives(string[] passives)
    {
        UpdateLoadoutSlots(passiveSlots, passives, false);
    }

    public void ShowPauseMenu()
    {
        if (pausePanel != null)
        {
            pausePanel.SetActive(true);
        }
    }

    public void HidePauseMenu()
    {
        if (pausePanel != null)
        {
            pausePanel.SetActive(false);
        }
    }

    public void ShowLevelUp(string[] options)
    {
        if (levelUpPanel == null)
        {
            return;
        }

        levelUpPanel.SetActive(true);
        for (int i = 0; i < levelUpOptions.Length; i++)
        {
            bool enabled = i < options.Length;
            levelUpButtons[i].gameObject.SetActive(enabled);
            if (enabled)
            {
                int optionIndex = i;
                levelUpOptions[i].text = options[i];
                levelUpButtons[i].onClick.RemoveAllListeners();
                levelUpButtons[i].onClick.AddListener(() => GameManager.Instance?.SelectUpgradeOption(optionIndex));
            }
        }
    }

    public void HideLevelUp()
    {
        if (levelUpPanel != null)
        {
            levelUpPanel.SetActive(false);
        }
    }

    public void ShowChestReward(string message)
    {
        if (chestPanel == null)
        {
            return;
        }

        chestText.text = message;
        chestPanel.SetActive(true);
    }

    public void HideChestReward()
    {
        if (chestPanel != null)
        {
            chestPanel.SetActive(false);
        }
    }

    public void ShowGameOver(int score, int level, int reward)
    {
        if (gameOverPanel == null)
        {
            return;
        }

        gameOverText.text = "GAME OVER\n\nFinal Level: " + level + "\nKills: " + score + "\nReward: +" + reward + " coins";
        gameOverPanel.SetActive(true);
    }

    private void EnsureCanvas()
    {
        canvas = FindAnyObjectByType<Canvas>();
        if (canvas == null)
        {
            GameObject canvasObject = new GameObject("Canvas");
            canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasObject.AddComponent<CanvasScaler>().uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            canvasObject.AddComponent<GraphicRaycaster>();
        }

        if (FindAnyObjectByType<EventSystem>() == null)
        {
            GameObject eventSystemObject = new GameObject("EventSystem");
            eventSystemObject.AddComponent<EventSystem>();
            eventSystemObject.AddComponent<InputSystemUIInputModule>();
        }
    }

    private void BuildHud()
    {
        levelText = FindOrCreateText("LevelHud", new Vector2(0f, 30f), new Vector2(240f, 42f), 30f, TextAlignmentOptions.Center, HudAnchor.BottomCenter);
        timerText = FindOrCreateText("RunTimerHud", new Vector2(0f, -18f), new Vector2(180f, 40f), 32f, TextAlignmentOptions.Center, HudAnchor.TopCenter);
        HideLegacyObject("CoinsLabelHud");
        CreateHudInlineIcon("CoinsHudIcon", new Vector2(24f, -22f), new Vector2(30f, 30f), coinHudSprite, HudAnchor.TopLeft);
        coinsValueText = FindOrCreateText("CoinsValueHud", new Vector2(62f, -24f), new Vector2(120f, 36f), 28f, TextAlignmentOptions.Left, HudAnchor.TopLeft);

        CreateAnchoredBar(
            "HpBar",
            new Vector2(0f, 1f),
            new Vector2(0f, 1f),
            new Vector2(0f, 1f),
            new Vector2(24f, -20f),
            new Vector2(320f, 24f),
            new Color(0.12f, 0.06f, 0.06f, 0.98f),
            new Color(0.96f, 0.18f, 0.24f, 1f),
            out hpFillRect
        );

        CreateAnchoredBar(
            "XpBar",
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(0.5f, 0f),
            new Vector2(0f, 0f),
            new Vector2(0f, 24f),
            new Color(0.06f, 0.09f, 0.14f, 0.98f),
            new Color(0.15f, 0.8f, 1f, 1f),
            out xpFillRect
        );

        CreateHudIconButton(canvas.transform, "PauseHudButton", new Vector2(-26f, -24f), 72f, pauseIconSprite, "II", () => PauseMenu.Instance?.TogglePause(), HudAnchor.TopRight);

        HideLegacyText("LifeText");
        HideLegacyText("ScoreText");
        HideLegacyObject("PauseMenu");
    }

    private void BuildLevelUpPanel()
    {
        levelUpPanel = CreatePanel("LevelUpPanel", new Vector2(0.5f, 0.5f), new Vector2(900f, 560f), PanelOverlay, true);
        CreateChildText(levelUpPanel.transform, "LevelUpTitle", new Vector2(0f, 210f), new Vector2(760f, 60f), 42f, "LEVEL UP", TextAlignmentOptions.Center);

        levelUpButtons = new Button[3];
        levelUpOptions = new TextMeshProUGUI[3];
        for (int i = 0; i < 3; i++)
        {
            Button button = CreateButton(levelUpPanel.transform, "OptionCard" + i, new Vector2(0f, 90f - i * 130f), new Vector2(720f, 94f), "", null, HudAnchor.Center, true);
            levelUpButtons[i] = button;
            levelUpOptions[i] = button.GetComponentInChildren<TextMeshProUGUI>();
        }

        levelUpPanel.SetActive(false);
    }

    private void BuildChestPanel()
    {
        chestPanel = CreatePanel("ChestPanel", new Vector2(0.5f, 0.5f), new Vector2(720f, 260f), PanelOverlay, true);
        chestText = CreateChildText(chestPanel.transform, "ChestText", new Vector2(0f, 28f), new Vector2(640f, 150f), 30f, "", TextAlignmentOptions.Center);
        CreateButton(chestPanel.transform, "ChestContinueButton", new Vector2(0f, -78f), new Vector2(220f, 56f), "Continue", () => GameManager.Instance?.ContinueChestReward(), HudAnchor.Center, true);
        chestPanel.SetActive(false);
    }

    private void BuildGameOverPanel()
    {
        gameOverPanel = CreatePanel("GameOverPanel", new Vector2(0.5f, 0.5f), new Vector2(760f, 360f), new Color(0.42f, 0.04f, 0.07f, 0.78f), true);
        gameOverText = CreateChildText(gameOverPanel.transform, "GameOverText", new Vector2(0f, 44f), new Vector2(660f, 200f), 34f, "", TextAlignmentOptions.Center);
        CreateButton(gameOverPanel.transform, "RestartButton", new Vector2(-130f, -112f), new Vector2(220f, 60f), "Restart", () => GameManager.Instance?.RestartFromUi(), HudAnchor.Center, true);
        CreateButton(gameOverPanel.transform, "MainMenuButton", new Vector2(130f, -112f), new Vector2(220f, 60f), "Main Menu", () => GameManager.Instance?.LoadMainMenuFromUi(), HudAnchor.Center, true);
        gameOverPanel.SetActive(false);
    }

    private void BuildPausePanel()
    {
        pausePanel = CreatePanel("PausePanel", new Vector2(0.5f, 0.5f), new Vector2(560f, 340f), PanelOverlay, true);
        pauseHeaderText = CreateChildText(pausePanel.transform, "PauseHeader", new Vector2(0f, 88f), new Vector2(320f, 64f), 40f, "Paused", TextAlignmentOptions.Center);

        HidePausePanelElement("WeaponsTitle");
        HidePausePanelElement("PassivesTitle");
        HidePausePanelElement("PauseRestartButton");

        HideLoadoutColumn("WeaponSlot");
        HideLoadoutColumn("PassiveSlot");
        weaponSlots = new LoadoutSlot[0];
        passiveSlots = new LoadoutSlot[0];

        CreateButton(pausePanel.transform, "PauseResumeButton", new Vector2(0f, -8f), new Vector2(240f, 58f), "Resume", () => PauseMenu.Instance?.Resume(), HudAnchor.Center, true);
        CreateButton(pausePanel.transform, "PauseMenuButton", new Vector2(0f, -88f), new Vector2(240f, 58f), "Main Menu", () => PauseMenu.Instance?.LoadMainMenu(), HudAnchor.Center, true);
        pausePanel.SetActive(false);
    }

    private LoadoutSlot[] BuildLoadoutColumn(Transform parent, string prefix, float x, bool weapons)
    {
        LoadoutSlot[] slots = new LoadoutSlot[4];
        for (int i = 0; i < slots.Length; i++)
        {
            GameObject slotRoot = FindChildByName(parent, prefix + i);
            if (slotRoot == null)
            {
                slotRoot = new GameObject(prefix + i, typeof(RectTransform), typeof(Image));
            }

            RectTransform rect = slotRoot.GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(x, 124f - i * 86f);
            rect.sizeDelta = new Vector2(360f, 74f);
            Image slotImage = slotRoot.GetComponent<Image>();
            slotImage.color = CardColor;
            AddOrUpdateOutline(slotRoot, new Color(0.41f, 0.22f, 0.1f, 0.65f), new Vector2(2f, -2f));

            GameObject iconObject = FindChildByName(slotRoot.transform, prefix + i + "_Icon");
            if (iconObject == null)
            {
                iconObject = new GameObject(prefix + i + "_Icon", typeof(RectTransform), typeof(Image));
            }

            RectTransform iconRect = iconObject.GetComponent<RectTransform>();
            iconRect.SetParent(slotRoot.transform, false);
            iconRect.anchorMin = new Vector2(0f, 0.5f);
            iconRect.anchorMax = new Vector2(0f, 0.5f);
            iconRect.pivot = new Vector2(0f, 0.5f);
            iconRect.anchoredPosition = new Vector2(10f, 0f);
            iconRect.sizeDelta = new Vector2(54f, 54f);

            Image icon = iconObject.GetComponent<Image>();
            icon.sprite = GetPlaceholderIcon(weapons ? i : i + 10, weapons);
            icon.color = weapons ? GetWeaponColor(i) : GetPassiveColor(i);

            TextMeshProUGUI label = FindTextByName(prefix + i + "_Label");
            if (label == null || label.transform.parent != slotRoot.transform)
            {
                label = CreateChildText(slotRoot.transform, prefix + i + "_Label", new Vector2(80f, 0f), new Vector2(244f, 54f), 20f, "---", TextAlignmentOptions.Left);
            }
            else
            {
                label.rectTransform.anchoredPosition = new Vector2(80f, 0f);
                label.rectTransform.sizeDelta = new Vector2(244f, 54f);
                label.fontSize = 20f;
            }

            label.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            label.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            label.rectTransform.pivot = new Vector2(0f, 0.5f);

            slots[i] = new LoadoutSlot
            {
                Root = slotRoot,
                Icon = icon,
                Label = label
            };
        }

        return slots;
    }

    private void UpdateLoadoutSlots(LoadoutSlot[] slots, string[] entries, bool weapons)
    {
        if (slots == null)
        {
            return;
        }

        for (int i = 0; i < slots.Length; i++)
        {
            bool occupied = entries != null && i < entries.Length;
            slots[i].Label.text = occupied ? entries[i] : "---";
            slots[i].Icon.color = occupied
                ? (weapons ? GetWeaponColor(i) : GetPassiveColor(i))
                : new Color(0.26f, 0.26f, 0.29f, 1f);
        }
    }

    private void CreateAnchoredBar(
        string name,
        Vector2 anchorMin,
        Vector2 anchorMax,
        Vector2 pivot,
        Vector2 anchoredPosition,
        Vector2 sizeDelta,
        Color backgroundColor,
        Color fillColor,
        out RectTransform fillRect)
    {
        GameObject root = FindChildByName(canvas.transform, name);
        bool createdRoot = root == null;
        if (root == null)
        {
            root = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline));
        }

        RectTransform rootRect = root.GetComponent<RectTransform>();
        rootRect.SetParent(canvas.transform, false);
        if (createdRoot)
        {
            rootRect.anchorMin = anchorMin;
            rootRect.anchorMax = anchorMax;
            rootRect.pivot = pivot;
            rootRect.anchoredPosition = anchoredPosition;
            rootRect.sizeDelta = sizeDelta;
        }

        root.GetComponent<Image>().color = backgroundColor;
        Outline outline = root.GetComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.8f);
        outline.effectDistance = new Vector2(2f, -2f);

        GameObject fill = FindChildByName(root.transform, name + "_Fill");
        bool createdFill = fill == null;
        if (fill == null)
        {
            fill = new GameObject(name + "_Fill", typeof(RectTransform), typeof(Image));
        }

        fillRect = fill.GetComponent<RectTransform>();
        fillRect.SetParent(root.transform, false);
        if (createdFill)
        {
            fillRect.anchorMin = new Vector2(0f, 0f);
            fillRect.anchorMax = new Vector2(1f, 1f);
            fillRect.pivot = new Vector2(0f, 0.5f);
            fillRect.localScale = Vector3.one;
            fillRect.offsetMin = new Vector2(3f, 3f);
            fillRect.offsetMax = new Vector2(-3f, -3f);
        }

        fill.GetComponent<Image>().color = fillColor;
    }

    private void SetBarFill(RectTransform fillRect, float normalized)
    {
        if (fillRect == null)
        {
            return;
        }

        float clamped = Mathf.Clamp01(normalized);
        fillRect.localScale = new Vector3(clamped, 1f, 1f);
        fillRect.gameObject.SetActive(clamped > 0.001f);
    }

    private TextMeshProUGUI FindOrCreateText(string name, Vector2 anchoredPosition, Vector2 size, float fontSize, TextAlignmentOptions alignment, HudAnchor anchor)
    {
        TextMeshProUGUI existing = FindTextByName(name);
        if (existing != null)
        {
            RectTransform existingRect = existing.rectTransform;
            existingRect.SetParent(canvas.transform, false);
            existing.fontSize = fontSize;
            existing.alignment = alignment;
            existing.color = TextColor;
            return existing;
        }

        GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.SetParent(canvas.transform, false);
        ApplyAnchor(rect, anchor);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = TextColor;
        text.text = "";
        return text;
    }

    private TextMeshProUGUI CreateChildText(Transform parent, string name, Vector2 anchoredPosition, Vector2 size, float fontSize, string textValue, TextAlignmentOptions alignment)
    {
        GameObject textObject = FindChildByName(parent, name);
        bool created = textObject == null;
        if (textObject == null)
        {
            textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        }

        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        if (created)
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;
        }

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = TextColor;
        text.text = textValue;
        return text;
    }

    private GameObject CreatePanel(string name, Vector2 anchor, Vector2 size, Color color, bool outlined = false)
    {
        GameObject panel = FindChildByName(canvas.transform, name);
        bool created = panel == null;
        if (panel == null)
        {
            panel = new GameObject(name, typeof(RectTransform), typeof(Image));
        }

        RectTransform rect = panel.GetComponent<RectTransform>();
        rect.SetParent(canvas.transform, false);
        if (created)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = size;
        }

        panel.GetComponent<Image>().color = color;
        if (outlined)
        {
            AddOrUpdateOutline(panel, new Color(0.41f, 0.22f, 0.1f, 0.8f), new Vector2(4f, -4f));
        }
        return panel;
    }

    private Button CreateButton(Transform parent, string name, Vector2 anchoredPosition, Vector2 size, string label, UnityEngine.Events.UnityAction onClick, HudAnchor anchor)
    {
        return CreateButton(parent, name, anchoredPosition, size, label, onClick, anchor, false);
    }

    private Button CreateButton(Transform parent, string name, Vector2 anchoredPosition, Vector2 size, string label, UnityEngine.Events.UnityAction onClick, HudAnchor anchor, bool menuStyle)
    {
        GameObject buttonObject = FindChildByName(parent, name);
        bool created = buttonObject == null;
        if (buttonObject == null)
        {
            buttonObject = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        }

        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        if (created)
        {
            ApplyAnchor(rect, anchor);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;
        }

        Image image = buttonObject.GetComponent<Image>();
        if (menuStyle)
        {
            image.color = AccentColor;
            image.sprite = null;
            image.type = Image.Type.Simple;
            AddOrUpdateOutline(buttonObject, new Color(0.45f, 0.24f, 0.11f, 0.8f), new Vector2(3f, -3f));
        }
        else
        {
            image.color = new Color(0.18f, 0.18f, 0.22f, 1f);
        }

        Button button = buttonObject.GetComponent<Button>();
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 0.95f, 0.8f, 1f);
        colors.pressedColor = menuStyle ? AccentPressedColor : new Color(0.82f, 0.82f, 0.82f, 1f);
        colors.selectedColor = colors.highlightedColor;
        button.colors = colors;

        button.onClick.RemoveAllListeners();
        if (onClick != null)
        {
            button.onClick.AddListener(onClick);
        }

        TextMeshProUGUI existingLabel = FindTextByName(name + "_Text");
        if (existingLabel == null || existingLabel.transform.parent != buttonObject.transform)
        {
            existingLabel = CreateChildText(buttonObject.transform, name + "_Text", Vector2.zero, new Vector2(size.x - 20f, size.y - 10f), 24f, label, TextAlignmentOptions.Center);
        }
        else
        {
            existingLabel.text = label;
            existingLabel.fontSize = 24f;
            existingLabel.alignment = TextAlignmentOptions.Center;
        }

        existingLabel.color = menuStyle ? new Color(0.13f, 0.09f, 0.06f, 1f) : TextColor;
        return button;
    }

    private Button CreateHudIconButton(Transform parent, string name, Vector2 anchoredPosition, float size, Sprite iconSprite, string fallbackLabel, UnityEngine.Events.UnityAction onClick, HudAnchor anchor)
    {
        Button button = CreateButton(parent, name, anchoredPosition, new Vector2(size, size), "", onClick, anchor, true);
        TextMeshProUGUI label = FindTextByName(name + "_Text");
        if (label != null)
        {
            label.gameObject.SetActive(false);
        }

        GameObject iconObject = FindChildByName(button.transform, name + "_Icon");
        bool created = iconObject == null;
        if (iconObject == null)
        {
            iconObject = new GameObject(name + "_Icon", typeof(RectTransform), typeof(Image));
        }

        RectTransform iconRect = iconObject.GetComponent<RectTransform>();
        iconRect.SetParent(button.transform, false);
        if (created)
        {
            iconRect.anchorMin = new Vector2(0.5f, 0.5f);
            iconRect.anchorMax = new Vector2(0.5f, 0.5f);
            iconRect.pivot = new Vector2(0.5f, 0.5f);
            iconRect.anchoredPosition = Vector2.zero;
            iconRect.sizeDelta = new Vector2(34f, 34f);
        }

        Image iconImage = iconObject.GetComponent<Image>();
        if (iconSprite != null)
        {
            iconImage.sprite = iconSprite;
            iconImage.color = TextColor;
            iconImage.preserveAspect = true;
            iconImage.enabled = true;

            TextMeshProUGUI fallbackText = FindTextByName(name + "_Fallback");
            if (fallbackText != null)
            {
                fallbackText.gameObject.SetActive(false);
            }
        }
        else
        {
            iconImage.enabled = false;
            TextMeshProUGUI fallback = FindTextByName(name + "_Fallback");
            if (fallback == null || fallback.transform.parent != button.transform)
            {
                fallback = CreateChildText(button.transform, name + "_Fallback", Vector2.zero, new Vector2(size - 12f, size - 12f), 28f, fallbackLabel, TextAlignmentOptions.Center);
            }

            fallback.color = TextColor;
            fallback.gameObject.SetActive(true);
        }

        return button;
    }

    private Image CreateHudInlineIcon(string name, Vector2 anchoredPosition, Vector2 size, Sprite iconSprite, HudAnchor anchor)
    {
        GameObject iconObject = FindChildByName(canvas.transform, name);
        bool created = iconObject == null;
        if (iconObject == null)
        {
            iconObject = new GameObject(name, typeof(RectTransform), typeof(Image));
        }

        RectTransform rect = iconObject.GetComponent<RectTransform>();
        rect.SetParent(canvas.transform, false);
        if (created)
        {
            ApplyAnchor(rect, anchor);
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = size;
        }

        Image image = iconObject.GetComponent<Image>();
        image.sprite = iconSprite;
        image.color = iconSprite != null ? Color.white : new Color(1f, 0.82f, 0.32f, 1f);
        image.preserveAspect = true;
        image.enabled = iconSprite != null;
        return image;
    }

    private GameObject FindChildByName(Transform parent, string name)
    {
        if (parent == null)
        {
            return null;
        }

        Transform child = parent.Find(name);
        return child != null ? child.gameObject : null;
    }

    private void ApplyAnchor(RectTransform rect, HudAnchor anchor)
    {
        switch (anchor)
        {
            case HudAnchor.BottomCenter:
                rect.anchorMin = new Vector2(0.5f, 0f);
                rect.anchorMax = new Vector2(0.5f, 0f);
                rect.pivot = new Vector2(0.5f, 0f);
                break;
            case HudAnchor.TopRight:
                rect.anchorMin = new Vector2(1f, 1f);
                rect.anchorMax = new Vector2(1f, 1f);
                rect.pivot = new Vector2(1f, 1f);
                break;
            case HudAnchor.TopCenter:
                rect.anchorMin = new Vector2(0.5f, 1f);
                rect.anchorMax = new Vector2(0.5f, 1f);
                rect.pivot = new Vector2(0.5f, 1f);
                break;
            case HudAnchor.Center:
                rect.anchorMin = new Vector2(0.5f, 0.5f);
                rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                break;
            default:
                rect.anchorMin = new Vector2(0f, 1f);
                rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0f, 1f);
                break;
        }
    }

    private void HideLegacyText(string name)
    {
        TextMeshProUGUI oldText = FindTextByName(name);
        if (oldText != null)
        {
            oldText.gameObject.SetActive(false);
        }

        Text[] legacyTexts = FindObjectsByType<Text>(FindObjectsInactive.Include);
        for (int i = 0; i < legacyTexts.Length; i++)
        {
            if (legacyTexts[i].name == name)
            {
                legacyTexts[i].gameObject.SetActive(false);
            }
        }
    }

    private void HideLegacyObject(string name)
    {
        Transform[] transforms = FindObjectsByType<Transform>(FindObjectsInactive.Include);
        for (int i = 0; i < transforms.Length; i++)
        {
            if (transforms[i] != null && transforms[i].name == name)
            {
                transforms[i].gameObject.SetActive(false);
            }
        }
    }

    private void HidePausePanelElement(string name)
    {
        GameObject child = FindChildByName(pausePanel != null ? pausePanel.transform : null, name);
        if (child != null)
        {
            child.SetActive(false);
        }
    }

    private void HideLoadoutColumn(string prefix)
    {
        for (int i = 0; i < 4; i++)
        {
            HidePausePanelElement(prefix + i);
        }
    }

    private void TryAssignEditorAssets()
    {
#if UNITY_EDITOR
        if (pauseIconSprite == null)
        {
            pauseIconSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/icons/pause.png");
            if (pauseIconSprite != null)
            {
                EditorUtility.SetDirty(this);
            }
        }

        if (coinHudSprite == null)
        {
            coinHudSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/coin/coin10.png");
            if (coinHudSprite == null)
            {
                coinHudSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/coin/coin5.png");
            }

            if (coinHudSprite != null)
            {
                EditorUtility.SetDirty(this);
            }
        }
#endif
    }

    private static void AddOrUpdateOutline(GameObject target, Color color, Vector2 distance)
    {
        Outline outline = target.GetComponent<Outline>();
        if (outline == null)
        {
            outline = target.AddComponent<Outline>();
        }

        outline.effectColor = color;
        outline.effectDistance = distance;
        outline.useGraphicAlpha = true;
    }

    private static Color GetWeaponColor(int index)
    {
        Color[] colors =
        {
            new Color(0.95f, 0.48f, 0.28f, 1f),
            new Color(0.28f, 0.83f, 1f, 1f),
            new Color(1f, 0.82f, 0.32f, 1f),
            new Color(0.38f, 0.95f, 0.64f, 1f)
        };
        return colors[index % colors.Length];
    }

    private static Color GetPassiveColor(int index)
    {
        Color[] colors =
        {
            new Color(0.76f, 0.46f, 1f, 1f),
            new Color(0.98f, 0.58f, 0.18f, 1f),
            new Color(0.3f, 0.9f, 0.54f, 1f),
            new Color(1f, 0.32f, 0.48f, 1f)
        };
        return colors[index % colors.Length];
    }

    private static Sprite GetPlaceholderIcon(int variant, bool weapon)
    {
        const int size = 32;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Point;
        Color32[] pixels = new Color32[size * size];

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool filled;
                if (weapon)
                {
                    switch (variant % 4)
                    {
                        case 0:
                            filled = x >= 8 && x <= 24 && y >= 8 && y <= 24;
                            break;
                        case 1:
                            filled = Mathf.Abs(x - 16) + Mathf.Abs(y - 16) <= 10;
                            break;
                        case 2:
                            filled = (x - 16) * (x - 16) + (y - 16) * (y - 16) <= 96;
                            break;
                        default:
                            filled = y >= 8 && y <= 24 && x >= 10 && x <= 22 && Mathf.Abs(x - 16) <= y - 8;
                            break;
                    }
                }
                else
                {
                    switch (variant % 4)
                    {
                        case 0:
                            filled = x >= 6 && x <= 25 && y >= 12 && y <= 19;
                            break;
                        case 1:
                            filled = x >= 12 && x <= 19 && y >= 6 && y <= 25;
                            break;
                        case 2:
                            filled = Mathf.Abs(x - 16) <= 3 || Mathf.Abs(y - 16) <= 3;
                            break;
                        default:
                            filled = Mathf.Abs(x - 16) + Mathf.Abs(y - 16) <= 12 && Mathf.Abs(x - 16) + Mathf.Abs(y - 16) >= 5;
                            break;
                    }
                }

                pixels[y * size + x] = filled ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 32f);
    }

    private TextMeshProUGUI FindTextByName(string name)
    {
        TextMeshProUGUI[] texts = FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Include);
        foreach (TextMeshProUGUI text in texts)
        {
            if (text.name == name)
            {
                return text;
            }
        }

        return null;
    }

    private enum HudAnchor
    {
        TopLeft,
        TopRight,
        TopCenter,
        BottomCenter,
        Center
    }
}
