using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if UNITY_EDITOR
using UnityEditor;
#endif

[DisallowMultipleComponent]
[RequireComponent(typeof(Canvas))]
public class MainMenuHubController : MonoBehaviour
{
    private const string MainSceneName = "Main";
    private const string RootName = "MenuRoot";
    private const string GameSceneName = "SurvivorsPrototype";
    private static readonly Color AccentColor = new Color(0.86f, 0.43f, 0.18f, 1f);
    private static readonly Color AccentPressedColor = new Color(0.68f, 0.29f, 0.11f, 1f);
    private static readonly Color CardColor = new Color(0.15f, 0.11f, 0.09f, 0.95f);
    private static readonly Color TextColor = new Color(0.97f, 0.91f, 0.82f, 1f);
    private static readonly Color SecondaryTextColor = new Color(0.87f, 0.8f, 0.71f, 1f);
    private const string MenuMusicPath = "Assets/music/menumusic.mp3";

    private readonly List<ShopCardRefs> shopCards = new List<ShopCardRefs>();

    private Canvas canvas;
    private CanvasScaler scaler;
    private GameObject menuRoot;
    private GameObject mainPanel;
    private GameObject upgradesPanel;
    private GameObject settingsPanel;
    [SerializeField] private Sprite backgroundSprite;
    [SerializeField] private Sprite settingsIconSprite;
    [SerializeField] private Sprite quitIconSprite;
    [SerializeField] private AudioClip menuMusicClip;
    private TextMeshProUGUI currencyText;
    private TextMeshProUGUI upgradesCurrencyText;
    private TextMeshProUGUI statusText;
    private Slider masterSlider;
    private Slider musicSlider;
    private Slider sfxSlider;
    private Toggle fullscreenToggle;
    private bool resetArmed;
    private AudioSource musicSource;
    private bool layoutCreatedThisPass;

    private void Awake()
    {
        if (!IsMainScene())
        {
            return;
        }

        EnsureCanvasSetup();
        TryAssignEditorIcons();
        TryAssignEditorMusic();
        EnsureLayoutExists();
        CacheReferences();
        if (layoutCreatedThisPass)
        {
            NormalizeExistingLayout();
        }
        WireButtons();
        ApplyBackgroundSprite();
        ApplyIconSprites();
        RefreshAll();
        if (Application.isPlaying)
        {
            EnsureMusicSource();
            ApplyMusicSettings();
            PlayMenuMusic();
            ShowMain();
        }
    }

    private void OnValidate()
    {
        if (!IsMainScene())
        {
            return;
        }

        EnsureCanvasSetup();
        TryAssignEditorIcons();
        TryAssignEditorMusic();
        EnsureLayoutExists();
        CacheReferences();
        if (layoutCreatedThisPass)
        {
            NormalizeExistingLayout();
        }
        WireButtons();
        ApplyBackgroundSprite();
        ApplyIconSprites();
        RefreshAll();
    }

    private bool IsMainScene()
    {
        return gameObject.scene.IsValid() && gameObject.scene.name == MainSceneName;
    }

    private void EnsureCanvasSetup()
    {
        canvas = GetComponent<Canvas>();
        scaler = GetComponent<CanvasScaler>();

        if (scaler == null)
        {
            scaler = gameObject.AddComponent<CanvasScaler>();
        }

        if (GetComponent<GraphicRaycaster>() == null)
        {
            gameObject.AddComponent<GraphicRaycaster>();
        }

        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform rect = transform as RectTransform;
        if (rect != null)
        {
            rect.localScale = Vector3.one;
        }

        EventSystem eventSystem = FindAnyObjectByType<EventSystem>();
        if (eventSystem != null)
        {
            eventSystem.sendNavigationEvents = false;
            eventSystem.firstSelectedGameObject = null;
        }
    }

    private void EnsureMusicSource()
    {
        musicSource = GetComponent<AudioSource>();
        if (musicSource == null)
        {
            musicSource = gameObject.AddComponent<AudioSource>();
        }

        musicSource.playOnAwake = false;
        musicSource.loop = true;
        musicSource.spatialBlend = 0f;
    }

    private void EnsureLayoutExists()
    {
        layoutCreatedThisPass = false;
        Transform existingRoot = transform.Find(RootName);
        if (existingRoot != null)
        {
            menuRoot = existingRoot.gameObject;
            EnsureExistingLayoutElements();
            return;
        }

        HideLegacyObjects();
        menuRoot = CreateUiObject(RootName, transform);
        layoutCreatedThisPass = true;

        RectTransform rootRect = menuRoot.GetComponent<RectTransform>();
        Stretch(rootRect);

        shopCards.Clear();

        CreateText(menuRoot.transform, "Title", "GRA", 108f, TextColor, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(760f, 140f), TextAlignmentOptions.Center);

        mainPanel = CreatePanel(menuRoot.transform, "MainPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(620f, 460f), new Color(0f, 0f, 0f, 0f));
        upgradesPanel = CreateCardPanel(menuRoot.transform, "UpgradesPanel", "UPGRADES", 820f);
        settingsPanel = CreateCardPanel(menuRoot.transform, "SettingsPanel", "SETTINGS", 760f);

        BuildMainPanel(mainPanel.transform);
        BuildUpgradesPanel(upgradesPanel.transform);
        BuildSettingsPanel(settingsPanel.transform);
    }

    private void EnsureExistingLayoutElements()
    {
        if (menuRoot == null)
        {
            return;
        }

        if (FindText(menuRoot.transform, "Title") == null)
        {
            CreateText(menuRoot.transform, "Title", "GRA", 108f, TextColor, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(760f, 140f), TextAlignmentOptions.Center);
        }

        HideMainMenuCurrency();

        mainPanel = FindChild(menuRoot.transform, "MainPanel");
        if (mainPanel == null)
        {
            mainPanel = CreatePanel(menuRoot.transform, "MainPanel", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(620f, 460f), new Color(0f, 0f, 0f, 0f));
            BuildMainPanel(mainPanel.transform);
            layoutCreatedThisPass = true;
        }

        upgradesPanel = FindChild(menuRoot.transform, "UpgradesPanel");
        if (upgradesPanel == null)
        {
            upgradesPanel = CreateCardPanel(menuRoot.transform, "UpgradesPanel", "UPGRADES", 820f);
            BuildUpgradesPanel(upgradesPanel.transform);
            layoutCreatedThisPass = true;
        }
        else if (FindText(upgradesPanel.transform, "UpgradesCurrency") == null)
        {
            CreateText(upgradesPanel.transform, "UpgradesCurrency", "", 24f, SecondaryTextColor, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -106f), new Vector2(420f, 34f), TextAlignmentOptions.Center);
        }

        settingsPanel = FindChild(menuRoot.transform, "SettingsPanel");
        if (settingsPanel == null)
        {
            settingsPanel = CreateCardPanel(menuRoot.transform, "SettingsPanel", "SETTINGS", 760f);
            BuildSettingsPanel(settingsPanel.transform);
            layoutCreatedThisPass = true;
        }
    }

    private void CacheReferences()
    {
        if (menuRoot == null)
        {
            Transform rootTransform = transform.Find(RootName);
            menuRoot = rootTransform != null ? rootTransform.gameObject : null;
        }

        if (menuRoot == null)
        {
            return;
        }

        mainPanel = FindChild(menuRoot.transform, "MainPanel");
        upgradesPanel = FindChild(menuRoot.transform, "UpgradesPanel");
        settingsPanel = FindChild(menuRoot.transform, "SettingsPanel");
        currencyText = FindText(menuRoot.transform, "Currency");
        upgradesCurrencyText = FindText(upgradesPanel != null ? upgradesPanel.transform : null, "UpgradesCurrency");
        statusText = FindText(settingsPanel != null ? settingsPanel.transform : null, "StatusText");
        masterSlider = FindSlider(settingsPanel != null ? settingsPanel.transform : null, "MasterSlider");
        musicSlider = FindSlider(settingsPanel != null ? settingsPanel.transform : null, "MusicSlider");
        sfxSlider = FindSlider(settingsPanel != null ? settingsPanel.transform : null, "SfxSlider");
        fullscreenToggle = FindToggle(settingsPanel != null ? settingsPanel.transform : null, "FullscreenToggle");

        CacheShopCards();
    }

    private void CacheShopCards()
    {
        shopCards.Clear();
        if (upgradesPanel == null)
        {
            return;
        }

        IReadOnlyList<ShopUpgradeDefinition> definitions = MetaProgressService.GetShopDefinitions();
        for (int i = 0; i < definitions.Count; i++)
        {
            ShopUpgradeDefinition definition = definitions[i];
            Transform cardTransform = upgradesPanel.transform.Find("UpgradesScroll/Viewport/Content/Upgrade_" + definition.Id);
            if (cardTransform == null)
            {
                continue;
            }

            Button button = FindButton(cardTransform, "BuyButton");
            TextMeshProUGUI buttonLabel = button != null ? button.GetComponentInChildren<TextMeshProUGUI>(true) : null;

            shopCards.Add(new ShopCardRefs
            {
                definition = definition,
                title = FindText(cardTransform, "Title"),
                description = FindText(cardTransform, "Description"),
                status = FindText(cardTransform, "Status"),
                button = button,
                buttonLabel = buttonLabel
            });
        }
    }

    private void NormalizeExistingLayout()
    {
        if (menuRoot == null)
        {
            return;
        }

        RectTransform rootRect = menuRoot.GetComponent<RectTransform>();
        if (rootRect != null)
        {
            Stretch(rootRect);
        }

        NormalizePanel(mainPanel, new Vector2(620f, 460f));
        NormalizePanel(upgradesPanel, new Vector2(920f, 820f));
        NormalizePanel(settingsPanel, new Vector2(920f, 760f));
        NormalizeUpgradesLayout();
        NormalizeSettingsLayout();
    }

    private static void NormalizePanel(GameObject panel, Vector2 size)
    {
        if (panel == null)
        {
            return;
        }

        RectTransform rect = panel.GetComponent<RectTransform>();
        if (rect == null)
        {
            return;
        }

        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(0f, 20f);
        rect.sizeDelta = size;
        rect.localScale = Vector3.one;
    }

    private void NormalizeUpgradesLayout()
    {
        if (upgradesPanel == null)
        {
            return;
        }

        RectTransform panelRect = upgradesPanel.GetComponent<RectTransform>();
        GameObject scrollRoot = FindChild(upgradesPanel.transform, "UpgradesScroll");
        if (scrollRoot != null)
        {
            RectTransform scrollRect = scrollRoot.GetComponent<RectTransform>();
            scrollRect.anchorMin = new Vector2(0f, 0f);
            scrollRect.anchorMax = new Vector2(1f, 1f);
            scrollRect.pivot = new Vector2(0.5f, 0.5f);
            scrollRect.offsetMin = new Vector2(48f, 132f);
            scrollRect.offsetMax = new Vector2(-48f, -126f);
            scrollRect.localScale = Vector3.one;
        }

        if (upgradesCurrencyText != null)
        {
            RectTransform currencyRect = upgradesCurrencyText.rectTransform;
            currencyRect.anchorMin = new Vector2(0.5f, 1f);
            currencyRect.anchorMax = new Vector2(0.5f, 1f);
            currencyRect.pivot = new Vector2(0.5f, 1f);
            currencyRect.anchoredPosition = new Vector2(0f, -106f);
            currencyRect.sizeDelta = new Vector2(420f, 34f);
            currencyRect.localScale = Vector3.one;
        }

        GameObject backButton = FindChild(upgradesPanel.transform, "BackButton");
        if (backButton != null && panelRect != null)
        {
            RectTransform backRect = backButton.GetComponent<RectTransform>();
            backRect.anchorMin = new Vector2(0.5f, 0.5f);
            backRect.anchorMax = new Vector2(0.5f, 0.5f);
            backRect.pivot = new Vector2(0.5f, 0.5f);
            backRect.anchoredPosition = new Vector2(0f, -panelRect.sizeDelta.y * 0.5f + 56f);
            backRect.sizeDelta = new Vector2(320f, 92f);
            backRect.localScale = Vector3.one;
        }

        GameObject content = upgradesPanel.transform.Find("UpgradesScroll/Viewport/Content")?.gameObject;
        if (content == null)
        {
            return;
        }

        VerticalLayoutGroup layout = content.GetComponent<VerticalLayoutGroup>();
        if (layout != null)
        {
            layout.spacing = 14f;
            layout.padding = new RectOffset(0, 0, 0, 24);
            layout.childControlHeight = false;
            layout.childControlWidth = true;
            layout.childForceExpandHeight = false;
            layout.childForceExpandWidth = true;
        }

        ContentSizeFitter fitter = content.GetComponent<ContentSizeFitter>();
        if (fitter != null)
        {
            fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        for (int i = 0; i < shopCards.Count; i++)
        {
            ShopCardRefs card = shopCards[i];
            if (card.title == null || card.description == null || card.status == null || card.button == null)
            {
                continue;
            }

            RectTransform cardRect = card.title.transform.parent.GetComponent<RectTransform>();
            if (cardRect != null)
            {
                cardRect.sizeDelta = new Vector2(0f, 138f);
                cardRect.localScale = Vector3.one;
            }

            RectTransform titleRect = card.title.rectTransform;
            titleRect.anchorMin = new Vector2(0f, 1f);
            titleRect.anchorMax = new Vector2(0f, 1f);
            titleRect.pivot = new Vector2(0f, 1f);
            titleRect.anchoredPosition = new Vector2(20f, -16f);
            titleRect.sizeDelta = new Vector2(360f, 34f);

            RectTransform descRect = card.description.rectTransform;
            descRect.anchorMin = new Vector2(0f, 1f);
            descRect.anchorMax = new Vector2(1f, 1f);
            descRect.pivot = new Vector2(0f, 1f);
            descRect.offsetMin = new Vector2(20f, -96f);
            descRect.offsetMax = new Vector2(-210f, -52f);

            RectTransform statusRect = card.status.rectTransform;
            statusRect.anchorMin = new Vector2(0f, 0f);
            statusRect.anchorMax = new Vector2(1f, 0f);
            statusRect.pivot = new Vector2(0f, 0f);
            statusRect.offsetMin = new Vector2(20f, 18f);
            statusRect.offsetMax = new Vector2(-210f, 46f);

            RectTransform buttonRect = card.button.GetComponent<RectTransform>();
            buttonRect.anchorMin = new Vector2(1f, 0.5f);
            buttonRect.anchorMax = new Vector2(1f, 0.5f);
            buttonRect.pivot = new Vector2(1f, 0.5f);
            buttonRect.anchoredPosition = new Vector2(-20f, 0f);
            buttonRect.sizeDelta = new Vector2(170f, 60f);
            buttonRect.localScale = Vector3.one;
        }
    }

    private void NormalizeSettingsLayout()
    {
        if (settingsPanel == null)
        {
            return;
        }

        RectTransform panelRect = settingsPanel.GetComponent<RectTransform>();
        Transform body = settingsPanel.transform.Find("Body");
        if (body != null)
        {
            RectTransform bodyRect = body.GetComponent<RectTransform>();
            bodyRect.anchorMin = new Vector2(0f, 0f);
            bodyRect.anchorMax = new Vector2(1f, 1f);
            bodyRect.offsetMin = new Vector2(56f, 170f);
            bodyRect.offsetMax = new Vector2(-56f, -132f);
            bodyRect.localScale = Vector3.one;

            SetTopAnchored(body, "AudioTitle", new Vector2(0f, 0f), new Vector2(160f, 40f));
            SetTopAnchored(body, "MasterLabel", new Vector2(0f, -72f), new Vector2(240f, 28f));
            SetTopAnchored(body, "MasterSlider", new Vector2(0f, -114f), new Vector2(620f, 28f));
            SetTopAnchored(body, "MusicLabel", new Vector2(0f, -168f), new Vector2(240f, 28f));
            SetTopAnchored(body, "MusicSlider", new Vector2(0f, -210f), new Vector2(620f, 28f));
            SetTopAnchored(body, "SfxLabel", new Vector2(0f, -264f), new Vector2(240f, 28f));
            SetTopAnchored(body, "SfxSlider", new Vector2(0f, -306f), new Vector2(620f, 28f));
            SetTopAnchored(body, "FullscreenToggle", new Vector2(0f, -376f), new Vector2(360f, 36f));
            SetBottomCentered(body, "ApplyButton", new Vector2(0f, 56f), new Vector2(320f, 92f));
        }

        SetBottomCentered(settingsPanel.transform, "ResetButton", new Vector2(-210f, 56f), new Vector2(320f, 92f));
        SetBottomCentered(settingsPanel.transform, "BackButton", new Vector2(210f, 56f), new Vector2(320f, 92f));

        if (statusText != null && panelRect != null)
        {
            RectTransform statusRect = statusText.rectTransform;
            statusRect.anchorMin = new Vector2(0.5f, 0f);
            statusRect.anchorMax = new Vector2(0.5f, 0f);
            statusRect.pivot = new Vector2(0.5f, 0f);
            statusRect.anchoredPosition = new Vector2(0f, 126f);
            statusRect.sizeDelta = new Vector2(panelRect.sizeDelta.x - 120f, 34f);
        }
    }

    private static void SetTopAnchored(Transform parent, string childName, Vector2 anchoredPosition, Vector2 size)
    {
        GameObject child = FindChild(parent, childName);
        if (child == null)
        {
            return;
        }

        RectTransform rect = child.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;
        rect.localScale = Vector3.one;
    }

    private static void SetBottomCentered(Transform parent, string childName, Vector2 anchoredPosition, Vector2 size)
    {
        GameObject child = FindChild(parent, childName);
        if (child == null)
        {
            return;
        }

        RectTransform rect = child.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;
        rect.localScale = Vector3.one;
    }

    private void WireButtons()
    {
        WireButton(mainPanel != null ? mainPanel.transform : null, "StartButton", StartRun);
        WireButton(mainPanel != null ? mainPanel.transform : null, "UpgradesButton", OpenUpgrades);
        WireButton(mainPanel != null ? mainPanel.transform : null, "SettingsIconButton", OpenSettings);
        WireButton(mainPanel != null ? mainPanel.transform : null, "QuitIconButton", QuitGame);
        WireButton(upgradesPanel != null ? upgradesPanel.transform : null, "BackButton", ShowMain);
        WireButton(settingsPanel != null ? settingsPanel.transform : null, "BackButton", ShowMain);
        WireButton(settingsPanel != null ? settingsPanel.transform : null, "ResetButton", ToggleReset);

        Transform body = settingsPanel != null ? settingsPanel.transform.Find("Body") : null;
        WireButton(body, "ApplyButton", ApplySettings);

        for (int i = 0; i < shopCards.Count; i++)
        {
            if (shopCards[i].button == null)
            {
                continue;
            }

            string upgradeId = shopCards[i].definition.Id;
            shopCards[i].button.onClick.RemoveAllListeners();
            shopCards[i].button.onClick.AddListener(() => BuyUpgrade(upgradeId));
        }
    }

    private void ApplyIconSprites()
    {
        ApplyIcon(mainPanel != null ? mainPanel.transform : null, "SettingsIconButton", settingsIconSprite, "⚙");
        ApplyIcon(mainPanel != null ? mainPanel.transform : null, "QuitIconButton", quitIconSprite, "⏻");
    }

    private void ApplyBackgroundSprite()
    {
        if (menuRoot == null)
        {
            return;
        }

        GameObject backgroundObject = FindChild(menuRoot.transform, "Background");
        if (backgroundObject == null)
        {
            backgroundObject = CreateUiObject("Background", menuRoot.transform);
            backgroundObject.transform.SetSiblingIndex(0);
            RectTransform backgroundRect = backgroundObject.GetComponent<RectTransform>();
            Stretch(backgroundRect);
            backgroundObject.AddComponent<Image>();
        }

        Image backgroundImage = backgroundObject.GetComponent<Image>();
        if (backgroundImage == null)
        {
            backgroundImage = backgroundObject.AddComponent<Image>();
        }

        if (backgroundSprite != null)
        {
            backgroundImage.sprite = backgroundSprite;
            backgroundImage.color = Color.white;
            backgroundImage.preserveAspect = false;
            backgroundImage.type = Image.Type.Simple;
        }
        else
        {
            backgroundImage.sprite = null;
            backgroundImage.color = new Color(0.07f, 0.05f, 0.04f, 1f);
        }
    }

    private void HideLegacyObjects()
    {
        string[] legacyNames = { "Title", "PlayButton", "Settings" };
        for (int i = 0; i < legacyNames.Length; i++)
        {
            Transform legacy = transform.Find(legacyNames[i]);
            if (legacy != null)
            {
                legacy.gameObject.SetActive(false);
            }
        }
    }

    private void BuildMainPanel(Transform parent)
    {
        CreateMenuButton(parent, "StartButton", "START", new Vector2(0f, 120f), StartRun, new Vector2(500f, 116f));
        CreateMenuButton(parent, "UpgradesButton", "UPGRADES", new Vector2(0f, -24f), OpenUpgrades, new Vector2(500f, 96f));
        CreateIconButton(parent, "SettingsIconButton", settingsIconSprite, "⚙", new Vector2(-84f, 84f), OpenSettings, new Vector2(1f, 0f), 92f);
        CreateIconButton(parent, "QuitIconButton", quitIconSprite, "⏻", new Vector2(84f, 84f), QuitGame, new Vector2(0f, 0f), 92f);
    }

    private void BuildUpgradesPanel(Transform parent)
    {
        upgradesCurrencyText = CreateText(parent, "UpgradesCurrency", "", 24f, SecondaryTextColor, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -106f), new Vector2(420f, 34f), TextAlignmentOptions.Center);

        GameObject scrollRoot = CreateUiObject("UpgradesScroll", parent);
        RectTransform scrollRect = scrollRoot.GetComponent<RectTransform>();
        scrollRect.anchorMin = new Vector2(0f, 0f);
        scrollRect.anchorMax = new Vector2(1f, 1f);
        scrollRect.offsetMin = new Vector2(48f, 132f);
        scrollRect.offsetMax = new Vector2(-48f, -126f);

        Image scrollImage = scrollRoot.AddComponent<Image>();
        scrollImage.color = new Color(0.18f, 0.16f, 0.14f, 0.52f);

        ScrollRect scroll = scrollRoot.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.scrollSensitivity = 28f;

        GameObject viewport = CreateUiObject("Viewport", scrollRoot.transform);
        RectTransform viewportRect = viewport.GetComponent<RectTransform>();
        Stretch(viewportRect, 8f);
        Image viewportImage = viewport.AddComponent<Image>();
        viewportImage.color = new Color(0f, 0f, 0f, 0.01f);
        Mask mask = viewport.AddComponent<Mask>();
        mask.showMaskGraphic = false;

        GameObject content = CreateUiObject("Content", viewport.transform);
        RectTransform contentRect = content.GetComponent<RectTransform>();
        contentRect.anchorMin = new Vector2(0f, 1f);
        contentRect.anchorMax = new Vector2(1f, 1f);
        contentRect.pivot = new Vector2(0.5f, 1f);
        contentRect.anchoredPosition = Vector2.zero;
        contentRect.sizeDelta = new Vector2(0f, 0f);

        VerticalLayoutGroup layout = content.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 14f;
        layout.padding = new RectOffset(0, 0, 0, 24);
        layout.childControlHeight = false;
        layout.childControlWidth = true;
        layout.childForceExpandHeight = false;
        layout.childForceExpandWidth = true;

        ContentSizeFitter fitter = content.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;

        scroll.viewport = viewportRect;
        scroll.content = contentRect;

        IReadOnlyList<ShopUpgradeDefinition> definitions = MetaProgressService.GetShopDefinitions();
        for (int i = 0; i < definitions.Count; i++)
        {
            ShopUpgradeDefinition definition = definitions[i];
            GameObject card = CreateUiObject("Upgrade_" + definition.Id, content.transform);
            RectTransform cardRect = card.GetComponent<RectTransform>();
            cardRect.sizeDelta = new Vector2(0f, 138f);
            Image cardImage = card.AddComponent<Image>();
            cardImage.color = new Color(0.28f, 0.23f, 0.18f, 0.95f);
            LayoutElement element = card.AddComponent<LayoutElement>();
            element.preferredHeight = 138f;

            TextMeshProUGUI title = CreateText(card.transform, "Title", definition.Title, 24f, TextColor, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -16f), new Vector2(360f, 34f), TextAlignmentOptions.Left);
            TextMeshProUGUI description = CreateText(card.transform, "Description", definition.Description, 18f, SecondaryTextColor, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(20f, -52f), new Vector2(-210f, 44f), TextAlignmentOptions.Left);
            TextMeshProUGUI status = CreateText(card.transform, "Status", "", 18f, TextColor, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(20f, 18f), new Vector2(-210f, 28f), TextAlignmentOptions.Left);
            Button buyButton = CreateCardButton(card.transform, "Buy", new Vector2(-20f, 0f), () => BuyUpgrade(definition.Id));

            shopCards.Add(new ShopCardRefs
            {
                definition = definition,
                title = title,
                description = description,
                status = status,
                button = buyButton,
                buttonLabel = buyButton.GetComponentInChildren<TextMeshProUGUI>()
            });
        }

        CreateMenuButton(parent, "BackButton", "BACK", new Vector2(0f, -350f), ShowMain, new Vector2(320f, 92f));
    }

    private void BuildSettingsPanel(Transform parent)
    {
        GameObject settingsBody = CreateUiObject("Body", parent);
        RectTransform bodyRect = settingsBody.GetComponent<RectTransform>();
        bodyRect.anchorMin = new Vector2(0f, 0f);
        bodyRect.anchorMax = new Vector2(1f, 1f);
        bodyRect.offsetMin = new Vector2(56f, 140f);
        bodyRect.offsetMax = new Vector2(-56f, -140f);

        CreateText(settingsBody.transform, "AudioTitle", "Audio", 30f, TextColor, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f), new Vector2(160f, 40f), TextAlignmentOptions.Left);
        masterSlider = CreateSliderRow(settingsBody.transform, "Master", "Master Volume", new Vector2(0f, -90f));
        musicSlider = CreateSliderRow(settingsBody.transform, "Music", "Music Volume", new Vector2(0f, -200f));
        sfxSlider = CreateSliderRow(settingsBody.transform, "Sfx", "SFX Volume", new Vector2(0f, -310f));
        fullscreenToggle = CreateToggleRow(settingsBody.transform, "Fullscreen", "Fullscreen", new Vector2(0f, -430f));

        CreateMenuButton(settingsBody.transform, "ApplyButton", "APPLY", new Vector2(0f, -560f), ApplySettings, new Vector2(320f, 92f));
        CreateMenuButton(parent, "ResetButton", "RESET PROGRESS", new Vector2(0f, -250f), ToggleReset, new Vector2(420f, 92f));
        CreateMenuButton(parent, "BackButton", "BACK", new Vector2(0f, -350f), ShowMain, new Vector2(320f, 92f));
        statusText = CreateText(parent.transform, "StatusText", "", 20f, TextColor, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 84f), new Vector2(820f, 34f), TextAlignmentOptions.Center);
    }

    private void ShowMain()
    {
        SetPanelState(mainPanel, true);
        SetPanelState(upgradesPanel, false);
        SetPanelState(settingsPanel, false);
    }

    private void OpenUpgrades()
    {
        SetPanelState(mainPanel, false);
        SetPanelState(upgradesPanel, true);
        SetPanelState(settingsPanel, false);
        RefreshAll();
    }

    private void OpenSettings()
    {
        SetPanelState(mainPanel, false);
        SetPanelState(upgradesPanel, false);
        SetPanelState(settingsPanel, true);
        RefreshAll();
    }

    private void SetPanelState(GameObject panel, bool visible)
    {
        if (panel != null)
        {
            panel.SetActive(visible);
        }
    }

    private void RefreshAll()
    {
        if (!IsMainScene())
        {
            return;
        }

        MetaProgressService.EnsureLoaded();
        MetaProgressData data = MetaProgressService.Data;

        HideMainMenuCurrency();

        if (upgradesCurrencyText != null)
        {
            upgradesCurrencyText.text = "Coins: " + data.totalCurrency;
        }

        RefreshUpgrades();
        RefreshSettings();
    }

    private void RefreshUpgrades()
    {
        for (int i = 0; i < shopCards.Count; i++)
        {
            ShopCardRefs card = shopCards[i];
            if (card.title == null || card.description == null || card.status == null || card.button == null || card.buttonLabel == null)
            {
                continue;
            }

            int level = MetaProgressService.GetUpgradeLevel(card.definition.Id);
            bool unlocked = MetaProgressService.IsShopItemUnlocked(card.definition.Id);
            bool maxed = level >= card.definition.MaxLevel;
            int cost = MetaProgressService.GetUpgradeCost(card.definition);

            card.title.text = card.definition.Title;
            card.description.text = card.definition.Description;
            card.status.text = unlocked
                ? "Level " + level + "/" + card.definition.MaxLevel + (maxed ? "  MAX" : "  Cost: " + cost)
                : "Locked";
            card.button.interactable = Application.isPlaying && unlocked && !maxed && MetaProgressService.CanPurchase(card.definition);
            card.buttonLabel.text = !unlocked ? "LOCKED" : maxed ? "MAX" : "BUY";
        }
    }

    private void RefreshSettings()
    {
        SettingsData settings = MetaProgressService.GetSettingsCopy();

        if (masterSlider != null)
        {
            masterSlider.SetValueWithoutNotify(settings.masterVolume);
        }

        if (musicSlider != null)
        {
            musicSlider.SetValueWithoutNotify(settings.musicVolume);
        }

        if (sfxSlider != null)
        {
            sfxSlider.SetValueWithoutNotify(settings.sfxVolume);
        }

        if (fullscreenToggle != null)
        {
            fullscreenToggle.SetIsOnWithoutNotify(settings.fullscreen);
        }

        ApplyMusicSettings();

        if (statusText != null && !resetArmed)
        {
            statusText.text = string.Empty;
        }
    }

    private void StartRun()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        Time.timeScale = 1f;
        SceneManager.LoadScene(GameSceneName);
    }

    private void BuyUpgrade(string upgradeId)
    {
        if (!Application.isPlaying)
        {
            return;
        }

        if (MetaProgressService.PurchaseUpgrade(upgradeId))
        {
            RefreshAll();
        }
    }

    private void ApplySettings()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        MetaProgressService.UpdateSettings(masterSlider.value, musicSlider.value, sfxSlider.value, fullscreenToggle.isOn);
        ApplyMusicSettings();
        resetArmed = false;
        if (statusText != null)
        {
            statusText.text = "Settings saved.";
        }
    }

    private void ToggleReset()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        if (resetArmed)
        {
            MetaProgressService.ResetAllProgress();
            resetArmed = false;
            RefreshAll();
            if (statusText != null)
            {
                statusText.text = "Progress cleared.";
            }

            return;
        }

        resetArmed = true;
        if (statusText != null)
        {
            statusText.text = "Press RESET PROGRESS again to confirm.";
        }
    }

    private void QuitGame()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        Application.Quit();
    }

    private static GameObject CreateUiObject(string name, Transform parent)
    {
        GameObject gameObject = new GameObject(name, typeof(RectTransform));
        gameObject.layer = 5;
        gameObject.transform.SetParent(parent, false);
        return gameObject;
    }

    private static void ClearChildren(Transform parent)
    {
        for (int i = parent.childCount - 1; i >= 0; i--)
        {
            if (Application.isPlaying)
            {
                Destroy(parent.GetChild(i).gameObject);
            }
            else
            {
                DestroyImmediate(parent.GetChild(i).gameObject);
            }
        }
    }

    private static void Stretch(RectTransform rectTransform, float padding = 0f)
    {
        rectTransform.anchorMin = Vector2.zero;
        rectTransform.anchorMax = Vector2.one;
        rectTransform.offsetMin = new Vector2(padding, padding);
        rectTransform.offsetMax = new Vector2(-padding, -padding);
        rectTransform.pivot = new Vector2(0.5f, 0.5f);
    }

    private GameObject CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPosition, Vector2 sizeDelta, Color color)
    {
        GameObject panel = CreateUiObject(name, parent);
        RectTransform rect = panel.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = sizeDelta;
        Image image = panel.AddComponent<Image>();
        image.color = color;
        return panel;
    }

    private GameObject CreateCardPanel(Transform parent, string name, string title, float height)
    {
        GameObject panel = CreatePanel(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(920f, height), CardColor);
        Outline outline = panel.AddComponent<Outline>();
        outline.effectColor = new Color(0.41f, 0.22f, 0.1f, 0.9f);
        outline.effectDistance = new Vector2(4f, -4f);

        CreateText(panel.transform, "Header", title, 40f, TextColor, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -54f), new Vector2(500f, 52f), TextAlignmentOptions.Center);
        return panel;
    }

    private TextMeshProUGUI CreateText(Transform parent, string name, string value, float size, Color color, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPosition, Vector2 sizeDelta, TextAlignmentOptions alignment)
    {
        GameObject textObject = CreateUiObject(name, parent);
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = anchoredPosition;

        if (sizeDelta.x < 0f)
        {
            rect.offsetMin = new Vector2(anchoredPosition.x, anchoredPosition.y - sizeDelta.y);
            rect.offsetMax = new Vector2(sizeDelta.x, anchoredPosition.y);
        }
        else
        {
            rect.sizeDelta = sizeDelta;
        }

        TextMeshProUGUI text = textObject.AddComponent<TextMeshProUGUI>();
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.textWrappingMode = TextWrappingModes.Normal;
        return text;
    }

    private Button CreateMenuButton(Transform parent, string name, string label, Vector2 anchoredPosition, UnityEngine.Events.UnityAction action)
    {
        return CreateMenuButton(parent, name, label, anchoredPosition, action, new Vector2(420f, 110f));
    }

    private Button CreateMenuButton(Transform parent, string name, string label, Vector2 anchoredPosition, UnityEngine.Events.UnityAction action, Vector2 size)
    {
        GameObject buttonObject = CreatePanel(parent, name, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), anchoredPosition, size, AccentColor);
        Button button = buttonObject.AddComponent<Button>();
        Navigation navigation = button.navigation;
        navigation.mode = Navigation.Mode.None;
        button.navigation = navigation;

        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 0.9f, 0.78f, 1f);
        colors.pressedColor = AccentPressedColor;
        colors.selectedColor = colors.highlightedColor;
        button.colors = colors;

        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(action);

        Image image = buttonObject.GetComponent<Image>();
        image.sprite = null;
        image.type = Image.Type.Simple;

        CreateText(buttonObject.transform, name + "_Label", label, 42f, new Color(0.13f, 0.09f, 0.06f, 1f), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, TextAlignmentOptions.Center);
        return button;
    }

    private Button CreateCardButton(Transform parent, string label, Vector2 anchoredPosition, UnityEngine.Events.UnityAction action)
    {
        GameObject buttonObject = CreatePanel(parent, label + "Button", new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), anchoredPosition, new Vector2(170f, 60f), AccentColor);
        Button button = buttonObject.AddComponent<Button>();
        Navigation navigation = button.navigation;
        navigation.mode = Navigation.Mode.None;
        button.navigation = navigation;
        button.onClick.AddListener(action);

        Image image = buttonObject.GetComponent<Image>();
        image.sprite = null;
        image.type = Image.Type.Simple;

        CreateText(buttonObject.transform, "Label", label, 24f, new Color(0.13f, 0.09f, 0.06f, 1f), Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, TextAlignmentOptions.Center);
        return button;
    }

    private Button CreateIconButton(Transform parent, string name, Sprite iconSprite, string fallbackGlyph, Vector2 anchoredOffset, UnityEngine.Events.UnityAction action, Vector2 anchor, float size)
    {
        GameObject buttonObject = CreatePanel(parent, name, anchor, anchor, new Vector2(0.5f, 0.5f), anchoredOffset, new Vector2(size, size), new Color(0.11f, 0.09f, 0.08f, 0.9f));
        Button button = buttonObject.AddComponent<Button>();
        Navigation navigation = button.navigation;
        navigation.mode = Navigation.Mode.None;
        button.navigation = navigation;

        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, 0.9f, 0.78f, 1f);
        colors.pressedColor = AccentPressedColor;
        colors.selectedColor = colors.highlightedColor;
        button.colors = colors;
        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(action);

        Image image = buttonObject.GetComponent<Image>();
        image.sprite = null;
        image.type = Image.Type.Simple;

        Outline outline = buttonObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.45f, 0.24f, 0.11f, 0.8f);
        outline.effectDistance = new Vector2(3f, -3f);

        if (iconSprite != null)
        {
            GameObject iconObject = CreateUiObject(name + "_Sprite", buttonObject.transform);
            RectTransform iconRect = iconObject.GetComponent<RectTransform>();
            iconRect.anchorMin = new Vector2(0.5f, 0.5f);
            iconRect.anchorMax = new Vector2(0.5f, 0.5f);
            iconRect.pivot = new Vector2(0.5f, 0.5f);
            iconRect.anchoredPosition = Vector2.zero;
            iconRect.sizeDelta = new Vector2(42f, 42f);
            Image iconImage = iconObject.AddComponent<Image>();
            iconImage.sprite = iconSprite;
            iconImage.preserveAspect = true;
            iconImage.color = TextColor;
        }
        else
        {
            CreateText(buttonObject.transform, name + "_Icon", fallbackGlyph, 40f, TextColor, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, TextAlignmentOptions.Center);
        }

        return button;
    }

    private void TryAssignEditorIcons()
    {
#if UNITY_EDITOR
        bool changed = false;
        if (settingsIconSprite == null)
        {
            settingsIconSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/icons/settings.png");
            changed |= settingsIconSprite != null;
        }

        if (backgroundSprite == null)
        {
            backgroundSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Sprites/background.png");
            changed |= backgroundSprite != null;
        }

        if (quitIconSprite == null)
        {
            quitIconSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/icons/quit.png");
            changed |= quitIconSprite != null;
        }

        if (changed)
        {
            EditorUtility.SetDirty(this);
        }
#endif
    }

    private void TryAssignEditorMusic()
    {
#if UNITY_EDITOR
        if (menuMusicClip == null)
        {
            menuMusicClip = AssetDatabase.LoadAssetAtPath<AudioClip>(MenuMusicPath);
            if (menuMusicClip != null)
            {
                EditorUtility.SetDirty(this);
            }
        }
#endif
    }

    private void PlayMenuMusic()
    {
        if (musicSource == null || menuMusicClip == null)
        {
            return;
        }

        if (musicSource.clip != menuMusicClip)
        {
            musicSource.clip = menuMusicClip;
        }

        if (!musicSource.isPlaying)
        {
            musicSource.Play();
        }
    }

    private void ApplyMusicSettings()
    {
        if (musicSource == null)
        {
            return;
        }

        SettingsData settings = MetaProgressService.GetSettingsCopy();
        musicSource.volume = Mathf.Clamp01(settings.musicVolume);
        musicSource.mute = settings.musicVolume <= 0.001f;
    }

    private void HideMainMenuCurrency()
    {
        if (currencyText == null)
        {
            currencyText = FindText(menuRoot != null ? menuRoot.transform : null, "Currency");
        }

        if (currencyText == null)
        {
            return;
        }

        currencyText.text = string.Empty;
        currencyText.gameObject.SetActive(false);
    }

    private Slider CreateSliderRow(Transform parent, string id, string label, Vector2 anchoredPosition)
    {
        CreateText(parent, id + "Label", label, 20f, TextColor, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), anchoredPosition, new Vector2(240f, 28f), TextAlignmentOptions.Left);

        GameObject sliderObject = CreateUiObject(id + "Slider", parent);
        RectTransform sliderRect = sliderObject.GetComponent<RectTransform>();
        sliderRect.anchorMin = new Vector2(0f, 1f);
        sliderRect.anchorMax = new Vector2(0f, 1f);
        sliderRect.pivot = new Vector2(0f, 1f);
        sliderRect.anchoredPosition = anchoredPosition + new Vector2(0f, -42f);
        sliderRect.sizeDelta = new Vector2(620f, 28f);

        Image background = sliderObject.AddComponent<Image>();
        background.color = new Color(0.29f, 0.21f, 0.16f, 0.95f);
        Slider slider = sliderObject.AddComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;

        GameObject fillArea = CreateUiObject("Fill Area", sliderObject.transform);
        RectTransform fillAreaRect = fillArea.GetComponent<RectTransform>();
        Stretch(fillAreaRect, 10f);

        GameObject fill = CreateUiObject("Fill", fillArea.transform);
        RectTransform fillRect = fill.GetComponent<RectTransform>();
        Stretch(fillRect);
        Image fillImage = fill.AddComponent<Image>();
        fillImage.color = TextColor;

        GameObject handleArea = CreateUiObject("Handle Slide Area", sliderObject.transform);
        RectTransform handleAreaRect = handleArea.GetComponent<RectTransform>();
        Stretch(handleAreaRect, 10f);

        GameObject handle = CreateUiObject("Handle", handleArea.transform);
        RectTransform handleRect = handle.GetComponent<RectTransform>();
        handleRect.sizeDelta = new Vector2(22f, 40f);
        Image handleImage = handle.AddComponent<Image>();
        handleImage.color = AccentColor;

        slider.fillRect = fillRect;
        slider.handleRect = handleRect;
        slider.targetGraphic = handleImage;
        slider.direction = Slider.Direction.LeftToRight;
        return slider;
    }

    private Toggle CreateToggleRow(Transform parent, string id, string label, Vector2 anchoredPosition)
    {
        GameObject toggleObject = CreateUiObject(id + "Toggle", parent);
        RectTransform toggleRect = toggleObject.GetComponent<RectTransform>();
        toggleRect.anchorMin = new Vector2(0f, 1f);
        toggleRect.anchorMax = new Vector2(0f, 1f);
        toggleRect.pivot = new Vector2(0f, 1f);
        toggleRect.anchoredPosition = anchoredPosition;
        toggleRect.sizeDelta = new Vector2(360f, 36f);

        GameObject background = CreateUiObject("Background", toggleObject.transform);
        RectTransform backgroundRect = background.GetComponent<RectTransform>();
        backgroundRect.anchorMin = new Vector2(0f, 0.5f);
        backgroundRect.anchorMax = new Vector2(0f, 0.5f);
        backgroundRect.pivot = new Vector2(0f, 0.5f);
        backgroundRect.anchoredPosition = Vector2.zero;
        backgroundRect.sizeDelta = new Vector2(28f, 28f);
        Image backgroundImage = background.AddComponent<Image>();
        backgroundImage.color = new Color(0.29f, 0.21f, 0.16f, 0.95f);

        GameObject checkmark = CreateUiObject("Checkmark", background.transform);
        RectTransform checkmarkRect = checkmark.GetComponent<RectTransform>();
        checkmarkRect.anchorMin = new Vector2(0.5f, 0.5f);
        checkmarkRect.anchorMax = new Vector2(0.5f, 0.5f);
        checkmarkRect.pivot = new Vector2(0.5f, 0.5f);
        checkmarkRect.sizeDelta = new Vector2(16f, 16f);
        Image checkmarkImage = checkmark.AddComponent<Image>();
        checkmarkImage.color = AccentColor;

        CreateText(toggleObject.transform, "Label", label, 22f, TextColor, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(48f, 0f), new Vector2(220f, 30f), TextAlignmentOptions.Left);

        Toggle toggle = toggleObject.AddComponent<Toggle>();
        toggle.targetGraphic = backgroundImage;
        toggle.graphic = checkmarkImage;
        return toggle;
    }

    private static GameObject FindChild(Transform parent, string name)
    {
        if (parent == null)
        {
            return null;
        }

        Transform child = parent.Find(name);
        return child != null ? child.gameObject : null;
    }

    private static TextMeshProUGUI FindText(Transform parent, string name)
    {
        GameObject child = FindChild(parent, name);
        return child != null ? child.GetComponent<TextMeshProUGUI>() : null;
    }

    private static Button FindButton(Transform parent, string name)
    {
        GameObject child = FindChild(parent, name);
        return child != null ? child.GetComponent<Button>() : null;
    }

    private static Slider FindSlider(Transform parent, string name)
    {
        GameObject child = FindChild(parent, name);
        return child != null ? child.GetComponent<Slider>() : null;
    }

    private static Toggle FindToggle(Transform parent, string name)
    {
        GameObject child = FindChild(parent, name);
        return child != null ? child.GetComponent<Toggle>() : null;
    }

    private static void WireButton(Transform parent, string name, UnityEngine.Events.UnityAction action)
    {
        Button button = FindButton(parent, name);
        if (button == null)
        {
            return;
        }

        button.onClick.RemoveAllListeners();
        button.onClick.AddListener(action);
    }

    private void ApplyIcon(Transform parent, string buttonName, Sprite iconSprite, string fallbackGlyph)
    {
        GameObject buttonObject = FindChild(parent, buttonName);
        if (buttonObject == null)
        {
            return;
        }

        Transform spriteTransform = buttonObject.transform.Find(buttonName + "_Sprite");
        Transform textTransform = buttonObject.transform.Find(buttonName + "_Icon");

        if (iconSprite != null)
        {
            if (textTransform != null)
            {
                textTransform.gameObject.SetActive(false);
            }

            Image iconImage;
            if (spriteTransform == null)
            {
                GameObject iconObject = CreateUiObject(buttonName + "_Sprite", buttonObject.transform);
                RectTransform iconRect = iconObject.GetComponent<RectTransform>();
                iconRect.anchorMin = new Vector2(0.5f, 0.5f);
                iconRect.anchorMax = new Vector2(0.5f, 0.5f);
                iconRect.pivot = new Vector2(0.5f, 0.5f);
                iconRect.anchoredPosition = Vector2.zero;
                iconRect.sizeDelta = new Vector2(42f, 42f);
                iconImage = iconObject.AddComponent<Image>();
            }
            else
            {
                iconImage = spriteTransform.GetComponent<Image>();
                if (iconImage == null)
                {
                    iconImage = spriteTransform.gameObject.AddComponent<Image>();
                }
            }

            iconImage.sprite = iconSprite;
            iconImage.preserveAspect = true;
            iconImage.color = TextColor;
            iconImage.gameObject.SetActive(true);
        }
        else
        {
            if (spriteTransform != null)
            {
                spriteTransform.gameObject.SetActive(false);
            }

            TextMeshProUGUI iconText;
            if (textTransform == null)
            {
                iconText = CreateText(buttonObject.transform, buttonName + "_Icon", fallbackGlyph, 40f, TextColor, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, TextAlignmentOptions.Center);
            }
            else
            {
                iconText = textTransform.GetComponent<TextMeshProUGUI>();
            }

            if (iconText != null)
            {
                iconText.text = fallbackGlyph;
                iconText.gameObject.SetActive(true);
            }
        }
    }

    private struct ShopCardRefs
    {
        public ShopUpgradeDefinition definition;
        public TextMeshProUGUI title;
        public TextMeshProUGUI description;
        public TextMeshProUGUI status;
        public Button button;
        public TextMeshProUGUI buttonLabel;
    }
}
