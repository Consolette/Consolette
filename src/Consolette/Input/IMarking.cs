namespace Consolette;

/// <summary>What the user marks in a question and copies with Ctrl+C: a part of a typed text, or rows of a table.</summary>
internal interface IMarking
{
    bool IsMarked { get; }

    /// <summary>The keys for what is marked, or none.</summary>
    (string Key, string What)[] MarkKeys { get; }

    /// <summary>
    /// True when a new row may name these keys. Not after the mouse: the text could move away below the pointer, and the next click would miss it. A
    /// table names them in its own last line.
    /// </summary>
    bool MayAddRow { get; }

    /// <summary>What the user should know about the last key, for example that a text was not copied.</summary>
    string Note { get; set; }

    /// <summary>Ctrl+C: copies and takes the mark away, so the next Ctrl+C cancels as always. False when nothing is marked.</summary>
    bool Copies();

    /// <summary>Takes the mark away. False when nothing was marked.</summary>
    bool Unmark();

    /// <summary>True for an item of the picture that the pointer can go to: a letter, or a row.</summary>
    bool IsPlace(int item);

    /// <summary>True from a press on it until <see cref="LetGo"/>. The mark follows the pointer then.</summary>
    bool IsHeld { get; }

    /// <summary>The button is up again.</summary>
    void LetGo();
}

/// <summary>The pointer moves with the button down after a press on something that can be marked, see <see cref="IQuestion.Drag"/>.</summary>
/// <param name="Item">The letter or the row below the pointer, or the one that is nearest to it.</param>
/// <param name="Side">-1 when the pointer is at the left side of everything in its row, 1 at the right side, else 0.</param>
/// <param name="Column">The column of the pointer, counted from the first place of the row.</param>
/// <param name="Rows">How many rows the pointer is above the text or the table (below 0) or below it.</param>
/// <param name="Edge">-1 in the first row of the window when the text begins there, 1 in the last one when it ends there: nobody can go further.</param>
/// <param name="Rests">The pointer has not moved. This one is only for something that scrolls, because the pointer is where it goes on.</param>
internal readonly record struct MarkDrag(int Item, int Side, int Column, int Rows, int Edge, bool Rests);
