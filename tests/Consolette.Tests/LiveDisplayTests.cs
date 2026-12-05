using System.Text;
using System.Threading;
using Consolette.Live;
using Consolette.Rendering;
using Consolette.Style;
using Xunit;

namespace Consolette.Tests;

public sealed class LiveDisplayTests
{
    // ---------- LiveDisplay renders frames ----------

    [Fact]
    public async Task LiveDisplay_RendersFrames_ToOutput()
    {
        var terminal = new TestTerminal(80, 24);
        var output = terminal.CreateOutput();
        int frameCount = 0;

        using var display = new LiveDisplay(
            output,
            async ctx =>
            {
                ctx.Buffer.Clear();
                ctx.Buffer.WriteText(0, 0, $"Frame {Interlocked.Increment(ref frameCount)}", UiStyle.Plain);
                await Task.CompletedTask;
            },
            column: 0, row: 0, width: 80, minHeight: 1);

        display.Start();
        await Task.Delay(100); // Let a few frames render
        await display.StopAsync();

        Assert.True(frameCount > 0, "Expected at least one frame to render");
        Assert.True(output.BytesWritten > 0, "Expected bytes written to output");
    }

    [Fact]
    public async Task LiveDisplay_StopAsync_CancelsLoop()
    {
        var terminal = new TestTerminal(80, 24);
        var output = terminal.CreateOutput();
        bool renderCalled = false;

        var display = new LiveDisplay(
            output,
            async ctx =>
            {
                renderCalled = true;
                ctx.Buffer.Clear();
                await Task.CompletedTask;
            },
            column: 0, row: 0, width: 80, minHeight: 1);

        display.Start();
        
        // Wait for the first render to complete (polling to avoid timing issues on slow runners)
        for (int i = 0; i < 100 && !renderCalled; i++)
        {
            await Task.Delay(10);
        }
        
        await display.StopAsync();

        Assert.True(renderCalled, "Render function should have been called");
    }

    [Fact]
    public async Task LiveDisplay_Dispose_StopsLoop()
    {
        var terminal = new TestTerminal(80, 24);
        var output = terminal.CreateOutput();
        bool renderCalled = false;

        var display = new LiveDisplay(
            output,
            async ctx =>
            {
                renderCalled = true;
                ctx.Buffer.Clear();
                await Task.CompletedTask;
            },
            column: 0, row: 0, width: 80, minHeight: 1);

        display.Start();
        await Task.Delay(50);
        display.Dispose(); // Synchronous dispose

        Assert.True(renderCalled, "Render function should have been called before dispose");
    }

    [Fact]
    public void LiveDisplay_Constructor_ThrowsOnNullOutput()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new LiveDisplay(null!, async ctx => await Task.CompletedTask));
    }

    [Fact]
    public void LiveDisplay_Constructor_ThrowsOnNullRenderAsync()
    {
        var terminal = new TestTerminal(80, 24);
        var output = terminal.CreateOutput();

        Assert.Throws<ArgumentNullException>(() =>
            new LiveDisplay(output, null!));
    }

    [Fact]
    public async Task LiveDisplay_MultipleStartCalls_AreIdempotent()
    {
        var terminal = new TestTerminal(80, 24);
        var output = terminal.CreateOutput();
        int frameCount = 0;

        using var display = new LiveDisplay(
            output,
            async ctx =>
            {
                Interlocked.Increment(ref frameCount);
                ctx.Buffer.Clear();
                await Task.CompletedTask;
            },
            column: 0, row: 0, width: 80, minHeight: 1);

        display.Start();
        display.Start(); // Second start should be a no-op
        await Task.Delay(100);
        await display.StopAsync();

        Assert.True(frameCount > 0);
    }

    [Fact]
    public async Task LiveDisplay_StopRightAfterStart_StillDrawsTheLastState()
    {
        for (int i = 0; i < 50; i++)
        {
            var terminal = new TestTerminal(20, 4);
            string state = "first";
            using var display = new LiveDisplay(
                terminal.CreateOutput(),
                ctx =>
                {
                    ctx.Buffer.WriteText(0, 0, state, UiStyle.Plain);
                    return Task.CompletedTask;
                },
                width: 20);

            display.Start();
            state = "done";
            await display.StopAsync(); // no waiting: a busy computer may not have started the loop yet

            Assert.Contains("done", string.Join("\n", terminal.GetRows()));
        }
    }

    // ---------- LiveRegion tests ----------

    [Fact]
    public async Task LiveRegion_StartsAndStops()
    {
        var terminal = new TestTerminal(80, 24);
        var output = terminal.CreateOutput();
        bool renderCalled = false;

        using var region = new LiveRegion(output, column: 0, row: 0, width: 80);
        region.Start(async ctx =>
        {
            renderCalled = true;
            ctx.Buffer.Clear();
            await Task.CompletedTask;
        }, minHeight: 1);

        await Task.Delay(50);
        await region.StopAsync();

        Assert.True(renderCalled);
    }

    [Fact]
    public void LiveRegion_PrintAbove_BuffersLines()
    {
        var terminal = new TestTerminal(80, 24);
        var output = terminal.CreateOutput();

        using var region = new LiveRegion(output);
        region.PrintAbove("Line 1");
        region.PrintAbove("Line 2");
        region.PrintAbove(new[] { "Line 3", "Line 4" });

        // PrintAbove buffers; the actual output happens when the next frame is rendered
        // (currently a TODO in LiveDisplay). We just verify it doesn't throw.
    }

    [Fact]
    public void LiveRegion_PrintAbove_ThrowsOnNull()
    {
        var terminal = new TestTerminal(80, 24);
        var output = terminal.CreateOutput();

        using var region = new LiveRegion(output);
        Assert.Throws<ArgumentNullException>(() => region.PrintAbove((string)null!));
        Assert.Throws<ArgumentNullException>(() => region.PrintAbove((IEnumerable<string>)null!));
    }

    [Fact]
    public async Task LiveRegion_Update_IsNoOpButDoesNotThrow()
    {
        var terminal = new TestTerminal(80, 24);
        var output = terminal.CreateOutput();

        using var region = new LiveRegion(output);
        region.Start(async ctx =>
        {
            ctx.Buffer.Clear();
            await Task.CompletedTask;
        });

        region.Update(); // Should not throw
        await region.StopAsync();
    }

    [Fact]
    public void LiveRegion_Dispose_IsIdempotent()
    {
        var terminal = new TestTerminal(80, 24);
        var output = terminal.CreateOutput();

        var region = new LiveRegion(output);
        region.Dispose();
        region.Dispose(); // Second dispose should not throw
    }
}
