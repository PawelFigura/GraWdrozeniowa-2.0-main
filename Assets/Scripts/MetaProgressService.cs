using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class IntStatEntry
{
    public string id;
    public int value;
}

[Serializable]
public class SettingsData
{
    public float masterVolume = 1f;
    public float musicVolume = 0.85f;
    public float sfxVolume = 0.9f;
    public bool fullscreen = true;
    public bool highContrast;
}

[Serializable]
public class RunSummaryData
{
    public bool hasData;
    public bool survived;
    public int kills;
    public int levelReached;
    public float runTimeSeconds;
    public int chestCount;
    public int eliteOrMinibossKills;
    public int currencyEarned;
}

[Serializable]
public class MetaProgressData
{
    public int version = 1;
    public int totalCurrency;
    public int lifetimeCurrencyEarned;
    public SettingsData settings = new SettingsData();
    public RunSummaryData lastRunSummary = new RunSummaryData();
    public List<IntStatEntry> shopUpgradeLevels = new List<IntStatEntry>();
    public List<IntStatEntry> achievementProgress = new List<IntStatEntry>();
    public List<string> unlockedShopItems = new List<string>();
    public List<string> completedAchievements = new List<string>();
}

public enum AchievementMetricType
{
    TotalRuns,
    BestKillsSingleRun,
    BestLevelSingleRun,
    BestRunTimeSeconds,
    LifetimeEliteOrMinibossKills,
    LifetimeChestsOpened
}

public static class MetaProgressIds
{
    public const string MetaMaxHp = "MetaMaxHp";
    public const string MetaDamage = "MetaDamage";
    public const string MetaMoveSpeed = "MetaMoveSpeed";
    public const string MetaPickupRange = "MetaPickupRange";
    public const string MetaCooldown = "MetaCooldown";
    public const string MetaWeaponSlot = "MetaWeaponSlot";
    public const string MetaPassiveSlot = "MetaPassiveSlot";

    public const string AchievementFirstRun = "AchievementFirstRun";
    public const string AchievementKills25 = "AchievementKills25";
    public const string AchievementLevel5 = "AchievementLevel5";
    public const string AchievementSurvive3Min = "AchievementSurvive3Min";
    public const string AchievementKillElite = "AchievementKillElite";
    public const string AchievementOpenChest = "AchievementOpenChest";
}

public class ShopUpgradeDefinition
{
    public string Id;
    public string Title;
    public string Description;
    public int MaxLevel;
    public int BaseCost;
    public int CostStep;
    public bool StartsUnlocked;
}

public class AchievementDefinition
{
    public string Id;
    public string Title;
    public string Description;
    public AchievementMetricType MetricType;
    public int TargetValue;
    public string[] RewardUnlockIds;
}

public static class MetaProgressService
{
    private const string SaveKey = "MetaProgressData";
    private const int DataVersion = 1;

    private static readonly List<ShopUpgradeDefinition> ShopDefinitions = new List<ShopUpgradeDefinition>
    {
        new ShopUpgradeDefinition
        {
            Id = MetaProgressIds.MetaMaxHp,
            Title = "Fortified Heart",
            Description = "+2 max HP per rank.",
            MaxLevel = 5,
            BaseCost = 20,
            CostStep = 14,
            StartsUnlocked = true
        },
        new ShopUpgradeDefinition
        {
            Id = MetaProgressIds.MetaDamage,
            Title = "Sharpened Edge",
            Description = "+10% global damage per rank.",
            MaxLevel = 5,
            BaseCost = 28,
            CostStep = 18,
            StartsUnlocked = false
        },
        new ShopUpgradeDefinition
        {
            Id = MetaProgressIds.MetaMoveSpeed,
            Title = "Traveler Boots",
            Description = "+0.8 move speed per rank.",
            MaxLevel = 5,
            BaseCost = 22,
            CostStep = 16,
            StartsUnlocked = false
        },
        new ShopUpgradeDefinition
        {
            Id = MetaProgressIds.MetaPickupRange,
            Title = "Magnet Thread",
            Description = "+0.75 pickup range per rank.",
            MaxLevel = 4,
            BaseCost = 24,
            CostStep = 18,
            StartsUnlocked = false
        },
        new ShopUpgradeDefinition
        {
            Id = MetaProgressIds.MetaCooldown,
            Title = "Swift Trigger",
            Description = "-5% cooldown multiplier per rank.",
            MaxLevel = 4,
            BaseCost = 32,
            CostStep = 22,
            StartsUnlocked = false
        },
        new ShopUpgradeDefinition
        {
            Id = MetaProgressIds.MetaWeaponSlot,
            Title = "Second Chance",
            Description = "Unlock card rerolls. +1 use per run per rank.",
            MaxLevel = 2,
            BaseCost = 65,
            CostStep = 45,
            StartsUnlocked = false
        },
        new ShopUpgradeDefinition
        {
            Id = MetaProgressIds.MetaPassiveSlot,
            Title = "Charm Satchel",
            Description = "+1 passive slot per rank.",
            MaxLevel = 2,
            BaseCost = 65,
            CostStep = 45,
            StartsUnlocked = false
        }
    };

    private static readonly List<AchievementDefinition> AchievementDefinitions = new List<AchievementDefinition>
    {
        new AchievementDefinition
        {
            Id = MetaProgressIds.AchievementFirstRun,
            Title = "First Blood",
            Description = "Finish your first run.",
            MetricType = AchievementMetricType.TotalRuns,
            TargetValue = 1,
            RewardUnlockIds = new[] { MetaProgressIds.MetaDamage }
        },
        new AchievementDefinition
        {
            Id = MetaProgressIds.AchievementKills25,
            Title = "Crowd Breaker",
            Description = "Reach 25 kills in a single run.",
            MetricType = AchievementMetricType.BestKillsSingleRun,
            TargetValue = 25,
            RewardUnlockIds = new[] { MetaProgressIds.MetaMoveSpeed }
        },
        new AchievementDefinition
        {
            Id = MetaProgressIds.AchievementLevel5,
            Title = "Growing Stronger",
            Description = "Reach level 5 in a single run.",
            MetricType = AchievementMetricType.BestLevelSingleRun,
            TargetValue = 5,
            RewardUnlockIds = new[] { MetaProgressIds.MetaWeaponSlot }
        },
        new AchievementDefinition
        {
            Id = MetaProgressIds.AchievementSurvive3Min,
            Title = "Hold The Line",
            Description = "Survive for 3 minutes in a single run.",
            MetricType = AchievementMetricType.BestRunTimeSeconds,
            TargetValue = 180,
            RewardUnlockIds = new[] { MetaProgressIds.MetaPassiveSlot }
        },
        new AchievementDefinition
        {
            Id = MetaProgressIds.AchievementKillElite,
            Title = "Big Game Hunter",
            Description = "Defeat an elite or miniboss.",
            MetricType = AchievementMetricType.LifetimeEliteOrMinibossKills,
            TargetValue = 1,
            RewardUnlockIds = new[] { MetaProgressIds.MetaCooldown }
        },
        new AchievementDefinition
        {
            Id = MetaProgressIds.AchievementOpenChest,
            Title = "Treasure Touch",
            Description = "Open your first chest.",
            MetricType = AchievementMetricType.LifetimeChestsOpened,
            TargetValue = 1,
            RewardUnlockIds = new[] { MetaProgressIds.MetaPickupRange }
        }
    };

    private static MetaProgressData cachedData;
    private static bool loaded;

    public static MetaProgressData Data
    {
        get
        {
            EnsureLoaded();
            return cachedData;
        }
    }

    public static IReadOnlyList<ShopUpgradeDefinition> GetShopDefinitions()
    {
        return ShopDefinitions;
    }

    public static IReadOnlyList<AchievementDefinition> GetAchievementDefinitions()
    {
        return AchievementDefinitions;
    }

    public static void EnsureLoaded()
    {
        if (loaded)
        {
            return;
        }

        loaded = true;
        if (PlayerPrefs.HasKey(SaveKey))
        {
            string saved = PlayerPrefs.GetString(SaveKey);
            try
            {
                cachedData = JsonUtility.FromJson<MetaProgressData>(saved);
            }
            catch (ArgumentException)
            {
                PlayerPrefs.SetString(SaveKey + ".CorruptBackup", saved);
                PlayerPrefs.Save();
                cachedData = null;
                Debug.LogWarning("The progress save could not be read. Its original content was kept in MetaProgressData.CorruptBackup.");
            }
        }

        if (cachedData == null)
        {
            cachedData = CreateDefaultData();
        }

        NormalizeData(cachedData);
        ApplySettings();
    }

    public static void Save()
    {
        EnsureLoaded();
        cachedData.version = DataVersion;
        string json = JsonUtility.ToJson(cachedData);
        PlayerPrefs.SetString(SaveKey, json);
        PlayerPrefs.Save();
    }

    public static void ResetAllProgress()
    {
        cachedData = CreateDefaultData();
        loaded = true;
        Save();
        ApplySettings();
    }

    public static SettingsData GetSettingsCopy()
    {
        EnsureLoaded();
        SettingsData source = cachedData.settings;
        return new SettingsData
        {
            masterVolume = source.masterVolume,
            musicVolume = source.musicVolume,
            sfxVolume = source.sfxVolume,
            fullscreen = source.fullscreen,
            highContrast = source.highContrast
        };
    }

    public static void UpdateSettings(float masterVolume, float musicVolume, float sfxVolume, bool fullscreen, bool? highContrast = null)
    {
        EnsureLoaded();
        cachedData.settings.masterVolume = Mathf.Clamp01(masterVolume);
        cachedData.settings.musicVolume = Mathf.Clamp01(musicVolume);
        cachedData.settings.sfxVolume = Mathf.Clamp01(sfxVolume);
        cachedData.settings.fullscreen = fullscreen;
        if (highContrast.HasValue) cachedData.settings.highContrast = highContrast.Value;
        Save();
        ApplySettings();
    }

    public static void ApplySettings()
    {
        EnsureLoaded();
        if (!Application.isPlaying)
        {
            return;
        }

        AudioListener.volume = Mathf.Clamp01(cachedData.settings.masterVolume);
        if (Screen.fullScreen != cachedData.settings.fullscreen)
        {
            Screen.fullScreen = cachedData.settings.fullscreen;
        }
    }

    public static int GetUpgradeLevel(string upgradeId)
    {
        EnsureLoaded();
        return GetStatValue(cachedData.shopUpgradeLevels, upgradeId);
    }

    public static bool IsShopItemUnlocked(string upgradeId)
    {
        EnsureLoaded();
        if (ContainsString(cachedData.unlockedShopItems, upgradeId))
        {
            return true;
        }

        ShopUpgradeDefinition definition = FindShopDefinition(upgradeId);
        return definition != null && definition.StartsUnlocked;
    }

    public static int GetUpgradeCost(ShopUpgradeDefinition definition)
    {
        int currentLevel = GetUpgradeLevel(definition.Id);
        return definition.BaseCost + definition.CostStep * currentLevel;
    }

    public static bool CanPurchase(ShopUpgradeDefinition definition)
    {
        EnsureLoaded();
        if (definition == null || !IsShopItemUnlocked(definition.Id))
        {
            return false;
        }

        int currentLevel = GetUpgradeLevel(definition.Id);
        if (currentLevel >= definition.MaxLevel)
        {
            return false;
        }

        return cachedData.totalCurrency >= GetUpgradeCost(definition);
    }

    public static bool PurchaseUpgrade(string upgradeId)
    {
        EnsureLoaded();
        ShopUpgradeDefinition definition = FindShopDefinition(upgradeId);
        if (definition == null || !CanPurchase(definition))
        {
            return false;
        }

        int currentLevel = GetUpgradeLevel(upgradeId);
        cachedData.totalCurrency -= GetUpgradeCost(definition);
        SetStatValue(cachedData.shopUpgradeLevels, upgradeId, currentLevel + 1);
        Save();
        return true;
    }

    public static bool IsAchievementCompleted(string achievementId)
    {
        EnsureLoaded();
        return ContainsString(cachedData.completedAchievements, achievementId);
    }

    public static int GetAchievementProgress(string achievementId)
    {
        EnsureLoaded();
        return GetStatValue(cachedData.achievementProgress, achievementId);
    }

    public static int GetAchievementMetricValue(AchievementMetricType metricType)
    {
        EnsureLoaded();
        return GetMetricValue(metricType);
    }

    public static int RecordCompletedRun(
        int kills, int levelReached, float runTimeSeconds, int chestCount, int eliteOrMinibossKills,
        bool survived = false, int bonusCurrency = 0, int collectedCurrency = 0)
    {
        EnsureLoaded();

        int reward = CalculateRunReward(kills, levelReached, runTimeSeconds) + Mathf.Max(0, bonusCurrency);
        cachedData.totalCurrency += reward;
        cachedData.lifetimeCurrencyEarned += reward;

        cachedData.lastRunSummary = new RunSummaryData
        {
            hasData = true,
            survived = survived,
            kills = kills,
            levelReached = levelReached,
            runTimeSeconds = runTimeSeconds,
            chestCount = chestCount,
            eliteOrMinibossKills = eliteOrMinibossKills,
            currencyEarned = reward + Mathf.Max(0, collectedCurrency)
        };

        UpdateRunMetric(AchievementMetricType.TotalRuns, GetMetricValue(AchievementMetricType.TotalRuns) + 1);
        UpdateRunMetric(AchievementMetricType.BestKillsSingleRun, Mathf.Max(GetMetricValue(AchievementMetricType.BestKillsSingleRun), kills));
        UpdateRunMetric(AchievementMetricType.BestLevelSingleRun, Mathf.Max(GetMetricValue(AchievementMetricType.BestLevelSingleRun), levelReached));
        UpdateRunMetric(AchievementMetricType.BestRunTimeSeconds, Mathf.Max(GetMetricValue(AchievementMetricType.BestRunTimeSeconds), Mathf.FloorToInt(runTimeSeconds)));
        UpdateRunMetric(AchievementMetricType.LifetimeEliteOrMinibossKills, GetMetricValue(AchievementMetricType.LifetimeEliteOrMinibossKills) + eliteOrMinibossKills);
        UpdateRunMetric(AchievementMetricType.LifetimeChestsOpened, GetMetricValue(AchievementMetricType.LifetimeChestsOpened) + chestCount);

        ResolveAchievements();
        Save();
        return reward;
    }

    public static void AddCurrency(int amount)
    {
        EnsureLoaded();
        if (amount <= 0)
        {
            return;
        }

        cachedData.totalCurrency += amount;
        cachedData.lifetimeCurrencyEarned += amount;
        Save();
    }

    public static int CalculateRunReward(int kills, int levelReached, float runTimeSeconds)
    {
        int killReward = Mathf.Max(0, kills);
        int levelReward = Mathf.Max(0, (levelReached - 1) * 6);
        int timeReward = Mathf.Max(0, Mathf.FloorToInt(runTimeSeconds / 20f));
        return killReward + levelReward + timeReward;
    }

    public static void ApplyMetaStats(PlayerStatsRuntime stats)
    {
        EnsureLoaded();
        if (stats == null)
        {
            return;
        }

        for (int i = 0; i < ShopDefinitions.Count; i++)
        {
            ShopUpgradeDefinition definition = ShopDefinitions[i];
            int level = GetUpgradeLevel(definition.Id);
            if (level <= 0)
            {
                continue;
            }

            stats.ApplyMetaUpgrade(definition.Id, level);
        }
    }

    private static MetaProgressData CreateDefaultData()
    {
        MetaProgressData data = new MetaProgressData();
        data.version = DataVersion;
        for (int i = 0; i < ShopDefinitions.Count; i++)
        {
            if (ShopDefinitions[i].StartsUnlocked)
            {
                data.unlockedShopItems.Add(ShopDefinitions[i].Id);
            }
        }

        return data;
    }

    private static void NormalizeData(MetaProgressData data)
    {
        if (data.shopUpgradeLevels == null)
        {
            data.shopUpgradeLevels = new List<IntStatEntry>();
        }

        if (data.achievementProgress == null)
        {
            data.achievementProgress = new List<IntStatEntry>();
        }

        if (data.unlockedShopItems == null)
        {
            data.unlockedShopItems = new List<string>();
        }

        if (data.completedAchievements == null)
        {
            data.completedAchievements = new List<string>();
        }

        if (data.settings == null)
        {
            data.settings = new SettingsData();
        }

        if (data.lastRunSummary == null)
        {
            data.lastRunSummary = new RunSummaryData();
        }

        for (int i = 0; i < ShopDefinitions.Count; i++)
        {
            if (ShopDefinitions[i].StartsUnlocked && !ContainsString(data.unlockedShopItems, ShopDefinitions[i].Id))
            {
                data.unlockedShopItems.Add(ShopDefinitions[i].Id);
            }
        }
    }

    private static int GetMetricValue(AchievementMetricType metricType)
    {
        return GetStatValue(cachedData.achievementProgress, metricType.ToString());
    }

    private static void UpdateRunMetric(AchievementMetricType metricType, int value)
    {
        SetStatValue(cachedData.achievementProgress, metricType.ToString(), value);
    }

    private static void ResolveAchievements()
    {
        for (int i = 0; i < AchievementDefinitions.Count; i++)
        {
            AchievementDefinition definition = AchievementDefinitions[i];
            if (IsAchievementCompleted(definition.Id))
            {
                continue;
            }

            int currentValue = GetMetricValue(definition.MetricType);
            if (currentValue < definition.TargetValue)
            {
                continue;
            }

            cachedData.completedAchievements.Add(definition.Id);
            SetStatValue(cachedData.achievementProgress, definition.Id, definition.TargetValue);
            if (definition.RewardUnlockIds == null)
            {
                continue;
            }

            for (int rewardIndex = 0; rewardIndex < definition.RewardUnlockIds.Length; rewardIndex++)
            {
                string rewardId = definition.RewardUnlockIds[rewardIndex];
                if (!ContainsString(cachedData.unlockedShopItems, rewardId))
                {
                    cachedData.unlockedShopItems.Add(rewardId);
                }
            }
        }
    }

    private static ShopUpgradeDefinition FindShopDefinition(string upgradeId)
    {
        for (int i = 0; i < ShopDefinitions.Count; i++)
        {
            if (ShopDefinitions[i].Id == upgradeId)
            {
                return ShopDefinitions[i];
            }
        }

        return null;
    }

    private static int GetStatValue(List<IntStatEntry> entries, string id)
    {
        if (entries == null)
        {
            return 0;
        }

        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i] != null && entries[i].id == id)
            {
                return entries[i].value;
            }
        }

        return 0;
    }

    private static void SetStatValue(List<IntStatEntry> entries, string id, int value)
    {
        if (entries == null)
        {
            return;
        }

        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i] != null && entries[i].id == id)
            {
                entries[i].value = value;
                return;
            }
        }

        entries.Add(new IntStatEntry { id = id, value = value });
    }

    private static bool ContainsString(List<string> entries, string value)
    {
        if (entries == null)
        {
            return false;
        }

        for (int i = 0; i < entries.Count; i++)
        {
            if (entries[i] == value)
            {
                return true;
            }
        }

        return false;
    }
}
