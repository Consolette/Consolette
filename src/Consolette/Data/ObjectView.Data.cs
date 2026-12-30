using System.Collections;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Consolette;

// An object for other programs: all of it, whatever Depth and MaxItems say.
public sealed partial class ObjectView
{
    private const int DeepestLevel = 256;

    internal override bool HasData => true;

    internal override void WriteData(DataWriter data) => Write(data, _read(_whole, 0, DeepestLevel, int.MaxValue, _hidden));

    private static void Write(DataWriter data, DataNode node)
    {
        if (node.IsSecret) data.Text(DataNode.Dots);
        else if (node.Children is { } children && !node.Folded) Write(data, node, children);
        else if (node.Part is CodePart.Type or CodePart.Removed) data.Text(node.Text); // no value, or an error in its place
        else if (node.Folded || node.Part is CodePart.Meta or CodePart.Comment) data.Raw("null"); // the same object once more, or nothing yet
        else if (node.Source is { } value) data.Value(value);
        else data.Raw(node.Text);
    }

    private static void Write(DataWriter data, DataNode node, List<DataNode> children)
    {
        if (node.IsList) data.List(children, child => Write(data, child));
        else if (node.Source is IEnumerable and not JsonNode) data.Object(() =>
        {
            foreach (DataNode entry in children)
            {
                data.QuotedName(entry.Name);
                Write(data, entry);
            }
        });
        else if (node.Source is null or JsonElement or JsonNode) data.Object(() =>
        {
            foreach (DataNode property in children)
            {
                data.Name(property.Name);
                Write(data, property);
            }
        });
        else data.Object(children, child => DataNames.Of(child.Name), child => Write(data, child));
    }
}
