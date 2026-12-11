using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public class PlayerHudController : MonoBehaviour
{
    private Color panelOverlay;
    private static readonly Color CardColor = new Color(0.28f, 0.23f, 0.18f, 0.95f);
    private static readonly Color TextColor = GameUiStyle.Paper;

    private struct LoadoutSlot
    {
        public Image Icon;
        public TextMeshProUGUI Label;
        public GameObject Root;
    }

    private Canvas canvas;
    private TextMeshProUGUI levelText;
    private TextMeshProUGUI hpValue;
    private TextMeshProUGUI timerText;
    private TextMeshProUGUI coinsValueText;
    private RectTransform hpFillRect;
    private RectTransform xpFillRect;
    private Button[] levelUpButtons;
    private Button rerollButton;
    internal struct UpgradeCard
    {
        public string Category, Title, Description;
        public UpgradeEmblem.Symbol Symbol;
        public int Rank, MaxRank;
    }

    private struct CardLabels
    {
        public TextMeshProUGUI Category, Title, Description, Rank;
    }
    private CardLabels[] levelUpOptions;
    private GameObject levelUpPanel;
    private GameObject gameOverPanel;
    private TextMeshProUGUI gameOverText;
    private TextMeshProUGUI gameOverTitle;
    private GameObject chestPanel;
    private TextMeshProUGUI chestText;
    private TextMeshProUGUI chestHeader;
    private TextMeshProUGUI chestTitle;
    private TextMeshProUGUI chestRank;
    private TextMeshProUGUI chestCoins;
    private GameObject chestBackdrop;
    private GameObject pausePanel;
    private TextMeshProUGUI pauseHeaderText;
    private LoadoutSlot[] weaponSlots;
    private LoadoutSlot[] passiveSlots;
    private bool initialized;
    private readonly GameObject[] bossPanels = new GameObject[3];
    private readonly TextMeshProUGUI[] bossLabels = new TextMeshProUGUI[3];
    private readonly RectTransform[] bossFills = new RectTransform[3];

    public void Initialize()
    {
        if (initialized)
        {
            return;
        }

        EnsureCanvas();
        panelOverlay = MetaProgressService.GetSettingsCopy().highContrast ? GameUiStyle.Ink : Color.clear;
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
        Initialize();

        if (!Application.isPlaying)
        {
            SetLevel(1);
            SetHp(4, 4);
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
        if (hpValue != null) hpValue.text = "HP  " + currentHp + " / " + maxHp;
        SetBarFill(hpFillRect, maxHp <= 0 ? 0f : (float)currentHp / maxHp);
    }

    public void SetXp(float currentXp, float requiredXp)
    {
        SetBarFill(xpFillRect, requiredXp <= 0f ? 0f : currentXp / requiredXp);
    }

    public void SetRunTime(float runTime, bool countdown = false)
    {
        int totalSeconds = countdown ? Mathf.CeilToInt(runTime) : Mathf.FloorToInt(runTime);
        int minutes = totalSeconds / 60;
        int seconds = totalSeconds % 60;
        string formatted = minutes.ToString("00") + ":" + seconds.ToString("00");

        if (timerText != null)
        {
            timerText.text = formatted;
        }
    }

    public void SetBossHealth(int index, string title, int current, int maximum)
    {
        Initialize();
        if (bossPanels[index] == null)
        {
            GameObject panel = CreatePanel("BossHealth" + index, new Vector2(0.5f, 1f),
                new Vector2(448f, 48f), new Color(0.035f, 0.043f, 0.055f, 0.95f));
            panel.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, -100f - index * 54f);
            bossPanels[index] = panel;
            bossLabels[index] = CreateChildText(panel.transform, "BossName", new Vector2(0f, 10f),
                new Vector2(428f, 24f), 18f, "", TextAlignmentOptions.Center);
            var track = new GameObject("Health track", typeof(RectTransform), typeof(Image));
            track.transform.SetParent(panel.transform, false);
            GameUiStyle.Center(track.GetComponent<RectTransform>(), new Vector2(0f, -12f), new Vector2(424f, 8f));
            track.GetComponent<Image>().color = new Color(0.15f, 0.16f, 0.18f);
            var fill = new GameObject("Health fill", typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(track.transform, false);
            RectTransform rect = fill.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(424f, 8f);
            fill.GetComponent<Image>().color = new Color32(205, 87, 83, 255);
            bossFills[index] = rect;
        }
        bossLabels[index].text = title + "   " + current + " / " + maximum;
        bossFills[index].localScale = new Vector3(maximum > 0 ? Mathf.Clamp01((float)current / maximum) : 0f, 1f, 1f);
        bossPanels[index].SetActive(current > 0);
    }

    public void HideBossHealth(int index)
    {
        if (bossPanels[index] != null) bossPanels[index].SetActive(false);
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
            GameUiStyle.Focus(pausePanel.transform.Find("PauseResumeButton").GetComponent<Button>());
        }
    }

    public void HidePauseMenu()
    {
        if (pausePanel != null)
        {
            pausePanel.SetActive(false);
        }
    }

    internal void ShowLevelUp(UpgradeCard[] options)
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
                var choice = options[i];
                var labels = levelUpOptions[i];
                labels.Category.text = choice.Category;
                labels.Title.text = choice.Title;
                labels.Description.text = choice.Description;
                labels.Rank.text = choice.Rank == 1 ? "New  ·  Rank 1 / " + choice.MaxRank
                    : "Rank " + (choice.Rank - 1) + " to " + choice.Rank + " / " + choice.MaxRank;
                var tile = levelUpButtons[i].transform;
                GameUiStyle.Center((RectTransform)tile,
                    new Vector2((i - (Mathf.Min(options.Length, levelUpButtons.Length) - 1) * .5f) * 296f, -12f),
                    new Vector2(280f, 372f));
                UpgradeEmblem.Place(tile, choice.Symbol, new Vector2(0f, 74f), 76f);
                levelUpButtons[i].onClick.RemoveAllListeners();
                levelUpButtons[i].onClick.AddListener(() => GameManager.Instance?.SelectUpgradeOption(optionIndex));
            }
        }
        if (options.Length > 0) GameUiStyle.Focus(levelUpButtons[0]);
    }

    public void SetRerolls(int remaining, bool available, bool unlocked = true)
    {
        if (rerollButton == null) return;
        rerollButton.interactable = available;
        rerollButton.GetComponentInChildren<TextMeshProUGUI>().text = (unlocked ? "Reroll (" + remaining + ")" : "Reroll locked");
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
        string[] lines = (message ?? string.Empty).Split(new[] { '\n' }, 2);
        ShowChestReward(lines[0], "", lines.Length > 1 ? lines[1] : "", 0, UpgradeEmblem.Symbol.Charm);
    }

    internal void ShowChestReward(string title, string rank, string description, int coins,
        UpgradeEmblem.Symbol symbol, bool evolution = false)
    {
        if (chestPanel == null) return;
        chestHeader.text = evolution ? "WEAPON EVOLUTION" : "CHEST REWARD";
        chestTitle.text = title;
        chestRank.text = rank;
        chestText.text = description;
        chestCoins.text = coins > 0 ? "+" + coins + " coins" : "";
        UpgradeEmblem.Place(chestPanel.transform, symbol, new Vector2(0f, 184f), 96f);
        chestBackdrop.SetActive(true);
        chestBackdrop.transform.SetAsLastSibling();
        chestPanel.SetActive(true);
        chestPanel.transform.SetAsLastSibling();
        GameUiStyle.Focus(chestPanel.transform.Find("ChestContinueButton").GetComponent<Button>());
    }

    public void HideChestReward()
    {
        if (chestBackdrop != null) chestBackdrop.SetActive(false);
        if (chestPanel != null)
        {
            chestPanel.SetActive(false);
        }
    }

    public void ShowRunResult(int score, int level, int reward, float runTime, bool survived)
    {
        if (gameOverPanel == null)
        {
            return;
        }

        int seconds = Mathf.FloorToInt(runTime);
        string title = survived ? "SURVIVED" : "GAME OVER";
        string duration = (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00");
        gameOverTitle.text = title;
        gameOverTitle.color = survived ? new Color32(231, 189, 111, 255) : new Color32(233, 128, 120, 255);
        gameOverText.text = "Time survived  " + duration + "\nLevel reached  " + level
            + "\nEnemies defeated  " + score + "\n<color=#E7BD6F>Coins earned  +" + reward + "</color>";
        for (int i = 0; i < bossPanels.Length; i++) HideBossHealth(i);
        gameOverPanel.SetActive(true);
        GameUiStyle.Focus(gameOverPanel.transform.Find("RestartButton").GetComponent<Button>());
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

        GameUiStyle.SetupCanvas(canvas.GetComponent<CanvasScaler>() ?? canvas.gameObject.AddComponent<CanvasScaler>());

        if (FindAnyObjectByType<EventSystem>() == null)
        {
            GameObject eventSystemObject = new GameObject("EventSystem");
            eventSystemObject.AddComponent<EventSystem>();
            eventSystemObject.AddComponent<InputSystemUIInputModule>();
        }
        GameUiStyle.EnableMenuInput(FindAnyObjectByType<EventSystem>());
    }

    private void BuildHud()
    {
        levelText = FindOrCreateText("LevelHud", new Vector2(0f, 14f), new Vector2(240f, 36f), 24f, TextAlignmentOptions.Center, HudAnchor.BottomCenter);
        timerText = FindOrCreateText("RunTimerHud", new Vector2(0f, -16f), new Vector2(144f, 52f), 30f, TextAlignmentOptions.Center, HudAnchor.TopCenter);
        hpValue = FindOrCreateText("HpValueHud", new Vector2(32f, -5f), new Vector2(208f, 27f), 19f, TextAlignmentOptions.Left, HudAnchor.TopLeft);
        HideLegacyObject("CoinsLabelHud");
        CreateHudInlineIcon("CoinsHudIcon", new Vector2(32f, -58f), new Vector2(26f, 26f), CemeteryLoot.Frames(CemeteryLoot.Coin)[0], HudAnchor.TopLeft);
        coinsValueText = FindOrCreateText("CoinsValueHud", new Vector2(68f, -56f), new Vector2(160f, 32f), 22f, TextAlignmentOptions.Left, HudAnchor.TopLeft);

        CreateAnchoredBar(
            "HpBar",
            new Vector2(0f, 1f),
            new Vector2(0f, 1f),
            new Vector2(0f, 1f),
            new Vector2(32f, -32f),
            new Vector2(208f, 16f),
            Color.clear,
            new Color32(225, 96, 93, 255),
            out hpFillRect
        );

        CreateAnchoredBar(
            "XpBar",
            new Vector2(0f, 0f),
            new Vector2(1f, 0f),
            new Vector2(0.5f, 0f),
            new Vector2(0f, 0f),
            new Vector2(0f, 12f),
            Color.clear,
            new Color32(90, 195, 175, 255),
            out xpFillRect
        );

        foreach (var label in new[] { levelText, timerText, hpValue, coinsValueText })
        {
            label.outlineColor = Color.black;
            label.outlineWidth = .24f;
        }
        BuildPauseButton();

        HideLegacyText("LifeText");
        HideLegacyText("ScoreText");
        HideLegacyObject("PauseMenu");
    }

    private void BuildLevelUpPanel()
    {
        levelUpPanel = CreatePanel("LevelUpPanel", new Vector2(0.5f, 0.5f), new Vector2(900f, 560f), panelOverlay, true);
        CreateChildText(levelUpPanel.transform, "LevelUpTitle", new Vector2(0f, 210f), new Vector2(760f, 60f), 42f, "Choose a run upgrade", TextAlignmentOptions.Center);

        levelUpButtons = new Button[3];
        levelUpOptions = new CardLabels[3];
        for (int i = 0; i < levelUpButtons.Length; i++)
        {
            Button button = CreateButton(levelUpPanel.transform, "OptionCard" + i, Vector2.zero,
                new Vector2(280f, 372f), "", null, HudAnchor.Center);
            var tile = button.transform;
            var title = tile.Find(button.name + "_Text").GetComponent<TextMeshProUGUI>();
            GameUiStyle.Center(title.rectTransform, new Vector2(0f, -4f), new Vector2(246f, 68f));
            title.fontSize = 29f;
            var category = CreateChildText(tile, "Category", new Vector2(0f, 148f), new Vector2(240f, 32f),
                17f, "", TextAlignmentOptions.Center);
            category.color = GameUiStyle.Muted;
            category.characterSpacing = 6f;
            var description = CreateChildText(tile, "Effect", new Vector2(0f, -85f), new Vector2(250f, 122f),
                18f, "", TextAlignmentOptions.Center);
            var rank = CreateChildText(tile, "Rank", new Vector2(0f, -153f), new Vector2(242f, 36f),
                19f, "", TextAlignmentOptions.Center);
            rank.color = GameUiStyle.Gold;
            levelUpButtons[i] = button;
            levelUpOptions[i] = new CardLabels { Category = category, Title = title, Description = description, Rank = rank };
        }

        rerollButton = CreateButton(levelUpPanel.transform, "RerollButton", new Vector2(0f, -240f),
            new Vector2(240f, 52f), "Reroll (locked)", () => GameManager.Instance?.RerollUpgradeCards(), HudAnchor.Center);
        levelUpPanel.SetActive(false);
    }

    private void BuildChestPanel()
    {
        chestBackdrop = FindChildByName(canvas.transform, "ChestBackdrop");
        if (chestBackdrop == null)
            chestBackdrop = new GameObject("ChestBackdrop", typeof(RectTransform), typeof(Image));
        RectTransform backdrop = chestBackdrop.GetComponent<RectTransform>();
        backdrop.SetParent(canvas.transform, false);
        backdrop.anchorMin = Vector2.zero;
        backdrop.anchorMax = Vector2.one;
        backdrop.offsetMin = backdrop.offsetMax = Vector2.zero;
        chestBackdrop.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.7f);
        chestBackdrop.SetActive(false);

        chestPanel = CreatePanel("ChestPanel", new Vector2(0.5f, 0.5f),
            new Vector2(740f, 640f), new Color(0.035f, 0.043f, 0.055f, 1f));
        chestPanel.GetComponent<Image>().sprite = null;
        chestHeader = CreateChildText(chestPanel.transform, "ChestHeader", new Vector2(0f, 274f),
            new Vector2(660f, 36f), 20f, "CHEST REWARD", TextAlignmentOptions.Center);
        chestHeader.color = GameUiStyle.Gold;
        chestHeader.characterSpacing = 3f;
        chestTitle = CreateChildText(chestPanel.transform, "RewardTitle", new Vector2(0f, 95f),
            new Vector2(660f, 60f), 34f, "", TextAlignmentOptions.Center);
        chestTitle.fontStyle = FontStyles.Bold;
        chestTitle.enableAutoSizing = false;
        chestRank = CreateChildText(chestPanel.transform, "RewardRank", new Vector2(0f, 45f),
            new Vector2(660f, 26f), 18f, "", TextAlignmentOptions.Center);
        chestRank.color = GameUiStyle.Muted;
        chestText = CreateChildText(chestPanel.transform, "ChestText", new Vector2(0f, -58f),
            new Vector2(644f, 160f), 24f, "", TextAlignmentOptions.Center);
        chestText.color = new Color32(226, 231, 227, 255);
        chestText.enableAutoSizing = false;
        chestCoins = CreateChildText(chestPanel.transform, "RewardCoins", new Vector2(0f, -180f),
            new Vector2(660f, 40f), 28f, "", TextAlignmentOptions.Center);
        chestCoins.color = GameUiStyle.Gold;
        CreateButton(chestPanel.transform, "ChestContinueButton", new Vector2(0f, -250f),
            new Vector2(260f, 60f), "Continue", () => GameManager.Instance?.ContinueChestReward(), HudAnchor.Center);
        chestPanel.SetActive(false);
    }

    private void BuildGameOverPanel()
    {
        gameOverPanel = CreatePanel("GameOverPanel", new Vector2(0.5f, 0.5f), new Vector2(760f, 480f), new Color(0.035f, 0.043f, 0.055f, 1f));
        gameOverTitle = CreateChildText(gameOverPanel.transform, "GameOverTitle", new Vector2(0f, 158f), new Vector2(660f, 72f), 48f, "", TextAlignmentOptions.Center);
        gameOverTitle.fontStyle = FontStyles.Bold;
        gameOverTitle.enableAutoSizing = false;
        gameOverText = CreateChildText(gameOverPanel.transform, "GameOverText", new Vector2(0f, 12f), new Vector2(620f, 208f), 30f, "", TextAlignmentOptions.Center);
        gameOverText.color = new Color32(242, 240, 233, 255);
        gameOverText.enableAutoSizing = false;
        gameOverText.lineSpacing = 14f;
        CreateButton(gameOverPanel.transform, "RestartButton", new Vector2(-130f, -160f), new Vector2(220f, 60f), "Restart", () => GameManager.Instance?.RestartFromUi(), HudAnchor.Center);
        CreateButton(gameOverPanel.transform, "MainMenuButton", new Vector2(130f, -160f), new Vector2(220f, 60f), "Main Menu", () => GameManager.Instance?.LoadMainMenuFromUi(), HudAnchor.Center);
        gameOverPanel.SetActive(false);
    }

    private void BuildPausePanel()
    {
        pausePanel = CreatePanel("PausePanel", new Vector2(0.5f, 0.5f), new Vector2(560f, 340f), panelOverlay, true);
        pauseHeaderText = CreateChildText(pausePanel.transform, "PauseHeader", new Vector2(0f, 88f), new Vector2(320f, 64f), 40f, "Paused", TextAlignmentOptions.Center);

        HidePausePanelElement("WeaponsTitle");
        HidePausePanelElement("PassivesTitle");
        HidePausePanelElement("PauseRestartButton");

        HideLoadoutColumn("WeaponSlot");
        HideLoadoutColumn("PassiveSlot");
        weaponSlots = new LoadoutSlot[0];
        passiveSlots = new LoadoutSlot[0];

        CreateButton(pausePanel.transform, "PauseResumeButton", new Vector2(0f, -8f), new Vector2(240f, 58f), "Resume", () => PauseMenu.Instance?.Resume(), HudAnchor.Center);
        CreateButton(pausePanel.transform, "PauseMenuButton", new Vector2(0f, -88f), new Vector2(240f, 58f), "Main Menu", () => PauseMenu.Instance?.LoadMainMenu(), HudAnchor.Center);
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
        if (root == null)
        {
            root = new GameObject(name, typeof(RectTransform), typeof(Image));
        }

        RectTransform rootRect = root.GetComponent<RectTransform>();
        rootRect.SetParent(canvas.transform, false);
        rootRect.anchorMin = anchorMin;
        rootRect.anchorMax = anchorMax;
        rootRect.pivot = pivot;
        rootRect.anchoredPosition = anchoredPosition;
        rootRect.sizeDelta = sizeDelta;

        root.GetComponent<Image>().color = backgroundColor;
        if (root.TryGetComponent(out Outline outline)) outline.enabled = false;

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
            ApplyAnchor(existingRect, anchor);
            existingRect.anchoredPosition = anchoredPosition;
            existingRect.sizeDelta = size;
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
        if (textObject == null)
        {
            textObject = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        }

        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        GameUiStyle.Center(rect, anchoredPosition, size);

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
        if (panel == null)
        {
            panel = new GameObject(name, typeof(RectTransform), typeof(Image));
        }

        RectTransform rect = panel.GetComponent<RectTransform>();
        rect.SetParent(canvas.transform, false);
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = size;

        panel.GetComponent<Image>().color = color;
        if (outlined)
        {
            GameUiStyle.Surface(panel, color);
        }
        return panel;
    }

    private Button CreateButton(Transform parent, string name, Vector2 anchoredPosition, Vector2 size, string label, UnityEngine.Events.UnityAction onClick, HudAnchor anchor)
    {
        GameObject buttonObject = FindChildByName(parent, name);
        if (buttonObject == null)
        {
            buttonObject = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        }

        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        ApplyAnchor(rect, anchor);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;

        Button button = buttonObject.GetComponent<Button>();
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

        GameUiStyle.Center(existingLabel.rectTransform, Vector2.zero, new Vector2(size.x - 32f, size.y - 8f));
        GameUiStyle.Action(button, name == "PauseResumeButton" || name == "ChestContinueButton" || name == "RestartButton", 24f);
        return button;
    }

    private void BuildPauseButton()
    {
        const string name = "PauseHudButton";
        Button button = CreateButton(canvas.transform, name, new Vector2(-20f, -18f),
            new Vector2(62f, 62f), "", () => PauseMenu.Instance?.TogglePause(), HudAnchor.TopRight);
        // Escape opens pause during play. Modal navigation stays on the visible choices.
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        foreach (string suffix in new[] { "_Text", "_Icon", "_Fallback" })
        {
            var old = button.transform.Find(name + suffix);
            if (old != null) old.gameObject.SetActive(false);
        }
        UpgradeEmblem.Place(button.transform, UpgradeEmblem.Symbol.Pause, Vector2.zero, 34f);
    }

    private Image CreateHudInlineIcon(string name, Vector2 anchoredPosition, Vector2 size, Sprite iconSprite, HudAnchor anchor)
    {
        GameObject iconObject = FindChildByName(canvas.transform, name);
        if (iconObject == null)
        {
            iconObject = new GameObject(name, typeof(RectTransform), typeof(Image));
        }

        RectTransform rect = iconObject.GetComponent<RectTransform>();
        rect.SetParent(canvas.transform, false);
        ApplyAnchor(rect, anchor);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;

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
