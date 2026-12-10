using System;
using System.Collections.Generic;
using UnityEngine;

public class Health : MonoBehaviour
{
    // ---------- Statyczny cache Collider2D -> Health ----------
    private static readonly Dictionary<EntityId, Health> colliderCache = new Dictionary<EntityId, Health>(256);

    /// <summary>Globalne zdarzenia (np. dla mostka do GameManagera, UI, floating damage, SFX).</summary>
    public static event Action<Health, int, bool> AnyDamaged;   // (health, amount, isCrit)
    public static event Action<Health, int> AnyHealed;          // (health, amount)
    public static event Action<Health> AnyDied;
    public static event Action<Health, int, int> AnyHealthChanged; // (health, current, max)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        colliderCache.Clear();
        AnyDamaged = null;
        AnyHealed = null;
        AnyDied = null;
        AnyHealthChanged = null;
    }

    public static bool TryGetFromCollider(Collider2D col, out Health health)
    {
        health = null;
        if (col == null)
        {
            return false;
        }

        EntityId id = col.GetEntityId();
        if (colliderCache.TryGetValue(id, out health) && health != null)
        {
            return true;
        }

        health = col.GetComponentInParent<Health>();
        if (health != null)
        {
            colliderCache[id] = health;
            return true;
        }

        colliderCache.Remove(id);
        return false;
    }

    // ---------- Dane (nazwy pól zachowane, więc prefaby się nie zepsują) ----------
    [SerializeField] private int maxHp = 5;
    [SerializeField] private int currentHp;
    [SerializeField, Min(0f)] private float playerHitGraceSeconds;

    [Header("Enemy Rewards")]
    [SerializeField] private int experienceReward = 1;
    [SerializeField] private bool dropsChestOnDeath;
    [SerializeField] private bool elite;
    [SerializeField] private EnemyRank enemyRank = EnemyRank.Normal;

    [Header("Death")]
    [SerializeField] private bool destroyOnDeath = true;

    [Header("UI Elements")]
    [SerializeField] private UnityEngine.UI.Slider healthBar;

    // ---------- Zdarzenia instancji ----------
    public event Action<Health, int, bool> OnDamaged;      // (health, amount, isCrit)
    public event Action<Health, int> OnHealed;             // (health, amount)
    public event Action<Health> OnDied;
    public event Action<Health, int, int> OnHealthChanged; // (health, current, max)

    public int CurrentHp => currentHp;
    public int MaxHp => maxHp;
    public float NormalizedHp => maxHp <= 0 ? 0f : (float)currentHp / maxHp;
    public bool IsElite => elite;
    public bool IsDead => isDead;
    public bool IsPlayer => isPlayer;
    public int ExperienceReward => experienceReward;
    public bool DropsChestOnDeath => dropsChestOnDeath;
    public EnemyRank EnemyRank => enemyRank;

    private Collider2D[] colliders;
    private bool isPlayer;
    private bool isDead;
    private float nextPlayerHitTime;

    private void Awake()
    {
        isPlayer = CompareTag("Player");
        colliders = GetComponentsInChildren<Collider2D>(true);

        if (currentHp <= 0)
        {
            currentHp = maxHp;
        }
    }

    private void OnEnable()
    {
        if (isDead)
        {
            // ponowne użycie z puli
            ResetHealth();
        }

        if (colliders == null)
        {
            return;
        }

        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] != null)
            {
                colliderCache[colliders[i].GetEntityId()] = this;
            }
        }
    }

    private void OnDisable()
    {
        if (colliders == null)
        {
            return;
        }

        for (int i = 0; i < colliders.Length; i++)
        {
            if (colliders[i] != null)
            {
                colliderCache.Remove(colliders[i].GetEntityId());
            }
        }
    }

    private void Start()
    {
        if (healthBar == null && !isPlayer)
        {
            healthBar = GetComponentInChildren<UnityEngine.UI.Slider>();
        }

        if (!isPlayer && healthBar != null)
        {
            healthBar.gameObject.SetActive(false);
            healthBar = null;
        }

        UpdateHealthBar();
        RaiseHealthChanged();
    }

    public void TakeDamage(int damage)
    {
        TakeDamage(damage, false);
    }

    public void TakeDamage(int damage, bool isCrit)
    {
        TryTakeDamage(damage, isCrit);
    }

    public bool TryTakeDamage(int damage, bool isCrit = false)
    {
        if (isDead || damage <= 0 || currentHp <= 0 || (isPlayer && Time.time < nextPlayerHitTime))
        {
            return false;
        }

        if (isPlayer)
        {
            nextPlayerHitTime = Time.time + playerHitGraceSeconds;
        }

        currentHp = Mathf.Max(0, currentHp - damage);
        UpdateHealthBar();

        OnDamaged?.Invoke(this, damage, isCrit);
        AnyDamaged?.Invoke(this, damage, isCrit);
        RaiseHealthChanged();

        if (currentHp <= 0)
        {
            Die();
        }

        return true;
    }

    public void SetMaxHp(int newMaxHp, int healAmount = 0)
    {
        maxHp = Mathf.Max(1, newMaxHp);
        currentHp = Mathf.Clamp(currentHp + healAmount, 0, maxHp);
        UpdateHealthBar();
        RaiseHealthChanged();
    }

    public void Heal(int amount)
    {
        if (isDead || amount <= 0 || currentHp <= 0)
        {
            return;
        }

        int before = currentHp;
        currentHp = Mathf.Clamp(currentHp + amount, 0, maxHp);
        int healed = currentHp - before;
        UpdateHealthBar();

        if (healed > 0)
        {
            OnHealed?.Invoke(this, healed);
            AnyHealed?.Invoke(this, healed);
        }

        RaiseHealthChanged();
    }

    public void ConfigureEnemy(int newMaxHp, int xpReward, bool shouldDropChest, EnemyRank rank)
    {
        maxHp = Mathf.Max(1, newMaxHp);
        currentHp = maxHp;
        isDead = false;
        experienceReward = Mathf.Max(1, xpReward);
        dropsChestOnDeath = shouldDropChest;
        enemyRank = rank;
        elite = rank != EnemyRank.Normal;
        UpdateHealthBar();
        RaiseHealthChanged();
    }

    public void ResetHealth()
    {
        isDead = false;
        currentHp = maxHp;
        UpdateHealthBar();
        RaiseHealthChanged();
    }

    private void Die()
    {
        if (isDead)
        {
            return;
        }

        isDead = true;

        OnDied?.Invoke(this);
        AnyDied?.Invoke(this);

        if (!isPlayer && destroyOnDeath)
        {
            ObjectPool.Despawn(gameObject); // nie-poolowane obiekty są zwyczajnie niszczone
        }
    }

    private void RaiseHealthChanged()
    {
        OnHealthChanged?.Invoke(this, currentHp, maxHp);
        AnyHealthChanged?.Invoke(this, currentHp, maxHp);
    }

    private void UpdateHealthBar()
    {
        if (healthBar != null)
        {
            healthBar.maxValue = maxHp;
            healthBar.value = currentHp;
        }
    }
}
