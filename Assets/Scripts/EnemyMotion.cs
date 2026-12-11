using UnityEngine;

// Keeps the animated picture separate from the body used for movement and collisions.
[DisallowMultipleComponent]
public sealed class EnemyMotion : MonoBehaviour
{
    private SpriteRenderer source;
    private SpriteRenderer picture;
    private Animator animator;
    private Rigidbody2D body;
    private Vector3 restPosition;
    private float phase;
    private bool flying;

    public void Configure(float targetHeight, bool flies)
    {
        source = GetComponent<SpriteRenderer>();
        if (source == null || source.sprite == null) return;
        flying = flies;
        animator = GetComponent<Animator>();
        body = GetComponent<Rigidbody2D>();
        float scale = targetHeight / Mathf.Max(0.01f, source.sprite.bounds.size.y);
        transform.localScale = new Vector3(scale, scale, 1f);
        var visual = new GameObject("EnemyVisual");
        visual.transform.SetParent(transform, false);
        picture = visual.AddComponent<SpriteRenderer>();
        restPosition = new Vector3(-source.sprite.bounds.center.x,
            -source.sprite.bounds.min.y - 0.15f / scale, 0f);
        visual.transform.localPosition = restPosition;
        source.forceRenderingOff = true;
        phase = Random.value * Mathf.PI * 2f;

        float width = Mathf.Clamp(source.sprite.bounds.size.x * scale * 0.4f, 0.65f, 1.05f);
        foreach (Collider2D collider in GetComponents<Collider2D>())
        {
            if (collider is BoxCollider2D box)
            {
                box.offset = Vector2.zero;
                box.size = new Vector2(width / scale, 0.55f / scale);
            }
        }
        CopyAppearance();
    }

    private void CopyAppearance()
    {
        picture.sprite = source.sprite;
        picture.color = source.color;
        picture.sharedMaterial = source.sharedMaterial;
        picture.sortingLayerID = source.sortingLayerID;
        picture.sortingOrder = source.sortingOrder;
        picture.flipX = source.flipX;
        picture.flipY = source.flipY;
        picture.enabled = source.enabled;
    }

    private void LateUpdate()
    {
        if (picture == null || source == null) return;
        CopyAppearance();
        float speed = body != null ? body.linearVelocity.magnitude : 0f;
        bool moving = speed > 0.12f;
        if (animator != null)
            animator.speed = moving ? Mathf.Clamp(speed / 2.5f, 0.65f, 1.45f) : flying ? 0.8f : 0f;
        if (Time.timeScale <= 0f) return;
        phase += Time.deltaTime * (flying ? 9f : 7f);
        float step = moving || flying ? Mathf.Sin(phase) : 0f;
        float scale = Mathf.Max(0.01f, Mathf.Abs(transform.localScale.y));
        picture.transform.localPosition = restPosition + Vector3.up * (Mathf.Abs(step) * (flying ? 0.06f : 0f) / scale);
        picture.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
    }

    private void OnDestroy()
    {
        if (source != null) source.forceRenderingOff = false;
    }
}
