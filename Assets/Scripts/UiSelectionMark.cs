using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Selectable))]
public sealed class UiSelectionMark : MonoBehaviour, ISelectHandler
{
    internal static void EnableNavigation(Selectable control)
    {
        Navigation nav = control.navigation;
        nav.mode = Navigation.Mode.Automatic;
        control.navigation = nav;
        if (!control.TryGetComponent<UiSelectionMark>(out _)) control.gameObject.AddComponent<UiSelectionMark>();
    }

    public void OnSelect(BaseEventData data)
    {
        var scroll = GetComponentInParent<ScrollRect>();
        if (scroll == null || !scroll.vertical) return;
        Canvas.ForceUpdateCanvases();
        var viewport = scroll.viewport;
        Transform tile = transform.parent == scroll.content ? transform : transform.parent;
        Bounds bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(viewport, tile);
        float adjustment = bounds.min.y < viewport.rect.yMin ? viewport.rect.yMin - bounds.min.y
            : Mathf.Min(0f, viewport.rect.yMax - bounds.max.y);
        float travel = scroll.content.rect.height - viewport.rect.height;
        if (travel > 0f && adjustment != 0f)
            scroll.verticalNormalizedPosition = Mathf.Clamp01(scroll.verticalNormalizedPosition - adjustment / travel);
    }

}
