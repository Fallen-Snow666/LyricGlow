namespace QQMusicLyricGlow;

// The order is persisted numerically in settings.json. Append new providers; do not reorder.
internal enum LyricsPlatform
{
    Auto = 0,
    QQMusic = 1,
    NetEase = 2,
    Kugou = 3,
    SodaMusic = 4,
    Lrclib = 5
}

internal enum PlayerKind
{
    Unknown,
    QQMusic,
    NetEase,
    Kugou,
    SodaMusic,
    AppleMusic,
    Spotify
}

internal sealed record PlayerProfile(PlayerKind Kind, string Name, LyricsPlatform? Preferred);

internal sealed record PlatformInfo(LyricsPlatform Id, string ShortName, string Format);

internal static class PlatformCatalog
{
    internal static readonly PlatformInfo[] Providers =
    [
        new(LyricsPlatform.QQMusic, "QQ 音乐", "QRC"),
        new(LyricsPlatform.NetEase, "网易云", "YRC"),
        new(LyricsPlatform.Kugou, "酷狗", "KRC"),
        new(LyricsPlatform.SodaMusic, "汽水", "KRC"),
        new(LyricsPlatform.Lrclib, "LRCLIB", "LRC")
    ];

    internal static readonly PlatformInfo[] Choices =
        [new(LyricsPlatform.Auto, "自动", "跟随播放器"), .. Providers];

    internal static PlatformInfo Info(LyricsPlatform platform) =>
        Choices.FirstOrDefault(p => p.Id == platform) ?? Choices[0];

    internal static string Name(LyricsPlatform platform) => Info(platform).ShortName;

    internal static LyricsPlatform Normalize(LyricsPlatform platform) =>
        Choices.Any(p => p.Id == platform) ? platform : LyricsPlatform.Auto;

    // SMTC exposes the source application's AUMID. Use case-insensitive fragments because
    // store, desktop and unpackaged builds of the same player publish different identifiers.
    internal static PlayerProfile Detect(string? sourceAppId)
    {
        string id = (sourceAppId ?? "").Trim();
        string lower = id.ToLowerInvariant();
        if (Has(lower, "qqmusic", "qq音乐"))
            return new(PlayerKind.QQMusic, "QQ 音乐", LyricsPlatform.QQMusic);
        if (Has(lower, "cloudmusic", "netease", "music.163", "网易云"))
            return new(PlayerKind.NetEase, "网易云音乐", LyricsPlatform.NetEase);
        if (Has(lower, "kugou", "kgmusic", "酷狗"))
            return new(PlayerKind.Kugou, "酷狗音乐", LyricsPlatform.Kugou);
        if (Has(lower, "sodamusic", "qishui", "lunapc", "luna.exe", "汽水音乐"))
            return new(PlayerKind.SodaMusic, "汽水音乐", LyricsPlatform.SodaMusic);
        if (Has(lower, "applemusic", "itunes"))
            return new(PlayerKind.AppleMusic, "Apple Music", LyricsPlatform.Lrclib);
        if (Has(lower, "spotify"))
            return new(PlayerKind.Spotify, "Spotify", LyricsPlatform.Lrclib);
        return new(PlayerKind.Unknown, FriendlyName(id), null);
    }

    private static bool Has(string source, params string[] fragments) =>
        fragments.Any(source.Contains);

    private static string FriendlyName(string id)
    {
        if (id.Length == 0) return "播放器";
        int bang = id.LastIndexOf('!');
        if (bang >= 0 && bang + 1 < id.Length) id = id[(bang + 1)..];
        try
        {
            int slash = id.LastIndexOfAny(['\\', '/']);
            if (slash >= 0 && slash + 1 < id.Length) id = id[(slash + 1)..];
            id = Path.GetFileNameWithoutExtension(id);
        }
        catch (ArgumentException) { }
        return id.Length is > 0 and <= 28 ? id : "播放器";
    }

    // Automatic mode starts with the running player's own service. Alternatives are
    // fallbacks only, never a silent replacement when the preferred service has lyrics.
    internal static LyricsPlatform[] Order(PlayerKind player, LyricsPlatform selected)
    {
        LyricsPlatform[] defaults = player switch
        {
            PlayerKind.QQMusic =>
                [LyricsPlatform.QQMusic, LyricsPlatform.NetEase, LyricsPlatform.Kugou, LyricsPlatform.SodaMusic, LyricsPlatform.Lrclib],
            PlayerKind.NetEase =>
                [LyricsPlatform.NetEase, LyricsPlatform.QQMusic, LyricsPlatform.Kugou, LyricsPlatform.SodaMusic, LyricsPlatform.Lrclib],
            PlayerKind.Kugou =>
                [LyricsPlatform.Kugou, LyricsPlatform.QQMusic, LyricsPlatform.NetEase, LyricsPlatform.SodaMusic, LyricsPlatform.Lrclib],
            PlayerKind.SodaMusic =>
                [LyricsPlatform.SodaMusic, LyricsPlatform.QQMusic, LyricsPlatform.NetEase, LyricsPlatform.Kugou, LyricsPlatform.Lrclib],
            _ =>
                [LyricsPlatform.Lrclib, LyricsPlatform.QQMusic, LyricsPlatform.NetEase, LyricsPlatform.Kugou, LyricsPlatform.SodaMusic]
        };
        if (selected == LyricsPlatform.Auto) return defaults;
        return [selected, .. defaults.Where(p => p != selected)];
    }
}
