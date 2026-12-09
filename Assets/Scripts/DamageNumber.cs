using TMPro;
using UnityEngine;

/// <summary>Pojedyncza pływająca liczba (TextMeshPro w świecie). Zarządzana przez pulę w CombatJuice.</summary>
[RequireComponent(typeof(TextMeshPro))]
public class DamageNumber : MonoBehaviour
{
    private TextMeshPro text;
    private System.Action<DamageNumber> released;

    private Vector3 startPosition;
    private Vector2 travel;
    private Color color;
    private float age;
    private float lifetime;
    private float popTime;
    private int amount;
    private bool heal;

    public bool IsActive { get; private set; }
    public int TargetId { get; private set; }
    public float Age => age;
    public float SizeMultiplier { get; private set; }

    public void Init(System.Action<DamageNumber> onReleased, int sortingLayerId, int sortingOrder, bool outline)
    {
        released = onReleased;
        text = GetComponent<TextMeshPro>();
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.fontStyle = FontStyles.Bold;
        text.rectTransform.sizeDelta = new Vector2(6f, 2f);

        if (outline)
        {
            text.outlineWidth = 0.22f;
            text.outlineColor = new Color32(0, 0, 0, 255);
        }

        MeshRenderer meshRenderer = GetComponent<MeshRenderer>();
        if (meshRenderer != null)
        {
            meshRenderer.sortingLayerID = sortingLayerId;
            meshRenderer.sortingOrder = sortingOrder;
        }

        IsActive = false;
        gameObject.SetActive(false);
    }

    public void Show(int targetId, int value, bool isHeal, Vector3 position, Color tint, float fontSize, float duration, Vector2 travelVector, float sizeMultiplier)
    {
        TargetId = targetId;
        amount = value;
        heal = isHeal;
        startPosition = position;
        travel = travelVector;
        color = tint;
        lifetime = Mathf.Max(0.1f, duration);
        age = 0f;
        popTime = 0f;
        SizeMultiplier = sizeMultiplier;

        text.fontSize = fontSize;
        text.color = tint;
        UpdateText();

        transform.position = position;
        transform.localScale = Vector3.one * 1.5f;
        IsActive = true;
        gameObject.SetActive(true);
    }

    /// <summary>Scala kolejne trafienie w tego samego wroga w jedną liczbę.</summary>
    public void Merge(int value, Color tint, float sizeMultiplier, float fontSize)
    {
        amount += value;
        UpdateText();
        popTime = 0f;

        if (sizeMultiplier > SizeMultiplier)
        {
            SizeMultiplier = sizeMultiplier;
            color = tint;
            text.fontSize = fontSize;
        }
    }

    public void Release()
    {
        if (!IsActive)
        {
            return;
        }

        IsActive = false;
        gameObject.SetActive(false);
        released?.Invoke(this);
    }

    private void UpdateText()
    {
        if (heal)
        {
            text.SetText("+{0:0}", amount);
        }
        else
        {
            text.SetText("{0:0}", amount);
        }
    }

    private void Update()
    {
        if (!IsActive || Time.timeScale <= 0f)
        {
            return;
        }

        float dt = Time.unscaledDeltaTime;
        age += dt;
        popTime += dt;

        float t = age / lifetime;
        if (t >= 1f)
        {
            Release();
            return;
        }

        float ease = 1f - (1f - t) * (1f - t);
        transform.position = startPosition + new Vector3(travel.x * ease, travel.y * ease, 0f);

        float pop = popTime < 0.12f ? Mathf.Lerp(1.5f, 1f, popTime / 0.12f) : 1f;
        float shrink = t > 0.75f ? Mathf.Lerp(1f, 0.75f, (t - 0.75f) / 0.25f) : 1f;
        transform.localScale = Vector3.one * (pop * shrink);

        Color c = color;
        c.a = t > 0.5f ? 1f - (t - 0.5f) / 0.5f : 1f;
        text.color = c;
    }
}