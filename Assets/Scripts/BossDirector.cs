using System;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class BossDirector : MonoBehaviour
{
    public static BossDirector Instance { get; private set; }

    private static readonly float[] SpawnTimes = { 60f, 180f, 300f };
    private static readonly string[] Names = { "Grave Warden", "Bone Oracle", "Night Reaper" };
    private static readonly int[] HitPoints = { 180, 400, 750 };
    private readonly bool[] spawned = new bool[3];
    private EnemySpawner spawner;
    private GameManager manager;
    private PlayerHudController hud;
    private Sprite[] sprites;
    private int nextBoss;
    private float retryAt;
    private bool finalDefeated;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Instance = null;

    private void Awake()
    {
        Instance = this;
        spawner = GetComponent<EnemySpawner>();
        sprites = Resources.LoadAll<Sprite>("CemeteryBosses");
        Array.Sort(sprites, (a, b) => string.CompareOrdinal(a.name, b.name));
    }

    private void Update()
    {
        if (manager == null)
        {
            manager = GameManager.Instance;
            if (manager == null) return;
            hud = manager.GetComponent<PlayerHudController>();
        }
        if (finalDefeated)
        {
            manager.CompleteBossMap();
            return;
        }
        if (manager.IsOverlayOpen) return;
        if (nextBoss >= SpawnTimes.Length || manager.RunTime < SpawnTimes[nextBoss] || Time.time < retryAt)
            return;
        if (TrySpawnBoss(nextBoss))
            nextBoss++;
        else
            retryAt = Time.time + 1f;
    }

    private bool TrySpawnBoss(int index)
    {
        if (spawned[index] || sprites.Length != 12 || spawner == null || spawner.player == null)
            return false;
        if (!spawner.TryFindBossSpawnPoint(out Vector2 position)) return false;

        var frames = new Sprite[4];
        Array.Copy(sprites, index * 4, frames, 0, 4);
        var boss = new GameObject(Names[index]);
        boss.SetActive(false);
        boss.tag = "Enemy";
        boss.layer = LayerMask.NameToLayer("Enemy");
        boss.transform.position = position;
        var renderer = boss.AddComponent<SpriteRenderer>();
        renderer.sprite = frames[0];
        renderer.sortingLayerName = "enemy";
        if (spawner.enemyPrefabs.Length > 0 && spawner.enemyPrefabs[0] != null)
            renderer.sharedMaterial = spawner.enemyPrefabs[0].GetComponent<SpriteRenderer>().sharedMaterial;
        var body = boss.AddComponent<Rigidbody2D>();
        body.gravityScale = 0f;
        body.mass = 8f;
        body.constraints = RigidbodyConstraints2D.FreezeRotation;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        var collider = boss.AddComponent<BoxCollider2D>();
        var health = boss.AddComponent<Health>();
        var follow = boss.AddComponent<EnemyFollow>();
        follow.speed = index == 0 ? 2.2f : index == 1 ? 1.9f : 2.8f;
        follow.SetTarget(spawner.player);
        var attack = boss.AddComponent<EnemyAttack>();
        attack.damage = index == 2 ? 3 : 2;
        attack.attackCooldown = 1.1f;
        attack.knockbackForce = 3f;
        var combat = boss.AddComponent<BossCombat>();
        var motion = boss.AddComponent<EnemyMotion>();
        motion.Configure(index == 0 ? 4.2f : index == 1 ? 4.5f : 5f, index == 1);
        float scale = boss.transform.localScale.x;
        collider.offset = Vector2.zero;
        collider.size = new Vector2(1.25f, 0.75f) / scale;
        boss.SetActive(true);
        health.ConfigureEnemy(HitPoints[index], index == 0 ? 12 : 20, index < 2, EnemyRank.Miniboss);
        combat.Configure(index, frames, spawner.player);
        health.OnHealthChanged += (_, current, maximum) => hud?.SetBossHealth(index, Names[index], current, maximum);
        health.OnDied += _ =>
        {
            hud?.HideBossHealth(index);
            if (index == 2) finalDefeated = true;
        };
        spawned[index] = true;
        hud?.SetBossHealth(index, Names[index], health.CurrentHp, health.MaxHp);
        Physics2D.SyncTransforms();
        return true;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
