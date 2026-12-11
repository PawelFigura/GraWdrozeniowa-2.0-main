using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class BossCombat : MonoBehaviour
{
    private enum AttackState { Pursuit, Windup, Dash, Recovery }

    private int kind;
    private Sprite[] frames;
    private Transform player;
    private Collider2D playerCollider;
    private Health playerHealth;
    private Health health;
    private EnemyFollow follow;
    private Rigidbody2D body;
    private SpriteRenderer spriteRenderer;
    private LineRenderer warning;
    private Material warningMaterial;
    private AttackState state;
    private float stateUntil;
    private float nextAttack;
    private float animationTime;
    private Vector2 dashDirection;
    private bool dashAttack;
    private int attackNumber;
    private readonly List<GameObject> projectiles = new List<GameObject>();

    public void Configure(int bossKind, Sprite[] animation, Transform target)
    {
        kind = bossKind;
        frames = animation;
        player = target;
        playerCollider = player.GetComponent<Collider2D>();
        playerHealth = player.GetComponent<Health>();
        health = GetComponent<Health>();
        follow = GetComponent<EnemyFollow>();
        body = GetComponent<Rigidbody2D>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        nextAttack = Time.time + 2f;

        var marker = new GameObject("Attack warning");
        marker.transform.SetParent(transform, false);
        warning = marker.AddComponent<LineRenderer>();
        warningMaterial = new Material(spriteRenderer.sharedMaterial);
        warning.sharedMaterial = warningMaterial;
        warning.useWorldSpace = true;
        warning.widthMultiplier = 0.075f;
        warning.sortingLayerName = "Player";
        warning.sortingOrder = 100;
        warning.startColor = warning.endColor = new Color(1f, 0.35f, 0.2f, 0.9f);
        warning.enabled = false;
    }

    private void Update()
    {
        if (health == null || health.IsDead || player == null || Time.timeScale <= 0f ||
            GameManager.Instance != null && GameManager.Instance.IsOverlayOpen) return;

        if (body.linearVelocity.sqrMagnitude > 0.02f || kind == 1 || state == AttackState.Windup)
        {
            animationTime += Time.deltaTime * (kind == 1 ? 5f : 6f);
            spriteRenderer.sprite = frames[Mathf.FloorToInt(animationTime) % frames.Length];
        }

        if (state == AttackState.Dash)
        {
            body.linearVelocity = dashDirection * 12f;
            if (Time.time >= stateUntil) Recover();
            return;
        }
        if (state == AttackState.Windup)
        {
            body.linearVelocity = Vector2.zero;
            if (Time.time >= stateUntil) Strike();
            return;
        }
        if (state == AttackState.Recovery)
        {
            body.linearVelocity = Vector2.zero;
            if (Time.time >= stateUntil)
            {
                state = AttackState.Pursuit;
                follow.enabled = true;
            }
            return;
        }

        float range = kind == 0 ? 4f : 18f;
        if (Time.time < nextAttack || Vector2.Distance(transform.position, player.position) > range)
            return;
        BeginAttack();
    }

    private void BeginAttack()
    {
        state = AttackState.Windup;
        stateUntil = Time.time + (kind == 2 ? 0.8f : 1f);
        follow.enabled = false;
        body.linearVelocity = Vector2.zero;
        dashAttack = kind == 2 && attackNumber % 2 == 0;
        dashDirection = ((Vector2)playerCollider.bounds.center - body.position).normalized;
        if (dashDirection == Vector2.zero) dashDirection = Vector2.right;
        attackNumber++;
        warning.enabled = true;
        warning.loop = !dashAttack;
        if (dashAttack)
        {
            warning.positionCount = 2;
            warning.SetPosition(0, transform.position);
            warning.SetPosition(1, transform.position + (Vector3)dashDirection * 8f);
        }
        else
        {
            float radius = kind == 0 ? 2.8f : 1.1f;
            warning.positionCount = 48;
            for (int i = 0; i < warning.positionCount; i++)
            {
                float angle = i * Mathf.PI * 2f / warning.positionCount;
                warning.SetPosition(i, transform.position + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle)) * radius);
            }
        }
    }

    private void Strike()
    {
        warning.enabled = false;
        if (dashAttack)
        {
            state = AttackState.Dash;
            stateUntil = Time.time + 0.65f;
            return;
        }
        if (kind == 0)
        {
            Vector2 nearest = playerCollider.ClosestPoint(body.position);
            if (Vector2.Distance(nearest, body.position) <= 2.8f &&
                SpawnPointValidator.HasLineOfSight(body.position, nearest))
                playerHealth.TryTakeDamage(2);
        }
        else
        {
            projectiles.RemoveAll(p => p == null);
            int count = kind == 1 ? 8 : 12;
            for (int i = 0; i < count; i++)
            {
                float angle = i * Mathf.PI * 2f / count + attackNumber * 0.18f;
                Vector2 direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                projectiles.Add(BossProjectile.Create(body.position + direction * 0.9f, direction,
                    kind == 1 ? new Color(0.35f, 0.85f, 1f) : new Color(0.95f, 0.35f, 0.4f)));
            }
        }
        Recover();
    }

    private void Recover()
    {
        body.linearVelocity = Vector2.zero;
        state = AttackState.Recovery;
        stateUntil = Time.time + 0.55f;
        nextAttack = Time.time + (kind == 0 ? 3.2f : kind == 1 ? 3.8f : 3.3f);
    }

    private void OnDisable()
    {
        if (warning != null) warning.enabled = false;
        foreach (GameObject projectile in projectiles)
            if (projectile != null) Destroy(projectile);
        projectiles.Clear();
    }

    private void OnDestroy()
    {
        if (warningMaterial != null) Destroy(warningMaterial);
    }
}
