using System.Reflection;

namespace Consolette.Tests;

/// <summary>With <c>--json</c> the data is looked for in everything that holds other components, so each of them says what stands in it.</summary>
public class NestedTests
{
    // Pictures for people: what stands in them is a note, a shape or a part of the picture. Questions are for people too.
    // A list of steps holds no component at all, but a group knows the list around it.
    private static readonly HashSet<string> Pictures = ["AllLines", "LogView", "Progress", "Recording", "Skeleton", "Steps", "TaskList", "Timeline", "Toast"];

    [Fact]
    public void Everything_that_holds_a_component_says_so()
    {
        string[] silent = [.. typeof(UiComponent).Assembly.GetTypes()
            .Where(type => type is { IsClass: true, IsAbstract: false } && type.IsSubclassOf(typeof(UiComponent)))
            .Where(type => !type.IsAssignableTo(typeof(IQuestion)) && Fields(type).Any(field => Holds(field.FieldType, 3)) && !Says(type))
            .Select(type => type.Name.Split('`')[0]).Distinct().Order(StringComparer.Ordinal)];
        Assert.True(Pictures.Order(StringComparer.Ordinal).SequenceEqual(silent), "Say with Nested what stands in it, or add the reason here:\n" + string.Join("\n", silent));
    }

    private static IEnumerable<FieldInfo> Fields(Type type)
    {
        for (Type? one = type; one is not null && one != typeof(UiComponent); one = one.BaseType)
        {
            foreach (FieldInfo field in one.GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.DeclaredOnly)) yield return field;
        }
    }

    private static bool Holds(Type type, int depth)
    {
        if (type.IsAssignableTo(typeof(Delegate)) || depth == 0) return false;
        if (type.IsAssignableTo(typeof(UiComponent))) return type != typeof(StyledLine);
        if (type.HasElementType) return Holds(type.GetElementType()!, depth);
        if (type.IsGenericType && type.GetGenericArguments().Any(one => Holds(one, depth))) return true;
        return type.Assembly == typeof(UiComponent).Assembly && type.IsNested && Fields(type).Any(field => Holds(field.FieldType, depth - 1));
    }

    private static bool Says(Type type)
    {
        bool Own(string name) => type.GetProperty(name, BindingFlags.Instance | BindingFlags.NonPublic)!.DeclaringType != typeof(UiComponent);
        return Own(nameof(UiComponent.Nested)) || Own(nameof(UiComponent.HasData));
    }
}
