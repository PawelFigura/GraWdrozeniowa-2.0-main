using System.Collections.Generic;
using UnityEngine;

public class Bullet : MonoBehaviour, IPoolable
{
    [SerializeField] private float speed = 18f;
    [SerializeField] private int damage = 2;
    [SerializeField] private float lifeTime = 2f;

    private readonly HashSet<Health> hitEnemies = new HashSet<Health>();

    private Rigidbody2D rb;
    private SpriteRenderer spriteRenderer;

    private float defaultSpeed;
    private int defaultDamage;
    private float defaultLifeTime;
    private Vector3 baseScale;
    private Color baseColor = Color.white;

    private Vector2 moveDirection = Vector2.right;
    private int remainingHits = 1;
    private float age;
    private bool alive;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        spriteRenderer = GetComponent<SpriteRenderer>();

        defaultSpeed = speed;
        defaultDamage = damage;
        defaultLifeTime = lifeTime;
        baseScale = transform.localScale;
        if (spriteRenderer != null)
        {
            baseColor = spriteRenderer.color;
        }

        ResetRuntimeState();
    }

    // Wołane przez ObjectPool po wyjęciu z puli (po aktywacji i ustawieniu pozycji).
    public void OnGet()
    {
        ResetRuntimeState();

        if (rb != null)
        {
            rb.position = transform.position;
            rb.rotation = transform.eulerAngles.z;
            rb.angularVelocity = 0f;
        }

        ApplyVelocity();
    }

    // Wołane przez ObjectPool przed dezaktywacją.
    public void OnRelease()
    {
        alive = false;
        hitEnemies.Clear();

        if (rb != null)
        {
            rb.linearVelocity = Vector2.zero;
            rb.angularVelocity = 0f;
        }
    }

    private void ResetRuntimeState()
    {
        speed = defaultSpeed;
        damage = defaultDamage;
        lifeTime = defaultLifeTime;
        remainingHits = 1;
        age = 0f;
        alive = true;
        moveDirection = Vector2.right;
        hitEnemies.Clear();

        transform.localScale = baseScale;
        if (spriteRenderer != null)
        {
            spriteRenderer.color = baseColor;
        }

        ApplyVelocity();
    }

    private void Update()
    {
        if (!alive)
        {
            return;
        }

        age += Time.deltaTime;
        if (age >= lifeTime)
        {
            Release();
        }
    }

    public void SetDirection(Vector2 direction)
    {
        if (direction.sqrMagnitude > 0.0001f)
        {
            moveDirection = direction.normalized;
        }

        float angle = Mathf.Atan2(moveDirection.y, moveDirection.x) * Mathf.Rad2Deg;
        transform.rotation = Quaternion.AngleAxis(angle, Vector3.forward);
        ApplyVelocity();
    }

    public void Configure(int newDamage, float newScale, float newSpeed, int pierceCount = 0, float newLifetime = -1f, Color? tint = null)
    {
        damage = Mathf.Max(1, newDamage);
        speed = Mathf.Max(1f, newSpeed);
        remainingHits = Mathf.Max(1, pierceCount + 1);
        transform.localScale = new Vector3(newScale, newScale, 1f);

        if (newLifetime > 0f)
        {
            lifeTime = newLifetime;
        }

        if (tint.HasValue && spriteRenderer != null)
        {
            spriteRenderer.color = tint.Value;
        }

        ApplyVelocity();
    }

    private void ApplyVelocity()
    {
        if (rb != null)
        {
            rb.linearVelocity = moveDirection * speed;
        }
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        HandleHit(other);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        HandleHit(collision.collider);
    }

    private void HandleHit(Collider2D other)
    {
        if (!alive || other == null || !other.CompareTag("Enemy"))
        {
            return;
        }

        if (Health.TryGetFromCollider(other, out Health enemyHealth))
        {
            if (enemyHealth.IsDead || hitEnemies.Contains(enemyHealth))
            {
                return;
            }

            hitEnemies.Add(enemyHealth);
            enemyHealth.TakeDamage(damage);
        }

        remainingHits--;
        if (remainingHits <= 0)
        {
            Release();
        }
    }

    private void Release()
    {
        if (!alive)
        {
            return;
        }

        alive = false;
        ObjectPool.Despawn(gameObject); // bez PooledObject zadziała jak Destroy
    }
}