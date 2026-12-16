using System;
using System.Reflection;

namespace ReaperBalance.Source.Behaviours;

/// <summary>只解析一次接口。JIT 不得直接引用在另一版本里不存在的属性或方法。</summary>
internal static class NailArtImbuement
{
    private static readonly Type SourceType = typeof(HeroNailImbuement);
    private static readonly MethodInfo? ReadElement = SourceType.GetMethod("GetCurrentElement", new[] { typeof(bool) });
    private static readonly MethodInfo? ReadConfig = SourceType.GetMethod("GetConfig", new[] { typeof(NailElements) });
    private static readonly PropertyInfo? OldElement = SourceType.GetProperty("CurrentElement");
    private static readonly PropertyInfo? OldConfig = SourceType.GetProperty("CurrentImbuement");
    private static readonly object[] IncludeNailArt = { true };
    private static bool _logged;

    public static bool TryRead(HeroNailImbuement source, out NailElements element, out NailImbuementConfig? config)
    {
        element = NailElements.None;
        config = null;
        try
        {
            // 同原版 HeroExtraNailSlash。由游戏决定盐、火盐、毒盐和未来新元素的组合。
            if (ReadElement != null && ReadConfig != null &&
                ReadElement.Invoke(source, IncludeNailArt) is NailElements artElement)
            {
                element = artElement;
                config = (NailImbuementConfig?)ReadConfig.Invoke(source, new object[] { element });
                return true;
            }
            if (OldConfig != null && OldElement?.GetValue(source) is NailElements oldElement)
            {
                element = oldElement;
                config = (NailImbuementConfig?)OldConfig.GetValue(source);
                return true;
            }
            WarnOnce("未找到兼容的武器附魔接口");
        }
        catch (Exception ex) { WarnOnce(ex.GetBaseException().Message); }
        return false;
    }

    private static void WarnOnce(string reason)
    {
        if (_logged) return;
        _logged = true;
        Log.Warn($"十字斩将保留基础伤害，附魔读取失败。{reason}");
    }
}
