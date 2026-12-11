using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(CircleCollider2D))]
[RequireComponent(typeof(Rigidbody2D))]
[RequireComponent(typeof(SpriteRenderer))]
public class StagePickup : MonoBehaviour
{
    private const string PickupSortingLayer = "Default";

    public enum PickupType
    {
        Heal,
        Magnet
    }

    private static readonly List<StagePickup> ActivePickups = new List<StagePickup>();

    [SerializeField] private PickupType pickupType;
    [SerializeField] private int healAmount = 2;
    [SerializeField] private float animationFps = 10f;

    public static int ActiveCount => ActivePickups.Count;

    private SpriteRenderer spriteRenderer;
    private bool collected;
    private float animationTime;
    private int animationFrame;

    public static void Create(Vector3 position, PickupType type)
    {
        GameObject pickup = new GameObject(type + "Pickup");
        pickup.transform.position = new Vector3(position.x, position.y, 0f);

        SpriteRenderer renderer = pickup.AddComponent<SpriteRenderer>();
        renderer.sortingLayerName = PickupSortingLayer;
        renderer.sortingOrder = 20;
        pickup.transform.localScale = Vector3.one * 3.8f;

        CircleCollider2D collider = pickup.AddComponent<CircleCollider2D>();
        collider.isTrigger = true;
        collider.radius = 0.58f;

        Rigidbody2D body = pickup.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.simulated = true;

        StagePickup stagePickup = pickup.AddComponent<StagePickup>();
        stagePickup.pickupType = type;
        stagePickup.spriteRenderer = renderer;
        stagePickup.ApplyAnimationFrame();
    }

    private void OnEnable()
    {
        collected = false;
        if (!ActivePickups.Contains(this))
        {
            ActivePickups.Add(this);
        }

        spriteRenderer = GetComponent<SpriteRenderer>();
        animationFrame = Random.Range(0, Mathf.Max(1, GetFrames().Length));
        animationTime = Random.value;
        ApplyAnimationFrame();
    }

    private void OnDisable()
    {
        ActivePickups.Remove(this);
    }

    private void OnTriggerEnter2D(Collider2D collision)
    {
        if (collected || !collision.CompareTag("Player"))
        {
            return;
        }

        collected = true;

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
        Sprite[] frames = GetFrames();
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

        Sprite[] frames = GetFrames();
        animationFrame = Mathf.Clamp(animationFrame, 0, frames.Length - 1);
        spriteRenderer.sprite = frames[animationFrame];
    }

    private Sprite[] GetFrames()
    {
        return CemeteryLoot.Frames(pickupType == PickupType.Heal ? CemeteryLoot.Flask : CemeteryLoot.Magnet);
    }
}
