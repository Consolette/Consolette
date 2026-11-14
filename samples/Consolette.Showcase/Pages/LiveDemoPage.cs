using System.Text;
using Consolette.Rendering;
using Consolette.Style;
using Consolette.Theming;

namespace Consolette.Showcase;

public sealed class LiveDemoPage : ShowcasePage
{
    private int _counter;
    private Live.LiveRegion? _region;

    public override string Name => "live-demo";
    public override string Title => "Live demo";
    public override string Description => "A live-updating display that proves frame diffing works.";

    public override void Render(ScreenBuffer buffer, PageInput input)
    {
        UiTheme theme = ThemeManager.Current;
        
        // This page is a placeholder; the live demo runs via a separate code path.
        buffer.WriteText(2, 1, Title, theme.HeadingStyle);
        buffer.WriteText(2, 3, Description, theme.MutedStyle);
        buffer.WriteText(2, 5, "This page demonstrates the live engine. Press any key to exit.", theme.TextStyle);
    }

    /// <summary>
    /// Runs the live demo (called by the runner, not by Render).
    /// The live region is always stopped and disposed — even when the caller
    /// throws or cancels — so the terminal is left in a clean state.
    /// </summary>
    public async Task RunLiveDemoAsync(ITerminalOutput output, CancellationToken cancellationToken = default)
    {
        _region = new Live.LiveRegion(output, column: 0, row: 5, width: 80);
        // Draw below the user's prompt instead of over absolute screen coordinates.
        _region.SetRowOffset(1);
        try
        {
            _region.Start(async context =>
            {
                // Simulate work: render a counter and a progress bar
                context.Buffer.Clear();
                context.Buffer.WriteText(0, 0, $"Counter: {_counter++}", ThemeManager.Current.AccentStyle.WithBold());

                // Progress bar
                int progress = _counter % 80;
                string bar = new string('█', progress) + new string('░', 80 - progress);
                context.Buffer.WriteText(0, 2, bar, Consolette.Style.UiStyle.Plain.WithForeground(ThemeManager.Current.Success));

                context.Buffer.WriteText(0, 4, "Press Ctrl+C to exit", ThemeManager.Current.MutedStyle);

                await Task.Delay(100, cancellationToken);
            }, minHeight: 6);

            // Wait for cancellation
            try
            {
                await Task.Delay(Timeout.Infinite, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                // Expected
            }
        }
        finally
        {
            if (_region is not null)
            {
                await _region.StopAsync();
                _region.Dispose();
                _region = null;
            }

            // Hand the cursor back to where the user was: restore the point saved
            // by the live region, then move to a fresh line below the output.
            if (output is StreamTerminalOutput stream)
            {
                stream.RestoreCursor();
                stream.WriteAscii("\r\n");
                stream.Flush();
            }
        }
    }
}