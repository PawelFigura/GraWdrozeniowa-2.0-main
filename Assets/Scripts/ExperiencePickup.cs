using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(CircleCollider2D))]
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(SpriteRenderer))]
public class ExperiencePickup : MonoBehaviour
{
    private const string PickupSortingLayer = "Default";

    public static Sprite[] GlobalSprites;

    private static readonly List<ExperiencePickup> ActivePickups = new List<ExperiencePickup>();

    [SerializeField] private int amount = 1;
    [SerializeField] private float magnetSpeed = 8f;
    [SerializeField] private float animationFps = 12f;

    [Header("Inspector Sprites (opcjonalne)")]
    [SerializeField] private Sprite[] inspectorSprites;

    private Transform player;
    private PlayerStatsRuntime playerStats;
    private float forcedMagnetSpeed;
    private bool forceVacuum;
    private SpriteRenderer spriteRenderer;
    private bool collected;
    private float animationTime;
    private int animationFrame;

    public static void Create(Vector3 position, int xpAmount, Sprite[] customSprites = null)
    {
        GameObject pickup = new GameObject("ExperiencePickup");
        pickup.transform.position = new Vector3(position.x, position.y, 0f);
        pickup.transform.localScale = Vector3.one * 3.6f;

        ExperiencePickup pickupComponent = pickup.AddComponent<ExperiencePickup>();
        pickupComponent.amount = xpAmount;

        CircleCollider2D collider = pickup.GetComponent<CircleCollider2D>();
        if (collider != null)
        {
            collider.isTrigger = true;
            collider.radius = 0.5f;
        }

        Rigidbody2D body = pickup.GetComponent<Rigidbody2D>();
        if (body != null)
        {
            body.bodyType = RigidbodyType2D.Kinematic;
            body.simulated = true;
        }

        SpriteRenderer renderer = pickup.GetComponent<SpriteRenderer>();
        pickupComponent.spriteRenderer = renderer;

        if (customSprites != null && customSprites.Length > 0)
        {
            pickupComponent.inspectorSprites = customSprites;
            GlobalSprites = customSprites;
        }

        Sprite[] frames = pickupComponent.GetActiveSprites();
        if (renderer != null)
        {
            renderer.color = Color.white;
            renderer.sortingLayerName = PickupSortingLayer;
            renderer.sortingOrder = 0;
            renderer.sprite = frames.Length > 0 ? frames[0] : CemeteryLoot.Frames(CemeteryLoot.Crystal)[0];
        }
    }

    public static void StartVacuumAll(Transform target, float speed)
    {
        foreach (ExperiencePickup pickup in ActivePickups)
        {
            if (pickup == null)
            {
                continue;
            }

            pickup.player = target;
            pickup.forceVacuum = true;
            pickup.forcedMagnetSpeed = Mathf.Max(speed, pickup.magnetSpeed);
        }
    }

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        CacheInspectorSpritesToGlobal();
    }

    private void OnEnable()
    {
        collected = false;
        if (!ActivePickups.Contains(this))
        {
            ActivePickups.Add(this);
        }

        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
        }

        CacheInspectorSpritesToGlobal();
    }

    private void OnDisable()
    {
        ActivePickups.Remove(this);
    }

    private void Start()
    {
        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
        }

        Sprite[] frames = GetActiveSprites();
        animationFrame = Random.Range(0, Mathf.Max(1, frames.Length));
        animationTime = Random.value;
        ApplyAnimationFrame();
        FindPlayer();
    }

    private void Update()
    {
        UpdateAnimation();

        if (player == null || playerStats == null)
        {
            FindPlayer();
            return;
        }

        float distance = Vector2.Distance(transform.position, player.position);
        if (forceVacuum || distance <= playerStats.PickupRange)
        {
            transform.position = Vector3.MoveTowards(
                transform.position,
                player.position,
                (forceVacuum ? forcedMagnetSpeed : magnetSpeed) * Time.deltaTime
            );
        }
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collected || !collision.CompareTag("Player"))
        {
            return;
        }

        collected = true;

        GameManager.Instance?.AddExperience(amount);
        Destroy(gameObject);
    }

    private void FindPlayer()
    {
        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");
        if (playerObject == null)
        {
            return;
        }

        player = playerObject.transform;
        playerStats = playerObject.GetComponent<PlayerStatsRuntime>();
    }

    private void CacheInspectorSpritesToGlobal()
    {
        Sprite[] valid = ExtractValidSprites(inspectorSprites);
        if (valid != null && valid.Length > 0)
        {
            GlobalSprites = valid;
        }
    }

    private static Sprite[] ExtractValidSprites(Sprite[] source)
    {
        if (source == null || source.Length == 0)
        {
            return null;
        }

        List<Sprite> valid = new List<Sprite>();
        for (int i = 0; i < source.Length; i++)
        {
            if (source[i] != null)
            {
                valid.Add(source[i]);
            }
        }

        return valid.Count > 0 ? valid.ToArray() : null;
    }

    private Sprite[] GetActiveSprites()
    {
        Sprite[] validInspector = ExtractValidSprites(inspectorSprites);
        if (validInspector != null && validInspector.Length > 0)
        {
            return validInspector;
        }

        Sprite[] validGlobal = ExtractValidSprites(GlobalSprites);
        if (validGlobal != null && validGlobal.Length > 0)
        {
            return validGlobal;
        }

        return CemeteryLoot.Frames(CemeteryLoot.Crystal);
    }

    private void UpdateAnimation()
    {
        Sprite[] frames = GetActiveSprites();
        if (spriteRenderer == null || frames.Length <= 1)
        {
            return;
        }

        animationTime += Time.deltaTime * Mathf.Max(1f, animationFps);
        if (animationTime < 1f)
        {
            return;
        }

        int frameAdvance = Mathf.FloorToInt(animationTime);
        animationTime -= frameAdvance;
        animationFrame = (animationFrame + frameAdvance) % frames.Length;
        ApplyAnimationFrame();
    }

    private void ApplyAnimationFrame()
    {
        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer == null)
            {
                return;
            }
        }

        Sprite[] frames = GetActiveSprites();
        if (frames.Length == 0)
        {
            spriteRenderer.sprite = CemeteryLoot.Frames(CemeteryLoot.Crystal)[0];
            return;
        }

        animationFrame = Mathf.Clamp(animationFrame, 0, frames.Length - 1);
        spriteRenderer.sprite = frames[animationFrame];
    }
}
