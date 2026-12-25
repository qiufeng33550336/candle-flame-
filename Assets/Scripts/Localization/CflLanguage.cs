using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>CFL 的语言设置。类似 PAW 的 LanguageSettings：静态读，PlayerPrefs 记住。</summary>
public enum CflLanguage
{
    Chinese = 0,
    English = 1,
}

public static class CflLang
{
    private const string PrefKey = "cfl.language";
    private static bool loaded;
    private static CflLanguage current;

    // 短提示 / 交互提示用的中→英小词典（对白走各自的双语字段）。
    private static readonly Dictionary<string, string> EnglishText = new Dictionary<string, string>
    {
        { "蜡烛已燃尽", "The candle burned out" },
        { "划燃火柴", "Strike a match" },
        { "已上锁", "Locked" },
        { "关门", "Close the door" },
        { "开门", "Open the door" },
        { "空格 · 翻窗", "Space · Climb through the window" },
        { "翻窗", "Climb through the window" },
        { "穿洞", "Crawl through the gap" },
        { "空格 · 穿洞", "Space · Crawl through the gap" },
        { "还需要收集线索", "You need more clues first" },
        { "已放糖", "Candy already placed" },
        { "放入糖果", "Put in the candy" },
        { "壁炉点燃蜡烛", "Light the candle at the fireplace" },
        { "请手持未点燃的蜡烛", "Hold an unlit candle" },
        { "放置蜡烛", "Place the candle" },
        { "需要蜡烛", "You need a candle" },
        { "点燃烛台", "Light the candlestick" },
        { "取回蜡烛", "Take back the candle" },
        { "投掷酒瓶", "Throw the bottle" },
        { "阅读报纸", "Read the newspaper" },
        { "点燃蜡烛", "Light the candle" },
        { "背包已满，无法拾取", "Inventory is full — can't pick up" },
        { "一些积灰的纸张，也许记录了什么关于这里的东西吧。", "Dusty papers... maybe they say something about this place." },
        { "空着的酒瓶，扔出去砸人会很痛吧", "An empty bottle. Throwing it at someone would hurt..." },
        { "我会...亲手了断这一切", "I will... end all of this with my own hands" },
        { "厨房里有重要道具已解锁使用了。", "An important item in the kitchen is now unlocked." },
        { "出口被挡住了", "The exit is blocked" },
        { "通道被挡住了", "The passage is blocked" },
        { "蜡烛", "candle" },
        { "空瓶", "empty bottle" },
        { "菜刀", "kitchen knife" },
        { "火柴盒", "matchbox" },
        { "报纸", "newspaper" },
    };

    public static event Action Changed;

    public static CflLanguage Current
    {
        get
        {
            Load();
            return current;
        }
    }

    public static bool IsEnglish => Current == CflLanguage.English;

    public static void Set(CflLanguage language)
    {
        Load();
        if (current == language) return;
        current = language;
        PlayerPrefs.SetInt(PrefKey, (int)current);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    public static void Toggle()
    {
        Set(IsEnglish ? CflLanguage.Chinese : CflLanguage.English);
    }

    /// <summary>中文原样返回，英文返回英文文案。</summary>
    public static string Pick(string chinese, string english)
    {
        return IsEnglish ? english : chinese;
    }

    /// <summary>短提示翻成英文（没收录就原样返回）。动态的「拾取xxx」「xxx已拾取」也认。</summary>
    public static string T(string chinese)
    {
        if (!IsEnglish || string.IsNullOrEmpty(chinese)) return chinese;
        if (EnglishText.TryGetValue(chinese, out string english)) return english;
        if (chinese.StartsWith("拾取") && chinese.Length > 2)
            return "Take " + T(chinese.Substring(2));
        if (chinese.EndsWith("已拾取") && chinese.Length > 3)
            return T(chinese.Substring(0, chinese.Length - 3)) + " picked up";
        return chinese;
    }

    private static void Load()
    {
        if (loaded) return;
        loaded = true;
        current = (CflLanguage)Mathf.Clamp(PlayerPrefs.GetInt(PrefKey, 0), 0, 1);
    }
}
