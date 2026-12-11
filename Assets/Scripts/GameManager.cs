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
        StatUpgrade,
        EvolveWeapon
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
    [SerializeField, Min(0f)] private float levelXpAcceleration;
    [SerializeField, Min(0f)] private float survivalDuration;
    [SerializeField, Min(0)] private int victoryBonus;
    [SerializeField] private int maxActiveStagePickups = 3;
    [SerializeField] private int chestCurrencyRewardMin = 24;
    [SerializeField] private int chestCurrencyRewardMax = 96;
    [SerializeField, Range(0f, 1f)] private float stagePickupDropChance = 0.025f;
    [SerializeField, Range(0f, 1f)] private float magnetDropChance = 0.3f;
    [SerializeField] private AudioClip gameplayMusicClip;

    public bool IsRunModalOpen => isGameOver || isLevelUpOpen || isChestRewardOpen;
    public bool IsOverlayOpen => IsRunModalOpen || PauseMenu.Instance != null && PauseMenu.Instance.IsPaused;
    public float RunTime => runTime;
    private bool IsTimedRun => survivalDuration > 0f;

    private readonly List<ChoiceOption> statDefinitions = new List<ChoiceOption>();

    private PlayerHudController hud;
    private PlayerStatsRuntime playerStats;
    private PlayerArsenal playerArsenal;
    private Health playerHealth;
    private AudioSource musicSource;
    private AudioSource effectsSource;
    private float nextPickupSoundTime;
    private int score;
    private int level = 1;
    private int pendingLevelUps;
    public int RerollsRemaining { get; private set; }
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

        nextLevelXp = Mathf.Max(1f, baseLevelXp);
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

        RerollsRemaining = playerStats != null ? playerStats.BonusRerolls : 0;
        ApplyBackgroundSorting();
        hud.Initialize();
        MetaProgressService.ApplySettings();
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
        if (IsTimedRun && runTime >= survivalDuration && BossDirector.Instance == null)
        {
            runTime = survivalDuration;
            UpdateRunClock();
            FinishRun(true);
            return;
        }

        UpdateRunClock();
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
        effectsSource = gameObject.AddComponent<AudioSource>();
        effectsSource.playOnAwake = false;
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
        if (xpReward > 0)
        {
            ExperiencePickup.Create(ResolveDropPosition(position, position), xpReward);
        }

        if (dropChest)
        {
            int chestReward = CalculateChestCurrencyReward();
            int chestTier = CalculateChestTier(chestReward);
            Vector3 chestPosition = ResolveDropPosition(position + Vector3.right * 0.35f, position);
            ChestPickup.Create(chestPosition, chestReward, chestTier);
            return;
        }

        TrySpawnStagePickup(position);
    }

    public void AddExperience(int amount)
    {
        if (isGameOver || amount <= 0)
        {
            return;
        }

        currentXp += amount;
        if (Time.unscaledTime >= nextPickupSoundTime)
        {
            nextPickupSoundTime = Time.unscaledTime + 0.08f;
            GameAudio.PlayPickup(effectsSource, MetaProgressService.GetSettingsCopy().sfxVolume);
        }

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
        FinishRun(false);
    }

    public void CompleteBossMap() => FinishRun(true);

    private void FinishRun(bool survived)
    {
        if (isGameOver)
        {
            return;
        }

        isGameOver = true;
        hud.HideLevelUp();
        hud.HideChestReward();
        int reward = 0;
        if (!runRewardGranted)
        {
            reward = MetaProgressService.RecordCompletedRun(
                score, level, runTime, chestCount, eliteOrMinibossKills, survived, survived ? victoryBonus : 0, runCurrencyCollected);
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
        hud.ShowRunResult(score, level, reward + runCurrencyCollected, runTime, survived);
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

        RefreshUpgradeCards();
    }

    private void RefreshUpgradeCards()
    {
        var cards = new PlayerHudController.UpgradeCard[currentChoices.Length];
        for (int i = 0; i < currentChoices.Length; i++)
        {
            cards[i] = DescribeChoice(currentChoices[i]);
        }

        hud.ShowLevelUp(cards);
        hud.SetRerolls(RerollsRemaining, CanReroll, playerStats.BonusRerolls > 0);
    }

    private static bool SameChoice(ChoiceOption a, ChoiceOption b) =>
        a.Kind == b.Kind && a.Weapon == b.Weapon && a.Passive == b.Passive && a.Stat == b.Stat;

    public bool CanReroll => isLevelUpOpen && RerollsRemaining > 0 &&
        BuildChoicePool().Exists(choice => !System.Array.Exists(currentChoices, old => SameChoice(choice, old)));

    public void RerollUpgradeCards()
    {
        if (!CanReroll || isGameOver || isChestRewardOpen ||
            PauseMenu.Instance != null && PauseMenu.Instance.IsPaused) return;
        currentChoices = BuildUpgradeChoices(true);
        RerollsRemaining--;
        RefreshUpgradeCards();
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

        Time.timeScale = PauseMenu.Instance != null && PauseMenu.Instance.IsPaused ? 0f : 1f;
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
            case ChoiceKind.EvolveWeapon:
                playerArsenal.EvolveWeapon(option.Weapon);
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

    private ChoiceOption[] BuildUpgradeChoices(bool reroll = false)
    {
        List<ChoiceOption> pool = BuildChoicePool();
        List<ChoiceOption> previous = new List<ChoiceOption>();
        if (reroll)
        {
            previous = pool.FindAll(choice => System.Array.Exists(currentChoices, old => SameChoice(choice, old)));
            pool.RemoveAll(choice => previous.Exists(old => SameChoice(choice, old)));
        }
        List<ChoiceOption> result = new List<ChoiceOption>();
        if (IsTimedRun)
        {
            TakeChoice(pool, result, choice => choice.Kind == ChoiceKind.NewWeapon || choice.Kind == ChoiceKind.UpgradeWeapon);
            TakeChoice(pool, result, choice => choice.Kind == ChoiceKind.NewPassive || choice.Kind == ChoiceKind.UpgradePassive);
        }

        while (result.Count < 3 && pool.Count > 0)
        {
            int index = Random.Range(0, pool.Count);
            result.Add(pool[index]);
            pool.RemoveAt(index);
        }

        while (result.Count < 3 && previous.Count > 0)
        {
            int index = Random.Range(0, previous.Count);
            result.Add(previous[index]);
            previous.RemoveAt(index);
        }
        return result.ToArray();
    }

    private static void TakeChoice(List<ChoiceOption> pool, List<ChoiceOption> result, System.Predicate<ChoiceOption> matches)
    {
        List<ChoiceOption> matching = pool.FindAll(matches);
        if (matching.Count == 0)
        {
            return;
        }

        ChoiceOption choice = matching[Random.Range(0, matching.Count)];
        result.Add(choice);
        pool.Remove(choice);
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
                    Description = DescribeWeaponRank(weapon, 1),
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
                    Description = DescribeWeaponRank(weapon, nextRank),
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
        ShowChestReward(reward, coins);
        RefreshHud();
    }

    private ChoiceOption? RollChestReward()
    {
        if (playerStats == null || playerArsenal == null)
        {
            return null;
        }

        List<WeaponType> evolutions = new List<WeaponType>();
        foreach (WeaponType weapon in playerArsenal.GetWeaponOrder())
            if (playerArsenal.CanEvolve(weapon)) evolutions.Add(weapon);
        if (evolutions.Count > 0)
        {
            WeaponType weapon = evolutions[Random.Range(0, evolutions.Count)];
            return new ChoiceOption
            {
                Kind = ChoiceKind.EvolveWeapon,
                Weapon = weapon,
                Title = PlayerArsenal.EvolutionName(weapon),
                Description = PlayerArsenal.EvolutionDescription(weapon),
                Stacks = 1
            };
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
            if (pick.Kind == ChoiceKind.UpgradeWeapon)
                pick.Description = DescribeWeaponRank(pick.Weapon, pick.NextRank + pick.Stacks - 1, pick.NextRank - 1);
        }

        return pick;
    }

    private void ShowChestReward(ChoiceOption? reward, int coins)
    {
        if (!reward.HasValue)
        {
            hud.ShowChestReward("Fully upgraded", "", "All available upgrades have reached their maximum rank.",
                coins, UpgradeEmblem.Symbol.Charm);
            return;
        }
        ChoiceOption option = reward.Value;
        bool evolution = option.Kind == ChoiceKind.EvolveWeapon;
        int finalRank = option.NextRank + option.Stacks - 1;
        string rank = evolution ? "EVOLVED" : "Rank " + finalRank + " / " + option.MaxRank
            + (option.Stacks > 1 ? "  (+" + option.Stacks + " ranks)" : "");
        hud.ShowChestReward(option.Title, rank, option.Description, coins, DescribeChoice(option).Symbol, evolution);
    }

    private void TrySpawnStagePickup(Vector3 position)
    {
        if (StagePickup.ActiveCount >= maxActiveStagePickups || Random.value >= stagePickupDropChance)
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

        return Random.value < magnetDropChance ? StagePickup.PickupType.Magnet : StagePickup.PickupType.Heal;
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

    private static string DescribeWeaponRank(WeaponType weapon, int rank, int fromRank = -1)
    {
        WeaponDefinition definition = PlayerArsenal.GetDefinition(weapon);
        WeaponLevelStats before = definition.Evaluate(fromRank >= 0 ? fromRank : Mathf.Max(1, rank - 1));
        WeaponLevelStats after = definition.Evaluate(rank);
        List<string> changes = new List<string>();
        string Change(float from, float to, string format = "0.##") =>
            rank == 1 ? to.ToString(format) : from.ToString(format) + " to " + to.ToString(format);
        if (rank == 1 || before.damage != after.damage)
            changes.Add("Damage " + Change(before.damage, after.damage));
        if (rank == 1 || before.cooldown != after.cooldown)
            changes.Add("Cooldown " + Change(before.cooldown, after.cooldown) + " s");
        if (definition.Behavior == WeaponBehavior.AuraPulse)
        {
            if (rank == 1 || before.area != after.area)
                changes.Add("Radius " + Change(before.area, after.area));
        }
        else
        {
            if (rank == 1 || before.projectiles != after.projectiles)
                changes.Add("Shots " + Change(before.projectiles, after.projectiles, "0"));
            if (rank == 1 && after.pierce > 0 || before.pierce != after.pierce)
                changes.Add("Pierce " + Change(before.pierce, after.pierce, "0"));
        }
        if (rank == definition.MaxLevel)
            changes.Add("Evolve: " + GetPassiveDisplayName(PlayerArsenal.EvolutionPassive(weapon)) + " II + chest");
        return string.Join("\n", changes);
    }

    private static PlayerHudController.UpgradeCard DescribeChoice(ChoiceOption option)
    {
        bool weapon = option.Kind == ChoiceKind.NewWeapon || option.Kind == ChoiceKind.UpgradeWeapon || option.Kind == ChoiceKind.EvolveWeapon;
        bool passive = option.Kind == ChoiceKind.NewPassive || option.Kind == ChoiceKind.UpgradePassive;
        var symbol = weapon ? option.Weapon switch {
            WeaponType.Bow => UpgradeEmblem.Symbol.Bow,
            WeaponType.PierceShot => UpgradeEmblem.Symbol.Quiver,
            WeaponType.ArcBurst => UpgradeEmblem.Symbol.Bolt,
            _ => UpgradeEmblem.Symbol.Charm
        } : passive ? option.Passive switch {
            PassiveType.HollowHeart => UpgradeEmblem.Symbol.Heart,
            PassiveType.SwiftBoots => UpgradeEmblem.Symbol.Boot,
            PassiveType.MagnetCharm => UpgradeEmblem.Symbol.Magnet,
            PassiveType.QuickHands => UpgradeEmblem.Symbol.Bolt,
            PassiveType.HeavyDraw => UpgradeEmblem.Symbol.Bow,
            _ => UpgradeEmblem.Symbol.Charm
        } : option.Stat switch {
            SkillUpgrade.MaxHpUp => UpgradeEmblem.Symbol.Heart,
            SkillUpgrade.MoveSpeedUp => UpgradeEmblem.Symbol.Boot,
            SkillUpgrade.PickupRangeUp => UpgradeEmblem.Symbol.Magnet,
            SkillUpgrade.FireRateUp => UpgradeEmblem.Symbol.Bolt,
            SkillUpgrade.ProjectileCountUp => UpgradeEmblem.Symbol.Quiver,
            _ => UpgradeEmblem.Symbol.Blade
        };
        return new PlayerHudController.UpgradeCard {
            Category = weapon ? "WEAPON" : passive ? "PASSIVE" : "STAT",
            Symbol = symbol, Title = option.Title, Description = option.Description,
            Rank = option.NextRank, MaxRank = option.MaxRank
        };
    }

    private void RefreshHud()
    {
        UpdateScoreUI();
        hud.SetLevel(level);
        hud.SetXp(currentXp, nextLevelXp);
        UpdateRunClock();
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
            labels[i] = playerArsenal.GetEquippedDisplayName(weapon) + " Lv." + playerArsenal.GetWeaponLevel(weapon);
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
        int steps = currentLevel - 1;
        return Mathf.Max(1f, Mathf.Round(baseLevelXp + steps * levelXpGrowth + steps * steps * levelXpAcceleration));
    }

    private void UpdateRunClock()
    {
        bool countdown = IsTimedRun && BossDirector.Instance == null;
        hud.SetRunTime(countdown ? Mathf.Max(0f, survivalDuration - runTime) : runTime, countdown);
    }

    private void BuildStatDefinitions()
    {
        statDefinitions.Clear();
        statDefinitions.Add(new ChoiceOption { Kind = ChoiceKind.StatUpgrade, Stat = SkillUpgrade.DamageUp, Title = "Damage Up", Description = "+18% base weapon damage.", MaxRank = 5, Stacks = 1 });
        statDefinitions.Add(new ChoiceOption { Kind = ChoiceKind.StatUpgrade, Stat = SkillUpgrade.FireRateUp, Title = "Fire Rate Up", Description = "-8 percentage points cooldown. Global limit: -65%.", MaxRank = 5, Stacks = 1 });
        statDefinitions.Add(new ChoiceOption { Kind = ChoiceKind.StatUpgrade, Stat = SkillUpgrade.ProjectileSizeUp, Title = "Projectile Size Up", Description = "+12% base projectile size.", MaxRank = 4, Stacks = 1 });
        statDefinitions.Add(new ChoiceOption { Kind = ChoiceKind.StatUpgrade, Stat = SkillUpgrade.ProjectileCountUp, Title = "Projectile Count Up", Description = "+1 projectile for compatible weapons.", MaxRank = 4, Stacks = 1 });
        statDefinitions.Add(new ChoiceOption { Kind = ChoiceKind.StatUpgrade, Stat = SkillUpgrade.MoveSpeedUp, Title = "Move Speed Up", Description = "+1.25 movement speed.", MaxRank = 5, Stacks = 1 });
        statDefinitions.Add(new ChoiceOption { Kind = ChoiceKind.StatUpgrade, Stat = SkillUpgrade.MaxHpUp, Title = "Max HP Up", Description = "+2 maximum HP. Recover 2 HP.", MaxRank = 5, Stacks = 1 });
        statDefinitions.Add(new ChoiceOption { Kind = ChoiceKind.StatUpgrade, Stat = SkillUpgrade.PickupRangeUp, Title = "Pickup Range Up", Description = "+1.1 pickup range.", MaxRank = 4, Stacks = 1 });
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
                return "+12% base weapon damage.";
            case PassiveType.QuickHands:
                return "-7 percentage points cooldown. Global limit: -65%.";
            case PassiveType.HeavyDraw:
                return "+15% projectile size. +8% area.";
            case PassiveType.SwiftBoots:
                return "+1.1 movement speed.";
            case PassiveType.HollowHeart:
                return "+3 maximum HP. Recover 0.25 HP per second.";
            case PassiveType.MagnetCharm:
                return "+1.35 pickup range.";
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
