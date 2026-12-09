using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Cały juice walki w jednym miejscu: flash, knockback, damage numbers, odłamki, shake i hit-stop.
/// Nasłuchuje Health.AnyDamaged / AnyHealed / AnyDied oraz PlayerArsenal.WeaponFired.
/// Tworzy się sam w scenie z GameManagerem (lub dodaj ręcznie, żeby stroić wartości).
/// </summary>
[DisallowMultipleComponent]
public class CombatJuice : MonoBehaviour
{
    public static CombatJuice Instance { get; private set; }

    [Header("Skala efektów")]
    [Tooltip("Rozmiary i odległości efektów skalują się względem orthographicSize kamery / ta wartość.")]
    [SerializeField, Min(0.1f)] private float referenceOrthographicSize = 6f;

    [Header("Sortowanie (puste = najwyższy Sorting Layer)")]
    [SerializeField] private string sortingLayerName = "";
    [SerializeField] private int numberSortingOrder = 200;
    [SerializeField] private int particleSortingOrder = 100;

    [Header("Flash i punch")]
    [SerializeField] private bool hitFlashEnabled = true;
    [SerializeField] private Color enemyFlashColor = new Color(1f, 0.45f, 0.35f, 1f);
    [SerializeField, Min(0.01f)] private float enemyFlashDuration = 0.08f;
    [SerializeField] private Color playerFlashColor = new Color(1f, 0.3f, 0.3f, 1f);
    [SerializeField, Min(0.01f)] private float playerFlashDuration = 0.2f;
    [Tooltip("Opcjonalnie: materiał 'białego flasha' podmieniany na czas błysku.")]
    [SerializeField] private Material flashMaterial;
    [SerializeField, Range(0f, 0.5f)] private float enemyScalePunch = 0.15f;
    [SerializeField, Min(0.02f)] private float punchDuration = 0.12f;

    [Header("Knockback od trafień")]
    [SerializeField] private bool knockbackEnabled = true;
    [SerializeField, Min(0f)] private float hitKnockbackForce = 7f;
    [SerializeField, Min(0.02f)] private float hitKnockbackDuration = 0.12f;
    [SerializeField, Range(0f, 1f)] private float eliteKnockbackFactor = 0.5f;
    [SerializeField, Range(0f, 1f)] private float minibossKnockbackFactor = 0.2f;

    [Header("Pływające liczby")]
    [SerializeField] private bool damageNumbersEnabled = true;
    [SerializeField] private bool numberOutline = true;
    [SerializeField, Min(1f)] private float baseFontSize = 5f;
    [SerializeField, Min(0.1f)] private float numberLifetime = 0.65f;
    [SerializeField, Min(0f)] private float riseDistance = 1.3f;
    [SerializeField] private float enemyNumberHeight = 0.7f;
    [SerializeField] private float playerNumberHeight = 1.2f;
    [SerializeField, Range(4, 120)] private int maxActiveNumbers = 40;
    [SerializeField, Min(0f)] private float mergeWindow = 0.12f;
    [SerializeField, Min(1)] private int bigHitThreshold = 8;
    [SerializeField] private Color normalDamageColor = new Color(1f, 0.97f, 0.85f, 1f);
    [SerializeField] private Color bigHitColor = new Color(1f, 0.85f, 0.25f, 1f);
    [SerializeField] private Color critColor = new Color(1f, 0.5f, 0.15f, 1f);
    [SerializeField] private Color playerDamageColor = new Color(1f, 0.3f, 0.3f, 1f);
    [SerializeField] private Color healColor = new Color(0.4f, 1f, 0.5f, 1f);

    [Header("Camera shake (trauma 0-1, offset ~ trauma^2)")]
    [SerializeField] private bool screenShakeEnabled = true;
    [SerializeField, Min(0f)] private float maxShakeOffset = 0.7f;
    [SerializeField, Min(0.1f)] private float shakeDecayPerSecond = 1.6f;
    [SerializeField, Range(0f, 1f)] private float playerHitTrauma = 0.6f;
    [SerializeField, Range(0f, 1f)] private float eliteKillTrauma = 0.3f;
    [SerializeField, Range(0f, 1f)] private float minibossKillTrauma = 0.7f;
    [SerializeField, Range(0f, 1f)] private float lightFireTrauma = 0f;   // Bow
    [SerializeField, Range(0f, 1f)] private float heavyFireTrauma = 0.3f; // pozostałe bronie

    [Header("Hit-stop (z bezpiecznikami)")]
    [SerializeField] private bool hitStopEnabled = true;
    [SerializeField, Range(0f, 0.3f)] private float hitStopTimeScale = 0.05f;
    [SerializeField, Min(0f)] private float playerHitStop = 0.05f;
    [SerializeField, Min(0f)] private float eliteKillHitStop = 0.04f;
    [SerializeField, Min(0f)] private float minibossKillHitStop = 0.08f;
    [SerializeField, Min(0.01f)] private float maxHitStopDuration = 0.1f;
    [SerializeField, Min(0f)] private float hitStopCooldown = 0.3f;

    [Header("Cząsteczki (odłamki / iskry)")]
    [SerializeField] private bool particlesEnabled = true;
    [SerializeField, Range(16, 400)] private int maxShards = 160;
    [SerializeField, Min(0f)] private float shardDrag = 4f;
    [SerializeField, Range(0, 8)] private int hitSparks = 2;
    [SerializeField, Range(0, 20)] private int deathShardsNormal = 6;
    [SerializeField, Range(0, 8)] private int muzzleShards = 3;
    [SerializeField, Range(0, 16)] private int radialShards = 8;
    [SerializeField] private Color sparkColor = new Color(1f, 0.95f, 0.7f, 1f);

    // ---------- Stan ----------

    private struct Shard
    {
        public SpriteRenderer renderer;
        public Vector2 velocity;
        public float life;
        public float maxLife;
        public float startScale;
        public Color color;
        public bool active;
    }

    private static Sprite shardSprite;

    private Transform fxRoot;
    private Transform player;
    private Camera mainCamera;
    private float fxScale = 1f;
    private int sortingLayerId;

    private Shard[] shards;
    private readonly Stack<int> freeShards = new Stack<int>();
    private int activeShardCount;

    private readonly Stack<DamageNumber> freeNumbers = new Stack<DamageNumber>();
    private readonly List<DamageNumber> activeNumbers = new List<DamageNumber>();
    private readonly Dictionary<int, DamageNumber> numberByTarget = new Dictionary<int, DamageNumber>();

    private bool hitStopActive;
    private float hitStopEndTime;
    private float nextHitStopAllowed;

    // ---------- Bootstrap ----------

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Instance = null;
        shardSprite = null;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (Instance != null || GameManager.Instance == null)
        {
            return;
        }

        new GameObject("CombatJuice").AddComponent<CombatJuice>();
    }

    // ---------- Unity ----------

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        fxRoot = new GameObject("[CombatJuiceFX]").transform;
        fxRoot.position = Vector3.zero;

        ResolveSortingLayer();
        ApplyShakeSettings();
        BuildShardPool();
    }

    private void OnValidate()
    {
        ApplyShakeSettings();
    }

    private void OnEnable()
    {
        if (Instance != this)
        {
            return;
        }

        Health.AnyDamaged += OnAnyDamaged;
        Health.AnyHealed += OnAnyHealed;
        Health.AnyDied += OnAnyDied;
        PlayerArsenal.WeaponFired += OnWeaponFired;
    }

    private void OnDisable()
    {
        if (Instance != this)
        {
            return;
        }

        Health.AnyDamaged -= OnAnyDamaged;
        Health.AnyHealed -= OnAnyHealed;
        Health.AnyDied -= OnAnyDied;
        PlayerArsenal.WeaponFired -= OnWeaponFired;

        if (hitStopActive)
        {
            EndHitStop();
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
            if (fxRoot != null)
            {
                Destroy(fxRoot.gameObject);
            }
        }
    }

    private void Update()
    {
        UpdateFxScale();

        float dt = Time.timeScale > 0f ? Time.unscaledDeltaTime : 0f;
        UpdateShards(dt);
        UpdateHitStop();
    }

    // ---------- Ustawienia ----------

    private void ApplyShakeSettings()
    {
        CameraShake.Enabled = screenShakeEnabled;
        CameraShake.MaxOffset = maxShakeOffset;
        CameraShake.DecayPerSecond = shakeDecayPerSecond;
    }

    private void ResolveSortingLayer()
    {
        sortingLayerId = 0;

        if (!string.IsNullOrEmpty(sortingLayerName))
        {
            int id = SortingLayer.NameToID(sortingLayerName);
            if (SortingLayer.IsValid(id))
            {
                sortingLayerId = id;
                return;
            }
        }

        SortingLayer[] layers = SortingLayer.layers;
        sortingLayerId = layers.Length > 0 ? layers[layers.Length - 1].id : 0;
    }

    private void UpdateFxScale()
    {
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }

        float scale = 1f;
        if (mainCamera != null && mainCamera.orthographic)
        {
            scale = mainCamera.orthographicSize / Mathf.Max(0.1f, referenceOrthographicSize);
        }

        fxScale = Mathf.Clamp(scale, 0.25f, 5f);
        CameraShake.ScaleMultiplier = fxScale;
    }

    private Transform GetPlayer()
    {
        if (player == null)
        {
            GameObject go = GameObject.FindGameObjectWithTag("Player");
            if (go != null)
            {
                player = go.transform;
            }
        }

        return player;
    }

    // ---------- Zdarzenia ----------

    private void OnAnyDamaged(Health health, int amount, bool isCrit)
    {
        if (health == null || amount <= 0)
        {
            return;
        }

        bool lethal = health.CurrentHp <= 0;
        Vector2 hitPosition = health.transform.position;

        if (health.IsPlayer)
        {
            ShowNumber(health, amount, playerDamageColor, 1.3f, false);
            CameraShake.AddTrauma(playerHitTrauma);

            if (lethal)
            {
                return; // game over: bez flasha i hit-stopu
            }

            PlayFlash(health, playerFlashColor, playerFlashDuration, 0f);
            RequestHitStop(playerHitStop);
            SpawnShards(hitPosition, playerDamageColor, 6, 6f, 0.16f, 0.3f, false, Vector2.zero, 0f);
            return;
        }

        float sizeMul = 1f;
        Color color = normalDamageColor;
        if (isCrit)
        {
            color = critColor;
            sizeMul = 1.45f;
        }
        else if (amount >= bigHitThreshold)
        {
            color = bigHitColor;
            sizeMul = 1.25f;
        }

        ShowNumber(health, amount, color, sizeMul, false);

        if (lethal)
        {
            return; // reszta w OnAnyDied
        }

        PlayFlash(health, enemyFlashColor, enemyFlashDuration, enemyScalePunch);
        ApplyKnockback(health);

        Transform p = GetPlayer();
        Vector2 away = p != null ? hitPosition - (Vector2)p.position : Vector2.up;
        SpawnShards(hitPosition, sparkColor, hitSparks, 5f, 0.12f, 0.25f, true, away, 50f);
    }

    private void OnAnyHealed(Health health, int amount)
    {
        if (health == null || !health.IsPlayer || amount <= 0)
        {
            return;
        }

        ShowNumber(health, amount, healColor, 1.1f, true);
    }

    private void OnAnyDied(Health health)
    {
        if (health == null || health.IsPlayer)
        {
            return;
        }

        Vector2 position = health.transform.position;
        Color color = Color.white;

        if (health.TryGetComponent(out HitFlash flash))
        {
            color = flash.BaseColor;
        }
        else
        {
            SpriteRenderer sr = health.GetComponentInChildren<SpriteRenderer>();
            if (sr != null)
            {
                color = sr.color;
                color.a = 1f;
            }
        }

        switch (health.EnemyRank)
        {
            case EnemyRank.Miniboss:
                SpawnShards(position, color, deathShardsNormal * 4, 10f, 0.4f, 0.7f, false, Vector2.zero, 0f);
                CameraShake.AddTrauma(minibossKillTrauma);
                RequestHitStop(minibossKillHitStop);
                break;
            case EnemyRank.Elite:
                SpawnShards(position, color, deathShardsNormal * 2, 8.5f, 0.32f, 0.55f, false, Vector2.zero, 0f);
                CameraShake.AddTrauma(eliteKillTrauma);
                RequestHitStop(eliteKillHitStop);
                break;
            default:
                SpawnShards(position, color, deathShardsNormal, 7f, 0.26f, 0.45f, false, Vector2.zero, 0f);
                break;
        }
    }

    private void OnWeaponFired(WeaponType type, Vector2 position, Vector2 direction)
    {
        WeaponDefinition def = PlayerArsenal.GetDefinition(type);
        Color tint = def.Tint;
        tint.a = 1f;

        switch (def.Behavior)
        {
            case WeaponBehavior.AimedBurst:
                if (direction.sqrMagnitude > 0.01f)
                {
                    Vector2 muzzle = position + direction.normalized * 0.9f;
                    SpawnShards(muzzle, tint, muzzleShards, 9f, 0.14f, 0.18f, true, direction, 28f);
                }
                break;
            case WeaponBehavior.RadialBurst:
                SpawnShards(position, tint, radialShards, 8f, 0.16f, 0.28f, false, Vector2.zero, 0f);
                break;
        }

        CameraShake.AddTrauma(type == WeaponType.Bow ? lightFireTrauma : heavyFireTrauma);
    }

    // ---------- Flash / knockback ----------

    private void PlayFlash(Health health, Color color, float duration, float punch)
    {
        if (!hitFlashEnabled)
        {
            return;
        }

        if (!health.TryGetComponent(out HitFlash flash))
        {
            flash = health.gameObject.AddComponent<HitFlash>();
        }

        flash.Play(color, duration, punch, punchDuration, flashMaterial);
    }

    private void ApplyKnockback(Health health)
    {
        if (!knockbackEnabled || hitKnockbackForce <= 0f)
        {
            return;
        }

        if (!health.TryGetComponent(out EnemyFollow follow))
        {
            return;
        }

        Transform p = GetPlayer();
        if (p == null)
        {
            return;
        }

        float factor = 1f;
        if (health.EnemyRank == EnemyRank.Miniboss)
        {
            factor = minibossKnockbackFactor;
        }
        else if (health.EnemyRank == EnemyRank.Elite)
        {
            factor = eliteKnockbackFactor;
        }

        follow.ApplyHitKnockback(p.position, hitKnockbackForce * factor, hitKnockbackDuration);
    }

    // ---------- Hit-stop ----------

    private void RequestHitStop(float duration)
    {
        if (!hitStopEnabled || duration <= 0.001f || hitStopActive)
        {
            return;
        }

        if (Time.unscaledTime < nextHitStopAllowed)
        {
            return;
        }

        // Nie ruszamy czasu, jeśli ktoś inny nim steruje (pauza, level-up, skrzynia, game over, slow-mo).
        if (Time.timeScale < 0.99f)
        {
            return;
        }

        GameManager gm = GameManager.Instance;
        if (gm != null && gm.IsOverlayOpen)
        {
            return;
        }

        duration = Mathf.Min(duration, maxHitStopDuration);
        hitStopActive = true;
        hitStopEndTime = Time.unscaledTime + duration;
        nextHitStopAllowed = hitStopEndTime + hitStopCooldown;
        Time.timeScale = hitStopTimeScale;
    }

    private void UpdateHitStop()
    {
        if (!hitStopActive)
        {
            return;
        }

        GameManager gm = GameManager.Instance;
        bool overlay = gm != null && gm.IsOverlayOpen;
        if (overlay || Time.unscaledTime >= hitStopEndTime)
        {
            EndHitStop();
        }
    }

    private void EndHitStop()
    {
        hitStopActive = false;

        GameManager gm = GameManager.Instance;
        bool overlay = gm != null && gm.IsOverlayOpen;

        // Przywracamy 1 tylko, jeśli to nadal nasza wartość i żaden overlay nie przejął czasu.
        if (!overlay && Mathf.Approximately(Time.timeScale, hitStopTimeScale))
        {
            Time.timeScale = 1f;
        }
    }

    // ---------- Pływające liczby ----------

    private void ShowNumber(Health health, int amount, Color color, float sizeMul, bool heal)
    {
        if (!damageNumbersEnabled || fxRoot == null)
        {
            return;
        }

        int id = health.GetInstanceID();
        float fontSize = baseFontSize * sizeMul * fxScale;

        if (!heal
            && numberByTarget.TryGetValue(id, out DamageNumber existing)
            && existing != null
            && existing.IsActive
            && existing.Age < mergeWindow)
        {
            existing.Merge(amount, color, sizeMul, fontSize);
            return;
        }

        DamageNumber number = AcquireNumber();
        if (number == null)
        {
            return;
        }

        float height = (health.IsPlayer ? playerNumberHeight : enemyNumberHeight) * fxScale;
        Vector3 position = health.transform.position + new Vector3(Random.Range(-0.3f, 0.3f) * fxScale, height, 0f);
        Vector2 travel = new Vector2(Random.Range(-0.4f, 0.4f), riseDistance) * fxScale;

        number.Show(id, amount, heal, position, color, fontSize, numberLifetime, travel, sizeMul);
        activeNumbers.Add(number);
        if (!heal)
        {
            numberByTarget[id] = number;
        }
    }

    private DamageNumber AcquireNumber()
    {
        if (freeNumbers.Count > 0)
        {
            return freeNumbers.Pop();
        }

        if (activeNumbers.Count + freeNumbers.Count >= maxActiveNumbers)
        {
            if (activeNumbers.Count == 0)
            {
                return null;
            }

            activeNumbers[0].Release(); // recykling najstarszej, callback odkłada ją na stos
            return freeNumbers.Count > 0 ? freeNumbers.Pop() : null;
        }

        GameObject go = new GameObject("DamageNumber", typeof(TextMeshPro));
        go.transform.SetParent(fxRoot, false);
        DamageNumber number = go.AddComponent<DamageNumber>();
        number.Init(OnNumberReleased, sortingLayerId, numberSortingOrder, numberOutline);
        return number;
    }

    private void OnNumberReleased(DamageNumber number)
    {
        activeNumbers.Remove(number);

        if (numberByTarget.TryGetValue(number.TargetId, out DamageNumber mapped) && mapped == number)
        {
            numberByTarget.Remove(number.TargetId);
        }

        freeNumbers.Push(number);
    }

    // ---------- Cząsteczki ----------

    private void BuildShardPool()
    {
        shards = new Shard[maxShards];
        Sprite sprite = GetShardSprite();

        for (int i = 0; i < shards.Length; i++)
        {
            GameObject go = new GameObject("Shard");
            go.transform.SetParent(fxRoot, false);

            SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingLayerID = sortingLayerId;
            sr.sortingOrder = particleSortingOrder;
            sr.enabled = false;

            shards[i].renderer = sr;
            shards[i].active = false;
            freeShards.Push(i);
        }
    }

    private void SpawnShards(Vector2 position, Color color, int count, float speed, float size, float life, bool directional, Vector2 direction, float spreadDegrees)
    {
        if (!particlesEnabled || shards == null || count <= 0)
        {
            return;
        }

        color.a = 1f;
        float baseAngle = directional ? Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg : 0f;

        for (int i = 0; i < count; i++)
        {
            if (freeShards.Count == 0)
            {
                return;
            }

            int index = freeShards.Pop();
            ref Shard s = ref shards[index];

            float angle = directional ? baseAngle + Random.Range(-spreadDegrees, spreadDegrees) : Random.Range(0f, 360f);
            float rad = angle * Mathf.Deg2Rad;
            float velocity = speed * fxScale * Random.Range(0.5f, 1f);

            s.velocity = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad)) * velocity;
            s.maxLife = life * Random.Range(0.7f, 1.1f);
            s.life = s.maxLife;
            s.startScale = size * fxScale * Random.Range(0.7f, 1.2f);
            s.color = color;

            Transform t = s.renderer.transform;
            t.position = new Vector3(position.x, position.y, 0f);
            t.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
            t.localScale = Vector3.one * s.startScale;

            s.renderer.color = color;
            s.renderer.enabled = true;
            s.active = true;
            activeShardCount++;
        }
    }

    private void UpdateShards(float dt)
    {
        if (activeShardCount == 0 || dt <= 0f)
        {
            return;
        }

        for (int i = 0; i < shards.Length; i++)
        {
            ref Shard s = ref shards[i];
            if (!s.active)
            {
                continue;
            }

            s.life -= dt;
            if (s.life <= 0f)
            {
                s.renderer.enabled = false;
                s.active = false;
                activeShardCount--;
                freeShards.Push(i);
                continue;
            }

            float t = 1f - s.life / s.maxLife;
            s.velocity *= Mathf.Max(0f, 1f - shardDrag * dt);

            Transform tr = s.renderer.transform;
            tr.position += (Vector3)(s.velocity * dt);
            tr.localScale = Vector3.one * (s.startScale * (1f - t * t));

            Color c = s.color;
            c.a = 1f - t;
            s.renderer.color = c;
        }
    }

    private static Sprite GetShardSprite()
    {
        if (shardSprite != null)
        {
            return shardSprite;
        }

        const int size = 4;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Point;

        Color32[] pixels = new Color32[size * size];
        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = new Color32(255, 255, 255, 255);
        }

        texture.SetPixels32(pixels);
        texture.Apply();

        // 4 px przy 4 PPU = kwadrat 1x1 jednostki świata
        shardSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
        return shardSprite;
    }
}