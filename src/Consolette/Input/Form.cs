namespace Consolette;

/// <summary>
/// Several questions on one screen: <c>new Form("New user").Text("name", "Name").Number("age", "Age").Confirm("news", "Send news?").Ask()</c>.
/// Tab and the arrows go from field to field, Enter goes on, and the button at the end checks everything. <see cref="FormPrompt{TSelf, TResult}.Page"/>
/// makes pages, and <see cref="When"/> shows a field only when it is needed. For an own class there is <see cref="Form{T}"/>.
/// </summary>
public sealed partial class Form : FormPrompt<Form, FormAnswers>
{
    /// <summary>Creates the form.</summary>
    public Form(StyledLine? title = null, IInputReader? reader = null) : base(title, reader)
    {
    }

    /// <summary>Creates a form that reads from <paramref name="reader"/>.</summary>
    public Form(IInputReader reader) : base(null, reader)
    {
    }

    /// <summary>Adds a field for a text.</summary>
    public Form Text(string name, StyledLine label, Action<TextBox>? more = null) => Add(name, new TextBox(label), more);

    /// <summary>Adds a field for a password.</summary>
    public Form Password(string name, StyledLine label, Action<PasswordBox>? more = null) => Add(name, new PasswordBox(label), more);

    /// <summary>Adds a field for a whole number.</summary>
    public Form Number(string name, StyledLine label, Action<NumberBox>? more = null) => Add(name, new NumberBox(label), more);

    /// <summary>Adds a yes/no field.</summary>
    public Form Confirm(string name, StyledLine label, Action<Confirm>? more = null) => Add(name, new Confirm(label), more);

    /// <summary>Adds a field for one item of a list.</summary>
    public Form Select<T>(string name, StyledLine label, IEnumerable<T> items, Func<T, StyledLine>? show = null, Action<Select<T>>? more = null) =>
        Add(name, Filled(new Select<T>(label), show).Items(items), more);

    /// <summary>
    /// Adds a field for one item of a list that depends on the answers before it:
    /// <c>.Select("city", "City", a => CitiesOf(a.Text("country")))</c>. The function is called again only when an answer that it reads is another one.
    /// </summary>
    public Form Select<T>(string name, StyledLine label, Func<FormAnswers, IEnumerable<T>> items, Func<T, StyledLine>? show = null, Action<Select<T>>? more = null) =>
        Add(name, Filled(new Select<T>(label), show), more, items);

    /// <summary>Adds a field for some items of a list.</summary>
    public Form SelectMany<T>(string name, StyledLine label, IEnumerable<T> items, Func<T, StyledLine>? show = null, Action<MultiSelect<T>>? more = null) =>
        Add(name, Filled(new MultiSelect<T>(label), show).Items(items), more);

    /// <summary>Adds a field for some items of a list that depends on the answers before it.</summary>
    public Form SelectMany<T>(string name, StyledLine label, Func<FormAnswers, IEnumerable<T>> items, Func<T, StyledLine>? show = null, Action<MultiSelect<T>>? more = null) =>
        Add(name, Filled(new MultiSelect<T>(label), show), more, items);

    /// <summary>Adds a field for any other question: <c>.Question("price", new NumberBox&lt;decimal&gt;("Price").Unit("€"))</c>.</summary>
    public Form Question(string name, IFormInput question) => Put(name, question);

    /// <summary>Adds a question without a name of its own. Its label is the name.</summary>
    public Form Question(IFormInput question)
    {
        ArgumentNullException.ThrowIfNull(question);
        string name = question.Inner.Name;
        for (int i = 1; name.Length == 0 || HasField(name); i++) name = $"field{i}";
        return Put(name, question);
    }

    /// <summary>
    /// Shows the field or the page before it only when the condition is true: <c>.Text("image", "Image").When(a => a.Yes("docker"))</c>. It is asked
    /// after every change. A hidden field is not checked and has no answer.
    /// </summary>
    public Form When(Func<FormAnswers, bool> condition) => ShowWhen(condition);

    private Form Add<TInput>(string name, TInput input, Action<TInput>? more) where TInput : IFormInput
    {
        more?.Invoke(input);
        return Put(name, input);
    }

    private Form Add<TList, T, TResult>(string name, ListPrompt<TList, T, TResult> list, Action<TList>? more, Func<FormAnswers, IEnumerable<T>> items)
        where TList : ListPrompt<TList, T, TResult>
    {
        more?.Invoke((TList)list);
        return Put(name, list, Items(list, items));
    }

    private protected override bool TryMake(FormAnswers answers, out FormAnswers answer, out string problem)
    {
        (answer, problem) = (answers, string.Empty);
        return true;
    }
}
