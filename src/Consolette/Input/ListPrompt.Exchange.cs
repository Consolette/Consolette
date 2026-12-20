namespace Consolette;

public abstract partial class ListPrompt<TSelf, T, TResult>
{
    /// <summary>Shows other items, for a list that depends on another answer. What was chosen stays chosen when it is still there.</summary>
    internal void Exchange(IEnumerable<T> items)
    {
        bool had = TryCurrent(out T? current);
        HashSet<T> chosen = [.. All.Where(node => node.IsChosen).Select(node => node.Value)];
        Fill(items);
        Node? same = null;
        foreach (Node node in All)
        {
            node.IsChosen |= node.HasValue && chosen.Contains(node.Value);
            if (had && same is null && node.IsOpen && EqualityComparer<T>.Default.Equals(node.Value, current)) same = node;
        }

        if (same is not null) GoTo(same);
        else if (HasDefault && !IsMulti) DefaultChanged(DefaultValue);
    }
}
