using Consolette.Rendering;

namespace Consolette;

/// <summary>A question that can stand in a <see cref="Form"/> or on your own screen. Every prompt of the library is one.</summary>
public interface IFormInput
{
    /// <summary>True while the keys of the user go to this question.</summary>
    bool IsFocused { get; }

    /// <summary>Shows the cursor: the keys go to this question now.</summary>
    void Focus();

    /// <summary>Takes the cursor away.</summary>
    void Blur();

    /// <summary>Gives one key to the question.</summary>
    void HandleKey(ConsoleKeyInfo key);

    /// <summary>Draws the question at (x, y), at most <paramref name="width"/> columns wide.</summary>
    void Render(ScreenBuffer buffer, int x, int y, int width);

    /// <summary>The rows the question needs in this width.</summary>
    int Rows(int width);

    /// <summary>The part that forms and the ask loop work with.</summary>
    internal IQuestion Inner { get; }
}

/// <summary>Where a question is on its way to the answer.</summary>
internal enum PromptStage
{
    Open,

    /// <summary>The answer is good so far, a slow check still has to run.</summary>
    Checking,
    Done,
    Cancelled,
}

/// <summary>What the ask loop and the form need from a question. The loop exists only once, for all questions.</summary>
internal interface IQuestion
{
    /// <summary>The question without colors, for messages.</summary>
    string Name { get; }

    PromptStage Stage { get; }

    /// <summary>Starts from the beginning when the question was already answered.</summary>
    void Restart();

    /// <summary>
    /// The rows for the picture of another component that gives it the keys, for example the headings of a text. The window does not hear of this question,
    /// so Tab does not go to it. Without a height it is as high as it wants to be.
    /// </summary>
    List<Row> Inside(int width, int height, UiTheme theme);

    /// <summary>True for a question that is drawn on the whole window while it is asked.</summary>
    bool UsesWindow { get; }

    /// <summary>One key of the user while the question is asked: Enter answers, Esc cancels.</summary>
    void Step(ConsoleKeyInfo key);

    /// <summary>Ctrl+C while nothing is marked. Returns true when the question goes on, for example with an empty line.</summary>
    bool Interrupted();

    /// <summary>What the user can mark now, in this question or in a field of it: a typed text, or the rows of a table. Else null.</summary>
    IMarking? Marking { get; }

    /// <summary>True for the key that answers. It is Enter for most questions; a text with several lines needs Enter itself.</summary>
    bool Ends(ConsoleKeyInfo key);

    /// <summary>What Enter does here when it does not answer, for example "new line", or null.</summary>
    string? EnterDoes { get; }

    /// <summary>The keys that change the answer and what they do, for example "Space" and "switch". None where the answer is typed. The last line of a form says them.</summary>
    (string Key, string What)[] ChangesWith { get; }

    /// <summary>True for a text with several lines: a paste is one text, and a pipe gives all of its lines.</summary>
    bool TakesLines { get; }

    /// <summary>True when Shift+Enter is another key than Enter. A terminal has to be told that.</summary>
    bool TellsShiftEnter { get; }

    /// <summary>Work that needs the terminal for itself, for example the editor of the user. It is given out once.</summary>
    Action? TakeOutside();

    /// <summary>What opens the menu of an item. It is given out once. The question can still be seen below it, and what is chosen there comes as work.</summary>
    Action? TakeMenu();

    /// <summary>The code of the program for its own key, for example to delete an item. It is given out once.</summary>
    Action? TakeWork();

    /// <summary>Goes on with work beside the keys, such as loading items. <paramref name="now"/>: without waiting for more keys. True while it is not finished.</summary>
    bool Proceed(bool now);

    /// <summary>The question ends, so nobody waits for its work.</summary>
    void StopWork();

    /// <summary>One key for the field. Returns false when the key did nothing, so a form can use it.</summary>
    bool Handle(ConsoleKeyInfo key);

    /// <summary>Uses a click. <paramref name="enter"/> is what Enter does for the one who asks, or null in a window. False when it means nothing here.</summary>
    bool Click(UiClick click, Func<bool>? enter);

    /// <summary>The pointer moves with the button down after a press on a text or a row of this question. False when nothing has changed.</summary>
    bool Drag(MarkDrag drag);

    /// <summary>The pointer moves without a button.</summary>
    void Hover(UiClick click);

    /// <summary>True for a <see cref="Menu"/>: a press beside it closes it.</summary>
    bool IsMenu { get; }

    /// <summary>True when something in this question can have a menu of its own.</summary>
    bool HasMenu { get; }

    /// <summary>True when what was hit has a menu. A click with <see cref="UiClick.MenuAt"/> opens it.</summary>
    bool Offers(UiClick click);

    /// <summary>True when this part is a question inside of this one, for example a field of a form.</summary>
    bool Holds(IKeyTaker part);

    /// <summary>How many times one turn of the wheel presses an arrow.</summary>
    int WheelSteps { get; }

    /// <summary>Enter goes to the next part of the question, for example from a day to its time. False when this was the last one.</summary>
    bool NextPart();

    /// <summary>Checks the answer and remembers it. When it is not good the question shows why.</summary>
    bool Accept(bool finish);

    /// <summary>The form or the dialog around it is answered, so this question is too, with what it has accepted last.</summary>
    void Finish();

    /// <summary>An answered question takes keys and clicks again and keeps what is in it.</summary>
    void Reopen();

    /// <summary>Runs the slow check of the answer. Null when there is none.</summary>
    Task<string?>? CheckSlowly(CancellationToken cancellationToken);

    /// <summary>Ends the slow check: a message brings the question back, null finishes it.</summary>
    void EndCheck(string? problem);

    /// <summary>The time without a key after which the question answers itself, or null.</summary>
    TimeSpan? Patience { get; }

    /// <summary>Takes the default. False when there is none, or when it is not possible: then <see cref="Problem"/> says why.</summary>
    bool TakeDefault(bool orCurrent);

    /// <summary>What is wrong with the answer, or an empty text.</summary>
    string Problem { get; }

    /// <summary>Takes one line of a pipe as the answer. Returns what is wrong with it, or null.</summary>
    string? TakeLine(string line);

    /// <summary>True while a person answers with whole lines, because the terminal has no single keys.</summary>
    bool ByLine { get; set; }

    /// <summary>For forms: asks each question for its own line.</summary>
    IReadOnlyList<IQuestion> Parts { get; }

    /// <summary>What stands above this part when the parts are asked one after the other, or null: the title of its page.</summary>
    string? HeadingOf(IQuestion part);

    /// <summary>What is typed must not be seen.</summary>
    bool IsSecret { get; }

    /// <summary>Keys that were pressed before the question was there do not count.</summary>
    bool IsCareful { get; }

    /// <summary>
    /// What the program waits for, as the terminal calls it: question, permission, or auth for a password. Empty: for the next command, so nobody has to hurry.
    /// </summary>
    string WaitsFor { get; }

    /// <summary>The rows in a window of this size.</summary>
    List<Row> Picture(int width, int rows, string busy, int secondsLeft);

    /// <summary>The one row that stays on the screen.</summary>
    Row? LastRow(string why);

    /// <summary>In a full screen the question lies on the picture, at this place. Null: it stands below it.</summary>
    LayerPlace? OnTop { get; }

    /// <summary>The label for the row of a form.</summary>
    Row Label(UiTheme theme);

    PromptParts Inside(UiTheme theme, bool active);

    /// <summary>True for a field of a form. The form shows the label itself.</summary>
    bool InForm { get; set; }

    /// <summary>True when the answer has a slow check.</summary>
    bool IsSlow { get; }

    /// <summary>Forgets everything that was typed or chosen.</summary>
    void Reset();

    /// <summary>True when what is typed or chosen now is a good answer.</summary>
    bool IsGood { get; }

    /// <summary>What is typed or chosen now as a short text in color, or an empty row.</summary>
    Row Summary(UiTheme theme);

    /// <summary>The answer that was accepted last.</summary>
    object? Answer { get; }

    /// <summary>What is typed or chosen now when it is a good answer, else null. For the conditions of a form.</summary>
    object? Now { get; }

    /// <summary>The accepted answer as a short text in color.</summary>
    Row ShowAnswer(UiTheme theme);
}
