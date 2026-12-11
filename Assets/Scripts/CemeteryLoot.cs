using UnityEngine;

public static class CemeteryLoot
{
    public const int Crystal = 0;
    public const int Coin = 1;
    public const int Flask = 2;
    public const int Magnet = 3;
    public const int Chest = 4;
    private const int Cell = 32;
    private static readonly Sprite[][] frames = new Sprite[Chest + 9][];
    private static Texture2D texture;

    public static Sprite[] Frames(int item)
    {
        if (frames[item] != null && frames[item][0] != null)
            return frames[item];
        if (texture == null)
            texture = Resources.Load<Texture2D>("CemeteryLoot");
        float pixelsPerUnit = item >= Chest ? 36f : item == Crystal ? 120f : 96f;
        var animation = new Sprite[texture.height / Cell];
        for (int i = 0; i < animation.Length; i++)
        {
            animation[i] = Sprite.Create(texture, new Rect(item * Cell, i * Cell, Cell, Cell),
                new Vector2(0.5f, 0.5f), pixelsPerUnit, 0, SpriteMeshType.FullRect);
            animation[i].name = $"Loot_{item}_{i}";
        }
        frames[item] = animation;
        return animation;
    }
}
