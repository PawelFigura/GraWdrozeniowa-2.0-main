using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

internal static class GameUiStyle
{
    internal static readonly Color Ink = new Color32(20, 27, 30, 255);
    internal static readonly Color Panel = Color.clear;
    internal static readonly Color Card = new Color32(14, 27, 34, 168);
    internal static readonly Color Slate = new Color32(45, 59, 62, 255);
    internal static readonly Color Gold = new Color32(231, 189, 111, 255);
    internal static readonly Color Paper = new Color32(249, 242, 222, 255);
    internal static readonly Color Muted = new Color32(189, 204, 198, 255);

    internal static void SetupCanvas(CanvasScaler scaler)
    {
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1000f, 900f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
    }

    internal static void EnableMenuInput(EventSystem events)
    {
        if (events == null) return;
        events.sendNavigationEvents = true;
        if (events.TryGetComponent(out InputSystemUIInputModule module))
            module.deselectOnBackgroundClick = false;
    }

    internal static void Focus(Selectable control)
    {
        if (Application.isPlaying && EventSystem.current != null && control != null && control.IsActive() && control.IsInteractable())
            EventSystem.current.SetSelectedGameObject(control.gameObject);
    }

    internal static void Center(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, .5f);
        rect.localScale = Vector3.one;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    internal static void Surface(GameObject obj, Color color)
    {
        Image image = obj.GetComponent<Image>();
        image.sprite = null;
        image.color = color;
        if (obj.TryGetComponent(out Outline edge)) edge.enabled = false;
        if (color.a > 0f && !obj.TryGetComponent<CutCornerFace>(out _)) obj.AddComponent<CutCornerFace>();
    }

    internal static void Action(Button button, bool primary, float fontSize)
    {
        UiSelectionMark.EnableNavigation(button);
        Surface(button.gameObject, Color.white);
        button.targetGraphic = button.GetComponent<Image>();
        button.transition = Selectable.Transition.ColorTint;
        ColorBlock colors = ColorBlock.defaultColorBlock;
        colors.normalColor = primary ? Gold : Slate;
        colors.highlightedColor = primary ? Paper : new Color32(64, 81, 81, 255);
        colors.selectedColor = colors.highlightedColor;
        colors.pressedColor = primary ? new Color32(221, 180, 103, 255) : Ink;
        colors.disabledColor = new Color32(54, 57, 55, 255);
        button.colors = colors;

        foreach (TextMeshProUGUI label in button.GetComponentsInChildren<TextMeshProUGUI>(true))
        {
            label.color = primary ? Ink : Paper;
            label.fontSize = fontSize;
            label.fontStyle = FontStyles.Bold;
            label.raycastTarget = false;
        }
    }
}
