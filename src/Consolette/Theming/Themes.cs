namespace Consolette;

/// <summary>
/// Built-in themes. Colors that would be hard to read on their own background are made a little stronger, so every
/// text has enough contrast. The palettes from Mocha to Synthwave belong to their projects; see THIRD-PARTY.md.
/// </summary>
public static class UiThemes
{
    /// <summary>
    /// Only the 16 basic colors: the terminal shows them the way its owner has set them up.
    /// </summary>
    public static UiTheme Classic => field ?? Keep(ref field, new()
    {
        Name = "Classic",
        Accent = UiColor.Ansi16(12),     // bright blue
        Secondary = UiColor.Ansi16(6),   // cyan
        Success = UiColor.Ansi16(10),    // bright green
        Warning = UiColor.Ansi16(11),    // bright yellow
        Error = UiColor.Ansi16(9),       // bright red
        Info = UiColor.Ansi16(14),       // bright cyan
        Muted = UiColor.Ansi16(8),       // gray
        Border = UiColor.Ansi16(8),
        Surface = UiColor.Ansi256(236),
        Selection = UiColor.Ansi16(4),
        Text = UiColor.Ansi16(15),       // white
        Series = [UiColor.Ansi16(12), UiColor.Ansi16(10), UiColor.Ansi16(11), UiColor.Ansi16(13), UiColor.Ansi16(14), UiColor.Ansi16(9)],
        Gradient = new Gradient(UiColor.Ansi16(12)),
    });

    /// <summary>
    /// The default. It asks the terminal for its background and is <see cref="Aurora"/> in a dark one and
    /// <see cref="Daybreak"/> in a light one. Other themes do the same with <see cref="UiTheme.Auto()"/>.
    /// </summary>
    public static UiTheme Auto => AutoTheme.Default;

    /// <summary>The default in dark terminals: violet and mint like northern lights, on deep blue.</summary>
    public static UiTheme Aurora => field ?? Keep(ref field, Make("Aurora", light: false,
        background: "#0f1220", surface: "#1a1f33", selection: "#2b3252", border: "#465077", text: "#e3e7f5", muted: "#8f98ba",
        accent: "#9d8cff", secondary: "#5eead4", success: "#4ade80", warning: "#fbbf24", error: "#fb7185", info: "#60a5fa",
        series: ["#9d8cff", "#5eead4", "#fbbf24", "#f472b6", "#60a5fa", "#a3e635", "#fb923c"], gradient: ["#5eead4", "#60a5fa", "#a78bfa", "#f472b6"]));

    /// <summary>The default in light terminals: the violet and mint of Aurora as dark ink, on a morning sky.</summary>
    public static UiTheme Daybreak => field ?? Keep(ref field, Make("Daybreak", light: true,
        background: "#fbfaff", surface: "#efecfb", selection: "#ddd6f7", border: "#aca4d0", text: "#231f3a", muted: "#676285",
        accent: "#6a4df0", secondary: "#0f766e", success: "#15803d", warning: "#a15c00", error: "#c81e4a", info: "#1d62d1",
        series: ["#6a4df0", "#0d9488", "#c27803", "#db2777", "#2563eb", "#65a30d", "#ea580c"], gradient: ["#0d9488", "#2563eb", "#7c3aed", "#db2777"]));

    /// <summary>Glowing orange on warm dark brown.</summary>
    public static UiTheme Ember => field ?? Keep(ref field, Make("Ember", light: false,
        background: "#1a1412", surface: "#291e1a", selection: "#40302a", border: "#6b5449", text: "#f3e7df", muted: "#ab998e",
        accent: "#ff8a4c", secondary: "#ffc145", success: "#9bd65a", warning: "#ffd93d", error: "#ff5c5c", info: "#6cc5d9",
        series: ["#ff8a4c", "#6cc5d9", "#ffd166", "#e86a92", "#9bd65a", "#b79cff", "#ff5c5c"], gradient: ["#ff4d4d", "#ff8a4c", "#ffd166"]));

    /// <summary>Teal and sea blue for light terminals.</summary>
    public static UiTheme Lagoon => field ?? Keep(ref field, Make("Lagoon", light: true,
        background: "#f4fafb", surface: "#e3f0f3", selection: "#c9e4ea", border: "#9dbfc8", text: "#16323a", muted: "#557079",
        accent: "#0b7285", secondary: "#1864ab", success: "#2b7a3e", warning: "#a05a00", error: "#c0392b", info: "#1864ab",
        series: ["#0b7285", "#e8590c", "#1864ab", "#2b8a3e", "#9c36b5", "#c0392b", "#b08900"], gradient: ["#0ca678", "#1c7ed6", "#5f3dc4"]));

    /// <summary>Leaf green and honey for light terminals.</summary>
    public static UiTheme Meadow => field ?? Keep(ref field, Make("Meadow", light: true,
        background: "#f8faf3", surface: "#ebf1de", selection: "#d6e4bd", border: "#a9bb8c", text: "#26331c", muted: "#5f6f50",
        accent: "#3f7d20", secondary: "#8a6d00", success: "#2e7d32", warning: "#a15c00", error: "#b3261e", info: "#1f6f8b",
        series: ["#3f7d20", "#d9730d", "#1f6f8b", "#b83280", "#8a6d00", "#6b46c1", "#b3261e"], gradient: ["#2e7d32", "#7cb342", "#d4a017"]));

    /// <summary>Ink red and navy on paper: like a printed report.</summary>
    public static UiTheme Paper => field ?? Keep(ref field, Make("Paper", light: true,
        background: "#fcfaf5", surface: "#f1ece0", selection: "#e2d8c3", border: "#c3b9a4", text: "#2b2620", muted: "#6f675a",
        accent: "#8c2f39", secondary: "#2f4b7c", success: "#2f6b3a", warning: "#955700", error: "#b00020", info: "#2f4b7c",
        series: ["#8c2f39", "#2f4b7c", "#b5651d", "#2f6b3a", "#6b4c9a", "#0f7173", "#a1375b"], gradient: ["#8c2f39", "#b5651d", "#2f4b7c"]));

    /// <summary>Cherry blossom pink for light terminals.</summary>
    public static UiTheme Sakura => field ?? Keep(ref field, Make("Sakura", light: true,
        background: "#fff6f9", surface: "#fde8ef", selection: "#f9cfdd", border: "#e0a9bd", text: "#3b2530", muted: "#7f6470",
        accent: "#c2255c", secondary: "#7048e8", success: "#2b8a3e", warning: "#b35c00", error: "#d6293e", info: "#1971c2",
        series: ["#c2255c", "#7048e8", "#e8590c", "#1971c2", "#2b8a3e", "#0c8599", "#a61e4d"], gradient: ["#f06595", "#cc5de8", "#845ef7"]));

    /// <summary>Shades of gray, for terminals where color would distract.</summary>
    public static UiTheme Mono => field ?? Keep(ref field, Make("Mono", light: false,
        background: "#101113", surface: "#1d1f22", selection: "#33363b", border: "#5a5f66", text: "#e8eaed", muted: "#9aa0a6",
        accent: "#ffffff", secondary: "#c4c8cd", success: "#d5d9dd", warning: "#b4b9bf", error: "#f5f6f7", info: "#c4c8cd",
        series: ["#ffffff", "#b4b9bf", "#7d838a", "#d5d9dd", "#969ca3", "#e8eaed"], gradient: ["#6f757c", "#b9bec4", "#ffffff"]));

    /// <summary>A green screen from 1980, with amber warnings.</summary>
    public static UiTheme Phosphor => field ?? Keep(ref field, Make("Phosphor", light: false,
        background: "#05130a", surface: "#0b2413", selection: "#134023", border: "#1f7a3d", text: "#a8ffc0", muted: "#4fb870",
        accent: "#39ff7a", secondary: "#b6ff5c", success: "#7dff9b", warning: "#ffb000", error: "#ff6b5c", info: "#5cffd6",
        series: ["#39ff7a", "#ffb000", "#5cffd6", "#b6ff5c", "#ff6b5c", "#a8ffc0"], gradient: ["#0f9d4a", "#39ff7a", "#d4ffb0"]));

    /// <summary>An amber screen from 1980.</summary>
    public static UiTheme Amber => field ?? Keep(ref field, Make("Amber", light: false,
        background: "#140d02", surface: "#251804", selection: "#42290a", border: "#8a5a12", text: "#ffd899", muted: "#c18f42",
        accent: "#ffb000", secondary: "#ff8c1a", success: "#e6d24a", warning: "#ffe066", error: "#ff6a3d", info: "#ffcf70",
        series: ["#ffb000", "#ff7a1a", "#ffe066", "#d98c5f", "#e6d24a", "#ff6a3d"], gradient: ["#b35c00", "#ffb000", "#ffe9a8"]));

    /// <summary>Sand, sage and evening sky on warm dark.</summary>
    public static UiTheme Dune => field ?? Keep(ref field, Make("Dune", light: false,
        background: "#211c16", surface: "#2f281f", selection: "#463b2c", border: "#77674f", text: "#efe3cf", muted: "#aa9c84",
        accent: "#e0b36a", secondary: "#7fb7a3", success: "#a3bf6b", warning: "#f0c24b", error: "#e8806a", info: "#83aeca",
        series: ["#e0b36a", "#7fb7a3", "#83aeca", "#d98a6a", "#c79bc2", "#a3bf6b", "#e8806a"], gradient: ["#d98a6a", "#e0b36a", "#f3e0a8"]));

    /// <summary>Black on white with strong colors: bright rooms and projectors.</summary>
    public static UiTheme Contrast => field ?? Keep(ref field, Make("Contrast", light: true,
        background: "#ffffff", surface: "#eeeeee", selection: "#cfe0ff", border: "#767676", text: "#000000", muted: "#4a4a4a",
        accent: "#0037b3", secondary: "#7a0099", success: "#006622", warning: "#8a4b00", error: "#b30000", info: "#004d80",
        series: ["#0037b3", "#b34700", "#006622", "#7a0099", "#b30000", "#005f73"], gradient: ["#0037b3", "#7a0099", "#b30000"]));

    /// <summary>White on black with strong colors, easy to see for everyone.</summary>
    public static UiTheme ContrastDark => field ?? Keep(ref field, Make("ContrastDark", light: false,
        background: "#000000", surface: "#1c1c1c", selection: "#003a8c", border: "#a0a0a0", text: "#ffffff", muted: "#c8c8c8",
        accent: "#ffd400", secondary: "#4de1ff", success: "#4dff88", warning: "#ffa632", error: "#ff7a7a", info: "#8ab8ff",
        series: ["#ffd400", "#4de1ff", "#ff8ad8", "#4dff88", "#ffa632", "#b9a3ff"], gradient: ["#ffd400", "#ff8ad8", "#4de1ff"]));

    /// <summary>Catppuccin Mocha: soft pastel colors on a warm dark background.</summary>
    public static UiTheme Mocha => field ?? Keep(ref field, Make("Mocha", light: false,
        background: "#1e1e2e", surface: "#313244", selection: "#45475a", border: "#585b70", text: "#cdd6f4", muted: "#a6adc8",
        accent: "#cba6f7", secondary: "#89b4fa", success: "#a6e3a1", warning: "#f9e2af", error: "#f38ba8", info: "#89dceb",
        series: ["#89b4fa", "#fab387", "#94e2d5", "#cba6f7", "#a6e3a1", "#f38ba8", "#f9e2af"], gradient: ["#89b4fa", "#cba6f7", "#f5c2e7"]));

    /// <summary>Catppuccin Latte: the light one of the Catppuccin family.</summary>
    public static UiTheme Latte => field ?? Keep(ref field, Make("Latte", light: true,
        background: "#eff1f5", surface: "#e6e9ef", selection: "#ccd0da", border: "#acb0be", text: "#4c4f69", muted: "#6c6f85",
        accent: "#8839ef", secondary: "#1e66f5", success: "#179299", warning: "#e64553", error: "#d20f39", info: "#1e66f5",
        series: ["#1e66f5", "#fe640b", "#8839ef", "#40a02b", "#ea76cb", "#d20f39", "#df8e1d", "#179299"], gradient: ["#1e66f5", "#8839ef", "#ea76cb"]));

    /// <summary>Dracula: pink, purple and green on dark gray.</summary>
    public static UiTheme Dracula => field ?? Keep(ref field, Make("Dracula", light: false,
        background: "#282a36", surface: "#343746", selection: "#44475a", border: "#6272a4", text: "#f8f8f2", muted: "#6272a4",
        accent: "#bd93f9", secondary: "#ff79c6", success: "#50fa7b", warning: "#ffb86c", error: "#ff5555", info: "#8be9fd",
        series: ["#bd93f9", "#50fa7b", "#ff79c6", "#f1fa8c", "#ff5555", "#8be9fd", "#ffb86c"], gradient: ["#8be9fd", "#bd93f9", "#ff79c6"]));

    /// <summary>Nord: cool, quiet arctic blues.</summary>
    public static UiTheme Nord => field ?? Keep(ref field, Make("Nord", light: false,
        background: "#2e3440", surface: "#3b4252", selection: "#434c5e", border: "#4c566a", text: "#d8dee9", muted: "#5e81ac",
        accent: "#88c0d0", secondary: "#b48ead", success: "#a3be8c", warning: "#ebcb8b", error: "#bf616a", info: "#81a1c1",
        series: ["#88c0d0", "#d08770", "#5e81ac", "#a3be8c", "#bf616a", "#ebcb8b", "#b48ead"], gradient: ["#8fbcbb", "#81a1c1", "#b48ead"]));

    /// <summary>Tokyo Night: blue and violet city lights.</summary>
    public static UiTheme TokyoNight => field ?? Keep(ref field, Make("TokyoNight", light: false,
        background: "#1a1b26", surface: "#1f2335", selection: "#283457", border: "#3b4261", text: "#c0caf5", muted: "#737aa2",
        accent: "#7aa2f7", secondary: "#bb9af7", success: "#9ece6a", warning: "#e0af68", error: "#f7768e", info: "#0db9d7",
        series: ["#7aa2f7", "#ff9e64", "#9d7cd8", "#f7768e", "#2ac3de", "#9ece6a", "#1abc9c"], gradient: ["#7dcfff", "#7aa2f7", "#bb9af7"]));

    /// <summary>Tokyo Night Day: the light one of the Tokyo family.</summary>
    public static UiTheme TokyoDay => field ?? Keep(ref field, Make("TokyoDay", light: true,
        background: "#e1e2e7", surface: "#d0d5e3", selection: "#b7c1e3", border: "#a8aecb", text: "#3760bf", muted: "#68709a",
        accent: "#7847bd", secondary: "#2e7de9", success: "#587539", warning: "#8c6c3e", error: "#c64343", info: "#007197",
        series: ["#2e7de9", "#587539", "#9854f1", "#d20065", "#b15c00", "#118c74", "#c64343"], gradient: ["#007197", "#2e7de9", "#9854f1"]));

    /// <summary>Gruvbox: warm retro colors on dark brown.</summary>
    public static UiTheme Gruvbox => field ?? Keep(ref field, Make("Gruvbox", light: false,
        background: "#282828", surface: "#32302f", selection: "#504945", border: "#665c54", text: "#ebdbb2", muted: "#a89984",
        accent: "#fe8019", secondary: "#8ec07c", success: "#b8bb26", warning: "#fabd2f", error: "#fb4934", info: "#83a598",
        series: ["#fe8019", "#83a598", "#fb4934", "#fabd2f", "#d3869b", "#b8bb26", "#458588", "#8ec07c"], gradient: ["#fb4934", "#fe8019", "#fabd2f"]));

    /// <summary>Gruvbox Light: warm retro colors on cream.</summary>
    public static UiTheme GruvboxLight => field ?? Keep(ref field, Make("GruvboxLight", light: true,
        background: "#fbf1c7", surface: "#f2e5bc", selection: "#d5c4a1", border: "#bdae93", text: "#3c3836", muted: "#7c6f64",
        accent: "#af3a03", secondary: "#427b58", success: "#79740e", warning: "#b57614", error: "#9d0006", info: "#076678",
        series: ["#076678", "#d65d0e", "#8f3f71", "#79740e", "#9d0006", "#b57614", "#427b58"], gradient: ["#9d0006", "#d65d0e", "#b57614"]));

    /// <summary>Rosé Pine: muted rose and gold on deep violet.</summary>
    public static UiTheme RosePine => field ?? Keep(ref field, Make("RosePine", light: false,
        background: "#191724", surface: "#1f1d2e", selection: "#403d52", border: "#524f67", text: "#e0def4", muted: "#908caa",
        accent: "#c4a7e7", secondary: "#ebbcba", success: "#95b1ac", warning: "#f6c177", error: "#eb6f92", info: "#9ccfd8",
        series: ["#c4a7e7", "#f6c177", "#eb6f92", "#ebbcba", "#31748f", "#9ccfd8"], gradient: ["#9ccfd8", "#c4a7e7", "#eb6f92"]));

    /// <summary>Rosé Pine Dawn: the light one of the Rosé Pine family.</summary>
    public static UiTheme RosePineDawn => field ?? Keep(ref field, Make("RosePineDawn", light: true,
        background: "#faf4ed", surface: "#f2e9e1", selection: "#dfdad9", border: "#cecacd", text: "#575279", muted: "#797593",
        accent: "#286983", secondary: "#56949f", success: "#6d8f89", warning: "#907aa9", error: "#b4637a", info: "#56949f",
        series: ["#286983", "#907aa9", "#d7827e", "#b4637a", "#ea9d34", "#56949f"], gradient: ["#286983", "#907aa9", "#b4637a"]));

    /// <summary>One Dark: the calm dark colors of the Atom editor.</summary>
    public static UiTheme OneDark => field ?? Keep(ref field, Make("OneDark", light: false,
        background: "#282c34", surface: "#31363f", selection: "#3e4451", border: "#5c6370", text: "#abb2bf", muted: "#828997",
        accent: "#61afef", secondary: "#c678dd", success: "#98c379", warning: "#e5c07b", error: "#e06c75", info: "#56b6c2",
        series: ["#61afef", "#98c379", "#c678dd", "#d19a66", "#56b6c2", "#e5c07b", "#e06c75"], gradient: ["#56b6c2", "#61afef", "#c678dd"]));

    /// <summary>Solarized Dark: low contrast, easy on the eyes.</summary>
    public static UiTheme SolarizedDark => field ?? Keep(ref field, Make("SolarizedDark", light: false,
        background: "#002b36", surface: "#073642", selection: "#004052", border: "#586e75", text: "#93a1a1", muted: "#657b83",
        accent: "#268bd2", secondary: "#2aa198", success: "#859900", warning: "#b58900", error: "#dc322f", info: "#6c71c4",
        series: ["#268bd2", "#859900", "#6c71c4", "#cb4b16", "#2aa198", "#b58900", "#d33682"], gradient: ["#2aa198", "#268bd2", "#6c71c4"]));

    /// <summary>Solarized Light: the same colors on cream.</summary>
    public static UiTheme SolarizedLight => field ?? Keep(ref field, Make("SolarizedLight", light: true,
        background: "#fdf6e3", surface: "#eee8d5", selection: "#ddd6c1", border: "#93a1a1", text: "#586e75", muted: "#657b83",
        accent: "#6c71c4", secondary: "#d33682", success: "#268bd2", warning: "#cb4b16", error: "#dc322f", info: "#6c71c4",
        series: ["#268bd2", "#859900", "#6c71c4", "#cb4b16", "#2aa198", "#b58900", "#d33682"], gradient: ["#268bd2", "#6c71c4", "#d33682"]));

    /// <summary>Everforest: soft forest greens.</summary>
    public static UiTheme Everforest => field ?? Keep(ref field, Make("Everforest", light: false,
        background: "#2d353b", surface: "#343f44", selection: "#475258", border: "#56635f", text: "#d3c6aa", muted: "#859289",
        accent: "#a7c080", secondary: "#e69875", success: "#83c092", warning: "#dbbc7f", error: "#e67e80", info: "#7fbbb3",
        series: ["#a7c080", "#d699b6", "#e69875", "#7fbbb3", "#dbbc7f", "#e67e80"], gradient: ["#a7c080", "#83c092", "#7fbbb3"]));

    /// <summary>Kanagawa: ink blue and wave colors of the famous woodblock print.</summary>
    public static UiTheme Kanagawa => field ?? Keep(ref field, Make("Kanagawa", light: false,
        background: "#1f1f28", surface: "#2a2a37", selection: "#2d4f67", border: "#54546d", text: "#dcd7ba", muted: "#717c7c",
        accent: "#7e9cd8", secondary: "#957fb8", success: "#98bb6c", warning: "#ff9e3b", error: "#e82424", info: "#7fb4ca",
        series: ["#7e9cd8", "#ffa066", "#957fb8", "#98bb6c", "#c34043", "#7aa89f", "#e6c384", "#d27e99"], gradient: ["#7fb4ca", "#7e9cd8", "#957fb8"]));

    /// <summary>Monokai: loud colors on olive black.</summary>
    public static UiTheme Monokai => field ?? Keep(ref field, Make("Monokai", light: false,
        background: "#272822", surface: "#34352f", selection: "#414339", border: "#75715e", text: "#f8f8f2", muted: "#88846f",
        accent: "#66d9ef", secondary: "#f92672", success: "#a6e22e", warning: "#fd971f", error: "#f44747", info: "#819aff",
        series: ["#66d9ef", "#fd971f", "#ae81ff", "#a6e22e", "#819aff", "#e6db74", "#f92672"], gradient: ["#f92672", "#fd971f", "#e6db74"]));

    /// <summary>GitHub Dark: the dark colors of GitHub.</summary>
    public static UiTheme GitHubDark => field ?? Keep(ref field, Make("GitHubDark", light: false,
        background: "#0d1117", surface: "#151b23", selection: "#2f3742", border: "#3d444d", text: "#f0f6fc", muted: "#9198a1",
        accent: "#4493f8", secondary: "#ab7df8", success: "#3fb950", warning: "#d29922", error: "#f85149", info: "#79c0ff",
        series: ["#4493f8", "#db6d28", "#db61a2", "#d29922", "#106c70", "#3fb950", "#ab7df8", "#f85149"], gradient: ["#4493f8", "#ab7df8", "#db61a2"]));

    /// <summary>GitHub Light: the light colors of GitHub.</summary>
    public static UiTheme GitHubLight => field ?? Keep(ref field, Make("GitHubLight", light: true,
        background: "#ffffff", surface: "#f6f8fa", selection: "#ddf4ff", border: "#d1d9e0", text: "#1f2328", muted: "#59636e",
        accent: "#0969da", secondary: "#8250df", success: "#1a7f37", warning: "#9a6700", error: "#d1242f", info: "#0550ae",
        series: ["#006edb", "#30a147", "#894ceb", "#df0c24", "#179b9b", "#eb670f", "#ce2c85", "#b88700"], gradient: ["#0969da", "#8250df", "#bf3989"]));

    /// <summary>Ayu: amber and sky blue on near black.</summary>
    public static UiTheme Ayu => field ?? Keep(ref field, Make("Ayu", light: false,
        background: "#0d1017", surface: "#141821", selection: "#172e51", border: "#404953", text: "#bfbdb6", muted: "#667381",
        accent: "#e6b450", secondary: "#d2a6ff", success: "#aad94c", warning: "#ff8f40", error: "#d95757", info: "#59c2ff",
        series: ["#e6b450", "#59c2ff", "#aad94c", "#d2a6ff", "#ff8f40", "#95e6cb", "#f07178"], gradient: ["#f07178", "#ff8f40", "#ffb454"]));

    /// <summary>Synthwave '84: neon pink, yellow and cyan.</summary>
    public static UiTheme Synthwave => field ?? Keep(ref field, Make("Synthwave", light: false,
        background: "#262335", surface: "#34294f", selection: "#463465", border: "#495495", text: "#ffffff", muted: "#848bbd",
        accent: "#ff7edb", secondary: "#36f9f6", success: "#72f1b8", warning: "#fede5d", error: "#fe4450", info: "#03edf9",
        series: ["#ff7edb", "#fede5d", "#848bbd", "#72f1b8", "#fe4450", "#36f9f6", "#ff8b39"], gradient: ["#fede5d", "#f97e72", "#ff7edb"]));

    /// <summary>Every built-in theme, in a stable order for lists and docs.</summary>
    public static IReadOnlyList<UiTheme> All => field ??=
    [
        Aurora, Daybreak, Classic, Ember, Lagoon, Meadow, Paper, Sakura, Mono, Phosphor, Amber, Dune, Contrast, ContrastDark, Mocha, Latte, Dracula, Nord, TokyoNight, TokyoDay, Gruvbox, GruvboxLight, RosePine, RosePineDawn, OneDark, SolarizedDark, SolarizedLight, Everforest, Kanagawa, Monokai, GitHubDark, GitHubLight, Ayu, Synthwave,
    ];

    /// <summary>Finds a built-in theme by its name, for example from a setting. Case, spaces and "-" do not matter.</summary>
    public static UiTheme? Find(string name) => string.Concat((name ?? string.Empty).Where(char.IsLetterOrDigit)).ToLowerInvariant() switch
    {
        "aurora" => Aurora,
        "daybreak" => Daybreak,
        "classic" => Classic,
        "ember" => Ember,
        "lagoon" => Lagoon,
        "meadow" => Meadow,
        "paper" => Paper,
        "sakura" => Sakura,
        "mono" => Mono,
        "phosphor" => Phosphor,
        "amber" => Amber,
        "dune" => Dune,
        "contrast" => Contrast,
        "contrastdark" => ContrastDark,
        "mocha" => Mocha,
        "latte" => Latte,
        "dracula" => Dracula,
        "nord" => Nord,
        "tokyonight" => TokyoNight,
        "tokyoday" => TokyoDay,
        "gruvbox" => Gruvbox,
        "gruvboxlight" => GruvboxLight,
        "rosepine" => RosePine,
        "rosepinedawn" => RosePineDawn,
        "onedark" => OneDark,
        "solarizeddark" => SolarizedDark,
        "solarizedlight" => SolarizedLight,
        "everforest" => Everforest,
        "kanagawa" => Kanagawa,
        "monokai" => Monokai,
        "githubdark" => GitHubDark,
        "githublight" => GitHubLight,
        "ayu" => Ayu,
        "synthwave" => Synthwave,
        _ => null,
    };

    /// <summary>
    /// A theme is made when somebody asks for it: a program needs one or two of them, and it should not wait for the
    /// others. When two threads ask at the same time, both get the same object.
    /// </summary>
    private static UiTheme Keep(ref UiTheme? place, UiTheme made) => Interlocked.CompareExchange(ref place, made, null) ?? made;

    private static UiTheme Make(string name, bool light, UiColor background, UiColor surface, UiColor selection, UiColor border,
        UiColor text, UiColor muted, UiColor accent, UiColor secondary, UiColor success, UiColor warning, UiColor error, UiColor info,
        UiColor[] series, UiColor[] gradient)
    {
        // A soft text color would turn every other color into itself before it helps.
        UiColor strong = UiTheme.Contrast(text, background) >= 7 ? text : light ? UiColor.Rgb(0, 0, 0) : UiColor.Rgb(255, 255, 255);
        UiColor Readable(UiColor color, double least = 4.5)
        {
            for (int step = 0; step < 24 && UiTheme.Contrast(color, background) < least; step++) color = color.Mix(strong, 0.08);
            return color;
        }

        return new UiTheme
        {
            Name = name,
            IsLight = light,
            Background = background,
            Surface = surface,
            Selection = selection,
            Border = Readable(border, 1.9),
            Text = text,
            Muted = Readable(muted),
            Accent = Readable(accent),
            Secondary = Readable(secondary),
            Success = Readable(success),
            Warning = Readable(warning),
            Error = Readable(error),
            Info = Readable(info),
            Series = [.. series.Select(color => Readable(color, 3))],
            Gradient = new Gradient([.. gradient.Select(color => Readable(color, 3))]),
        };
    }
}

/// <summary>
/// Holds the currently active theme. Controls read <see cref="Current"/> when
/// they render, so changing it takes effect immediately everywhere.
/// </summary>
public static class ThemeManager
{
    private static State _state = new(UiThemes.Auto);

    /// <summary>
    /// The theme used by all controls. Set once at startup, or anytime. A theme that fits itself to the terminal, such
    /// as <see cref="UiThemes.Auto"/>, comes back as the one that it has become.
    /// </summary>
    public static UiTheme Current
    {
        get => _state.Theme;
        set => _state = new State(value ?? throw new ArgumentNullException(nameof(value)));
    }

    /// <summary>Another theme until the result is disposed: <c>using (ThemeManager.Use(UiThemes.Ember)) …</c></summary>
    public static IDisposable Use(UiTheme theme)
    {
        State previous = _state;
        Current = theme ?? throw new ArgumentNullException(nameof(theme));
        return new Restore(previous);
    }

    /// <summary>Chooses between light and dark again.</summary>
    internal static void Refresh() => _state = new State(_state.Wanted);

    private sealed class Restore(State previous) : IDisposable
    {
        public void Dispose() => _state = previous;
    }

    /// <summary>The theme that was set and the one that it is in this terminal.</summary>
    private sealed class State(UiTheme wanted)
    {
        private UiTheme? _theme = wanted.IsAuto ? null : wanted;

        public UiTheme Wanted => wanted;

        public UiTheme Theme => UI.Plain ? _plain ??= Real.WithAsciiGlyphs() : Real;

        private UiTheme? _plain;

        private UiTheme Real
        {
            get
            {
                if (_theme is { } known) return known;
                bool sure = AutoTheme.TryFind(out bool light);
                UiTheme theme = wanted.For(light);
                if (sure) _theme = theme;
                return theme;
            }
        }
    }
}
