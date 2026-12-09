using System.Collections.Generic;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

[RequireComponent(typeof(CircleCollider2D))]
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(SpriteRenderer))]
public class StagePickup : MonoBehaviour
{
    private const string CoinFolderPath = "Assets/Sprites/coin";
    private const string PickupSortingLayer = "Default";

    public enum PickupType
    {
        Heal,
        Magnet
    }

    private static readonly List<StagePickup> ActivePickups = new List<StagePickup>();
    private static readonly Dictionary<PickupType, Sprite> FallbackSpriteCache = new Dictionary<PickupType, Sprite>();
    private static Sprite[] cachedCoinFrames;

    [SerializeField] private PickupType pickupType;
    [SerializeField] private int healAmount = 2;
    [SerializeField] private float animationFps = 10f;

    public static int ActiveCount => ActivePickups.Count;

    private SpriteRenderer spriteRenderer;
    private float animationTime;
    private int animationFrame;

    public static void Create(Vector3 position, PickupType type)
    {
        GameObject pickup = new GameObject(type + "Pickup");
        pickup.transform.position = new Vector3(position.x, position.y, 0f);

        SpriteRenderer renderer = pickup.AddComponent<SpriteRenderer>();
        Sprite[] frames = GetCoinFrames();
        renderer.sprite = frames.Length > 0 ? frames[0] : GetFallbackSprite(type);
        renderer.color = type == PickupType.Heal
            ? new Color(1f, 0.92f, 0.92f, 1f)
            : new Color(0.88f, 1f, 1f, 1f);
        renderer.sortingLayerName = PickupSortingLayer;
        renderer.sortingOrder = 0;
        pickup.transform.localScale = Vector3.one * 3.8f;

        CircleCollider2D collider = pickup.AddComponent<CircleCollider2D>();
        collider.isTrigger = true;
        collider.radius = 0.58f;

        Rigidbody2D body = pickup.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.simulated = true;

        StagePickup stagePickup = pickup.AddComponent<StagePickup>();
        stagePickup.pickupType = type;
    }

    private void OnEnable()
    {
        if (!ActivePickups.Contains(this))
        {
            ActivePickups.Add(this);
        }

        spriteRenderer = GetComponent<SpriteRenderer>();
        animationFrame = Random.Range(0, Mathf.Max(1, GetCoinFrames().Length));
        animationTime = Random.value;
        ApplyAnimationFrame();
    }

    private void OnDisable()
    {
        ActivePickups.Remove(this);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (!collision.CompareTag("Player"))
        {
            return;
        }

        switch (pickupType)
        {
            case PickupType.Heal:
                Health health = collision.GetComponent<Health>();
                if (health != null)
                {
                    health.Heal(healAmount);
                }
                break;
            case PickupType.Magnet:
                ExperiencePickup.StartVacuumAll(collision.transform, 28f);
                break;
        }

        Destroy(gameObject);
    }

    private void Update()
    {
        Sprite[] frames = GetCoinFrames();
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
            return;
        }

        Sprite[] frames = GetCoinFrames();
        if (frames.Length > 0)
        {
            animationFrame = Mathf.Clamp(animationFrame, 0, frames.Length - 1);
            spriteRenderer.sprite = frames[animationFrame];
            return;
        }

        spriteRenderer.sprite = GetFallbackSprite(pickupType);
    }

    private static Sprite[] GetCoinFrames()
    {
        if (cachedCoinFrames != null)
        {
            return cachedCoinFrames;
        }

#if UNITY_EDITOR
        List<Sprite> sprites = new List<Sprite>();
        for (int i = 1; i <= 10; i++)
        {
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(CoinFolderPath + "/coin" + i + ".png");
            if (sprite != null)
            {
                sprites.Add(sprite);
            }
        }

        if (sprites.Count > 0)
        {
            cachedCoinFrames = sprites.ToArray();
            return cachedCoinFrames;
        }
#endif

        cachedCoinFrames = new Sprite[0];
        return cachedCoinFrames;
    }

    private static Sprite GetFallbackSprite(PickupType type)
    {
        if (FallbackSpriteCache.TryGetValue(type, out Sprite sprite))
        {
            return sprite;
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
                bool draw = false;
                if (type == PickupType.Heal)
                {
                    draw = Mathf.Abs(x - center) <= 3f && Mathf.Abs(y - center) <= radius
                        || Mathf.Abs(y - center) <= 3f && Mathf.Abs(x - center) <= radius;
                }
                else
                {
                    float dx = x - center;
                    float dy = y - center;
                    draw = dx * dx + dy * dy <= radius * radius;
                    if (draw && x > center + 4f)
                    {
                        draw = false;
                    }
                }

                pixels[y * size + x] = draw ? new Color32(255, 255, 255, 255) : new Color32(0, 0, 0, 0);
            }
        }

        texture.SetPixels32(pixels);
        texture.Apply();
        sprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 32f);
        FallbackSpriteCache[type] = sprite;
        return sprite;
    }
}
