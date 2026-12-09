using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
#if UNITY_EDITOR
using UnityEditor;
#endif

public class GameManager : MonoBehaviour
{
    private const string PlayMusicPath = "Assets/music/playmusic.mp3";
    private const string PlayerSortingLayer = "Player";
    private const string BackgroundSortingLayer = "Background";

    private enum ChoiceKind
    {
        NewWeapon,
        UpgradeWeapon,
        NewPassive,
        UpgradePassive,
        StatUpgrade
    }

    private struct ChoiceOption
    {
        public ChoiceKind Kind;
        public WeaponType Weapon;
        public PassiveType Passive;
        public SkillUpgrade Stat;
        public string Title;
        public string Description;
        public int NextRank;
        public int MaxRank;
        public int Stacks;
    }

    public static GameManager Instance;

    [SerializeField] private TextMeshProUGUI scoreText;
    [SerializeField] private string mainMenuSceneName = "Main";
    [SerializeField] private float baseLevelXp = 5f;
    [SerializeField] private float levelXpGrowth = 3f;
    [SerializeField] private int maxActiveStagePickups = 3;
    [SerializeField] private int chestCurrencyRewardMin = 24;
    [SerializeField] private int chestCurrencyRewardMax = 96;
    [SerializeField][Range(0f, 1f)] private float enemyDropChance = 0.20f;
    [SerializeField][Range(0f, 1f)] private float experienceDropWeight = 0.98f;
    [SerializeField][Range(0f, 1f)] private float magnetDropWeight = 0.03f;
    [SerializeField] private AudioClip gameplayMusicClip;

    public bool IsOverlayOpen => isGameOver || isLevelUpOpen || isChestRewardOpen || PauseMenu.Instance != null && PauseMenu.Instance.IsPaused;
    public float RunTime => runTime;

    private readonly List<ChoiceOption> statDefinitions = new List<ChoiceOption>();

    private PlayerHudController hud;
    private PlayerStatsRuntime playerStats;
    private PlayerArsenal playerArsenal;
    private Health playerHealth;
    private AudioSource musicSource;
    private int score;
    private int level = 1;
    private int pendingLevelUps;
    private float currentXp;
    private float nextLevelXp;
    private float runTime;
    private int chestCount;
    private int eliteOrMinibossKills;
    private int runCurrencyCollected;
    private bool isGameOver;
    private bool isLevelUpOpen;
    private bool isChestRewardOpen;
    private bool runRewardGranted;
    private ChoiceOption[] currentChoices = new ChoiceOption[0];
    [SerializeField] private bool chestAlsoGivesCurrency = true;
    [SerializeField, Min(1)] private int chestUpgradeStacks = 2;

    private readonly Queue<int> chestQueue = new Queue<int>();

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        nextLevelXp = baseLevelXp;
        BuildStatDefinitions();
        TryAssignEditorMusic();

        hud = GetComponent<PlayerHudController>();
        if (hud == null)
        {
            hud = gameObject.AddComponent<PlayerHudController>();
        }

        if (GetComponent<PauseMenu>() == null)
        {
            gameObject.AddComponent<PauseMenu>();
        }

        EnsureMusicSource();
    }

    private void Start()
    {
        if (scoreText == null)
        {
            scoreText = FindScoreText();
        }

        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
        if (playerObject != null)
        {
            playerStats = playerObject.GetComponent<PlayerStatsRuntime>();
            if (playerStats == null)
            {
                playerStats = playerObject.AddComponent<PlayerStatsRuntime>();
            }

            playerArsenal = playerObject.GetComponent<PlayerArsenal>();
            if (playerArsenal == null)
            {
                playerArsenal = playerObject.AddComponent<PlayerArsenal>();
            }

            playerHealth = playerObject.GetComponent<Health>();
            ApplyPlayerSorting(playerObject);
        }

        ApplyBackgroundSorting();
        hud.Initialize();
        ApplyMusicSettings();
        PlayGameplayMusic();
        RefreshHud();
    }

    private void Update()
    {
        if (isGameOver || IsOverlayOpen)
        {
            return;
        }

        runTime += Time.deltaTime;
        hud.SetRunTime(runTime);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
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

    private Vector3 ResolveDropPosition(Vector3 desired, Vector3 origin)
    {
        Vector2 target = playerHealth != null ? (Vector2)playerHealth.transform.position : (Vector2)origin;

        if (SpawnPointValidator.TryFindFreePoint(
                desired, target, 0.35f, 8, 0.6f,
                false,   // bez wymogu line-of-sight
                true,    // w razie czego przesuń w stronę gracza
                4f,
                Vector2.zero,
                out Vector2 free))
        {
            return new Vector3(free.x, free.y, 0f);
        }

        return new Vector3(origin.x, origin.y, 0f);
    }

    public void HandleEnemyDeath(Vector3 position, int xpReward, bool dropChest, EnemyRank rank)
    {
        if (isGameOver)
        {
            return;
        }

        score++;
        if (rank != EnemyRank.Normal)
        {
            eliteOrMinibossKills++;
        }

        UpdateScoreUI();
        if (dropChest)
        {
            int chestReward = CalculateChestCurrencyReward();
            int chestTier = CalculateChestTier(chestReward);
            Vector3 chestPosition = ResolveDropPosition(position + Vector3.right * 0.35f, position);
            ChestPickup.Create(chestPosition, chestReward, chestTier);
            return;
        }

        TrySpawnEnemyDrop(position, xpReward);
    }

    public void AddExperience(int amount)
    {
        if (isGameOver || amount <= 0)
        {
            return;
        }

        currentXp += amount;

        while (currentXp >= nextLevelXp)
        {
            currentXp -= nextLevelXp;
            level++;
            nextLevelXp = CalculateNextLevelXp(level);
            pendingLevelUps++;
        }

        RefreshHud();

        if (!isLevelUpOpen && !isChestRewardOpen && pendingLevelUps > 0)
        {
            OpenLevelUp();
        }
    }

    public void OpenChestReward()
    {
        OpenChestReward(CalculateChestCurrencyReward());
    }

    public void OpenChestReward(int currencyReward)
    {
        if (isGameOver)
        {
            return;
        }

        chestCount++;
        int grantedCurrency = 0;
        if (chestAlsoGivesCurrency)
        {
            grantedCurrency = Mathf.Max(1, currencyReward);
            runCurrencyCollected += grantedCurrency;
            MetaProgressService.AddCurrency(grantedCurrency);
            hud.SetCoins(runCurrencyCollected);
        }

        chestQueue.Enqueue(grantedCurrency);
        if (!isLevelUpOpen && !isChestRewardOpen)
        {
            ShowNextChest();
        }
    }

    public void NotifyPlayerHealthChanged(int currentHp, int maxHp)
    {
        hud.SetHp(currentHp, maxHp);
    }

    public void HandlePlayerDeath()
    {
        if (isGameOver)
        {
            return;
        }

        isGameOver = true;
        int reward = 0;
        if (!runRewardGranted)
        {
            reward = MetaProgressService.RecordCompletedRun(score, level, runTime, chestCount, eliteOrMinibossKills);
            runRewardGranted = true;
        }

        Time.timeScale = 0f;
        if (PauseMenu.Instance != null)
        {
            PauseMenu.Instance.ShowGameOver();
        }
        if (playerArsenal != null)
        {
            playerArsenal.enabled = false;
        }
        if (playerStats != null)
        {
            PlayerMovement movement = playerStats.GetComponent<PlayerMovement>();
            if (movement != null)
            {
                movement.StopImmediately();
                movement.enabled = false;
            }

            KeyboardInput keyboardInput = playerStats.GetComponent<KeyboardInput>();
            if (keyboardInput != null)
            {
                keyboardInput.enabled = false;
            }
        }
        hud.ShowGameOver(score, level, reward);
    }

    public void SelectUpgradeOption(int index)
    {
        SelectUpgrade(index);
    }

    public void ContinueChestReward()
    {
        ResolveChestReward();
    }

    public void RestartFromUi()
    {
        RestartLevel();
    }

    public void LoadMainMenuFromUi()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(mainMenuSceneName);
    }

    private void OpenLevelUp()
    {
        pendingLevelUps = Mathf.Max(0, pendingLevelUps - 1);
        currentChoices = BuildUpgradeChoices();

        if (currentChoices.Length == 0)
        {
            ResumeGameplayIfPossible();
            return;
        }

        isLevelUpOpen = true;
        Time.timeScale = 0f;

        string[] labels = new string[currentChoices.Length];
        for (int i = 0; i < currentChoices.Length; i++)
        {
            labels[i] = BuildChoiceLabel(currentChoices[i]);
        }

        hud.ShowLevelUp(labels);
    }

    private void SelectUpgrade(int index)
    {
        if (!isLevelUpOpen || index < 0 || index >= currentChoices.Length)
        {
            return;
        }

        ApplyChoice(currentChoices[index]);
        isLevelUpOpen = false;
        currentChoices = new ChoiceOption[0];
        hud.HideLevelUp();
        RefreshHud();
        ResumeGameplayIfPossible();
    }

    private void ResolveChestReward()
    {
        if (!isChestRewardOpen)
        {
            return;
        }

        isChestRewardOpen = false;
        hud.HideChestReward();
        RefreshHud();
        ResumeGameplayIfPossible();
    }
    private void ResumeGameplayIfPossible()
    {
        if (isGameOver)
        {
            return;
        }

        if (chestQueue.Count > 0)
        {
            ShowNextChest();
            return;
        }

        if (pendingLevelUps > 0)
        {
            OpenLevelUp();
            return;
        }

        Time.timeScale = 1f;
    }

    private void ApplyChoice(ChoiceOption option)
    {
        if (playerStats == null || playerArsenal == null)
        {
            return;
        }

        switch (option.Kind)
        {
            case ChoiceKind.NewWeapon:
            case ChoiceKind.UpgradeWeapon:
                playerArsenal.AddOrUpgradeWeapon(option.Weapon, option.Stacks);
                break;
            case ChoiceKind.NewPassive:
            case ChoiceKind.UpgradePassive:
                playerStats.ApplyPassive(option.Passive, option.Stacks);
                break;
            case ChoiceKind.StatUpgrade:
                playerStats.ApplyStatUpgrade(option.Stat, option.Stacks);
                break;
        }

        if (playerHealth != null)
        {
            hud.SetHp(playerHealth.CurrentHp, playerHealth.MaxHp);
        }
    }

    private ChoiceOption[] BuildUpgradeChoices()
    {
        List<ChoiceOption> pool = BuildChoicePool();
        List<ChoiceOption> result = new List<ChoiceOption>();
        int count = Mathf.Min(3, pool.Count);

        for (int i = 0; i < count; i++)
        {
            int pickedIndex = Random.Range(0, pool.Count);
            result.Add(pool[pickedIndex]);
            pool.RemoveAt(pickedIndex);
        }

        return result.ToArray();
    }

    private List<ChoiceOption> BuildChoicePool()
    {
        List<ChoiceOption> pool = new List<ChoiceOption>();

        foreach (WeaponType weapon in System.Enum.GetValues(typeof(WeaponType)))
        {
            if (playerArsenal.CanOfferWeapon(weapon))
            {
                pool.Add(new ChoiceOption
                {
                    Kind = ChoiceKind.NewWeapon,
                    Weapon = weapon,
                    Title = PlayerArsenal.GetDisplayName(weapon),
                    Description = PlayerArsenal.GetDescription(weapon),
                    NextRank = 1,
                    MaxRank = PlayerArsenal.GetMaxLevel(weapon),
                    Stacks = 1
                });
            }
            else if (playerArsenal.CanUpgradeWeapon(weapon))
            {
                int nextRank = playerArsenal.GetWeaponLevel(weapon) + 1;
                pool.Add(new ChoiceOption
                {
                    Kind = ChoiceKind.UpgradeWeapon,
                    Weapon = weapon,
                    Title = PlayerArsenal.GetDisplayName(weapon),
                    Description = "upgrade current weapon",
                    NextRank = nextRank,
                    MaxRank = PlayerArsenal.GetMaxLevel(weapon),
                    Stacks = 1
                });
            }
        }

        foreach (PassiveType passive in System.Enum.GetValues(typeof(PassiveType)))
        {
            if (!playerStats.HasPassive(passive) && playerStats.CanAddPassive(passive))
            {
                pool.Add(new ChoiceOption
                {
                    Kind = ChoiceKind.NewPassive,
                    Passive = passive,
                    Title = GetPassiveDisplayName(passive),
                    Description = GetPassiveDescription(passive),
                    NextRank = 1,
                    MaxRank = GetPassiveMaxRank(passive),
                    Stacks = 1
                });
            }
            else if (playerStats.HasPassive(passive) && playerStats.CanUpgradePassive(passive, GetPassiveMaxRank(passive)))
            {
                pool.Add(new ChoiceOption
                {
                    Kind = ChoiceKind.UpgradePassive,
                    Passive = passive,
                    Title = GetPassiveDisplayName(passive),
                    Description = GetPassiveDescription(passive),
                    NextRank = playerStats.GetPassiveRank(passive) + 1,
                    MaxRank = GetPassiveMaxRank(passive),
                    Stacks = 1
                });
            }
        }

        for (int i = 0; i < statDefinitions.Count; i++)
        {
            ChoiceOption definition = statDefinitions[i];
            if (!playerStats.CanUpgradeStat(definition.Stat, definition.MaxRank))
            {
                continue;
            }

            definition.NextRank = playerStats.GetStatRank(definition.Stat) + 1;
            pool.Add(definition);
        }

        return pool;
    }

    private void ShowNextChest()
    {
        if (chestQueue.Count == 0)
        {
            return;
        }

        int coins = chestQueue.Dequeue();
        ChoiceOption? reward = RollChestReward();
        if (reward.HasValue)
        {
            ApplyChoice(reward.Value);
        }

        isChestRewardOpen = true;
        Time.timeScale = 0f;
        hud.ShowChestReward(BuildChestMessage(reward, coins));
        RefreshHud();
    }

    private ChoiceOption? RollChestReward()
    {
        if (playerStats == null || playerArsenal == null)
        {
            return null;
        }

        List<ChoiceOption> pool = BuildChoicePool();
        if (pool.Count == 0)
        {
            return null;
        }

        ChoiceOption pick = pool[Random.Range(0, pool.Count)];
        if (pick.Kind != ChoiceKind.NewWeapon && pick.Kind != ChoiceKind.NewPassive)
        {
            int ranksLeft = Mathf.Max(1, pick.MaxRank - pick.NextRank + 1);
            pick.Stacks = Mathf.Clamp(chestUpgradeStacks, 1, ranksLeft);
        }

        return pick;
    }

    private string BuildChestMessage(ChoiceOption? reward, int coins)
    {
        string message;
        if (reward.HasValue)
        {
            ChoiceOption option = reward.Value;
            int finalRank = option.NextRank + option.Stacks - 1;
            message = option.Title + " [" + finalRank + "/" + option.MaxRank + "]" + (option.Stacks > 1 ? " (+" + option.Stacks + ")" : "") + "\n" + option.Description;
        }
        else
        {
            message = "Everything is maxed out!";
        }

        if (coins > 0)
        {
            message += "\n+" + coins + " coins";
        }

        return message;
    }

    private void TrySpawnEnemyDrop(Vector3 position, int xpReward)
    {
        if (Random.value > enemyDropChance)
        {
            return;
        }

        if (Random.value <= Mathf.Clamp01(experienceDropWeight))
        {
            ExperiencePickup.Create(ResolveDropPosition(position, position), Mathf.Max(1, xpReward));
            return;
        }

        if (StagePickup.ActiveCount >= maxActiveStagePickups)
        {
            return;
        }

        StagePickup.PickupType pickupType = ChoosePickupType();
        StagePickup.Create(ResolveDropPosition(position + Vector3.up * 0.25f, position), pickupType);
    }

    private StagePickup.PickupType ChoosePickupType()
    {
        bool needsHealing = playerHealth != null && playerHealth.CurrentHp <= Mathf.Max(2, playerHealth.MaxHp / 2);
        if (needsHealing && Random.value < 0.65f)
        {
            return StagePickup.PickupType.Heal;
        }

        float magnetChance = Mathf.Clamp01(magnetDropWeight / Mathf.Max(0.001f, 1f - experienceDropWeight));
        return Random.value < magnetChance ? StagePickup.PickupType.Magnet : StagePickup.PickupType.Heal;
    }

    private int CalculateChestCurrencyReward()
    {
        int levelBonus = Mathf.Max(0, (level - 1) * 3);
        int timeBonus = Mathf.FloorToInt(runTime / 45f) * 4;
        int reward = Random.Range(chestCurrencyRewardMin, chestCurrencyRewardMax + 1) + levelBonus + timeBonus;
        return Mathf.Clamp(reward, chestCurrencyRewardMin, chestCurrencyRewardMax + 24);
    }

    private int CalculateChestTier(int reward)
    {
        int maxReward = chestCurrencyRewardMax + 24;
        float normalized = Mathf.InverseLerp(chestCurrencyRewardMin, maxReward, reward);
        return Mathf.Clamp(Mathf.RoundToInt(normalized * 8f), 0, 8);
    }

    private string BuildChoiceLabel(ChoiceOption option)
    {
        return option.Title + " [" + option.NextRank + "/" + option.MaxRank + "]\n" + option.Description;
    }

    private void RefreshHud()
    {
        UpdateScoreUI();
        ApplyMusicSettings();
        hud.SetLevel(level);
        hud.SetXp(currentXp, nextLevelXp);
        hud.SetRunTime(runTime);
        hud.SetCoins(runCurrencyCollected);
        hud.SetWeapons(BuildWeaponHudLines());
        hud.SetPassives(BuildPassiveHudLines());

        if (playerHealth != null)
        {
            hud.SetHp(playerHealth.CurrentHp, playerHealth.MaxHp);
        }
    }

    private string[] BuildWeaponHudLines()
    {
        if (playerArsenal == null)
        {
            return new string[0];
        }

        IReadOnlyList<WeaponType> weapons = playerArsenal.GetWeaponOrder();
        string[] labels = new string[weapons.Count];
        for (int i = 0; i < weapons.Count; i++)
        {
            WeaponType weapon = weapons[i];
            labels[i] = PlayerArsenal.GetDisplayName(weapon) + " Lv." + playerArsenal.GetWeaponLevel(weapon);
        }

        return labels;
    }

    private string[] BuildPassiveHudLines()
    {
        if (playerStats == null)
        {
            return new string[0];
        }

        List<string> labels = new List<string>();
        foreach (KeyValuePair<PassiveType, int> pair in playerStats.GetPassiveRanks())
        {
            labels.Add(GetPassiveDisplayName(pair.Key) + " Lv." + pair.Value);
        }

        return labels.ToArray();
    }

    private void UpdateScoreUI()
    {
        if (scoreText == null)
        {
            scoreText = FindScoreText();
        }

        if (scoreText != null)
        {
            scoreText.text = "Kills: " + score;
        }

        hud.SetScore(score);
    }

    private void RestartLevel()
    {
        Time.timeScale = 1f;
        Scene currentScene = SceneManager.GetActiveScene();
        SceneManager.LoadScene(currentScene.buildIndex);
    }

    private float CalculateNextLevelXp(int currentLevel)
    {
        return baseLevelXp + (currentLevel - 1) * levelXpGrowth;
    }

    private void BuildStatDefinitions()
    {
        statDefinitions.Clear();
        statDefinitions.Add(new ChoiceOption { Kind = ChoiceKind.StatUpgrade, Stat = SkillUpgrade.DamageUp, Title = "Damage Up", Description = "+global weapon damage", MaxRank = 5, Stacks = 1 });
        statDefinitions.Add(new ChoiceOption { Kind = ChoiceKind.StatUpgrade, Stat = SkillUpgrade.FireRateUp, Title = "Fire Rate Up", Description = "lower all weapon cooldowns", MaxRank = 5, Stacks = 1 });
        statDefinitions.Add(new ChoiceOption { Kind = ChoiceKind.StatUpgrade, Stat = SkillUpgrade.ProjectileSizeUp, Title = "Projectile Size Up", Description = "bigger projectiles and hit feel", MaxRank = 4, Stacks = 1 });
        statDefinitions.Add(new ChoiceOption { Kind = ChoiceKind.StatUpgrade, Stat = SkillUpgrade.ProjectileCountUp, Title = "Projectile Count Up", Description = "more projectiles for compatible weapons", MaxRank = 4, Stacks = 1 });
        statDefinitions.Add(new ChoiceOption { Kind = ChoiceKind.StatUpgrade, Stat = SkillUpgrade.MoveSpeedUp, Title = "Move Speed Up", Description = "move faster", MaxRank = 5, Stacks = 1 });
        statDefinitions.Add(new ChoiceOption { Kind = ChoiceKind.StatUpgrade, Stat = SkillUpgrade.MaxHpUp, Title = "Max HP Up", Description = "+2 max HP and heal 2", MaxRank = 5, Stacks = 1 });
        statDefinitions.Add(new ChoiceOption { Kind = ChoiceKind.StatUpgrade, Stat = SkillUpgrade.PickupRangeUp, Title = "Pickup Range Up", Description = "XP pulls from farther away", MaxRank = 4, Stacks = 1 });
    }

    private static string GetPassiveDisplayName(PassiveType passive)
    {
        switch (passive)
        {
            case PassiveType.PowerCore:
                return "Power Core";
            case PassiveType.QuickHands:
                return "Quick Hands";
            case PassiveType.HeavyDraw:
                return "Heavy Draw";
            case PassiveType.SwiftBoots:
                return "Swift Boots";
            case PassiveType.HollowHeart:
                return "Hollow Heart";
            case PassiveType.MagnetCharm:
                return "Magnet Charm";
            default:
                return passive.ToString();
        }
    }

    private static string GetPassiveDescription(PassiveType passive)
    {
        switch (passive)
        {
            case PassiveType.PowerCore:
                return "+damage for all weapons";
            case PassiveType.QuickHands:
                return "+attack speed for all weapons";
            case PassiveType.HeavyDraw:
                return "+projectile size and area";
            case PassiveType.SwiftBoots:
                return "+move speed";
            case PassiveType.HollowHeart:
                return "+max HP and light regen";
            case PassiveType.MagnetCharm:
                return "+pickup range";
            default:
                return "passive upgrade";
        }
    }

    private static int GetPassiveMaxRank(PassiveType passive)
    {
        return passive == PassiveType.HollowHeart ? 4 : 5;
    }

    private TextMeshProUGUI FindScoreText()
    {
        TextMeshProUGUI[] texts = FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Include);
        foreach (TextMeshProUGUI text in texts)
        {
            if (text != null && text.name == "ScoreText")
            {
                return text;
            }
        }

        return null;
    }

    private void TryAssignEditorMusic()
    {
#if UNITY_EDITOR
        if (gameplayMusicClip == null)
        {
            gameplayMusicClip = AssetDatabase.LoadAssetAtPath<AudioClip>(PlayMusicPath);
            if (gameplayMusicClip != null)
            {
                EditorUtility.SetDirty(this);
            }
        }
#endif
    }

    private void PlayGameplayMusic()
    {
        if (musicSource == null || gameplayMusicClip == null)
        {
            return;
        }

        if (musicSource.clip != gameplayMusicClip)
        {
            musicSource.clip = gameplayMusicClip;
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

    private void ApplyPlayerSorting(GameObject playerObject)
    {
        if (playerObject == null)
        {
            return;
        }

        SpriteRenderer[] spriteRenderers = playerObject.GetComponentsInChildren<SpriteRenderer>(true);
        for (int i = 0; i < spriteRenderers.Length; i++)
        {
            spriteRenderers[i].sortingLayerName = PlayerSortingLayer;
            spriteRenderers[i].sortingOrder = Mathf.Max(0, spriteRenderers[i].sortingOrder);
        }
    }

    private void ApplyBackgroundSorting()
    {
        SpriteRenderer[] spriteRenderers = FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include);
        for (int i = 0; i < spriteRenderers.Length; i++)
        {
            SpriteRenderer renderer = spriteRenderers[i];
            if (renderer == null || renderer.gameObject == null)
            {
                continue;
            }

            string objectName = renderer.gameObject.name;
            if (!objectName.StartsWith("background", System.StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            renderer.sortingLayerName = BackgroundSortingLayer;
            renderer.sortingOrder = 0;
        }
    }
}