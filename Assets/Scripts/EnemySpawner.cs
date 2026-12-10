using UnityEngine;

public class EnemySpawner : MonoBehaviour
{
    private const string EnemySortingLayer = "enemy";

    [System.Serializable]
    public struct SpawnVariant
    {
        public ProceduralEnemyVariant.ShapeType shape;
        public Color color;
        public int hp;
        public float moveSpeed;
        public float scale;
    }

    [System.Serializable]
    private struct SurvivalPhase
    {
        [Min(0f)] public float startsAt;
        [Min(0.25f)] public float interval;
        [Min(1)] public int waveSize;
        [Min(1)] public int aliveLimit;
        [Min(0)] public int flankSize;
        [Min(1)] public int enemyHp;
        [Min(0.1f)] public float speedMultiplier;
        [Min(1)] public int xp;
    }

    [Header("Enemy Pool")]
    public GameObject[] enemyPrefabs;

    [Header("Player And Arena")]
    public Transform player;
    public float arenaHalfWidth = 48f;
    public float arenaHalfHeight = 48f;

    [Header("Przeszkody i walidacja spawnu")]
    [Tooltip("Warstwy ścian/przeszkód z colliderami. NIE zaznaczaj tu warstw wrogów, gracza ani pickupów.")]
    public LayerMask obstacleLayers = 0;
    [Tooltip("Promień wolnego miejsca wokół punktu spawnu (mniej więcej promień collidera wroga).")]
    [Min(0.05f)] public float spawnClearanceRadius = 0.6f;
    [Range(1, 40)] public int maxSpawnAttempts = 15;
    [Tooltip("Rozrzut losowanych prób wokół zaplanowanego punktu.")]
    [Min(0f)] public float spawnJitterRadius = 3f;
    [Tooltip("Między graczem a punktem spawnu nie może być ściany (wyklucza spawn za odciętą ścianą).")]
    public bool requireLineOfSight = true;
    [Tooltip("Gdy nie ma wolnego punktu: przesuń punkt w stronę gracza. Wyłączone = pomiń spawn.")]
    public bool pullTowardPlayerIfBlocked = true;
    [Min(0f)] public float maxPullTowardPlayer = 8f;

    [Header("Wave Balance")]
    public float initialSpawnDelay = 2f;
    public float waveInterval = 4.5f;
    public float minimumWaveInterval = 2.0f;
    public float waveIntervalRampPerSecond = 0.01f;
    public int baseWaveSize = 4;
    public int waveGrowthEvery = 4;
    public float chordSpacing = 1.2f;
    public float spawnMarginFromCamera = 1.5f;
    public int maxAliveEnemies = 36;
    public int maxWaveSize = 8;
    public int flankThreatTier = 3;
    [Range(0.2f, 1f)] public float flankWaveFactor = 0.4f;

    [Header("Ranks And Difficulty")]
    public int eliteEvery = 8;
    public int minibossEvery = 6;
    public SpawnVariant[] variants;

    [Header("Timed Survival")]
    [SerializeField] private SurvivalPhase[] survivalPhases;
    [SerializeField, Min(0f)] private float minibossInterval;

    private float timer;
    private float elapsedTime;
    private int spawnCount;
    private int waveIndex;
    private float nextMinibossTime;

    private void Awake()
    {
        // wspólna maska dla EnemyFollow (ślizg po ścianach) i dropów w GameManagerze
        SpawnPointValidator.ObstacleMask = obstacleLayers;
    }

    private void OnValidate()
    {
        SpawnPointValidator.ObstacleMask = obstacleLayers;
    }

    private void Start()
    {
        initialSpawnDelay = Mathf.Max(0.1f, initialSpawnDelay);
        waveInterval = Mathf.Max(0.5f, waveInterval);
        minimumWaveInterval = Mathf.Clamp(minimumWaveInterval, 0.25f, waveInterval);
        waveIntervalRampPerSecond = Mathf.Max(0f, waveIntervalRampPerSecond);
        baseWaveSize = Mathf.Max(1, baseWaveSize);
        maxWaveSize = Mathf.Max(baseWaveSize, maxWaveSize);
        maxAliveEnemies = Mathf.Max(maxWaveSize, maxAliveEnemies);
        flankThreatTier = Mathf.Max(0, flankThreatTier);
        flankWaveFactor = Mathf.Clamp(flankWaveFactor, 0.2f, 1f);
        timer = Mathf.Max(0.1f, initialSpawnDelay);
        nextMinibossTime = minibossInterval;

        SpawnPointValidator.ObstacleMask = obstacleLayers;

        if (player == null)
        {
            GameObject foundPlayer = GameObject.FindGameObjectWithTag("Player");
            if (foundPlayer != null)
            {
                player = foundPlayer.transform;
            }
        }
    }

    private void Update()
    {
        if (player == null || (GameManager.Instance != null && GameManager.Instance.IsOverlayOpen))
        {
            return;
        }

        elapsedTime += Time.deltaTime;
        timer -= Time.deltaTime;

        if (timer > 0f)
        {
            return;
        }

        SurvivalPhase? phase = GetSurvivalPhase();
        SpawnWave(phase);
        timer = phase.HasValue ? Mathf.Max(0.25f, phase.Value.interval) : CalculateNextWaveInterval();
    }

    private SurvivalPhase? GetSurvivalPhase()
    {
        if (survivalPhases == null)
        {
            return null;
        }

        for (int i = survivalPhases.Length - 1; i >= 0; i--)
        {
            if (elapsedTime >= survivalPhases[i].startsAt)
            {
                return survivalPhases[i];
            }
        }

        return null;
    }

    private void SpawnWave(SurvivalPhase? phase)
    {
        if (enemyPrefabs == null || enemyPrefabs.Length == 0 || player == null)
        {
            return;
        }

        waveIndex++;
        int threatTier = GetThreatTier();
        int aliveLimit = phase.HasValue ? phase.Value.aliveLimit : GetDynamicMaxAliveEnemies();
        int availableSlots = Mathf.Max(0, aliveLimit - CountAliveEnemies());
        if (availableSlots <= 0)
        {
            return;
        }

        int waveSize = phase.HasValue
            ? Mathf.Min(phase.Value.waveSize, availableSlots)
            : CalculateWaveSize(threatTier, availableSlots);
        if (waveSize <= 0)
        {
            return;
        }

        int side = ChooseSpawnSide();
        bool isMinibossWave = phase.HasValue
            ? minibossInterval > 0f && elapsedTime >= nextMinibossTime
            : minibossEvery > 0 && waveIndex % minibossEvery == 0;
        bool spawnedMinibossThisWave = false;
        bool spawnedEliteThisWave = false;

        for (int i = 0; i < waveSize; i++)
        {
            Vector2 spawnPosition = GetWaveSpawnPosition(side, i, waveSize);
            EnemyRank rank = EnemyRank.Normal;

            if (isMinibossWave && !spawnedMinibossThisWave && i >= waveSize / 2)
            {
                rank = EnemyRank.Miniboss;
            }
            else if (!spawnedEliteThisWave && eliteEvery > 0 && (spawnCount + 1) % eliteEvery == 0)
            {
                rank = EnemyRank.Elite;
            }

            bool spawned = SpawnEnemy(spawnPosition, rank, threatTier, phase);
            if (spawned && rank == EnemyRank.Elite)
            {
                spawnedEliteThisWave = true;
            }
            else if (spawned && rank == EnemyRank.Miniboss)
            {
                spawnedMinibossThisWave = true;
                nextMinibossTime = elapsedTime + minibossInterval;
            }
        }

        availableSlots = Mathf.Max(0, aliveLimit - CountAliveEnemies());
        int requestedFlankSize = phase.HasValue
            ? phase.Value.flankSize
            : threatTier >= flankThreatTier ? Mathf.CeilToInt(waveSize * flankWaveFactor) : 0;
        if (requestedFlankSize > 0 && !isMinibossWave && availableSlots > 0)
        {
            SpawnFlankWave(Mathf.Min(requestedFlankSize, availableSlots), side, phase);
        }
    }

    /// <summary>Zwraca false, gdy nie udało się znaleźć wolnego punktu i spawn został pominięty.</summary>
    private bool SpawnEnemy(Vector2 spawnPosition, EnemyRank rank, int threatTier, SurvivalPhase? phase)
    {
        if (enemyPrefabs == null || enemyPrefabs.Length == 0)
        {
            return false;
        }

        if (!TryResolveSpawnPoint(spawnPosition, out Vector2 finalPosition))
        {
            return false;
        }

        GameObject randomPrefab = enemyPrefabs[Random.Range(0, enemyPrefabs.Length)];
        GameObject spawnedEnemy = Instantiate(randomPrefab, finalPosition, Quaternion.identity);
        spawnedEnemy.tag = "Enemy";
        spawnCount++;

        SpriteRenderer[] spriteRenderers = spawnedEnemy.GetComponentsInChildren<SpriteRenderer>(true);
        for (int i = 0; i < spriteRenderers.Length; i++)
        {
            spriteRenderers[i].sortingLayerName = EnemySortingLayer;
            spriteRenderers[i].sortingOrder = Mathf.Max(0, spriteRenderers[i].sortingOrder);
        }

        Collider2D[] colliders = spawnedEnemy.GetComponentsInChildren<Collider2D>(true);
        for (int i = 0; i < colliders.Length; i++)
        {
            colliders[i].isTrigger = false;
        }

        Rigidbody2D enemyBody = spawnedEnemy.GetComponent<Rigidbody2D>();
        if (enemyBody != null)
        {
            enemyBody.bodyType = RigidbodyType2D.Dynamic;
            enemyBody.gravityScale = 0f;
            enemyBody.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            enemyBody.freezeRotation = true;
        }

        SpawnVariant variantData = GetRandomVariant();
        EnemyFollow follow = spawnedEnemy.GetComponent<EnemyFollow>();
        EnemyAttack attack = spawnedEnemy.GetComponent<EnemyAttack>();
        float prefabBaseSpeed = follow != null ? Mathf.Max(0.1f, follow.speed) : 2f;
        int baseHpWithBonus = variantData.hp + 3;

        float timeMultiplier = 1f;
        if (elapsedTime > 60f)
        {
            timeMultiplier = 1f + ((elapsedTime - 60f) / 75f) * 0.25f;
        }

        int finalHp = phase.HasValue
            ? phase.Value.enemyHp
            : Mathf.RoundToInt((baseHpWithBonus + threatTier) * timeMultiplier);
        float variantBaseSpeed = variantData.moveSpeed > 0.05f ? variantData.moveSpeed : prefabBaseSpeed;
        float finalSpeed = phase.HasValue
            ? variantBaseSpeed * phase.Value.speedMultiplier
            : variantBaseSpeed + (threatTier * 0.12f);

        if (rank == EnemyRank.Miniboss)
        {
            finalHp *= 4;
            finalSpeed *= 0.92f;
        }
        else if (rank == EnemyRank.Elite)
        {
            finalHp *= 2;
            finalSpeed *= 1.08f;
        }

        Health mobHealth = spawnedEnemy.GetComponent<Health>();
        if (mobHealth != null)
        {
            int xp = phase.HasValue ? phase.Value.xp : 1;
            int xpReward = rank == EnemyRank.Miniboss ? 5 * xp : rank == EnemyRank.Elite ? 2 * xp : xp;
            bool shouldDropChest = rank == EnemyRank.Miniboss;
            mobHealth.ConfigureEnemy(finalHp, xpReward, shouldDropChest, rank);
        }

        if (follow != null)
        {
            follow.speed = finalSpeed;
            follow.SetTarget(player);
        }

        if (attack != null)
        {
            attack.attackCooldown = rank == EnemyRank.Miniboss ? 0.9f : rank == EnemyRank.Elite ? 1f : 1.15f;
        }

        ProceduralEnemyVariant variant = spawnedEnemy.GetComponent<ProceduralEnemyVariant>();
        if (variant != null)
        {
            Destroy(variant);
        }

        return true;
    }

    private bool TryResolveSpawnPoint(Vector2 desired, out Vector2 result)
    {
        if (!SpawnPointValidator.HasMask)
        {
            result = desired;
            return true;
        }

        Vector2 target = player != null ? (Vector2)player.position : desired;
        return SpawnPointValidator.TryFindFreePoint(
            desired,
            target,
            spawnClearanceRadius,
            maxSpawnAttempts,
            spawnJitterRadius,
            requireLineOfSight,
            pullTowardPlayerIfBlocked,
            maxPullTowardPlayer,
            new Vector2(arenaHalfWidth, arenaHalfHeight),
            out result);
    }

    private void SpawnFlankWave(int waveSize, int mainSide, SurvivalPhase? phase)
    {
        int side = ChooseSpawnSide(mainSide);
        if (side < 0)
        {
            return;
        }

        int flankThreat = Mathf.Max(0, GetThreatTier() - 1);
        for (int i = 0; i < waveSize; i++)
        {
            Vector2 spawnPosition = GetWaveSpawnPosition(side, i, waveSize);
            SpawnEnemy(spawnPosition, EnemyRank.Normal, flankThreat, phase);
        }
    }

    private SpawnVariant GetRandomVariant()
    {
        SpawnVariant[] source = variants;
        if (source == null || source.Length == 0)
        {
            source = GetDefaultVariants();
        }

        return source[Random.Range(0, source.Length)];
    }

    private SpawnVariant[] GetDefaultVariants()
    {
        return new[]
        {
            new SpawnVariant { shape = ProceduralEnemyVariant.ShapeType.Square, color = Color.white, hp = 4, moveSpeed = 3.5f, scale = 1f },
            new SpawnVariant { shape = ProceduralEnemyVariant.ShapeType.Triangle, color = Color.white, hp = 6, moveSpeed = 3.0f, scale = 1f },
            new SpawnVariant { shape = ProceduralEnemyVariant.ShapeType.Diamond, color = Color.white, hp = 8, moveSpeed = 2.5f, scale = 1f },
            new SpawnVariant { shape = ProceduralEnemyVariant.ShapeType.Circle, color = Color.white, hp = 10, moveSpeed = 2.0f, scale = 1f }
        };
    }

    private int GetThreatTier()
    {
        if (elapsedTime >= 150f) return 3;
        if (elapsedTime >= 95f) return 2;
        if (elapsedTime >= 45f) return 1;
        return 0;
    }

    private float CalculateNextWaveInterval()
    {
        return Mathf.Max(minimumWaveInterval, waveInterval - elapsedTime * waveIntervalRampPerSecond);
    }

    private int CalculateWaveSize(int threatTier, int availableSlots)
    {
        int growthStep = Mathf.Max(2, waveGrowthEvery);
        int waveGrowth = Mathf.Max(0, (waveIndex - 1) / growthStep);
        int timeBonus = Mathf.FloorToInt(elapsedTime / 40f);
        int tierBonus = threatTier;
        int unclampedWaveSize = Mathf.Max(2, baseWaveSize + waveGrowth + timeBonus + tierBonus);
        int cappedWaveSize = Mathf.Min(maxWaveSize, unclampedWaveSize);
        return Mathf.Clamp(cappedWaveSize, 0, availableSlots);
    }

    private int GetDynamicMaxAliveEnemies()
    {
        int timeBonus = Mathf.FloorToInt(elapsedTime / 15f) * 5;
        return Mathf.Min(maxAliveEnemies, 20 + timeBonus);
    }

    private int CountAliveEnemies()
    {
        // rejestr aktywnych wrogów zamiast FindGameObjectsWithTag (bez alokacji)
        return EnemyFollow.ActiveCount;
    }

    private Vector2 GetWaveSpawnPosition(int side, int index, int waveSize)
    {
        Camera mainCamera = Camera.main;
        Vector2 cameraCenter = GetCameraCenter(mainCamera);
        float halfHeight = GetCameraHalfHeight(mainCamera);
        float halfWidth = GetCameraHalfWidth(mainCamera);
        float centeredOffset = (index - (waveSize - 1) * 0.5f) * chordSpacing;
        float spawnTop = cameraCenter.y + halfHeight + spawnMarginFromCamera;
        float spawnBottom = cameraCenter.y - halfHeight - spawnMarginFromCamera;
        float spawnLeft = cameraCenter.x - halfWidth - spawnMarginFromCamera;
        float spawnRight = cameraCenter.x + halfWidth + spawnMarginFromCamera;
        float spanX = Mathf.Clamp(cameraCenter.x + centeredOffset, -arenaHalfWidth, arenaHalfWidth);
        float spanY = Mathf.Clamp(cameraCenter.y + centeredOffset, -arenaHalfHeight, arenaHalfHeight);

        switch (side)
        {
            case 0: return ClampToArena(new Vector2(spanX, spawnTop));
            case 1: return ClampToArena(new Vector2(spanX, spawnBottom));
            case 2: return ClampToArena(new Vector2(spawnLeft, spanY));
            default: return ClampToArena(new Vector2(spawnRight, spanY));
        }
    }

    private int ChooseSpawnSide(int excludedSide = -1)
    {
        Camera mainCamera = Camera.main;
        Vector2 cameraCenter = GetCameraCenter(mainCamera);
        float halfHeight = GetCameraHalfHeight(mainCamera);
        float halfWidth = GetCameraHalfWidth(mainCamera);

        bool canSpawnTop = cameraCenter.y + halfHeight + spawnMarginFromCamera <= arenaHalfHeight;
        bool canSpawnBottom = cameraCenter.y - halfHeight - spawnMarginFromCamera >= -arenaHalfHeight;
        bool canSpawnLeft = cameraCenter.x - halfWidth - spawnMarginFromCamera >= -arenaHalfWidth;
        bool canSpawnRight = cameraCenter.x + halfWidth + spawnMarginFromCamera <= arenaHalfWidth;

        int[] candidates = new int[4];
        int count = 0;

        if (canSpawnTop && excludedSide != 0) candidates[count++] = 0;
        if (canSpawnBottom && excludedSide != 1) candidates[count++] = 1;
        if (canSpawnLeft && excludedSide != 2) candidates[count++] = 2;
        if (canSpawnRight && excludedSide != 3) candidates[count++] = 3;

        if (count > 0)
        {
            return candidates[Random.Range(0, count)];
        }

        if (excludedSide >= 0)
        {
            return -1;
        }

        float topGap = Mathf.Abs(arenaHalfHeight - (cameraCenter.y + halfHeight));
        float bottomGap = Mathf.Abs((-arenaHalfHeight) - (cameraCenter.y - halfHeight));
        float leftGap = Mathf.Abs((-arenaHalfWidth) - (cameraCenter.x - halfWidth));
        float rightGap = Mathf.Abs(arenaHalfWidth - (cameraCenter.x + halfWidth));

        float bestGap = topGap;
        int bestSide = 0;

        if (bottomGap > bestGap)
        {
            bestGap = bottomGap;
            bestSide = 1;
        }

        if (leftGap > bestGap)
        {
            bestGap = leftGap;
            bestSide = 2;
        }

        if (rightGap > bestGap)
        {
            bestSide = 3;
        }

        return bestSide;
    }

    private Vector2 ClampToArena(Vector2 candidate)
    {
        candidate.x = Mathf.Clamp(candidate.x, -arenaHalfWidth, arenaHalfWidth);
        candidate.y = Mathf.Clamp(candidate.y, -arenaHalfHeight, arenaHalfHeight);
        return candidate;
    }

    private float GetCameraHalfHeight(Camera mainCamera)
    {
        return mainCamera == null || !mainCamera.orthographic ? 6f : mainCamera.orthographicSize;
    }

    private float GetCameraHalfWidth(Camera mainCamera)
    {
        return mainCamera == null || !mainCamera.orthographic ? 10f : mainCamera.orthographicSize * mainCamera.aspect;
    }

    private Vector2 GetCameraCenter(Camera mainCamera)
    {
        if (mainCamera != null)
        {
            return mainCamera.transform.position;
        }

        return player != null ? player.position : Vector2.zero;
    }
}
