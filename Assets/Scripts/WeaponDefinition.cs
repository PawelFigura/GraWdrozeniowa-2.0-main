using UnityEngine;

public enum WeaponBehavior
{
    AimedBurst,   // salwa w stronę najbliższego wroga (łuk, drill)
    RadialBurst,  // pociski dookoła gracza
    AuraPulse     // impuls obrażeń wokół gracza
}

/// <summary>Statystyki broni policzone dla konkretnego poziomu (bez mnożników gracza).</summary>
public struct WeaponLevelStats
{
    public float damage;
    public float cooldown;
    public int projectiles;
    public int pierce;
    public float speed;
    public float size;
    public float lifetime;
    public float area;
}

[CreateAssetMenu(fileName = "Weapon_New", menuName = "Survivors/Weapon Definition")]
public class WeaponDefinition : ScriptableObject
{
    [System.Serializable]
    public struct Milestone
    {
        public int level;
        public int extraProjectiles;
    }

    [Header("Identity")]
    [SerializeField] private WeaponType id;
    [SerializeField] private string displayName = "New Weapon";
    [SerializeField, TextArea] private string description = "";
    [SerializeField] private Sprite icon;
    [SerializeField] private Sprite projectileSprite;
    [SerializeField, Min(1)] private int maxLevel = 5;
    [SerializeField] private WeaponBehavior behavior = WeaponBehavior.AimedBurst;
    [SerializeField] private Color tint = Color.white;
    [SerializeField] private bool usesProjectileCountBonus = true;

    [Header("Base (level 1)")]
    [SerializeField] private float baseDamage = 2f;
    [SerializeField] private float baseCooldown = 1f;
    [SerializeField] private float minCooldown = 0.2f;
    [SerializeField, Min(1)] private int baseProjectiles = 1;
    [SerializeField] private int basePierce;
    [SerializeField] private float projectileSpeed = 14f;
    [SerializeField] private float projectileSize = 0.4f;
    [SerializeField] private float projectileLifetime = 2f;
    [SerializeField] private float baseArea = 2f;

    [Header("Per level")]
    [SerializeField] private float damagePerLevel = 0.7f;
    [SerializeField] private float cooldownPerLevel = -0.05f;
    [SerializeField] private int projectilesPerLevel;
    [Tooltip("+1 pierce co N poziomów (0 = wyłączone)")]
    [SerializeField, Min(0)] private int pierceEveryLevels;
    [SerializeField] private float areaPerLevel;
    [SerializeField] private Milestone[] milestones;

    public WeaponType Id => id;
    public string DisplayName => string.IsNullOrEmpty(displayName) ? id.ToString() : displayName;
    public string Description => description;
    public Sprite Icon => icon;
    public int MaxLevel => Mathf.Max(1, maxLevel);
    public WeaponBehavior Behavior => behavior;
    public Color Tint => tint;
    public Sprite ProjectileSprite => projectileSprite;

    public bool UsesProjectileCountBonus => usesProjectileCountBonus;
    public float MinCooldown => minCooldown;

    public WeaponLevelStats Evaluate(int level)
    {
        int clamped = Mathf.Clamp(level, 1, MaxLevel);
        int steps = clamped - 1;

        int projectiles = baseProjectiles + projectilesPerLevel * steps;
        if (milestones != null)
        {
            for (int i = 0; i < milestones.Length; i++)
            {
                if (clamped >= milestones[i].level)
                {
                    projectiles += milestones[i].extraProjectiles;
                }
            }
        }

        return new WeaponLevelStats
        {
            damage = Mathf.Max(0.1f, baseDamage + damagePerLevel * steps),
            cooldown = Mathf.Max(0.05f, baseCooldown + cooldownPerLevel * steps),
            projectiles = Mathf.Max(1, projectiles),
            pierce = basePierce + (pierceEveryLevels > 0 ? clamped / pierceEveryLevels : 0),
            speed = projectileSpeed,
            size = projectileSize,
            lifetime = projectileLifetime,
            area = baseArea + areaPerLevel * steps
        };
    }

    private void OnValidate()
    {
        maxLevel = Mathf.Max(1, maxLevel);
        baseProjectiles = Mathf.Max(1, baseProjectiles);
        minCooldown = Mathf.Max(0.05f, minCooldown);
    }

    /// <summary>Wartości 1:1 z poprzednich hardkodów. Używane jako fallback i do generowania assetów.</summary>
    public static WeaponDefinition CreateDefault(WeaponType type)
    {
        WeaponDefinition d = CreateInstance<WeaponDefinition>();
        d.id = type;
        d.name = "Weapon_" + type;

        switch (type)
        {
            case WeaponType.Bow:
                d.displayName = "Hunter Bow";
                d.description = "fast auto-shot toward nearest enemy";
                d.maxLevel = 6;
                d.behavior = WeaponBehavior.AimedBurst;
                d.tint = Color.white;
                d.usesProjectileCountBonus = true;
                d.baseDamage = 2f; d.damagePerLevel = 0.7f;
                d.baseCooldown = 0.6f; d.cooldownPerLevel = -0.02f; d.minCooldown = 0.24f;
                d.baseProjectiles = 1; d.projectilesPerLevel = 0;
                d.milestones = new[] { new Milestone { level = 3, extraProjectiles = 1 }, new Milestone { level = 5, extraProjectiles = 1 } };
                d.basePierce = 0; d.pierceEveryLevels = 0;
                d.projectileSpeed = 13.5f; d.projectileSize = 0.45f; d.projectileLifetime = 2f;
                break;

            case WeaponType.ArcBurst:
                d.displayName = "Arc Burst";
                d.description = "fires a radial burst around the player";
                d.maxLevel = 5;
                d.behavior = WeaponBehavior.RadialBurst;
                d.tint = new Color(0.4f, 0.95f, 1f, 1f);
                d.usesProjectileCountBonus = true;
                d.baseDamage = 3.25f; d.damagePerLevel = 0.85f;
                d.baseCooldown = 2.28f; d.cooldownPerLevel = -0.12f; d.minCooldown = 0.7f;
                d.baseProjectiles = 8; d.projectilesPerLevel = 2;
                d.milestones = new Milestone[0];
                d.basePierce = 0; d.pierceEveryLevels = 0;
                d.projectileSpeed = 12.5f; d.projectileSize = 0.33f; d.projectileLifetime = 1.2f;
                break;

            case WeaponType.PierceShot:
                d.displayName = "Drill Shot";
                d.description = "heavy piercing shot through aligned enemies";
                d.maxLevel = 5;
                d.behavior = WeaponBehavior.AimedBurst;
                d.tint = new Color(1f, 0.86f, 0.35f, 1f);
                d.usesProjectileCountBonus = false;
                d.baseDamage = 5.5f; d.damagePerLevel = 1.3f;
                d.baseCooldown = 1.95f; d.cooldownPerLevel = -0.1f; d.minCooldown = 1.1f;
                d.baseProjectiles = 1; d.projectilesPerLevel = 0;
                d.milestones = new[] { new Milestone { level = 3, extraProjectiles = 1 }, new Milestone { level = 5, extraProjectiles = 1 } };
                d.basePierce = 2; d.pierceEveryLevels = 2;
                d.projectileSpeed = 22f; d.projectileSize = 0.38f; d.projectileLifetime = 2.7f;
                break;

            case WeaponType.AuraPulse:
                d.displayName = "Aura Pulse";
                d.description = "pulse damage around the player";
                d.maxLevel = 5;
                d.behavior = WeaponBehavior.AuraPulse;
                d.tint = new Color(0.35f, 0.95f, 0.75f, 0.4f);
                d.usesProjectileCountBonus = false;
                d.baseDamage = 2.8f; d.damagePerLevel = 0.8f;
                d.baseCooldown = 2.96f; d.cooldownPerLevel = -0.14f; d.minCooldown = 1.2f;
                d.baseArea = 2.2f; d.areaPerLevel = 0.4f;
                d.milestones = new Milestone[0];
                break;

            default:
                d.displayName = type.ToString();
                d.description = "weapon upgrade";
                d.milestones = new Milestone[0];
                break;
        }

        return d;
    }
}