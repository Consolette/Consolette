namespace Consolette;

// Text that comes in pieces.
public static partial class UI
{
    /// <summary>
    /// Shows Markdown while it arrives, for example the answer of an AI model: <c>string answer = await UI.Markdown(model.Answer(question));</c>.
    /// Finished paragraphs move up into the normal output, only the last one still changes. A pipe gets plain text. The whole text comes back.
    /// </summary>
    public static async Task<string> Markdown(IAsyncEnumerable<string> pieces, MarkdownStyle? style = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pieces);
        using var picture = new MarkdownStream(Output, style ?? MarkdownStyles.Page);
        try
        {
            await foreach (string piece in pieces.WithCancellation(cancellationToken).ConfigureAwait(false)) picture.Add(piece);
        }
        catch
        {
            Close(picture); // what has come so far stays
            throw;
        }

        return picture.Text;
    }
}
