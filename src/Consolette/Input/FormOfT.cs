using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace Consolette;

/// <summary>
/// A form that fills a class or a record of your own, without names in quotes. The name of the property is the label, and
/// <c>[Required]</c>, <c>[Range]</c>, <c>[Display]</c>, <c>[Compare]</c>, <c>IValidatableObject</c> and the other checks of .NET are used:
/// <code>
/// User user = new Form&lt;User&gt;("New user")
///     .Text(u => u.Name, x => x.Required())
///     .Number(u => u.Age, x => x.Range(18, 99))
///     .Select(u => u.Role)
///     .Ask();
/// </code>
/// Without any field it asks for every property. The short way for that is <c>UI.Fill&lt;User&gt;("New user")</c>.
/// </summary>
public sealed class Form<[DynamicallyAccessedMembers(ObjectMaker<object>.Members)] T> : FormPrompt<Form<T>, T> where T : notnull
{
    private readonly ObjectMaker<T> _object;
    private readonly Dictionary<string, Func<object?, object?>> _become = []; // for lists: the items as the type of the property
    private readonly Dictionary<string, PropertyFacts> _facts = [];
    private string? _wrong; // the property that the last problem is about

    /// <summary>Creates a form for a new object.</summary>
    public Form(StyledLine? title = null, IInputReader? reader = null) : base(title, reader) => _object = new ObjectMaker<T>(default!, hasGiven: false);

    /// <summary>
    /// Creates a form that starts with the values of <paramref name="item"/>. After the answer the same object has the new values; a record,
    /// which never changes, comes back as a new one. After Esc nothing has changed.
    /// </summary>
    public Form(StyledLine? title, T item, IInputReader? reader = null) : base(title, reader)
    {
        ArgumentNullException.ThrowIfNull(item);
        _object = new ObjectMaker<T>(item, hasGiven: true);
    }

    /// <summary>Creates a form without a title that starts with the values of <paramref name="item"/>.</summary>
    public Form(T item, IInputReader? reader = null) : this(null, item, reader)
    {
    }

    // ------------------------------------------------------------------ fields

    /// <summary>
    /// Adds a field that fits the type of the property: a text, a number, a yes/no switch, a list for an enum, a day, a time, several texts or
    /// numbers with commas between them, and your own types that <c>UI.Values</c> knows.
    /// </summary>
    /// <param name="property">The property, for example <c>u => u.Name</c>.</param>
    /// <param name="code">Comes from the compiler.</param>
    public Form<T> Field<TValue>(Func<T, TValue> property, [CallerArgumentExpression(nameof(property))] string code = "")
    {
        PropertyFacts facts = Of(code);
        return Put(facts, PropertyQuestion.For(facts) ?? throw new ArgumentException(
            $"There is no question for {code}. UI.Values.For<{TypeNames.Of(facts.Type)}>().Read(…) says how it is read from a text, and Question(…) takes any other question."));
    }

    /// <summary>Adds a field for every property that has none yet. A property whose type nobody can type, for example a list of objects, stays as it is.</summary>
    public Form<T> Rest()
    {
        foreach (PropertyFacts facts in _object.Fillable().Where(one => one.IsForPeople && !HasField(one.Property.Name)).OrderBy(one => one.Order))
        {
            if (PropertyQuestion.For(facts) is { } question) Put(facts, question);
        }

        return this;
    }

    /// <summary>Adds a field for a text.</summary>
    public Form<T> Text(Func<T, string?> property, Action<TextBox>? more = null, [CallerArgumentExpression(nameof(property))] string code = "") =>
        Add(code, PropertyQuestion.Text, more);

    /// <summary>Adds a field for a password. The old one is not shown, and Enter keeps it.</summary>
    public Form<T> Password(Func<T, string?> property, Action<PasswordBox>? more = null, [CallerArgumentExpression(nameof(property))] string code = "") =>
        Add(code, PropertyQuestion.Password, more);

    /// <summary>Adds a field for a number of any type.</summary>
    public Form<T> Number<TValue>(Func<T, TValue> property, Action<NumberBox<TValue>>? more = null, [CallerArgumentExpression(nameof(property))] string code = "")
        where TValue : struct, INumber<TValue> => Add(code, PropertyQuestion.Number<TValue>, more);

    /// <summary>Adds a field for a number that may stay empty, for a property like <c>int?</c>.</summary>
    public Form<T> Number<TValue>(Func<T, TValue?> property, Action<NumberBox<TValue>>? more = null, [CallerArgumentExpression(nameof(property))] string code = "")
        where TValue : struct, INumber<TValue> => Add(code, PropertyQuestion.Number<TValue>, more);

    /// <summary>Adds a yes/no field.</summary>
    public Form<T> Confirm(Func<T, bool> property, Action<Confirm>? more = null, [CallerArgumentExpression(nameof(property))] string code = "") =>
        Add(code, PropertyQuestion.YesNo, more);

    /// <summary>Adds a field for a day, with a calendar.</summary>
    public Form<T> Date(Func<T, DateOnly> property, Action<DatePicker>? more = null, [CallerArgumentExpression(nameof(property))] string code = "") =>
        Add(code, PropertyQuestion.Day, more);

    /// <summary>Adds a field for a time.</summary>
    public Form<T> Time(Func<T, TimeOnly> property, Action<TimePicker>? more = null, [CallerArgumentExpression(nameof(property))] string code = "") =>
        Add(code, PropertyQuestion.Time, more);

    /// <summary>Adds a slider for a number.</summary>
    public Form<T> Slider<TValue>(Func<T, TValue> property, TValue smallest, TValue largest, Action<Slider<TValue>>? more = null,
        [CallerArgumentExpression(nameof(property))] string code = "") where TValue : struct, INumber<TValue> =>
        Add(code, facts => PropertyQuestion.Started<Slider<TValue>, TValue>(facts, new Slider<TValue>(facts.Label).Range(smallest, largest)), more);

    /// <summary>Adds a field for some stars.</summary>
    public Form<T> Rating(Func<T, int> property, Action<Rating>? more = null, [CallerArgumentExpression(nameof(property))] string code = "") =>
        Add(code, facts => PropertyQuestion.Started<Rating, int>(facts, new Rating(facts.Label)), more);

    /// <summary>Adds a list with all values of an enum, or of a type with <c>UI.Values.For&lt;T&gt;().OneOf(…)</c>.</summary>
    public Form<T> Select<TValue>(Func<T, TValue> property, Action<Select<TValue>>? more = null, [CallerArgumentExpression(nameof(property))] string code = "") =>
        Add(code, facts => PropertyQuestion.Started<Select<TValue>, TValue>(facts, new Select<TValue>(facts.Label)), more);

    /// <summary>Adds a field for one item of a list: <c>.Select(u => u.City, cities, c => c.Name)</c>.</summary>
    public Form<T> Select<TValue>(Func<T, TValue> property, IEnumerable<TValue> items, Func<TValue, StyledLine>? show = null, Action<Select<TValue>>? more = null,
        [CallerArgumentExpression(nameof(property))] string code = "") =>
        Add(code, facts => PropertyQuestion.Started<Select<TValue>, TValue>(facts, Filled(new Select<TValue>(facts.Label), show).Items(items)), more);

    /// <summary>
    /// Adds a field for one item of a list that depends on the other answers: <c>.Select(u => u.City, u => CitiesOf(u.Country))</c>. The function is
    /// called again when another answer has changed.
    /// </summary>
    public Form<T> Select<TValue>(Func<T, TValue> property, Func<T, IEnumerable<TValue>> items, Func<TValue, StyledLine>? show = null, Action<Select<TValue>>? more = null,
        [CallerArgumentExpression(nameof(property))] string code = "")
    {
        ArgumentNullException.ThrowIfNull(items);
        PropertyFacts facts = Of(code);
        Select<TValue> list = PropertyQuestion.Started<Select<TValue>, TValue>(facts, Filled(new Select<TValue>(facts.Label), show));
        more?.Invoke(list);
        string own = facts.Property.Name;
        return Put(own, list, Items(list, answers => TrySoFar(answers, own, out T? item) ? items(item) : []));
    }

    /// <summary>Adds a field for some items of a list. The property can be an array, a <c>List</c>, a <c>HashSet</c> or an interface of them.</summary>
    public Form<T> SelectMany<TValue>(Func<T, IEnumerable<TValue>?> property, IEnumerable<TValue> items, Func<TValue, StyledLine>? show = null,
        Action<MultiSelect<TValue>>? more = null, [CallerArgumentExpression(nameof(property))] string code = "")
    {
        PropertyFacts facts = Of(code);
        Type type = facts.Property.PropertyType;
        _become[facts.Property.Name] = type.IsAssignableFrom(typeof(List<TValue>)) ? all => ((IEnumerable<TValue>)all!).ToList()
            : type.IsAssignableFrom(typeof(TValue[])) ? all => ((IEnumerable<TValue>)all!).ToArray()
            : type.IsAssignableFrom(typeof(HashSet<TValue>)) ? all => ((IEnumerable<TValue>)all!).ToHashSet()
            : throw new ArgumentException($"{code} is a {TypeNames.Of(type)}. It can be an array, a List or a HashSet.", nameof(property));
        MultiSelect<TValue> list = facts.On(Filled(new MultiSelect<TValue>(facts.Label), show)).Items(items);
        if (facts.Start is IEnumerable<TValue> start) list.Preselect(start);
        more?.Invoke(list);
        return Put(facts.Property.Name, list);
    }

    /// <summary>Adds a field with any other question whose answer has the type of the property.</summary>
    public Form<T> Question<TValue>(Func<T, TValue> property, IFormInput question, [CallerArgumentExpression(nameof(property))] string code = "") =>
        Put(Of(code).Property.Name, question);

    /// <summary>
    /// Shows the field or the page before it only when the condition is true: <c>.Text(a => a.Image).When(a => a.Docker)</c>. It is asked after
    /// every change. A hidden field is not checked, and its property keeps the value that it has at the start.
    /// </summary>
    public Form<T> When(Func<T, bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        return ShowWhen(answers => TrySoFar(answers, null, out T? item) && condition(item));
    }

    private Form<T> Put(PropertyFacts facts, IFormInput question)
    {
        if (facts.Become is { } become) _become[facts.Property.Name] = become;
        return Put(facts.Property.Name, question);
    }

    private Form<T> Add<TInput>(string code, Func<PropertyFacts, TInput> make, Action<TInput>? more) where TInput : IFormInput
    {
        PropertyFacts facts = Of(code);
        TInput question = make(facts);
        more?.Invoke(question);
        return Put(facts.Property.Name, question);
    }

    /// <summary>The property in the code of the user, <c>u => u.Name</c>.</summary>
    private PropertyFacts Of(string code)
    {
        int arrow = code.IndexOf("=>", StringComparison.Ordinal);
        ReadOnlySpan<char> item = arrow < 0 ? default : code.AsSpan(0, arrow).Trim(" ()"), body = code.AsSpan(arrow + 2).Trim().TrimEnd('!');
        if (item.Length == 0 || !body.StartsWith(item, StringComparison.Ordinal) || body.Length <= item.Length || body[item.Length] is not '.' || body[(item.Length + 1)..].ContainsAny(" .([?"))
            throw new ArgumentException($"Write one property of {TypeNames.Of(typeof(T))}, for example u => u.Name. This is not one: {code}");
        return _object.Facts(body[(item.Length + 1)..].TrimStart('@').ToString());
    }

    private PropertyFacts FactsOf(string name) => _facts.TryGetValue(name, out PropertyFacts? facts) ? facts : _facts[name] = _object.Facts(name);

    // ------------------------------------------------------------------ the object

    private protected override void Begin()
    {
        if (!HasFields) Rest();
        if (!HasFields) throw new InvalidOperationException($"{TypeNames.Of(typeof(T))} has no property that can be asked. A property needs \"set\", \"init\" or a parameter of the constructor.");
    }

    private protected override bool TryMake(FormAnswers answers, out T answer, out string problem)
    {
        var values = new Dictionary<string, object?>();
        foreach ((string name, object? value) in answers) values[name] = _become.TryGetValue(name, out var become) ? become(value) : value;
        _wrong = null;
        if (!TryMake(values, out answer, out problem)) return false;
        if (ObjectCheck.Of(answer, [.. values.Keys.Select(FactsOf)]) is not { } found) return true;
        (_wrong, problem) = found;
        return false;
    }

    private protected override string? WrongField => _wrong;

    /// <summary>The object with the answers so far, for a condition. A text without an answer is empty, everything else keeps its first value.</summary>
    private bool TrySoFar(FormAnswers answers, string? without, [MaybeNullWhen(false)] out T item)
    {
        var values = new Dictionary<string, object?>();
        foreach (string name in answers.Names)
        {
            if (name == without) continue;
            object? value = answers[name];
            if (value is not null) values[name] = _become.TryGetValue(name, out var become) ? become(value) : value;
            else if (FactsOf(name).Type == typeof(string)) values[name] = string.Empty;
        }

        return TryMake(values, out item, out _);
    }

    /// <summary>A class can refuse a value in its constructor or in a setter. Its words are shown in the form.</summary>
    private bool TryMake(Dictionary<string, object?> values, out T item, out string problem)
    {
        try
        {
            (item, problem) = (_object.Make(values), string.Empty);
            return true;
        }
        catch (Exception e) when (e is ArgumentException or FormatException or OverflowException or ValidationException)
        {
            string text = e is ArgumentException { ParamName: { } name } ? e.Message.Replace($" (Parameter '{name}')", string.Empty, StringComparison.Ordinal) : e.Message;
            (item, problem) = (default!, text);
            return false;
        }
    }

    private protected override void Finished(T answer)
    {
        base.Finished(answer);
        Becomes(_object.Keep(answer, AnsweredNames));
    }
}
