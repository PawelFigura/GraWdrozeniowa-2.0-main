using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

[DisallowMultipleComponent]
public class PlayerArsenal : MonoBehaviour
{
    private const float NoTargetRetryDelay = 0.1f;
    private const float PulseRingOuterRadius = 0.84f; // promień pierścienia w sprite'cie przy scale 1

    private static Sprite pulseSprite;
    private static readonly Dictionary<WeaponType, WeaponDefinition> Registry = new Dictionary<WeaponType, WeaponDefinition>();
    public const string EvolvedBowName = "Splitwood Bow";

    /// <summary>(broń, pozycja, kierunek) - pod muzzle flash, SFX, shake.</summary>
    public static event System.Action<WeaponType, Vector2, Vector2> WeaponFired;
    public event System.Action WeaponsChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Registry.Clear();
        WeaponFired = null;
        pulseSprite = null;
    }

    private class WeaponState
    {
        public WeaponType Type;
        public WeaponDefinition Def;
        public int Level;
        public float Cooldown;
        public bool Evolved;
    }

    [Header("Definitions")]
    [SerializeField] private WeaponDefinition[] definitions;

    [Header("Projectiles")]
    [SerializeField] private GameObject bulletPrefab;
    [SerializeField] private int prewarmBullets = 64;
    [SerializeField] private float spawnOffsetDistance = 0.9f;
    [SerializeField] private float spreadAngleStep = 10f;
    [SerializeField] private float orbitPulseVisualDuration = 0.16f;

    [Header("Targeting")]
    [SerializeField] private float autoAimRange = 20f;
    [SerializeField] private LayerMask enemyLayers = ~0;

    private readonly Collider2D[] aimHits = new Collider2D[64];
    private readonly Collider2D[] auraHits = new Collider2D[128];
    private readonly HashSet<Health> auraVictims = new HashSet<Health>();
    private readonly Dictionary<WeaponType, WeaponState> weapons = new Dictionary<WeaponType, WeaponState>();
    private readonly List<WeaponType> weaponOrder = new List<WeaponType>();

    private ContactFilter2D contactFilter;
    private Collider2D playerCollider;
    private PlayerMovement playerMovement;
    private PlayerStatsRuntime playerStats;
    private Camera mainCamera;

    private Transform cachedTarget;
    private int cachedTargetFrame = -1;

    private SpriteRenderer pulseRenderer;
    private float pulseTimeLeft;
    private float pulseRadius;
    private Color pulseColor;

    public int WeaponCount => weaponOrder.Count;

    // ---------- Unity ----------

    private void Awake()
    {
        playerMovement = GetComponent<PlayerMovement>();
        playerStats = GetComponent<PlayerStatsRuntime>();
        if (playerStats == null)
        {
            playerStats = gameObject.AddComponent<PlayerStatsRuntime>();
        }

        playerCollider = GetComponent<Collider2D>();

        if (playerMovement != null && bulletPrefab == null)
        {
            bulletPrefab = playerMovement.bulletPrefab;
        }

        contactFilter = new ContactFilter2D { useTriggers = true };
        contactFilter.SetLayerMask(enemyLayers);

        RegisterDefinitions();
        EnsureStarterWeapon();
    }

    private void Start()
    {
        // Prewarm w Start, bo ObjectPool czyści pule na sceneLoaded (po Awake).
        if (bulletPrefab != null && prewarmBullets > 0)
        {
            ObjectPool.Prewarm(bulletPrefab, prewarmBullets);
        }
    }

    private void OnDisable()
    {
        if (pulseRenderer != null)
        {
            pulseRenderer.enabled = false;
        }
    }

    private void OnDestroy()
    {
        if (pulseRenderer != null)
        {
            Destroy(pulseRenderer.gameObject);
        }
    }

    private void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.IsOverlayOpen)
        {
            return;
        }

        if (playerStats == null)
        {
            playerStats = GetComponent<PlayerStatsRuntime>();
            if (playerStats == null)
            {
                return;
            }
        }

        float deltaTime = Time.deltaTime;
        UpdatePulseVisual(deltaTime);

        for (int i = 0; i < weaponOrder.Count; i++)
        {
            WeaponState state = weapons[weaponOrder[i]];
            state.Cooldown -= deltaTime;
            if (state.Cooldown > 0f)
            {
                continue;
            }

            switch (state.Def.Behavior)
            {
                case WeaponBehavior.AimedBurst:
                    FireAimed(state);
                    break;
                case WeaponBehavior.RadialBurst:
                    FireRadial(state);
                    break;
                case WeaponBehavior.AuraPulse:
                    FireAura(state);
                    break;
            }
        }
    }

    // ---------- API (zgodne z GameManager) ----------

    public bool HasWeapon(WeaponType weapon)
    {
        return weapons.ContainsKey(weapon);
    }

    public int GetWeaponLevel(WeaponType weapon)
    {
        return weapons.TryGetValue(weapon, out WeaponState state) ? state.Level : 0;
    }

    public bool CanOfferWeapon(WeaponType weapon)
    {
        return !HasWeapon(weapon) && playerStats != null && WeaponCount < playerStats.MaxWeaponSlots;
    }

    public bool CanUpgradeWeapon(WeaponType weapon)
    {
        return HasWeapon(weapon) && GetWeaponLevel(weapon) < GetMaxLevel(weapon);
    }

    public bool CanEvolveBow => CanEvolve(WeaponType.Bow);

    public static PassiveType EvolutionPassive(WeaponType weapon) => weapon switch
    {
        WeaponType.Bow => PassiveType.HeavyDraw,
        WeaponType.ArcBurst => PassiveType.QuickHands,
        WeaponType.PierceShot => PassiveType.PowerCore,
        _ => PassiveType.HollowHeart
    };

    public static string EvolutionName(WeaponType weapon) => weapon switch
    {
        WeaponType.Bow => EvolvedBowName,
        WeaponType.ArcBurst => "Storm Quiver",
        WeaponType.PierceShot => "Gravebreaker",
        _ => "Soul Sanctuary"
    };

    public static string EvolutionDescription(WeaponType weapon) => weapon switch
    {
        WeaponType.Bow => "+1 arrow. +1 pierce.",
        WeaponType.ArcBurst => "+6 radial bolts. +1 pierce. +20% damage.",
        WeaponType.PierceShot => "+4 pierce. +50% damage. +20% shot size.",
        _ => "+35% radius. +50% damage. 20% shorter cooldown."
    };

    public bool CanEvolve(WeaponType weapon) =>
        playerStats != null && playerStats.GetPassiveRank(EvolutionPassive(weapon)) >= 2 &&
        weapons.TryGetValue(weapon, out WeaponState state) &&
        state.Level >= state.Def.MaxLevel && !state.Evolved;

    public bool IsEvolved(WeaponType weapon) =>
        weapons.TryGetValue(weapon, out WeaponState state) && state.Evolved;

    public bool EvolveWeapon(WeaponType weapon)
    {
        if (!CanEvolve(weapon)) return false;
        weapons[weapon].Evolved = true;
        WeaponsChanged?.Invoke();
        return true;
    }

    public void EvolveBow() => EvolveWeapon(WeaponType.Bow);

    public string GetEquippedDisplayName(WeaponType weapon) =>
        IsEvolved(weapon) ? EvolutionName(weapon) : GetDisplayName(weapon);

    public WeaponLevelStats GetEquippedStats(WeaponType weapon)
    {
        if (!weapons.TryGetValue(weapon, out WeaponState state)) return default;
        WeaponLevelStats stats = state.Def.Evaluate(state.Level);
        if (!state.Evolved) return stats;
        switch (weapon)
        {
            case WeaponType.Bow:
                stats.projectiles++;
                stats.pierce++;
                break;
            case WeaponType.ArcBurst:
                stats.projectiles += 6;
                stats.pierce++;
                stats.damage *= 1.2f;
                break;
            case WeaponType.PierceShot:
                stats.pierce += 4;
                stats.damage *= 1.5f;
                stats.size *= 1.2f;
                break;
            case WeaponType.AuraPulse:
                stats.area *= 1.35f;
                stats.damage *= 1.5f;
                stats.cooldown *= 0.8f;
                break;
        }
        return stats;
    }

    public bool AddOrUpgradeWeapon(WeaponType weapon, int levels = 1)
    {
        if (!weapons.TryGetValue(weapon, out WeaponState state))
        {
            if (playerStats == null || WeaponCount >= playerStats.MaxWeaponSlots)
            {
                return false;
            }

            state = new WeaponState
            {
                Type = weapon,
                Def = GetDefinition(weapon),
                Level = 0,
                Cooldown = 0f
            };
            weapons[weapon] = state;
            weaponOrder.Add(weapon);
        }

        state.Level = Mathf.Clamp(state.Level + Mathf.Max(1, levels), 1, GetMaxLevel(weapon));
        WeaponsChanged?.Invoke();
        return true;
    }

    public IReadOnlyList<WeaponType> GetWeaponOrder()
    {
        return weaponOrder;
    }

    public static WeaponDefinition GetDefinition(WeaponType type)
    {
        if (Registry.TryGetValue(type, out WeaponDefinition def) && def != null)
        {
            return def;
        }

        def = WeaponDefinition.CreateDefault(type);
        def.hideFlags = HideFlags.HideAndDontSave;
        Registry[type] = def;
        return def;
    }

    public static string GetDisplayName(WeaponType weapon)
    {
        return GetDefinition(weapon).DisplayName;
    }

    public static string GetDescription(WeaponType weapon)
    {
        return GetDefinition(weapon).Description;
    }

    public static int GetMaxLevel(WeaponType weapon)
    {
        return GetDefinition(weapon).MaxLevel;
    }

    // ---------- Setup ----------

    private void RegisterDefinitions()
    {
        if (definitions == null)
        {
            return;
        }

        for (int i = 0; i < definitions.Length; i++)
        {
            if (definitions[i] != null)
            {
                Registry[definitions[i].Id] = definitions[i];
            }
        }
    }

    private void EnsureStarterWeapon()
    {
        if (!HasWeapon(WeaponType.Bow))
        {
            AddOrUpgradeWeapon(WeaponType.Bow, 1);
        }
    }

    // ---------- Zachowania broni ----------

    private void FireAimed(WeaponState state)
    {
        Vector2 direction = GetAimDirection();
        if (direction == Vector2.zero)
        {
            state.Cooldown = NoTargetRetryDelay;
            return;
        }

        WeaponDefinition def = state.Def;
        WeaponLevelStats s = GetEquippedStats(state.Type);

        int count = s.projectiles + (def.UsesProjectileCountBonus ? playerStats.ProjectileCountBonus : 0);

        state.Cooldown = GetCooldown(def, s);
        PlayShoot();

        ShootBurst(
            direction,
            count,
            s.damage * playerStats.DamageMultiplier,
            s.size * playerStats.ProjectileSizeMultiplier,
            s.speed,
            s.pierce,
            s.lifetime,
            def.Tint);

        WeaponFired?.Invoke(def.Id, transform.position, direction);
    }

    private void FireRadial(WeaponState state)
    {
        WeaponDefinition def = state.Def;
        WeaponLevelStats s = GetEquippedStats(state.Type);
        int count = Mathf.Max(1, s.projectiles + (def.UsesProjectileCountBonus ? playerStats.ProjectileCountBonus : 0));
        float damage = s.damage * playerStats.DamageMultiplier;
        float scale = s.size * playerStats.ProjectileSizeMultiplier;
        float angleStep = 360f / count;

        state.Cooldown = GetCooldown(def, s);
        PlayShoot();

        for (int i = 0; i < count; i++)
        {
            Vector2 direction = Quaternion.Euler(0f, 0f, i * angleStep) * Vector2.right;
            SpawnBullet(direction, damage, scale, s.speed, s.pierce, s.lifetime, def.Tint);
        }

        WeaponFired?.Invoke(def.Id, transform.position, Vector2.right);
    }

    private void FireAura(WeaponState state)
    {
        WeaponDefinition def = state.Def;
        WeaponLevelStats s = GetEquippedStats(state.Type);
        float radius = s.area * playerStats.AreaMultiplier;
        float damage = s.damage * playerStats.DamageMultiplier;

        state.Cooldown = GetCooldown(def, s);

        int hitCount = Physics2D.OverlapCircle(transform.position, radius, contactFilter, auraHits);
        auraVictims.Clear();
        bool dealtDamage = false;

        for (int i = 0; i < hitCount; i++)
        {
            Collider2D col = auraHits[i];
            auraHits[i] = null;

            if (col == null || !col.CompareTag("Enemy"))
            {
                continue;
            }

            if (!Health.TryGetFromCollider(col, out Health health) || health.IsDead || !auraVictims.Add(health))
            {
                continue;
            }

            health.TakeDamage(RollDamage(damage));
            dealtDamage = true;
        }

        if (dealtDamage)
        {
            ShowPulse(radius, def.Tint);
            WeaponFired?.Invoke(def.Id, transform.position, Vector2.zero);
        }
    }

    private float GetCooldown(WeaponDefinition def, WeaponLevelStats stats)
    {
        return Mathf.Max(def.MinCooldown, stats.cooldown * playerStats.CooldownMultiplier);
    }

    private void PlayShoot()
    {
        if (playerMovement != null)
        {
            playerMovement.PlayShootAnimation();
        }
    }

    /// <summary>Losowe zaokrąglanie: 2.3 dmg = 2 lub 3 (30%). Małe bonusy % są odczuwalne średnio.</summary>
    private static int RollDamage(float value)
    {
        int whole = Mathf.FloorToInt(value);
        if (Random.value < value - whole)
        {
            whole++;
        }

        return Mathf.Max(1, whole);
    }

    // ---------- Pociski ----------

    private void ShootBurst(Vector2 centerDirection, int projectileCount, float damage, float scale, float speed, int pierce, float lifetime, Color color)
    {
        float centerOffset = (projectileCount - 1) * 0.5f;
        for (int i = 0; i < projectileCount; i++)
        {
            float angleOffset = (i - centerOffset) * spreadAngleStep;
            Vector2 direction = Quaternion.Euler(0f, 0f, angleOffset) * centerDirection;
            SpawnBullet(direction.normalized, damage, scale, speed, pierce, lifetime, color);
        }
    }

    private void SpawnBullet(Vector2 direction, float damage, float scale, float speed, int pierce, float lifetime, Color color)
    {
        if (bulletPrefab == null)
        {
            return;
        }

        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        Vector3 spawnPosition = transform.position + (Vector3)(direction * spawnOffsetDistance);
        spawnPosition.z = 0f;

        GameObject projectile = ObjectPool.Spawn(bulletPrefab, spawnPosition, Quaternion.Euler(0f, 0f, angle));
        if (projectile == null)
        {
            return;
        }

        if (playerCollider != null)
        {
            Collider2D projectileCollider = projectile.GetComponent<Collider2D>();
            if (projectileCollider != null)
            {
                Physics2D.IgnoreCollision(projectileCollider, playerCollider);
            }
        }

        Bullet bullet = projectile.GetComponent<Bullet>();
        if (bullet != null)
        {
            bullet.Configure(RollDamage(damage), scale, speed, pierce, lifetime, color);
            bullet.SetDirection(direction);
        }
    }

    // ---------- Celowanie ----------

    private Vector2 GetAimDirection()
    {
        if (cachedTargetFrame != Time.frameCount)
        {
            cachedTarget = FindNearestEnemy();
            cachedTargetFrame = Time.frameCount;
        }

        if (cachedTarget == null)
        {
            return Vector2.zero;
        }

        Vector2 aimDirection = ((Vector2)cachedTarget.position - (Vector2)transform.position).normalized;
        if (playerMovement != null)
        {
            playerMovement.SetFacingDirection(aimDirection);
        }

        return aimDirection;
    }

    private Transform FindNearestEnemy()
    {
        Transform closestEnemy = null;
        float closestDistance = autoAimRange * autoAimRange;
        int hitCount = Physics2D.OverlapCircle(transform.position, autoAimRange, contactFilter, aimHits);

        for (int i = 0; i < hitCount; i++)
        {
            Collider2D hit = aimHits[i];
            aimHits[i] = null;

            if (hit == null || !hit.CompareTag("Enemy"))
            {
                continue;
            }

            if (!Health.TryGetFromCollider(hit, out Health health) || health.IsDead)
            {
                continue;
            }

            Vector3 enemyPosition = health.transform.position;
            if (!IsInsideCameraView(enemyPosition))
            {
                continue;
            }

            float sqrDistance = ((Vector2)enemyPosition - (Vector2)transform.position).sqrMagnitude;
            if (sqrDistance >= closestDistance)
            {
                continue;
            }

            closestDistance = sqrDistance;
            closestEnemy = health.transform;
        }

        return closestEnemy;
    }

    private bool IsInsideCameraView(Vector3 worldPosition)
    {
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }

        if (mainCamera == null)
        {
            return true;
        }

        Vector3 viewportPoint = mainCamera.WorldToViewportPoint(worldPosition);
        return viewportPoint.z > 0f
            && viewportPoint.x >= 0.02f && viewportPoint.x <= 0.98f
            && viewportPoint.y >= 0.02f && viewportPoint.y <= 0.98f;
    }

    // ---------- Wizualizacja pulsu (jeden obiekt, wielokrotnego użytku) ----------

    private void ShowPulse(float radius, Color tint)
    {
        if (pulseRenderer == null)
        {
            GameObject go = new GameObject("AuraPulseVisual");
            pulseRenderer = go.AddComponent<SpriteRenderer>();
            pulseRenderer.sprite = GetPulseSprite();
            pulseRenderer.sortingOrder = 8;
        }

        pulseRadius = radius;
        pulseColor = tint;
        pulseTimeLeft = Mathf.Max(0.05f, orbitPulseVisualDuration);
        pulseRenderer.enabled = true;
        ApplyPulseVisual(0f);
    }

    private void UpdatePulseVisual(float deltaTime)
    {
        if (pulseRenderer == null || !pulseRenderer.enabled)
        {
            return;
        }

        pulseTimeLeft -= deltaTime;
        if (pulseTimeLeft <= 0f)
        {
            pulseRenderer.enabled = false;
            return;
        }

        float duration = Mathf.Max(0.05f, orbitPulseVisualDuration);
        ApplyPulseVisual(1f - pulseTimeLeft / duration);
    }

    private void ApplyPulseVisual(float t)
    {
        float eased = 1f - (1f - t) * (1f - t);
        float scale = Mathf.Lerp(0.7f, 1f, eased) * pulseRadius / PulseRingOuterRadius;

        pulseRenderer.transform.position = new Vector3(transform.position.x, transform.position.y, 0f);
        pulseRenderer.transform.localScale = new Vector3(scale, scale, 1f);

        Color c = pulseColor;
        c.a = pulseColor.a * (1f - t);
        pulseRenderer.color = c;
    }

    private static Sprite GetPulseSprite()
    {
        if (pulseSprite != null)
        {
            return pulseSprite;
        }

        const int size = 64;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Point;
        Color32[] pixels = new Color32[size * size];
        float center = (size - 1) * 0.5f;
        float outer = size * 0.42f;
        float inner = size * 0.3f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - center;
                float dy = y - center;
                float dist = dx * dx + dy * dy;
                bool ring = dist <= outer * outer && dist >= inner * inner;
                pixels[y * size + x] = ring ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();
        pulseSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 32f);
        return pulseSprite;
    }

#if UNITY_EDITOR
    [ContextMenu("Generate Default Weapon Assets")]
    private void GenerateDefaultWeaponAssets()
    {
        const string folder = "Assets/Data/Weapons";
        EnsureFolder("Assets/Data");
        EnsureFolder(folder);

        List<WeaponDefinition> list = new List<WeaponDefinition>();
        foreach (WeaponType type in System.Enum.GetValues(typeof(WeaponType)))
        {
            string path = folder + "/Weapon_" + type + ".asset";
            WeaponDefinition asset = AssetDatabase.LoadAssetAtPath<WeaponDefinition>(path);
            if (asset == null)
            {
                asset = WeaponDefinition.CreateDefault(type);
                AssetDatabase.CreateAsset(asset, path);
            }

            list.Add(asset);
        }

        definitions = list.ToArray();
        EditorUtility.SetDirty(this);
        AssetDatabase.SaveAssets();
        Debug.Log("Weapon definitions generated in " + folder);
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
        {
            return;
        }

        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }
#endif
}
