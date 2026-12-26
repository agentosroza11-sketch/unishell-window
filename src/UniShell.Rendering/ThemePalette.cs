using UniShell.Core.Terminal;
using Windows.UI;

namespace UniShell.Rendering;

public sealed class ThemePalette
{
    public required string Name { get; init; }
    public required Color Background { get; init; }
    public required Color Foreground { get; init; }
    public required Color Cursor { get; init; }
    public required Color Selection { get; init; }
    public required Color[] Ansi16 { get; init; }

    private static Color Hex(byte r, byte g, byte b, byte a = 255) => Color.FromArgb(a, r, g, b);

    public Color Resolve(TerminalColor color, bool isForeground)
    {
        return color.Kind switch
        {
            TerminalColorKind.Default => isForeground ? Foreground : Background,
            TerminalColorKind.Rgb => Color.FromArgb(255, color.R, color.G, color.B),
            TerminalColorKind.Indexed => ResolveIndexed(color.Index),
            _ => isForeground ? Foreground : Background
        };
    }

    private Color ResolveIndexed(byte index)
    {
        if (index < 16)
        {
            return Ansi16[index];
        }

        if (index < 232)
        {
            int c = index - 16;
            int r = c / 36;
            int g = (c % 36) / 6;
            int b = c % 6;
            return Color.FromArgb(
                255,
                (byte)(r == 0 ? 0 : 55 + r * 40),
                (byte)(g == 0 ? 0 : 55 + g * 40),
                (byte)(b == 0 ? 0 : 55 + b * 40));
        }

        byte gray = (byte)(8 + (index - 232) * 10);
        return Color.FromArgb(255, gray, gray, gray);
    }

    public static ThemePalette UniShellDark { get; } = new()
    {
        Name = "UniShell Dark",
        Background = Hex(18, 20, 26),
        Foreground = Hex(229, 233, 240),
        Cursor = Hex(136, 192, 208),
        Selection = Hex(76, 128, 196, 110),
        Ansi16 =
        [
            Hex(46, 52, 64), Hex(224, 108, 117), Hex(152, 195, 121), Hex(229, 192, 123),
            Hex(97, 175, 239), Hex(198, 120, 221), Hex(86, 182, 194), Hex(216, 222, 233),
            Hex(92, 99, 112), Hex(240, 128, 136), Hex(174, 218, 140), Hex(244, 210, 146),
            Hex(130, 196, 255), Hex(218, 148, 240), Hex(112, 206, 218), Hex(248, 250, 252)
        ]
    };

    public static ThemePalette AngkorNight { get; } = new()
    {
        Name = "Angkor Night (Khmer Gold)",
        Background = Hex(16, 18, 24),
        Foreground = Hex(240, 236, 226),
        Cursor = Hex(235, 189, 88),
        Selection = Hex(212, 160, 58, 115),
        Ansi16 = UniShellDark.Ansi16
    };

    public static ThemePalette CatppuccinMocha { get; } = new()
    {
        Name = "Catppuccin Mocha",
        Background = Hex(30, 30, 46),
        Foreground = Hex(205, 214, 244),
        Cursor = Hex(245, 224, 220),
        Selection = Hex(88, 91, 112, 140),
        Ansi16 =
        [
            Hex(69, 71, 90), Hex(243, 139, 168), Hex(166, 227, 161), Hex(249, 226, 175),
            Hex(137, 180, 250), Hex(245, 194, 231), Hex(148, 226, 213), Hex(186, 194, 222),
            Hex(88, 91, 112), Hex(243, 139, 168), Hex(166, 227, 161), Hex(249, 226, 175),
            Hex(137, 180, 250), Hex(245, 194, 231), Hex(148, 226, 213), Hex(166, 173, 200)
        ]
    };

    public static ThemePalette CatppuccinLatte { get; } = new()
    {
        Name = "Catppuccin Latte",
        Background = Hex(239, 241, 245),
        Foreground = Hex(76, 79, 105),
        Cursor = Hex(220, 138, 120),
        Selection = Hex(172, 176, 190, 120),
        Ansi16 =
        [
            Hex(92, 95, 119), Hex(210, 15, 57), Hex(64, 160, 43), Hex(223, 142, 29),
            Hex(30, 102, 245), Hex(234, 118, 203), Hex(23, 146, 153), Hex(172, 176, 190),
            Hex(108, 111, 133), Hex(210, 15, 57), Hex(64, 160, 43), Hex(223, 142, 29),
            Hex(30, 102, 245), Hex(234, 118, 203), Hex(23, 146, 153), Hex(188, 192, 204)
        ]
    };

    public static ThemePalette GruvboxDark { get; } = new()
    {
        Name = "Gruvbox Dark",
        Background = Hex(40, 40, 40),
        Foreground = Hex(235, 219, 178),
        Cursor = Hex(250, 189, 47),
        Selection = Hex(102, 92, 84, 140),
        Ansi16 =
        [
            Hex(40, 40, 40), Hex(204, 36, 29), Hex(152, 151, 26), Hex(215, 153, 33),
            Hex(69, 133, 136), Hex(177, 98, 134), Hex(104, 157, 106), Hex(168, 153, 132),
            Hex(146, 131, 116), Hex(251, 73, 52), Hex(184, 187, 38), Hex(250, 189, 47),
            Hex(131, 165, 152), Hex(211, 134, 155), Hex(142, 192, 124), Hex(235, 219, 178)
        ]
    };

    public static ThemePalette TokyoNight { get; } = new()
    {
        Name = "Tokyo Night",
        Background = Hex(26, 27, 38),
        Foreground = Hex(192, 202, 245),
        Cursor = Hex(192, 202, 245),
        Selection = Hex(51, 70, 124, 150),
        Ansi16 =
        [
            Hex(21, 22, 30), Hex(247, 118, 142), Hex(158, 206, 106), Hex(224, 175, 104),
            Hex(122, 162, 247), Hex(187, 154, 247), Hex(125, 207, 255), Hex(169, 177, 214),
            Hex(65, 72, 104), Hex(247, 118, 142), Hex(158, 206, 106), Hex(224, 175, 104),
            Hex(122, 162, 247), Hex(187, 154, 247), Hex(125, 207, 255), Hex(192, 202, 245)
        ]
    };

    public static ThemePalette RosePine { get; } = new()
    {
        Name = "Rosé Pine",
        Background = Hex(25, 23, 36),
        Foreground = Hex(224, 222, 244),
        Cursor = Hex(235, 188, 186),
        Selection = Hex(64, 61, 82, 150),
        Ansi16 =
        [
            Hex(38, 35, 58), Hex(235, 111, 146), Hex(49, 116, 143), Hex(246, 193, 119),
            Hex(156, 207, 216), Hex(196, 167, 231), Hex(235, 188, 186), Hex(224, 222, 244),
            Hex(110, 106, 134), Hex(235, 111, 146), Hex(49, 116, 143), Hex(246, 193, 119),
            Hex(156, 207, 216), Hex(196, 167, 231), Hex(235, 188, 186), Hex(224, 222, 244)
        ]
    };

    public static ThemePalette Dracula { get; } = new()
    {
        Name = "Dracula",
        Background = Hex(40, 42, 54),
        Foreground = Hex(248, 248, 242),
        Cursor = Hex(248, 248, 242),
        Selection = Hex(68, 71, 90, 160),
        Ansi16 =
        [
            Hex(33, 34, 44), Hex(255, 85, 85), Hex(80, 250, 123), Hex(241, 250, 140),
            Hex(189, 147, 249), Hex(255, 121, 198), Hex(139, 233, 253), Hex(248, 248, 242),
            Hex(98, 114, 164), Hex(255, 110, 110), Hex(105, 255, 148), Hex(255, 255, 165),
            Hex(214, 172, 255), Hex(255, 146, 223), Hex(164, 255, 255), Hex(255, 255, 255)
        ]
    };

    public static ThemePalette Nord { get; } = new()
    {
        Name = "Nord",
        Background = Hex(46, 52, 64),
        Foreground = Hex(216, 222, 233),
        Cursor = Hex(216, 222, 233),
        Selection = Hex(76, 86, 106, 150),
        Ansi16 =
        [
            Hex(59, 66, 82), Hex(191, 97, 106), Hex(163, 190, 140), Hex(235, 203, 139),
            Hex(129, 161, 193), Hex(180, 142, 173), Hex(136, 192, 208), Hex(229, 233, 240),
            Hex(76, 86, 106), Hex(191, 97, 106), Hex(163, 190, 140), Hex(235, 203, 139),
            Hex(129, 161, 193), Hex(180, 142, 173), Hex(143, 188, 187), Hex(236, 239, 244)
        ]
    };

    public static ThemePalette OneDark { get; } = new()
    {
        Name = "One Dark",
        Background = Hex(40, 44, 52),
        Foreground = Hex(171, 178, 191),
        Cursor = Hex(82, 139, 255),
        Selection = Hex(62, 68, 81, 150),
        Ansi16 =
        [
            Hex(40, 44, 52), Hex(224, 108, 117), Hex(152, 195, 121), Hex(229, 192, 123),
            Hex(97, 175, 239), Hex(198, 120, 221), Hex(86, 182, 194), Hex(171, 178, 191),
            Hex(92, 99, 112), Hex(224, 108, 117), Hex(152, 195, 121), Hex(229, 192, 123),
            Hex(97, 175, 239), Hex(198, 120, 221), Hex(86, 182, 194), Hex(255, 255, 255)
        ]
    };

    public static ThemePalette NightOwl { get; } = new()
    {
        Name = "Night Owl",
        Background = Hex(1, 22, 39),
        Foreground = Hex(214, 222, 235),
        Cursor = Hex(128, 164, 194),
        Selection = Hex(29, 59, 83, 170),
        Ansi16 =
        [
            Hex(1, 22, 39), Hex(239, 83, 80), Hex(34, 218, 110), Hex(173, 219, 103),
            Hex(130, 170, 255), Hex(199, 146, 234), Hex(33, 199, 168), Hex(255, 255, 255),
            Hex(87, 86, 86), Hex(239, 83, 80), Hex(34, 218, 110), Hex(255, 235, 149),
            Hex(130, 170, 255), Hex(199, 146, 234), Hex(127, 219, 202), Hex(255, 255, 255)
        ]
    };

    public static ThemePalette SolarizedDark { get; } = new()
    {
        Name = "Solarized Dark",
        Background = Hex(0, 43, 54),
        Foreground = Hex(131, 148, 150),
        Cursor = Hex(147, 161, 161),
        Selection = Hex(7, 54, 66, 170),
        Ansi16 =
        [
            Hex(7, 54, 66), Hex(220, 50, 47), Hex(133, 153, 0), Hex(181, 137, 0),
            Hex(38, 139, 210), Hex(211, 54, 130), Hex(42, 161, 152), Hex(238, 232, 213),
            Hex(88, 110, 117), Hex(203, 75, 22), Hex(88, 110, 117), Hex(101, 123, 131),
            Hex(131, 148, 150), Hex(108, 113, 196), Hex(147, 161, 161), Hex(253, 246, 227)
        ]
    };

    public static ThemePalette SolarizedLight { get; } = new()
    {
        Name = "Solarized Light",
        Background = Hex(253, 246, 227),
        Foreground = Hex(101, 123, 131),
        Cursor = Hex(88, 110, 117),
        Selection = Hex(238, 232, 213, 170),
        Ansi16 =
        [
            Hex(7, 54, 66), Hex(220, 50, 47), Hex(133, 153, 0), Hex(181, 137, 0),
            Hex(38, 139, 210), Hex(211, 54, 130), Hex(42, 161, 152), Hex(238, 232, 213),
            Hex(88, 110, 117), Hex(203, 75, 22), Hex(88, 110, 117), Hex(101, 123, 131),
            Hex(131, 148, 150), Hex(108, 113, 196), Hex(147, 161, 161), Hex(253, 246, 227)
        ]
    };

    public static ThemePalette UniShellLight { get; } = new()
    {
        Name = "UniShell Light",
        Background = Hex(249, 250, 252),
        Foreground = Hex(31, 35, 40),
        Cursor = Hex(9, 105, 218),
        Selection = Hex(9, 105, 218, 90),
        Ansi16 =
        [
            Hex(36, 41, 47), Hex(207, 34, 46), Hex(17, 99, 41), Hex(154, 103, 0),
            Hex(9, 105, 218), Hex(130, 80, 223), Hex(27, 124, 131), Hex(110, 119, 129),
            Hex(87, 96, 106), Hex(164, 14, 38), Hex(26, 127, 55), Hex(191, 135, 0),
            Hex(33, 139, 255), Hex(164, 117, 249), Hex(49, 146, 170), Hex(140, 149, 159)
        ]
    };

    public static IReadOnlyList<ThemePalette> BuiltInThemes { get; } =
    [
        UniShellDark,
        AngkorNight,
        CatppuccinMocha,
        CatppuccinLatte,
        GruvboxDark,
        TokyoNight,
        RosePine,
        Dracula,
        Nord,
        OneDark,
        NightOwl,
        SolarizedDark,
        SolarizedLight,
        UniShellLight
    ];
}
