namespace Consolette;

public abstract partial class Prompt<TSelf, TResult>
{
    /// <summary>
    /// Takes everything that was set on a question with one answer into a question with many: every answer has to pass the same
    /// checks.
    /// </summary>
    private protected void Continue<TOther, TOne>(Prompt<TOther, TOne> other, Func<TOne, TResult> many, Func<TResult, IEnumerable<TOne>> each)
        where TOther : Prompt<TOther, TOne>
    {
        (_reader, _label, _help, _look, _patience) = (other._reader, other._label, other._help, other._look, other._patience);
        (_showKeys, _leavesNothing, _focused) = (other._showKeys, other._leavesNothing, other._focused);
        if (other.LargestWidth < int.MaxValue) Width(other.LargestWidth);
        foreach (Func<TOne, string?> check in other._checks) Validate(all => each(all).Select(check).FirstOrDefault(problem => problem is { Length: > 0 }));
        if (other._slowCheck is { } slow)
        {
            ValidateAsync(async (all, stop) =>
            {
                foreach (TOne one in each(all))
                {
                    if (await slow(one, stop).ConfigureAwait(false) is { Length: > 0 } problem) return problem;
                }

                return null;
            });
        }

        if (other.HasDefault) Default(many(other._default!));
    }
}
