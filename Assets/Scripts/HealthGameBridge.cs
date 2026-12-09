using UnityEngine;

internal static class HealthGameBridge
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init()
    {
        Health.AnyDied -= HandleDied;
        Health.AnyHealthChanged -= HandleHealthChanged;
        Health.AnyDied += HandleDied;
        Health.AnyHealthChanged += HandleHealthChanged;
    }

    private static void HandleDied(Health health)
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || health == null)
        {
            return;
        }

        if (health.IsPlayer)
        {
            gm.HandlePlayerDeath();
        }
        else
        {
            gm.HandleEnemyDeath(health.transform.position, health.ExperienceReward, health.DropsChestOnDeath, health.EnemyRank);
        }
    }

    private static void HandleHealthChanged(Health health, int current, int max)
    {
        if (health == null || !health.IsPlayer)
        {
            return;
        }

        GameManager gm = GameManager.Instance;
        if (gm != null)
        {
            gm.NotifyPlayerHealthChanged(current, max);
        }
    }
}