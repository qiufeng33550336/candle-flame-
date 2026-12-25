/// <summary>
/// 快捷栏里能装的东西。糖不在这里：它占左边独立的格子。
/// 顺序和数量以后要加新道具时直接往后追加，别改已有值，免得场景里序列化的枚举错位。
/// </summary>
public enum CflItemType
{
    None = 0,
    Candle = 1,
    EmptyBottle = 2,
    Knife = 3,
    Matchbox = 4,
    Newspaper = 5,
}

/// <summary>手上正在生效的光源种类。PlayerHandLight 按它切不同档的亮度/范围/颜色。</summary>
public enum CflLightKind
{
    None = 0,
    Match = 1,
    Candle = 2,
}

/// <summary>
/// 道具的占位信息和堆叠规则。等美术给了正式图标，再把图标交给 HotbarUI，不在这里塞 Sprite。
/// </summary>
public static class CflItems
{
    public const int MatchboxMaxCharges = 10;
    public const int NewspaperMaxPages = 3;
    public const int CandleMaxStack = 5;

    public static bool IsValid(CflItemType type)
    {
        switch (type)
        {
            case CflItemType.Candle:
            case CflItemType.EmptyBottle:
            case CflItemType.Knife:
            case CflItemType.Matchbox:
            case CflItemType.Newspaper:
                return true;
            default:
                return false;
        }
    }

    /// <summary>没有图标素材时，快捷栏格子里先显示这个字。</summary>
    public static string GetGlyph(CflItemType type)
    {
        switch (type)
        {
            case CflItemType.Candle: return "烛";
            case CflItemType.EmptyBottle: return "瓶";
            case CflItemType.Knife: return "刀";
            case CflItemType.Matchbox: return "火";
            case CflItemType.Newspaper: return "报";
            default: return string.Empty;
        }
    }

    public static string GetDisplayName(CflItemType type)
    {
        switch (type)
        {
            case CflItemType.Candle: return CflLang.Pick("蜡烛", "Candle");
            case CflItemType.EmptyBottle: return CflLang.Pick("空瓶", "Empty Bottle");
            case CflItemType.Knife: return CflLang.Pick("菜刀", "Kitchen Knife");
            case CflItemType.Matchbox: return CflLang.Pick("火柴盒", "Matchbox");
            case CflItemType.Newspaper: return CflLang.Pick("报纸", "Newspaper");
            default: return string.Empty;
        }
    }

    /// <summary>火柴盒的 count 是剩余根数，所以一盒最多十；空瓶和蜡烛可叠。</summary>
    public static int GetMaxStack(CflItemType type)
    {
        switch (type)
        {
            case CflItemType.EmptyBottle: return 5;
            case CflItemType.Matchbox: return MatchboxMaxCharges;
            case CflItemType.Candle: return CandleMaxStack;
            case CflItemType.Knife: return 1;
            case CflItemType.Newspaper: return NewspaperMaxPages;
            default: return 0;
        }
    }

    /// <summary>只有火柴盒的剩余次数必须一直显示，哪怕只剩一根。</summary>
    public static bool AlwaysShowsCount(CflItemType type)
    {
        return type == CflItemType.Matchbox;
    }
}
