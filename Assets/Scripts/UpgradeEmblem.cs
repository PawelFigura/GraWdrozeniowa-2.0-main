using UnityEngine;
using UnityEngine.UI;

internal static class UpgradeEmblem
{
    internal enum Symbol { Blade, Heart, Boot, Magnet, Bolt, Quiver, Charm, Bow, Pause }
    private static readonly Sprite[] sprites = new Sprite[(int)Symbol.Pause + 1];

    internal static void Place(Transform parent, Symbol shape, Vector2 position, float size)
    {
        Transform child = parent.Find("Emblem");
        var icon = child != null ? child.GetComponent<Image>()
            : new GameObject("Emblem", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        icon.transform.SetParent(parent, false);
        GameUiStyle.Center(icon.rectTransform, position, Vector2.one * size);
        icon.raycastTarget = false;
        int index = (int)shape;
        if (sprites[index] == null)
        {
            var atlas = Resources.Load<Texture2D>("UpgradeEmblems");
            sprites[index] = Sprite.Create(atlas, new Rect(index * 9, 0, 9, 9), Vector2.one * .5f,
                100f, 0, SpriteMeshType.FullRect);
            sprites[index].hideFlags = HideFlags.DontSave;
        }
        icon.sprite = sprites[index];
        icon.color = shape switch {
            Symbol.Heart => new Color32(239, 133, 138, 255),
            Symbol.Magnet or Symbol.Charm => new Color32(140, 212, 192, 255),
            Symbol.Boot or Symbol.Quiver => new Color32(217, 171, 130, 255),
            Symbol.Pause => Color.white,
            _ => GameUiStyle.Gold
        };
    }
}
