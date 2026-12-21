using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 物品栏图标：加载 Assets/Resources/ItemIcons 下的模型快照 PNG。
/// 没图的物品返回 null，HotbarUI 会退回原来的单字占位。
/// </summary>
public static class CflItemIconSprites
{
    private static readonly Dictionary<CflItemType, Sprite> Cache = new Dictionary<CflItemType, Sprite>();
    private static bool candyLoaded;
    private static Sprite candySprite;

    public static Sprite Get(CflItemType type)
    {
        if (Cache.TryGetValue(type, out Sprite cached)) return cached;

        string resourceName = null;
        switch (type)
        {
            case CflItemType.Candle: resourceName = "ItemIcons/candle"; break;
            case CflItemType.EmptyBottle: resourceName = "ItemIcons/empty_bottle"; break;
            case CflItemType.Matchbox: resourceName = "ItemIcons/matchbox"; break;
            case CflItemType.Knife: resourceName = "ItemIcons/knife"; break;
            case CflItemType.Newspaper: resourceName = "ItemIcons/newspaper"; break;
        }

        Sprite sprite = string.IsNullOrEmpty(resourceName) ? null : Load(resourceName);

        Cache[type] = sprite;
        return sprite;
    }

    /// <summary>糖不占五格（左边独立格），所以不在 CflItemType 里，单独给个入口。</summary>
    public static Sprite GetCandy()
    {
        if (candyLoaded) return candySprite;
        candyLoaded = true;
        candySprite = Load("ItemIcons/candy");
        return candySprite;
    }

    private static Sprite Load(string resourceName)
    {
        Texture2D texture = Resources.Load<Texture2D>(resourceName);
        if (texture == null) return null;
        var sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height),
            new Vector2(0.5f, 0.5f), 100f);
        sprite.name = resourceName + " Sprite";
        return sprite;
    }
}
