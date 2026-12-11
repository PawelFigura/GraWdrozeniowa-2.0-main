using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(BoxCollider2D))]
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(SpriteRenderer))]
public class ChestPickup : MonoBehaviour
{
    private const string PickupSortingLayer = "Default";

    public static Sprite[] GlobalSprites;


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
    private bool collected;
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
        collected = false;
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
        if (collected || !collision.CompareTag("Player"))
        {
            return;
        }

        collected = true;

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

        return CemeteryLoot.Frames(CemeteryLoot.Chest + Mathf.Clamp(tier, 0, 8));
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
            spriteRenderer.sprite = CemeteryLoot.Frames(CemeteryLoot.Chest)[0];
            return;
        }

        animationFrame = Mathf.Clamp(animationFrame, 0, frames.Length - 1);
        spriteRenderer.sprite = frames[animationFrame] != null ? frames[animationFrame] : CemeteryLoot.Frames(CemeteryLoot.Chest)[0];
    }
}
