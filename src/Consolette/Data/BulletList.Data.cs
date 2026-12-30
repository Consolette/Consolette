namespace Consolette;

// A list for other programs: ["Milk","Bread"], or objects when some items say more than their name.
public sealed partial class BulletList
{
    internal override bool HasData => true;

    internal override void WriteData(DataWriter data) => Write(data, HasChecks, HasLevels);

    private bool HasChecks => _checks || _items.Exists(item => item.Done is not null || item.Inside is { HasChecks: true });

    private bool HasLevels => _levels || _items.Exists(item => item.Inside is not null);

    /// <summary>All items have the same parts, so nobody has to look at each of them.</summary>
    private void Write(DataWriter data, bool checks, bool levels) => data.List(_items, item =>
    {
        if (!checks && !levels) data.Value(item.Value);
        else data.Object(() =>
        {
            data.Pair("name", item.Value);
            if (checks) data.Pair("done", item.Done);
            if (!levels) return;
            data.Name("children");
            (item.Inside ?? new BulletList()).Write(data, checks, levels);
        });
    });
}
