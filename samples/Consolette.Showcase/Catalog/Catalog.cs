namespace Consolette.Showcase.Catalog;

/// <summary>One page of the website and of the showcase: a component, one sentence about it and its examples.</summary>
public sealed record Entry(string Group, string Name, string Blurb, IReadOnlyList<Example> Examples);

/// <summary>
/// Every component with its examples. The website, the showcase and the tests read this list,
/// so a new component needs exactly one line here.
/// </summary>
public static class Catalog
{
    private const string Texts = "Text", Data = "Data", Code = "Code", Charts = "Charts", Work = "Progress", Input = "Input", Layout = "Layout", Pictures = "Pictures", More = "More";

    public static IReadOnlyList<Entry> Entries { get; } =
    [
        // Text
        new(Texts, "Text", "Messages, headings and several colors in one line.", TextExamples.All),
        new(Texts, "Rule", "A line that separates two parts of the output.", RuleExamples.All),
        new(Texts, "Callout", "Messages that must not be overlooked.", CalloutExamples.All),
        new(Texts, "Banner", "Big letters for a name or an important word.", BannerExamples.All),
        new(Texts, "Quote", "Words of somebody else, with the author.", QuoteExamples.All),
        new(Texts, "KeyHelp", "One line that says which keys work.", KeyHelpExamples.All),
        new(Texts, "StatusBar", "One line with short facts at both ends, for a window.", StatusBarExamples.All),
        new(Texts, "Badge", "Short facts as small labels.", BadgeExamples.All),
        new(Texts, "Chips", "Tags and filters beside each other, in as many rows as they need.", ChipsExamples.All),
        new(Texts, "BulletList", "Points, numbers, letters or check marks, also lists in lists.", BulletListExamples.All),
        new(Texts, "Emoji", "Small pictures by their names.", EmojiExamples.All),
        new(Texts, "Markdown", "Texts with headings, lists, tables and code, for example a README.", MarkdownExamples.All),
        new(Texts, "Toast", "Short messages in a corner that go by themselves.", ToastExamples.All),
        new(Texts, "TextPath", "The path of a file, short enough for every window.", TextPathExamples.All),

        // Data
        new(Data, "Table", "Your objects as a table, in many ready-made looks.", TableExamples.All),
        new(Data, "DataGrid", "A table on the whole window: move, sort, filter and choose rows.", DataGridExamples.All),
        new(Data, "Tree", "Folders, menus and everything else with levels.", TreeExamples.All),
        new(Data, "KeyValueList", "Names and values, for settings and details.", KeyValueListExamples.All),
        new(Data, "Calendar", "Months with marked days, holidays and events.", CalendarExamples.All),
        new(Data, "Timeline", "What happened and when.", TimelineExamples.All),

        // Code
        new(Code, "CodeBlock", "Code in colors, with numbers, marks and notes.", CodeBlockExamples.All),
        new(Code, "JsonView", "JSON that is easy to read, also when it is broken.", JsonViewExamples.All),
        new(Code, "DiffView", "What changed between two texts, down to the word.", DiffViewExamples.All),
        new(Code, "ExceptionView", "An error with the message first and your own code in front.", ExceptionViewExamples.All),
        new(Code, "ObjectView", "Any object with everything in it, for finding mistakes.", ObjectViewExamples.All),
        new(Code, "HexView", "Bytes as numbers with their text beside them, and marks with names.", HexViewExamples.All),

        // Charts
        new(Charts, "Charts", "Bars for comparing and shares of a total.", ChartExamples.All),
        new(Charts, "ColumnChart", "Standing bars, good for days, months and other things in a row.", ColumnChartExamples.All),
        new(Charts, "LineChart", "Lines that show how values change over time.", LineChartExamples.All),
        new(Charts, "ScatterChart", "Points with two numbers: does one have to do with the other?", ScatterChartExamples.All),
        new(Charts, "Histogram", "How often values come, counted from your raw numbers.", HistogramExamples.All),
        new(Charts, "Heatmap", "A grid of colors, for hours, days and everything with two directions.", HeatmapExamples.All),
        new(Charts, "Gauge", "How full something is, as a bar, a dial or a thermometer.", GaugeExamples.All),
        new(Charts, "Sparkline", "A very small chart in one line.", SparklineExamples.All),
        new(Charts, "StatCard", "One important number and how it changed.", StatCardExamples.All),
        new(Charts, "FlowChart", "Boxes and arrows: what follows what.", FlowChartExamples.All),

        // Progress
        new(Work, "Progress", "Bars that move while your program works.", ProgressExamples.All),
        new(Work, "Spinner", "For work of which you do not know the end.", SpinnerExamples.All),
        new(Work, "Skeleton", "Quiet bars where the content will be, while it loads.", SkeletonExamples.All),
        new(Work, "Status", "One line that says how something is.", StatusExamples.All),
        new(Work, "TimeCounter", "How long something takes, and how much time is left.", TimeCounterExamples.All),
        new(Work, "Steps", "The steps of a longer way, and where you are.", StepsExamples.All),
        new(Work, "TaskList", "Steps that follow each other, like a build or an installation.", TaskListExamples.All),
        new(Work, "Log", "Lines with a time and a level, for programs that run for a long time.", LogExamples.All),

        // Input
        new(Input, "TextBox", "A question with one line of text as the answer.", TextBoxExamples.All),
        new(Input, "PasswordBox", "Text that nobody sees on the screen.", PasswordBoxExamples.All),
        new(Input, "NumberBox", "Whole and decimal numbers, with limits, steps and a unit.", NumberBoxExamples.All),
        new(Input, "Select", "One item of a list, with groups, a filter and descriptions.", [.. SelectExamples.All, .. ListExamples.Select]),
        new(Input, "MultiSelect", "Several items of a list.", [.. MultiSelectExamples.All, .. ListExamples.MultiSelect]),
        new(Input, "SearchBox", "One item of a long list, found by typing.", [.. SearchBoxExamples.All, .. ListExamples.SearchBox]),
        new(Input, "Arrange", "Items that the user brings into an order.", ListExamples.Arrange),
        new(Input, "Confirm", "Yes or no.", ConfirmExamples.All),
        new(Input, "TextArea", "A question with several lines of text as the answer.", TextAreaExamples.All),
        new(Input, "FilePicker", "A file, some files or a folder.", FilePickerExamples.All),
        new(Input, "DatePicker", "A day, some days, or a day with a time, with a calendar.", DatePickerExamples.All),
        new(Input, "TimePicker", "Hours and minutes, changed with the arrows.", TimePickerExamples.All),
        new(Input, "Slider", "A number with a line and a knob.", SliderExamples.All),
        new(Input, "Toggle", "A switch for a setting, or a whole list of them.", ToggleExamples.All),
        new(Input, "Rating", "Some stars for an opinion.", RatingExamples.All),
        new(Input, "ColorPicker", "A color, chosen from real colors.", ColorPickerExamples.All),
        new(Input, "Form", "Several questions on one screen or on pages.", [.. FormExamples.All, .. FormPageExamples.All]),
        new(Input, "Dialog", "A question with buttons that lies on the picture.", DialogExamples.All),
        new(Input, "Palette", "All commands of a program in one list to search.", PaletteExamples.All),
        new(Input, "Menu", "What can be done with one thing, at the pointer or at the cursor.", MenuExamples.All),
        new(Input, "Guide", "A guided setup: questions and answers on one line.", GuideExamples.All),

        // Layout
        new(Layout, "Pane", "A frame with a title around any other component.", PaneExamples.All),
        new(Layout, "Columns", "Components side by side, below each other when the window is narrow.", ColumnsExamples.All),
        new(Layout, "TabBar", "A row of tabs.", TabBarExamples.All),
        new(Layout, "Layout", "Components beside and below each other.", [.. LayoutExamples.All, .. PlacingExamples.All]),
        new(Layout, "Grid", "Rows and columns that line up, with or without lines.", GridExamples.All),
        new(Layout, "Split", "A screen with areas that have names and sizes.", SplitExamples.All),
        new(Layout, "Pager", "Long texts and tables on the whole window, to scroll and to search in.", PagerExamples.All),
        new(Layout, "Section", "A title that opens and closes its content.", SectionExamples.All),
        new(Layout, "Overlay", "One component lies on another one, with a shadow.", OverlayExamples.All),
        new(Layout, "FullScreen", "The whole window for your program, and the terminal back at the end.", FullScreenExamples.All),

        // Pictures
        new(Pictures, "Canvas", "Lines, circles and curves, drawn with small pixels.", CanvasExamples.All),
        new(Pictures, "Picture", "PNG, JPEG, GIF and BMP files, with real pixels where the terminal can, else with colored characters.", PictureExamples.All),
        new(Pictures, "QrCode", "Codes that a phone reads from the screen.", QrCodeExamples.All),

        // More
        new(More, "App", "Programs with commands, options, help and Tab completion.", AppExamples.All),
        new(More, "Browser", "Your program as a page, for one person or for many at the same time.", BrowserExamples.All),
        new(More, "Themes", $"{ThemeNames.All.Count} sets of colors, for dark and for light terminals.", ThemeExamples.All),
        new(More, "Your own", "Components, questions, looks, themes and methods that you add in your program.", OwnExamples.All),
        new(More, "Languages", "The texts of the library itself in your own words or in another language.", LanguageExamples.All),
        new(More, "Terminal", "What the library finds out about the terminal by itself, and what you can do with it.", TerminalExamples.All),
        new(More, "Export", "Save the output as a picture or a page, and test your program.", ExportExamples.All),
        new(More, "Recipes", "Short answers to the question: how do I do that?", RecipeExamples.All),
    ];

    /// <summary>Every example, in the order of the pages.</summary>
    public static IReadOnlyList<Example> All { get; } = [.. Entries.SelectMany(e => e.Examples)];

    /// <summary>The names of the components, in the order of the pages.</summary>
    public static IReadOnlyList<string> Components { get; } = [.. Entries.Select(e => e.Name)];

    /// <summary>The examples of one component.</summary>
    public static IReadOnlyList<Example> ForComponent(string component) =>
        Entries.FirstOrDefault(e => e.Name == component)?.Examples ?? [];
}
