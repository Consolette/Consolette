using System.Reflection;

namespace Consolette.Showcase.Catalog.Reference;

/// <summary>
/// The page on which a class and a call of <see cref="UI"/> are described. A test says when something new has no place, or two. A class that
/// only has what others have in common, such as the base of all questions with a list, has no place: its options stand with those classes.
/// </summary>
internal static class OptionPlaces
{
    /// <summary>
    /// The page, the calls of UI, and the classes: the most important one first. "Error(Exception)" is the method whose first parameter is
    /// an exception, and "Error" are all others with this name.
    /// </summary>
    private static readonly (string Page, string Calls, string Types)[] Places =
    [
        ("Text", "Say Write Ok Error Warn Info Heading Muted Line Markup Ansi Text Tags", "StyledLine UiStyle TagNames AnsiText TextAlignment"),
        ("Rule", "Rule", "Rule RuleStyle RuleStyles"),
        ("Callout", "", "Callout CalloutStyle CalloutStyles"),
        ("Banner", "Banner", "Banner BannerStyle BannerStyles BannerFonts BannerFont BannerShape BannerMove BannerSpacing"),
        ("Quote", "", "Quote QuoteStyle QuoteStyles QuoteShape"),
        ("KeyHelp", "", "KeyHelp KeyHelpStyle KeyHelpStyles"),
        ("StatusBar", "", "StatusBar StatusBarStyle StatusBarStyles StatusBarShape"),
        ("Badge", "", "Badge BadgeStyle BadgeStyles"),
        ("Chips", "", "Chips ChipsStyle ChipsStyles ChipFill"),
        ("BulletList", "List", "BulletList BulletListStyle BulletListStyles"),
        ("Emoji", "Emoji", "Emoji"),
        ("Markdown", "Markdown", "Markdown MarkdownStyle MarkdownStyles MarkdownHeading"),
        ("Toast", "Toast Toasts", "Toast ToastSettings ToastStyle ToastStyles ToastShape"),
        ("TextPath", "", "TextPath PathStyle PathStyles PathLook"),

        ("Table", "Table", "Table TableColumn TableCell DataTable TableStyle TableStyles"),
        ("DataGrid", "Browse Pick PickAsync PickMany PickManyAsync", "DataGrid MultiDataGrid GridStyle GridStyles"),
        ("Tree", "Browse(Tree)", "Tree TreeNode TreeStyle TreeStyles TreePaint"),
        ("KeyValueList", "", "KeyValueList KeyValueListStyle KeyValueListStyles"),
        ("Calendar", "", "Calendar CalendarStyle CalendarStyles"),
        ("Timeline", "", "Timeline TimelineStyle TimelineStyles"),

        ("CodeBlock", "Code", "CodeBlock CodeStyle CodeStyles CodeLanguages CodeLanguageBuilder"),
        ("JsonView", "Json Browse(JsonView)", "JsonView JsonStyle JsonStyles DataShape"),
        ("DiffView", "Diff", "DiffView DiffStyle DiffStyles"),
        ("ExceptionView", "Error(Exception) CatchErrors", "ExceptionView ExceptionStyle ExceptionStyles"),
        ("ObjectView", "Dump Browse(ObjectView)", "ObjectView ObjectStyle ObjectStyles"),
        ("HexView", "Hex", "HexView HexStyle HexStyles"),

        ("Charts", "", "BarChart ShareChart BarChartStyle BarChartStyles ShareChartStyle ShareChartStyles ChartPaint"),
        ("ColumnChart", "", "ColumnChart ColumnChartStyle ColumnChartStyles"),
        ("LineChart", "", "LineChart LineChartStyle LineChartStyles LineShape ChartLegend"),
        ("ScatterChart", "", "ScatterChart ScatterChartStyle ScatterChartStyles ScatterShape"),
        ("Histogram", "", "Histogram HistogramStyle HistogramStyles HistogramShape"),
        ("Heatmap", "", "Heatmap HeatmapStyle HeatmapStyles"),
        ("Gauge", "", "Gauge GaugeStyle GaugeStyles GaugeShape"),
        ("Sparkline", "", "Sparkline SparklineStyle SparklineStyles"),
        ("StatCard", "", "StatCard StatCardStyle StatCardStyles"),
        ("FlowChart", "", "FlowChart FlowChartStyle FlowChartStyles FlowShape"),

        ("Progress", "Progress Track TrackRead TrackWrite Together Download TabProgress", "Progress ProgressTask ProgressBar ProgressBarStyle ProgressBarStyles ProgressColumns"),
        ("Spinner", "Status Run RunAsync", "Spinner LiveStatus ProgramRun SpinnerStyle SpinnerStyles"),
        ("Skeleton", "", "Skeleton SkeletonStyle SkeletonStyles"),
        ("Status", "", "StatusIndicator StatusStyle StatusStyles StatusLevel"),
        ("TimeCounter", "Time Countdown CountdownAsync", "TimeCounter TimeCounterStyle TimeCounterStyles TimeCounterShape"),
        ("Steps", "", "Steps StepsStyle StepsStyles StepsShape"),
        ("TaskList", "", "TaskList TaskStep TaskListStyle TaskListStyles TaskListShape WorkState"),
        ("Log", "Log", "UiLog LogView LogStyle LogStyles LogKind LogMark LogShape"),

        ("TextBox", "Ask AskAsync", "TextBox ValueBox PromptStyle PromptStyles"),
        ("PasswordBox", "AskPassword AskPasswordAsync", "PasswordBox"),
        ("NumberBox", "", "NumberBox"),
        ("Select", "Select SelectAsync", "Select SelectStyle SelectStyles"),
        ("MultiSelect", "SelectMany SelectManyAsync", "MultiSelect"),
        ("SearchBox", "Search SearchAsync", "SearchBox"),
        ("Arrange", "Arrange ArrangeAsync", "Arrange"),
        ("Confirm", "Confirm ConfirmAsync WaitForKey WaitForKeyAsync", "Confirm ConfirmStyle ConfirmStyles ConfirmShape"),
        ("TextArea", "AskText AskTextAsync", "TextArea"),
        ("FilePicker", "PickFile PickFiles PickFolder", "FilePicker MultiFilePicker FileItem"),
        ("DatePicker", "PickDate PickDateAsync PickDates PickDatesAsync PickDateTime PickDateTimeAsync", "DatePicker DateSpanPicker DateTimePicker DateSpan DatePickerStyle DatePickerStyles DatePickerShape"),
        ("TimePicker", "PickTime PickTimeAsync", "TimePicker TimePickerStyle TimePickerStyles TimePickerShape"),
        ("Slider", "Slide SlideAsync SlideRange", "Slider RangeSlider SliderStyle SliderStyles SliderShape"),
        ("Toggle", "Toggle", "Toggle Toggles ToggleStyle ToggleStyles"),
        ("Rating", "Rate", "Rating RatingStyle RatingStyles RatingShape"),
        ("ColorPicker", "PickColor", "ColorPicker ColorPickerStyle ColorPickerStyles"),
        ("Form", "Fill FillAsync", "Form FormAnswers IFormInput"),
        ("Dialog", "Dialog", "Dialog DialogStyle DialogStyles ButtonShape"),
        ("Palette", "Palette", "Palette PaletteCommand PaletteStyle PaletteStyles PaletteMark"),
        ("Menu", "", "Menu MenuEntry MenuStyle MenuStyles"),
        ("Guide", "Guide", "Guide GuideStyle GuideStyles"),

        ("Pane", "", "Pane PaneStyle PaneStyles PaneSides LineKind"),
        ("Columns", "", "Columns ColumnsStyle ColumnsStyles"),
        ("TabBar", "", "TabBar TabBarStyle TabBarStyles TabShape"),
        ("Layout", "", "Stack Place"),
        ("Grid", "", "Grid GridColumn"),
        ("Split", "", "Split SplitArea SplitStyle SplitStyles"),
        ("Pager", "Pager", "Pager PagerStyle PagerStyles PagerLine"),
        ("Section", "", "Section Accordion SectionStyle SectionStyles SectionShape"),
        ("Overlay", "", "Overlay OverlayStyle OverlayStyles ShadowKind Spot"),
        ("FullScreen", "FullScreen Live Pause", "UiScreen ScreenKeys UiClick UiDrag LiveArea IKeyTaker"),

        ("Canvas", "", "Canvas Ink"),
        ("Picture", "Pictures", "Picture PixelStyle PixelStyles PixelShape PictureMode"),
        ("QrCode", "", "QrCode QrStyle QrStyles QrShape QrLevel"),

        ("App", "App WantsJson", "UiCommand UiOptions UiAppResult UiAppException"),
        ("Browser", "Serve", "UiServer"),
        ("Themes", "Theme", "ThemeManager UiThemes ThemeNames UiTheme ThemeGlyphs UiColor Gradient Tone ColorKind"),
        ("Your own", "Print Values", "UiPart UiDrawing Pen CustomPrompt ValueKinds ValueKind ScreenBuffer Cell CharacterWidth StyleSequence ScreenText FrameDiff"),
        ("Languages", "Language Words Culture", "UiWords"),
        ("Terminal", "Terminal Output Plain Highlight Copy Notify NotifyAfter WindowTitle", "TerminalInfo ColorMode TerminalDetection TerminalSession LibraryInfo"),
        ("Export", "Record Film Test Capture WriteTo", "Recording Film UiKeys MemoryScreen UiRecorder UiOutput TestInputReader IInputReader ConsoleInputReader ITerminalOutput StreamTerminalOutput RecordingTerminalOutput TestTerminal"),

        (EveryQuestion, "Prompts", "Prompt PromptSettings PromptInput"),
        (EveryComponent, "", "UiComponent"),
    ];

    /// <summary>What every question has, whatever it asks for.</summary>
    public const string EveryQuestion = "every question";

    /// <summary>What everything has that can be shown.</summary>
    public const string EveryComponent = "every component";

    /// <summary>Bases that only hold what several classes have in common. Their options stand on the pages of these classes.</summary>
    private static readonly HashSet<string> Bases = ["UiBlock", "ValueChart", "PlotChart", "ColumnOptions", "GridPrompt", "ListPrompt", "TextPrompt", "WordPrompt", "NumberPrompt", "FormPrompt", "DatePrompt", "FilePrompt", "SliderPrompt", "UiCommandBase"];

    /// <summary>What stands in the table and does not exist, with its page.</summary>
    public static IEnumerable<string> Unknown => Places.SelectMany(place => Words(place.Calls).Where(call => !Calls.Any(option => Fits(call, option))).Select(call => $"{place.Page}: UI.{call}")
        .Concat(Words(place.Types).Where(name => !Library.Types.Any(type => type.Name == name)).Select(name => $"{place.Page}: {name}")));

    /// <summary>All places in the order of the pages.</summary>
    public static IEnumerable<string> All => Places.Select(place => place.Page);

    /// <summary>True for a class without a place of its own.</summary>
    /// <param name="name">The name without the types in angle brackets.</param>
    public static bool IsBase(string name) => Bases.Contains(name);

    /// <summary>The classes of a page, the most important one first.</summary>
    public static IEnumerable<LibraryType> TypesOf(string page) => Words(Find(page).Types).SelectMany(name => Library.Types.Where(type => type.Name == name));

    /// <summary>The calls of <see cref="UI"/> that belong to a page, in the order of the table. A call that waits stands behind the same one without waiting.</summary>
    public static IEnumerable<Option> CallsOf(string page) => Words(Find(page).Calls).SelectMany(call => Calls.Where(option => Fits(call, option)));

    /// <summary>The page of a class, or null.</summary>
    public static string? PageOf(Type type) => Places.FirstOrDefault(place => place.Types.Split(' ').Contains(Library.ShortName(type))).Page;

    private static string[] Words(string words) => words.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static IReadOnlyList<Option> Calls => Library.Find(typeof(UI))!.Options;

    private static (string Page, string Calls, string Types) Find(string page) => Array.Find(Places, place => place.Page == page) is { Page: not null } place ? place : (page, "", "");

    private static bool Fits(string call, Option option)
    {
        string[] parts = call.Split('(', ')');
        if (parts[0] != option.Name) return false;
        bool isNamed = Places.Any(place => place.Calls.Split(' ').Any(other => other.Contains('(') && other[..other.IndexOf('(')] == option.Name && First(option) == other.Split('(', ')')[1]));
        return parts.Length > 1 ? First(option) == parts[1] : !isNamed;
    }

    /// <summary>The type of the first parameter.</summary>
    private static string First(Option option)
    {
        int at = option.Code.ToList().FindIndex(part => part.Text == "(");
        return at < 0 ? "" : option.Code[at + 1].Text;
    }
}
