using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(Rigidbody2D))]
public class EnemyFollow : MonoBehaviour
{
    private static readonly List<EnemyFollow> Active = new List<EnemyFollow>(128);
    private static PhysicsMaterial2D slideMaterial;

    public static int ActiveCount => Active.Count;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Active.Clear();
        slideMaterial = null;
    }

    public float speed = 2f;
    public float facingThreshold = 0.01f;
    public float contactKnockbackDuration = 0.3f;

    [Header("Ściany")]
    public bool avoidWalls = true;
    [Tooltip("Jak daleko przed wrogiem szukamy ściany (jednostki świata).")]
    public float probeDistance = 0.9f;
    [Tooltip("Co ile sekund sprawdzamy postęp ruchu.")]
    public float stuckCheckInterval = 0.2f;
    [Tooltip("Jaki ułamek spodziewanego dystansu musi pokonać wróg, żeby nie uznać go za zablokowanego.")]
    [Range(0.05f, 0.9f)] public float stuckProgressFactor = 0.25f;
    public float sidestepDuration = 0.4f;

    [Header("Separacja (rozpychanie wrogów)")]
    public bool separation = true;
    public float separationRadius = 0.8f;
    [Tooltip("Siła rozpychania jako ułamek prędkości wroga.")]
    public float separationStrength = 0.9f;

    private Transform player;
    private Rigidbody2D rb;

    private Vector2 knockbackVelocity;
    private float knockbackUntilTime;
    private float knockbackDuration;
    private bool knockbackDecays;

    // ściany
    private readonly RaycastHit2D[] castHits = new RaycastHit2D[1];
    private float probeRadius = 0.3f;
    private bool probeHit;
    private Vector2 probeNormal;
    private Vector2 contactNormal;
    private float contactTime = -10f;
    private float sideSign = 1f;
    private float sidestepUntil;
    private float nextStuckCheck;
    private Vector2 lastCheckPos;

    // separacja
    private Vector2 cachedSeparation;

    private int stepCounter;
    private int facingSide; // 0 = nie ustawiono, 1 = prawo, -1 = lewo

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        ConfigureBody();
        sideSign = Random.value < 0.5f ? -1f : 1f;
    }

    private void OnEnable()
    {
        if (!Active.Contains(this))
        {
            Active.Add(this);
        }

        lastCheckPos = rb != null ? rb.position : (Vector2)transform.position;
        nextStuckCheck = Time.time + stuckCheckInterval;
    }

    private void OnDisable()
    {
        Active.Remove(this);
    }

    private void Start()
    {
        TryFindPlayer();

        Collider2D col = GetComponent<Collider2D>();
        if (col != null)
        {
            Vector3 e = col.bounds.extents;
            probeRadius = Mathf.Max(0.1f, Mathf.Min(e.x, e.y) * 0.9f);
        }
    }

    private void ConfigureBody()
    {
        rb.bodyType = RigidbodyType2D.Dynamic;   // Kinematic przenika przez ściany
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.linearDamping = 0f;

        if (slideMaterial == null)
        {
            slideMaterial = new PhysicsMaterial2D("EnemySlide")
            {
                friction = 0f,
                bounciness = 0f
            };
        }

        rb.sharedMaterial = slideMaterial;
    }

    public void SetTarget(Transform target)
    {
        player = target;
    }

    private void FixedUpdate()
    {
        stepCounter++;

        if (player == null)
        {
            TryFindPlayer();
            rb.linearVelocity = Vector2.zero;
            if (player == null)
            {
                return;
            }
        }

        float now = Time.time;
        Vector2 pos = rb.position;

        if (now < knockbackUntilTime)
        {
            float k = 1f;
            if (knockbackDecays && knockbackDuration > 0.0001f)
            {
                k = Mathf.Clamp01((knockbackUntilTime - now) / knockbackDuration);
            }

            rb.linearVelocity = knockbackVelocity * k;

            // odrzut nie liczy się jako "brak postępu"
            lastCheckPos = pos;
            nextStuckCheck = now + stuckCheckInterval;
            UpdateFacing();
            return;
        }

        Vector2 toPlayer = (Vector2)player.position - pos;
        Vector2 baseDir = toPlayer.sqrMagnitude > 0.0001f ? toPlayer.normalized : Vector2.zero;

        Vector2 desired = avoidWalls ? SlideAlongWall(pos, baseDir) : baseDir;
        desired = ResolveStuck(pos, now, toPlayer, baseDir, desired);

        Vector2 velocity = desired * speed;

        if (separation)
        {
            Vector2 push = GetSeparation(pos);
            push = RemoveIntoWallComponent(push);
            velocity += push;
        }

        float maxSpeed = speed * 1.5f;
        if (velocity.sqrMagnitude > maxSpeed * maxSpeed)
        {
            velocity = velocity.normalized * maxSpeed;
        }

        rb.linearVelocity = velocity;
        UpdateFacing();
    }

    // ---------- Ściany ----------

    private bool TryGetWallNormal(out Vector2 normal)
    {
        if (probeHit)
        {
            normal = probeNormal;
            return true;
        }

        if (Time.fixedTime - contactTime < 0.15f)
        {
            normal = contactNormal;
            return true;
        }

        normal = Vector2.zero;
        return false;
    }

    private Vector2 SlideAlongWall(Vector2 pos, Vector2 desired)
    {
        if (desired == Vector2.zero || !SpawnPointValidator.HasMask)
        {
            return desired;
        }

        // sonda co drugi krok FixedUpdate (rozłożona w czasie między wrogami)
        if (((stepCounter + GetInstanceID()) & 1) == 0)
        {
            ContactFilter2D filter = new ContactFilter2D { useTriggers = false };
            filter.SetLayerMask(SpawnPointValidator.ObstacleMask);

            int hits = Physics2D.CircleCast(pos, probeRadius, desired, filter, castHits, probeDistance);
            probeHit = hits > 0;
            if (probeHit)
            {
                probeNormal = castHits[0].normal;
            }
        }

        if (!TryGetWallNormal(out Vector2 normal))
        {
            return desired;
        }

        float dot = Vector2.Dot(desired, normal);
        if (dot >= 0f)
        {
            return desired; // ruch już oddala od ściany
        }

        Vector2 slide = desired - normal * dot;
        if (slide.sqrMagnitude < 0.04f)
        {
            // uderzenie prosto w ścianę: wybierz stronę
            slide = new Vector2(-normal.y, normal.x) * sideSign;
        }

        return slide.normalized;
    }

    private Vector2 ResolveStuck(Vector2 pos, float now, Vector2 toPlayer, Vector2 baseDir, Vector2 steered)
    {
        if (now >= nextStuckCheck)
        {
            float moved = (pos - lastCheckPos).magnitude;
            float expected = speed * stuckCheckInterval;

            if (now >= sidestepUntil && moved < expected * stuckProgressFactor && toPlayer.magnitude > 1.5f)
            {
                sideSign = -sideSign;
                sidestepUntil = now + sidestepDuration;
            }

            lastCheckPos = pos;
            nextStuckCheck = now + stuckCheckInterval;
        }

        if (now < sidestepUntil && baseDir != Vector2.zero)
        {
            Vector2 side = new Vector2(-baseDir.y, baseDir.x) * sideSign;
            return (steered * 0.35f + side).normalized;
        }

        return steered;
    }

    private Vector2 RemoveIntoWallComponent(Vector2 push)
    {
        if (push == Vector2.zero || !TryGetWallNormal(out Vector2 normal))
        {
            return push;
        }

        float dot = Vector2.Dot(push, normal);
        return dot < 0f ? push - normal * dot : push;
    }

    private void OnCollisionStay2D(Collision2D collision)
    {
        RecordWallContact(collision);
    }

    private void OnCollisionEnter2D(Collision2D collision)
    {
        RecordWallContact(collision);
    }

    private void RecordWallContact(Collision2D collision)
    {
        if (!SpawnPointValidator.HasMask || collision.contactCount == 0)
        {
            return;
        }

        int layerBit = 1 << collision.gameObject.layer;
        if ((SpawnPointValidator.ObstacleMask.value & layerBit) == 0)
        {
            return;
        }

        ContactPoint2D contact = collision.GetContact(0);
        Vector2 n = contact.normal;

        // normalna ma wskazywać od ściany w stronę wroga
        if (Vector2.Dot(n, rb.position - contact.point) < 0f)
        {
            n = -n;
        }

        contactNormal = n.normalized;
        contactTime = Time.fixedTime;
    }

    // ---------- Separacja ----------

    private Vector2 GetSeparation(Vector2 pos)
    {
        // przeliczamy co 2. krok (rozłożone między wrogami), pomiędzy używamy wartości z cache
        if (((stepCounter + GetInstanceID()) & 1) == 0)
        {
            Vector2 push = Vector2.zero;
            float radius = Mathf.Max(0.1f, separationRadius);
            float radiusSqr = radius * radius;

            for (int i = 0; i < Active.Count; i++)
            {
                EnemyFollow other = Active[i];
                if (other == null || other == this)
                {
                    continue;
                }

                Vector2 delta = pos - other.rb.position;
                float sqr = delta.sqrMagnitude;
                if (sqr >= radiusSqr)
                {
                    continue;
                }

                if (sqr < 0.0001f)
                {
                    push += Random.insideUnitCircle;
                    continue;
                }

                float dist = Mathf.Sqrt(sqr);
                push += delta / dist * (1f - dist / radius);
            }

            if (push.sqrMagnitude > 1f)
            {
                push.Normalize();
            }

            cachedSeparation = push * (separationStrength * speed);
        }

        return cachedSeparation;
    }

    // ---------- Odrzut ----------

    /// <summary>Odrzut po kontakcie z graczem (stała prędkość, jak dotychczas).</summary>
    public void ApplyContactKnockback(Vector2 sourcePosition, float force)
    {
        Vector2 awayDirection = ((Vector2)transform.position - sourcePosition).normalized;
        if (awayDirection.sqrMagnitude <= 0.001f)
        {
            awayDirection = Random.insideUnitCircle.normalized;
        }

        knockbackVelocity = awayDirection * Mathf.Max(0f, force);
        knockbackDuration = contactKnockbackDuration;
        knockbackUntilTime = Time.time + contactKnockbackDuration;
        knockbackDecays = false;
    }

    /// <summary>Krótki, wygasający odrzut po trafieniu. Nie przerywa trwającego odrzutu kontaktowego.</summary>
    public void ApplyHitKnockback(Vector2 sourcePosition, float force, float duration)
    {
        if (force <= 0f || duration <= 0f)
        {
            return;
        }

        bool active = Time.time < knockbackUntilTime;
        if (active && !knockbackDecays)
        {
            return;
        }

        Vector2 away = (Vector2)transform.position - sourcePosition;
        if (away.sqrMagnitude <= 0.0001f)
        {
            away = Vector2.right;
        }

        knockbackVelocity = away.normalized * force;
        knockbackDuration = duration;
        knockbackUntilTime = Time.time + duration;
        knockbackDecays = true;
    }

    private void TryFindPlayer()
    {
        GameObject foundPlayer = GameObject.FindGameObjectWithTag("Player");
        if (foundPlayer != null)
        {
            player = foundPlayer.transform;
        }
    }

    private void UpdateFacing()
    {
        if (player == null) return;

        float deltaX = player.position.x - transform.position.x;

        if (Mathf.Abs(deltaX) < facingThreshold) return;

        int side = deltaX < 0f ? -1 : 1;
        if (side == facingSide) return; // rotację ustawiamy tylko przy zmianie strony

        facingSide = side;
        transform.rotation = Quaternion.Euler(0f, side < 0 ? 180f : 0f, 0f);
    }
}