using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

[RequireComponent(typeof(CircleCollider2D))]
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(SpriteRenderer))]
public class ExperiencePickup : MonoBehaviour
{
    private const string GemAssetPath = "Assets/Sprites/gem_round_16x16_12f_0d.png";
    private const string PickupSortingLayer = "Default";

    public static Sprite[] GlobalSprites;

    private static Sprite cachedFallbackSprite;
    private static Sprite[] cachedGemFrames;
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
            renderer.sprite = frames.Length > 0 ? frames[0] : GetFallbackSprite();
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
        if (!collision.CompareTag("Player"))
        {
            return;
        }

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

        return GetSprites();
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
            spriteRenderer.sprite = GetFallbackSprite();
            return;
        }

        animationFrame = Mathf.Clamp(animationFrame, 0, frames.Length - 1);
        spriteRenderer.sprite = frames[animationFrame];
    }

    private static Sprite[] GetSprites()
    {
        if (cachedGemFrames != null)
        {
            return cachedGemFrames;
        }

#if UNITY_EDITOR
        Object[] subAssets = AssetDatabase.LoadAllAssetRepresentationsAtPath(GemAssetPath);
        List<Sprite> sprites = new List<Sprite>();
        for (int i = 0; i < subAssets.Length; i++)
        {
            if (subAssets[i] is Sprite sprite)
            {
                if (IsValidGemFrame(sprite))
                {
                    sprites.Add(sprite);
                }
            }
        }

        if (sprites.Count > 0)
        {
            sprites.Sort((a, b) => ExtractFrameIndex(a.name).CompareTo(ExtractFrameIndex(b.name)));
            cachedGemFrames = sprites.ToArray();
            return cachedGemFrames;
        }
#endif

        cachedGemFrames = new[] { GetFallbackSprite() };
        return cachedGemFrames;
    }

    private static bool IsValidGemFrame(Sprite sprite)
    {
        Rect rect = sprite.rect;
        if (rect.width <= 0f || rect.height <= 0f)
        {
            return false;
        }

        float aspect = rect.width / rect.height;
        return rect.width <= rect.height * 1.35f && aspect >= 0.45f;
    }

    private static int ExtractFrameIndex(string spriteName)
    {
        int underscoreIndex = spriteName.LastIndexOf('_');
        if (underscoreIndex >= 0 && int.TryParse(spriteName.Substring(underscoreIndex + 1), out int parsed))
        {
            return parsed;
        }

        return 0;
    }

    private static Sprite GetFallbackSprite()
    {
        if (cachedFallbackSprite != null)
        {
            return cachedFallbackSprite;
        }

        const int size = 32;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.filterMode = FilterMode.Point;
        Color32[] pixels = new Color32[size * size];

        float center = (size - 1) * 0.5f;
        float radius = size * 0.28f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - center;
                float dy = y - center;
                bool inside = dx * dx + dy * dy <= radius * radius;
                pixels[y * size + x] = inside ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();
        cachedFallbackSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 32f);
        return cachedFallbackSprite;
    }
}