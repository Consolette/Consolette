namespace Consolette;

// Pages, fields that are shown only sometimes, and where the cursor is.
public abstract partial class FormPrompt<TSelf, TResult>
{
    /// <summary>The fields that stand on the screen together. A form without <see cref="Page"/> has one page.</summary>
    private sealed class FormPage(StyledLine? title)
    {
        public StyledLine Title => title ?? Said("Start");

        public List<Field> Fields { get; } = [];

        public Func<FormAnswers, bool>? When { get; set; }

        public bool IsHidden { get; set; }
    }

    private readonly List<Field> _stops = [];
    private FormPage? _page;
    private int _at;
    private bool _hasPages, _depends, _isOld = true;

    /// <summary>
    /// Begins a new page. The fields after it belong to it, up to the next page:
    /// <c>.Page("Basics").Text("name", "Name").Page("Docker").Number("port", "Port")</c>. A page is checked before the next one is shown,
    /// and Shift+Tab on its first field goes back. Give it a condition with <c>When</c>, and it is left out when it is not needed.
    /// </summary>
    public TSelf Page(StyledLine title)
    {
        ArgumentNullException.ThrowIfNull(title);
        if (!_hasPages && _pages[0].Fields.Count == 0) (_page, _) = (null, _pages.Remove(_pages[0]));
        _pages.Add(new FormPage(title));
        (_hasPages, _isOld) = (true, true);
        return (TSelf)this;
    }

    /// <summary>Shows the field or the page before it only when the condition is true.</summary>
    private protected TSelf ShowWhen(Func<FormAnswers, bool> condition)
    {
        ArgumentNullException.ThrowIfNull(condition);
        FormPage page = _pages[^1];
        if (page.Fields.Count > 0) page.Fields[^1].When = Both(page.Fields[^1].When);
        else if (_hasPages) page.When = Both(page.When);
        else throw new InvalidOperationException("When(…) belongs to the field or the page before it. Add that one first.");
        (_depends, _isOld) = (true, true);
        return (TSelf)this;

        Func<FormAnswers, bool> Both(Func<FormAnswers, bool>? before) => before is null ? condition : answers => before(answers) && condition(answers);
    }

    // ------------------------------------------------------------------ what is shown now

    /// <summary>The questions of this page that are shown.</summary>
    private List<Field> Stops
    {
        get
        {
            Renew();
            return _stops;
        }
    }

    /// <summary>The field with the cursor, or null when the button has it.</summary>
    private Field? Here => Stops is var stops && _at < stops.Count ? stops[_at] : null;

    /// <summary>Called before the form is used for the first time, for a form that finds its fields itself.</summary>
    private protected virtual void Begin()
    {
    }

    /// <summary>Asks the conditions again after a change. The cursor stays in its field, also when others come or go above it.</summary>
    private void Renew()
    {
        if (!_isOld) return;
        _isOld = false; // first, because the code of the program may look at the form
        if (_page is null) Begin();
        if (_depends) AskConditions();
        // The page with the cursor goes only when its condition reads its own fields. Then the one before it is shown.
        if (_page is null || _page.IsHidden) _page = _pages.Take(_page is null ? 0 : _pages.IndexOf(_page)).LastOrDefault(page => !page.IsHidden) ?? _pages.Find(page => !page.IsHidden) ?? _pages[0];

        Field? here = _at < _stops.Count ? _stops[_at] : null;
        bool onButton = here is null && _stops.Count > 0;
        _stops.Clear();
        foreach (Field field in _page.Fields)
        {
            if (field.IsAsked) _stops.Add(field);
        }

        int at = here is not null ? _stops.IndexOf(here) : onButton ? _stops.Count : 0;
        if (at < 0)
        {
            here!.Input!.Blur();
            at = Math.Clamp(_at, 0, Math.Max(0, _stops.Count - 1));
        }

        _at = at;
        if (_at < _stops.Count) _stops[_at].Input!.Focus();
    }

    /// <summary>Goes through the fields in their order: is it shown, and does its list need other items. A hidden field counts as not answered.</summary>
    private void AskConditions()
    {
        var now = All.Select(field => KeyValuePair.Create(field.Name, field.Question.Now)).ToList();
        var answers = new FormAnswers(now, soFar: true);
        int at = 0;
        foreach (FormPage page in _pages)
        {
            bool isNeeded = page.When?.Invoke(answers) != false, isEmpty = page.Fields.Count > 0;
            foreach (Field field in page.Fields)
            {
                field.IsHidden = !isNeeded || field.When?.Invoke(answers) == false;
                isEmpty &= field.IsHidden;
                if (field.Input is null) continue;
                if (field.IsHidden) now[at] = KeyValuePair.Create(field.Name, (object?)null);
                else if (field.Refill?.Invoke(answers) == true) now[at] = KeyValuePair.Create(field.Name, field.Question.Now);
                at++;
            }

            page.IsHidden = !isNeeded || isEmpty;
        }
    }

    // ------------------------------------------------------------------ the way through the form

    private List<FormPage> VisiblePages()
    {
        Renew();
        return _pages.FindAll(page => !page.IsHidden);
    }

    /// <summary>The next page (1) or the one before (-1), or null.</summary>
    private FormPage? PageBeside(int step)
    {
        List<FormPage> pages = VisiblePages();
        int at = pages.IndexOf(_page!) + step;
        return at >= 0 && at < pages.Count ? pages[at] : null;
    }

    private void TurnTo(FormPage page, bool last)
    {
        if (_at < _stops.Count) _stops[_at].Input!.Blur();
        _stops.Clear();
        (_page, _at, _isOld) = (page, 0, true);
        Renew();
        if (last && _stops.Count > 0) Go(_stops.Count - 1);
    }

    private void GoTo(Field field)
    {
        FormPage page = _pages.Find(one => one.Fields.Contains(field))!;
        if (page != _page) TurnTo(page, last: false);
        Go(Stops.IndexOf(field));
    }

    private void Go(int at)
    {
        List<Field> stops = Stops;
        if (_at < stops.Count) stops[_at].Input!.Blur();
        _at = at;
        if (_at < stops.Count) stops[_at].Input!.Focus();
    }
}
