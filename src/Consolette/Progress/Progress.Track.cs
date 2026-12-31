using System.Runtime.CompilerServices;

namespace Consolette;

// Loops that count their items. A loop inside of another one stands below it and goes away at its end.
public sealed partial class Progress
{
    /// <summary>The loop that this code runs in.</summary>
    private static readonly AsyncLocal<ProgressTask?> Loop = new();

    internal static double? CountOf<T>(IEnumerable<T> items) => items.TryGetNonEnumeratedCount(out int count) ? count : null;

    /// <summary>A task below the loop around this one, or null when there is none in the same picture.</summary>
    internal static ProgressTask? Inner(StyledLine label, double? total, Progress? of = null) =>
        Loop.Value is { State: WorkState.Running } outer && (of is null ? outer.Owner._output == UI.Output : outer.Owner == of) ? outer.Visit(label, total) : null;

    internal static IEnumerable<T> Items<T>(IEnumerable<T> items, Func<ProgressTask> begin)
    {
        using ProgressTask task = begin();
        ProgressTask? outer = Loop.Value;
        Loop.Value = task;
        try
        {
            ChildWatch others = ChildWatch.Begin();
            foreach (T item in items)
            {
                yield return item;
                others = others.Next();
                task.Advance();
            }

            task.Complete();
        }
        finally
        {
            Loop.Value = outer;
        }
    }

    internal static IAsyncEnumerable<T> Items<T>(IAsyncEnumerable<T> items, Func<ProgressTask> begin) => new LaterItems<T>(items, begin);

    /// <summary>
    /// The loop is remembered in methods without "async", because what an async method sets is forgotten when it comes back.
    /// </summary>
    private sealed class LaterItems<T>(IAsyncEnumerable<T> items, Func<ProgressTask> begin) : IAsyncEnumerable<T>
    {
        public IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default)
        {
            ProgressTask task = begin();
            ProgressTask? outer = Loop.Value;
            Loop.Value = task;
            return new Steps(Count(items, task, cancellationToken).GetAsyncEnumerator(CancellationToken.None), task, outer);
        }

        private static async IAsyncEnumerable<T> Count(IAsyncEnumerable<T> items, ProgressTask task, [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            ChildWatch others = ChildWatch.Begin();
            await foreach (T item in items.WithCancellation(cancellationToken).ConfigureAwait(false))
            {
                yield return item;
                others = others.Next();
                task.Advance();
            }

            task.Complete();
        }

        private sealed class Steps(IAsyncEnumerator<T> steps, ProgressTask task, ProgressTask? outer) : IAsyncEnumerator<T>
        {
            public T Current => steps.Current;

            public ValueTask<bool> MoveNextAsync() => steps.MoveNextAsync();

            public ValueTask DisposeAsync()
            {
                Loop.Value = outer;
                return End();
            }

            private async ValueTask End()
            {
                try
                {
                    await steps.DisposeAsync().ConfigureAwait(false);
                }
                finally
                {
                    task.Dispose();
                }
            }
        }
    }
}
