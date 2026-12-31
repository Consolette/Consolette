using System.Collections.Concurrent;

namespace Consolette.Showcase.Catalog.Reference;

/// <summary>What a part of the list of options is about.</summary>
internal enum ListKind
{
    /// <summary>The calls of <see cref="UI"/>.</summary>
    Calls,

    /// <summary>A class.</summary>
    Class,

    /// <summary>What several classes of the page have in common.</summary>
    Together,

    /// <summary>A look: the parts that a program can change, with their usual values.</summary>
    Look,

    /// <summary>The values of an enum.</summary>
    Values,

    /// <summary>What every question has, or everything that can be shown.</summary>
    Everywhere,
}

/// <summary>A part of the list of options on a page.</summary>
/// <param name="Kind">What it is about.</param>
/// <param name="Name">The name of the class, for addresses and for the search. What several classes have in common has the name of the first one.</param>
/// <param name="Title">The name as in C#, or all names, or a sentence.</param>
/// <param name="About">What it is for, in Markdown.</param>
/// <param name="Options">Everything that a program can write, the ways to make an object first.</param>
/// <param name="Type">The class, or null.</param>
/// <param name="Names">The ready-made ones of a look, for example those of <see cref="TableStyles"/>.</param>
internal sealed record OptionList(ListKind Kind, string Name, string Title, string About, IReadOnlyList<Option> Options, LibraryType? Type = null, LibraryType? Names = null);

/// <summary>All options of a page, in the order in which somebody needs them.</summary>
internal static class OptionLists
{
    private static readonly ConcurrentDictionary<string, IReadOnlyList<OptionList>> Read = new();

    /// <summary>The list for a page of <see cref="OptionPlaces"/>. It is empty for a page about something else.</summary>
    public static IReadOnlyList<OptionList> Of(string page) => Read.GetOrAdd(page, Make);

    /// <summary>The type that describes this one too: the look for its ready-made ones, and a command with one value for all with more values.</summary>
    public static LibraryType? Describes(Type type) => Library.Find(type) is not { } found ? null
        : IsMore(found) ? Library.Types.First(other => other.Name == found.Name && other.Type.GetGenericArguments().Length == 1)
        : found.IsLooks ? Library.Types.FirstOrDefault(other => other.IsLook && AreNames(found, other)) ?? found : found;

    /// <summary>"TableStyles" has the ready-made ones of "TableStyle".</summary>
    private static bool AreNames(LibraryType names, LibraryType look) => names.IsLooks && names.Name == look.Name + "s";

    private static List<OptionList> Make(string page)
    {
        var lists = new List<OptionList>();
        List<Option> calls = [.. OptionPlaces.CallsOf(page)];
        List<LibraryType> types = [.. OptionPlaces.TypesOf(page).Where(type => !IsMore(type))], classes = [.. types.Where(type => !type.Type.IsEnum && !type.IsLook && !type.IsLooks)];
        if (calls.Count > 0) lists.Add(new OptionList(ListKind.Calls, nameof(UI), nameof(UI), calls.Exists(call => call.Text.Contains('(')) && classes.Exists(type => type.Name == page) ? $"One line of code does it. With `{page}` you decide more." : "", calls));
        AddClasses(lists, classes);
        foreach (LibraryType look in types.Where(type => type.IsLook))
            lists.Add(new OptionList(ListKind.Look, look.Name, look.FullName, look.About, look.Options, look, types.Find(names => AreNames(names, look))));

        // An enum of another page is here too, so nobody has to go there for its values.
        LibraryType[] named = [.. lists.SelectMany(list => list.Options).SelectMany(option => option.Code).Select(part => part.Type).OfType<Type>().Where(type => type.IsEnum).Distinct().Select(Library.Find).OfType<LibraryType>()];
        foreach (LibraryType values in types.Where(type => type.Type.IsEnum).Concat(named).DistinctBy(type => type.Type))
            lists.Add(new OptionList(ListKind.Values, values.Name, values.FullName, values.About, values.Options, values));

        if (page is OptionPlaces.EveryQuestion or OptionPlaces.EveryComponent) return lists;
        LibraryType[] asks = [.. classes.Where(type => Bases(type).Any(IsQuestion))];
        if (asks.Length > 0)
        {
            // With one question on the page its own types stand here, "bool" and not "TResult".
            LibraryType question = Library.Read(asks.Length == 1 ? Bases(asks[0]).First(IsQuestion) : typeof(Prompt<,>));
            lists.Add(new OptionList(ListKind.Everywhere, question.Name, "Every question has these too", "", Together(question), question));
        }

        if (classes.Exists(type => Bases(type).Any(IsComponent)))
        {
            LibraryType component = Library.Find(typeof(UiComponent))!;
            lists.Add(new OptionList(ListKind.Everywhere, component.Name, "Everything that can be shown has these too", "", Together(component), component));
        }

        return lists;
    }

    private static void AddClasses(List<OptionList> lists, List<LibraryType> classes)
    {
        // The classes that have the same options from their bases, by their names.
        var common = new Dictionary<string, (LibraryType[] Users, LibraryType Type, List<Option> Options)>();
        foreach (LibraryType type in classes)
        {
            List<Option> options = Together(type);
            bool hasOwn = type.Options.Count > 0;
            string about = type.About;
            var shared = new List<string>();
            foreach (Type above in Bases(type).Where(above => !IsQuestion(above) && !IsComponent(above)))
            {
                LibraryType[] users = [.. classes.Where(other => other.Type != Library.Definition(above) && Bases(other).Any(one => Library.Definition(one) == Library.Definition(above)))];
                if (users.Length == 1)
                {
                    // What only this class has from a base stands with it. Nobody has to know that there is a base.
                    AddNew(options, Together(Library.Read(above)));
                    hasOwn = true;
                    continue;
                }

                string key = string.Join(' ', users.Select(user => user.FullName));
                if (!common.TryGetValue(key, out var together)) common[key] = together = (users, Library.Find(above)!, []);
                if (users[0] == type) AddNew(together.Options, Together(Library.Find(above)!));
                if (!shared.Contains(key)) shared.Add(key);
            }

            if (HasMore(type)) about = With(about, $"With more values it is the same, up to {MostValues(type)}.");

            // A class that has nothing but the common options takes them itself, and the others say so.
            foreach (string key in shared.ToList())
            {
                var (users, _, more) = common[key];
                if (users[0].Options.Count > 0 || shared.Count > 1) continue;
                if (users[0] == type) (options, hasOwn) = ([.. options, .. more], true);
                else about = With(about, $"Everything of `{users[0].FullName}` works here too.");
                shared.Remove(key);
            }

            lists.Add(new OptionList(ListKind.Class, type.Name, type.FullName, about, options, type));
            foreach (string key in shared)
            {
                var (users, above, more) = common[key];
                if (users[0] != type || more.Count == 0) continue;
                string[] names = [.. users.Select(user => $"`{user.FullName}`")];
                lists.Add(new OptionList(ListKind.Together, type.Name, $"{string.Join(", ", names[..^1])} and {names[^1]}", names.Length == 2 ? "Both have these options." : "All of them have these options.", more, above));
            }
        }
    }

    /// <summary>One more sentence. Behind an example it stands alone.</summary>
    private static string With(string about, string more) => about + (about.EndsWith("```", StringComparison.Ordinal) ? "\n\n" : " ") + more;

    /// <summary>Adds the options of a base. The class can have the same one with better words or other types, and then this one counts.</summary>
    private static void AddNew(List<Option> options, List<Option> above) => options.AddRange(above.Where(option => !options.Exists(own => own.Name == option.Name && Parameters(own) == Parameters(option))).ToList());

    /// <summary>"(Consolette.StyledLine)" from the name that the compiler gives a method.</summary>
    private static string Parameters(Option option) => option.Id.IndexOf('(') is >= 0 and var at ? option.Id[at..] : "";

    // ------------------------------------------------------------------ classes with one, two, three … values

    private static bool IsOne(LibraryType type) => type.Type.GetGenericArguments() is [{ Name: "T1" }];

    /// <summary><c>UiCommand&lt;T1, T2&gt;</c> is the same as <c>UiCommand&lt;T1&gt;</c>, only with one value more.</summary>
    private static bool IsMore(LibraryType type) => type.Type.GetGenericArguments() is { Length: > 1 } values && values[0].Name == "T1";

    private static bool HasMore(LibraryType type) => IsOne(type) && Library.Types.Any(other => other.Name == type.Name && IsMore(other));

    private static string MostValues(LibraryType type) => $"`{Library.Types.Last(other => other.Name == type.Name).FullName}`";

    // ------------------------------------------------------------------ bases

    /// <summary>The bases of a class that a program can see, the nearest one first.</summary>
    private static IEnumerable<Type> Bases(LibraryType type)
    {
        for (Type? above = type.Base; above is not null; above = Library.BaseOf(above)) yield return above;
    }

    private static bool IsQuestion(Type type) => Library.Definition(type) == typeof(Prompt<,>);

    private static bool IsComponent(Type type) => type == typeof(UiComponent);

    /// <summary>The ways to make one and all options. What has the same name stands together, and a call that waits stands behind the same one without waiting.</summary>
    private static List<Option> Together(LibraryType type) =>
        [.. type.Make, .. type.Options.GroupBy(option => WithoutAsync(option.Name)).SelectMany(group => group.OrderBy(option => option.Name.Length))];

    private static string WithoutAsync(string name) => name.EndsWith("Async", StringComparison.Ordinal) ? name[..^5] : name;
}
