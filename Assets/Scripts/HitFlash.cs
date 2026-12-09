using UnityEngine;

/// <summary>
/// Flash koloru + scale punch. Doklejany automatycznie przez CombatJuice przy pierwszym trafieniu.
/// Działa w czasie nieskalowanym (flash jest widoczny także podczas hit-stopu), a przy timeScale = 0 zamarza.
/// </summary>
[DisallowMultipleComponent]
public class HitFlash : MonoBehaviour
{
    private SpriteRenderer[] renderers;
    private Color[] baseColors;
    private Material[] baseMaterials;
    private Vector3 baseScale;
    private bool allowPunch;

    private bool flashing;
    private bool materialSwapped;
    private bool punching;
    private float flashLeft;
    private float punchLeft;
    private float punchDuration;
    private float punchAmount;
    private Color flashColor;
    private Material flashMaterial;

    public Color BaseColor
    {
        get
        {
            if (baseColors != null && baseColors.Length > 0)
            {
                Color c = baseColors[0];
                c.a = 1f;
                return c;
            }

            return Color.white;
        }
    }

    private void Awake()
    {
        renderers = GetComponentsInChildren<SpriteRenderer>(true);
        baseColors = new Color[renderers.Length];
        baseMaterials = new Material[renderers.Length];
        Capture();
        baseScale = transform.localScale;
        allowPunch = !CompareTag("Player"); // PlayerMovement sam zarządza skalą (flip)
        enabled = false;
    }

    private void OnDisable()
    {
        Restore();
    }

    public void Play(Color color, float duration, float punch, float punchTime, Material material)
    {
        if (renderers == null || renderers.Length == 0)
        {
            return;
        }

        if (!flashing)
        {
            Capture();
        }

        flashColor = color;
        flashMaterial = material;
        flashLeft = Mathf.Max(0.01f, duration);
        ApplyFlash();

        if (allowPunch && punch > 0f)
        {
            if (!punching)
            {
                baseScale = transform.localScale;
            }

            punching = true;
            punchAmount = punch;
            punchDuration = Mathf.Max(0.02f, punchTime);
            punchLeft = punchDuration;
        }

        enabled = true;
    }

    private void Update()
    {
        if (Time.timeScale <= 0f)
        {
            return;
        }

        float dt = Time.unscaledDeltaTime;

        if (flashing)
        {
            flashLeft -= dt;
            if (flashLeft <= 0f)
            {
                RestoreVisuals();
            }
        }

        if (punching)
        {
            punchLeft -= dt;
            if (punchLeft <= 0f)
            {
                transform.localScale = baseScale;
                punching = false;
            }
            else
            {
                float t = 1f - Mathf.Clamp01(punchLeft / punchDuration);
                float factor = 1f + punchAmount * (1f - t) * (1f - t);
                transform.localScale = baseScale * factor;
            }
        }

        if (!flashing && !punching)
        {
            enabled = false;
        }
    }

    private void Capture()
    {
        for (int i = 0; i < renderers.Length; i++)
        {
            if (renderers[i] == null)
            {
                continue;
            }

            baseColors[i] = renderers[i].color;
            baseMaterials[i] = renderers[i].sharedMaterial;
        }
    }

    private void ApplyFlash()
    {
        flashing = true;
        materialSwapped = flashMaterial != null;

        for (int i = 0; i < renderers.Length; i++)
        {
            SpriteRenderer r = renderers[i];
            if (r == null)
            {
                continue;
            }

            Color c = flashColor;
            c.a = baseColors[i].a;
            r.color = c;

            if (flashMaterial != null)
            {
                r.sharedMaterial = flashMaterial;
            }
        }
    }

    private void RestoreVisuals()
    {
        if (!flashing)
        {
            return;
        }

        flashing = false;
        for (int i = 0; i < renderers.Length; i++)
        {
            SpriteRenderer r = renderers[i];
            if (r == null)
            {
                continue;
            }

            r.color = baseColors[i];
            if (materialSwapped)
            {
                r.sharedMaterial = baseMaterials[i];
            }
        }

        materialSwapped = false;
    }

    private void Restore()
    {
        RestoreVisuals();

        if (punching)
        {
            transform.localScale = baseScale;
            punching = false;
        }
    }
}