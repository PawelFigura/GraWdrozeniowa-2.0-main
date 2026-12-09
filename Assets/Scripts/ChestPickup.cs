using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

[RequireComponent(typeof(BoxCollider2D))]
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(SpriteRenderer))]
public class ChestPickup : MonoBehaviour
{
    private const string ChestAssetPath = "Assets/Sprites/RPG Chests.png";
    private const string PickupSortingLayer = "Default";

    public static Sprite[] GlobalSprites;

    private static Sprite cachedFallbackSprite;
    private static Sprite[][] cachedChestFrames;

    [Header("Chest")]
    [SerializeField] private int currencyReward;
    [SerializeField] private int chestTier;
    [SerializeField] private float animationFps = 8f;

    [Header("Live Motion (jak w XP)")]
    [SerializeField] private float bobSpeed = 3.2f;
    [SerializeField] private float bobHeight = 0.06f;
    [SerializeField] private float pulseAmount = 0.05f;

    [Header("Inspector Sprites (opcjonalne)")]
    [SerializeField] private Sprite[] inspectorSprites;

    private SpriteRenderer spriteRenderer;
    private Vector3 basePosition;
    private Vector3 baseScale;
    private float motionPhase;
    private float animationTime;
    private int animationFrame;

    public static void Create(Vector3 position, int reward, int tier, Sprite[] customSprites = null)
    {
        GameObject chest = new GameObject("ChestPickup");
        Vector3 spawnPos = new Vector3(position.x, position.y, 0f);
        chest.transform.position = spawnPos;

        // Lekko powiększone pod PPU = 512 — w razie potrzeby zmień np. na 1.5f - 2.0f
        Vector3 targetScale = Vector3.one * 1.7f;
        chest.transform.localScale = targetScale;

        ChestPickup chestPickup = chest.AddComponent<ChestPickup>();
        chestPickup.currencyReward = Mathf.Max(1, reward);
        chestPickup.chestTier = Mathf.Clamp(tier, 0, 8);
        chestPickup.basePosition = spawnPos;
        chestPickup.baseScale = targetScale;
        chestPickup.motionPhase = Random.Range(0f, Mathf.PI * 2f);

        BoxCollider2D collider = chest.GetComponent<BoxCollider2D>();
        if (collider != null)
        {
            collider.isTrigger = true;
            collider.size = new Vector2(0.9f, 0.82f);
        }

        Rigidbody2D body = chest.GetComponent<Rigidbody2D>();
        if (body != null)
        {
            body.bodyType = RigidbodyType2D.Kinematic;
            body.simulated = true;
        }

        SpriteRenderer renderer = chest.GetComponent<SpriteRenderer>();
        chestPickup.spriteRenderer = renderer;

        if (customSprites != null && customSprites.Length > 0)
        {
            chestPickup.inspectorSprites = customSprites;
            GlobalSprites = customSprites;
        }

        chestPickup.ApplyFrame();
    }

    private void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
        basePosition = transform.position;
        baseScale = transform.localScale;
        motionPhase = Random.Range(0f, Mathf.PI * 2f);
        CacheInspectorSpritesToGlobal();
    }

    private void OnEnable()
    {
        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
        }

        if (baseScale == Vector3.zero)
        {
            baseScale = transform.localScale;
        }

        basePosition = transform.position;
        CacheInspectorSpritesToGlobal();
        animationFrame = 0;
        animationTime = 0f;
        ApplyFrame();
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
        }

        CacheInspectorSpritesToGlobal();
        ApplyFrame();
    }
#endif

    private void Update()
    {
        UpdateSpriteFrames();
        UpdateLiveMotion();
    }

    private void UpdateSpriteFrames()
    {
        Sprite[] frames = GetActiveFrames(chestTier);
        if (spriteRenderer == null || frames.Length <= 1)
        {
            return;
        }

        animationTime += Time.deltaTime * Mathf.Max(1f, animationFps);
        if (animationTime < 1f)
        {
            return;
        }

        int step = Mathf.FloorToInt(animationTime);
        animationTime -= step;
        animationFrame = (animationFrame + step) % frames.Length;
        ApplyFrame();
    }

    private void UpdateLiveMotion()
    {
        if (!Application.isPlaying)
        {
            return;
        }

        float t = Time.time * bobSpeed + motionPhase;
        float yOffset = Mathf.Sin(t) * bobHeight;
        float scaleFactor = 1f + Mathf.Sin(t * 1.3f) * pulseAmount;

        transform.position = basePosition + new Vector3(0f, yOffset, 0f);
        transform.localScale = baseScale * scaleFactor;
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!collision.CompareTag("Player"))
        {
            return;
        }

        GameManager.Instance?.OpenChestReward(currencyReward);
        Destroy(gameObject);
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

    private Sprite[] GetActiveFrames(int tier)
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

        return GetChestFrames(tier);
    }

    private void ApplyFrame()
    {
        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer == null)
            {
                return;
            }
        }

        spriteRenderer.color = Color.white;
        spriteRenderer.sortingLayerName = PickupSortingLayer;
        spriteRenderer.sortingOrder = 0;

        Sprite[] frames = GetActiveFrames(chestTier);
        if (frames.Length == 0)
        {
            spriteRenderer.sprite = GetFallbackSprite();
            return;
        }

        animationFrame = Mathf.Clamp(animationFrame, 0, frames.Length - 1);
        spriteRenderer.sprite = frames[animationFrame] != null ? frames[animationFrame] : GetFallbackSprite();
    }

    private static Sprite[] GetChestFrames(int tier)
    {
        if (cachedChestFrames == null)
        {
            cachedChestFrames = new Sprite[9][];
#if UNITY_EDITOR
            Object[] subAssets = AssetDatabase.LoadAllAssetRepresentationsAtPath(ChestAssetPath);
            Sprite[] sprites = ExtractAndSortSprites(subAssets);
            if (sprites.Length >= 36)
            {
                for (int column = 0; column < 9; column++)
                {
                    cachedChestFrames[column] = new[]
                    {
                        sprites[column],
                        sprites[column + 9],
                        sprites[column + 18],
                        sprites[column + 27]
                    };
                }
            }
#endif
        }

        if (cachedChestFrames == null || tier < 0 || tier >= cachedChestFrames.Length || cachedChestFrames[tier] == null)
        {
            return new[] { GetFallbackSprite() };
        }

        return cachedChestFrames[tier];
    }

    private static Sprite[] ExtractAndSortSprites(Object[] subAssets)
    {
        List<Sprite> sprites = new List<Sprite>();
        for (int i = 0; i < subAssets.Length; i++)
        {
            if (subAssets[i] is Sprite sprite)
            {
                sprites.Add(sprite);
            }
        }

        sprites.Sort((a, b) => ExtractIndex(a.name).CompareTo(ExtractIndex(b.name)));
        return sprites.ToArray();
    }

    private static int ExtractIndex(string spriteName)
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

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                bool inside = x >= 5 && x <= 26 && y >= 7 && y <= 24;
                bool lockArea = inside && x >= 14 && x <= 17 && y >= 11 && y <= 16;
                pixels[y * size + x] = inside
                    ? (lockArea ? new Color32(250, 195, 55, 255) : new Color32(140, 88, 36, 255))
                    : new Color32(0, 0, 0, 0);
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();
        cachedFallbackSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 32f);
        return cachedFallbackSprite;
    }
}