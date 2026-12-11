using UnityEngine;

public sealed class BossProjectile : MonoBehaviour
{
    private float expiresAt;
    private bool spent;

    public static GameObject Create(Vector2 position, Vector2 direction, Color color)
    {
        var projectile = new GameObject("Boss bolt");
        projectile.transform.position = position;
        projectile.transform.localScale = Vector3.one * 2f;
        var renderer = projectile.AddComponent<SpriteRenderer>();
        renderer.sprite = CemeteryLoot.Frames(CemeteryLoot.Crystal)[0];
        renderer.color = color;
        renderer.sortingLayerName = "Player";
        renderer.sortingOrder = 20;
        var collider = projectile.AddComponent<CircleCollider2D>();
        collider.radius = 0.12f;
        collider.isTrigger = true;
        var body = projectile.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.linearVelocity = direction.normalized * 5f;
        projectile.AddComponent<BossProjectile>().expiresAt = Time.time + 6f;
        return projectile;
    }

    private void Update()
    {
        if (Time.time >= expiresAt) Destroy(gameObject);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (spent) return;
        if (Health.TryGetFromCollider(other, out Health health) && health.IsPlayer)
        {
            spent = true;
            health.TryTakeDamage(2);
            Destroy(gameObject);
        }
        else if ((SpawnPointValidator.ObstacleMask.value & (1 << other.gameObject.layer)) != 0)
        {
            spent = true;
            Destroy(gameObject);
        }
    }
}
