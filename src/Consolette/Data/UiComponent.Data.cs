namespace Consolette;

// What a component gives to a command with --json. A native program without it carries nothing of this.
public partial class UiComponent
{
    /// <summary>True for data that other programs want to read, such as a table. Everything else is for people.</summary>
    internal virtual bool HasData => false;

    /// <summary>What stands in it, when it gives others a place.</summary>
    internal virtual IEnumerable<UiComponent> Nested => [];

    /// <summary>Writes the data. What is only for people is a text.</summary>
    internal virtual void WriteData(DataWriter data) => data.Text(AsText?.PlainText ?? ToText().Trim());

    /// <summary>The component as a value in other data, for example in a cell of a table.</summary>
    internal virtual void WriteValue(DataWriter data)
    {
        List<UiComponent> all = DataOutput.In(this);
        if (all.Count > 1) data.List(all, one => one.WriteData(data));
        else if (all.Count == 1) all[0].WriteData(data);
        else if (Nested.ToList() is [var only]) only.WriteValue(data);
        else WriteData(data);
    }
}
