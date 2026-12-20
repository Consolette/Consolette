using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Reflection;

namespace Consolette;

/// <summary>
/// What a program has written about a property: its name as words, <c>[Display]</c>, <c>[Required]</c>, <c>[Range]</c> and the other checks
/// of .NET. In a record these stand at the parameter of the constructor.
/// </summary>
internal sealed class PropertyFacts
{
    private readonly List<ValidationAttribute> _checks = [];

    /// <param name="property">The property.</param>
    /// <param name="parameter">The parameter of the constructor with the same name, or null.</param>
    /// <param name="start">The value at the start, or null when there is nothing worth showing.</param>
    public PropertyFacts(PropertyInfo property, ParameterInfo? parameter, object? start)
    {
        (Property, Start, Label) = (property, start, EnumNames.Words(property.Name));
        Type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
        MayBeEmpty = Type != property.PropertyType || !Type.IsValueType;
        Read(property.GetCustomAttributes(inherit: true));
        if (parameter is not null) Read(parameter.GetCustomAttributes(inherit: true));
    }

    public PropertyInfo Property { get; }

    /// <summary>The type without the question mark of <c>int?</c>.</summary>
    public Type Type { get; }

    public object? Start { get; }

    public string Label { get; private set; }

    public string? Help { get; private set; }

    public string Example { get; private set; } = string.Empty;

    /// <summary>The place among the others. Without <c>[Display(Order = …)]</c> it stands behind those that have one.</summary>
    public int Order { get; private set; } = 10_000;

    /// <summary>False with <c>[Display(AutoGenerateField = false)]</c>: only the program itself puts it into a form.</summary>
    public bool IsForPeople { get; private set; } = true;

    public bool MayBeEmpty { get; private set; }

    /// <summary>What to say when nothing is typed, or null when it may stay empty.</summary>
    public string? Missing { get; private set; }

    public (object Smallest, object Largest)? Range { get; private set; }

    public bool IsSecret { get; private set; }

    /// <summary>A text with several lines.</summary>
    public bool IsLong { get; private set; }

    /// <summary>Gives a question the help and the checks of the property.</summary>
    public TPrompt On<TPrompt, TAnswer>(Prompt<TPrompt, TAnswer> question) where TPrompt : Prompt<TPrompt, TAnswer>
    {
        if (Help is not null) question.Help(Help);
        if (_checks.Count > 0) question.Validate(answer => Problem(answer));
        return (TPrompt)question;
    }

    private string? Problem(object? answer)
    {
        if (answer is "") answer = null; // an empty field is no answer, and only [Required] has something against that
        foreach (ValidationAttribute check in _checks)
        {
            if (check.GetValidationResult(answer, new ValidationContext(this, Label, null, null)) is { } wrong) return wrong.ErrorMessage ?? check.FormatErrorMessage(Label);
        }

        return null;
    }

    private void Read(object[] attributes)
    {
        foreach (object one in attributes)
        {
            switch (one)
            {
                case DisplayAttribute display:
                    Label = display.GetName() ?? Label;
                    Help = display.GetDescription() ?? Help;
                    Example = display.GetPrompt() ?? Example;
                    Order = display.GetOrder() ?? Order;
                    IsForPeople = display.GetAutoGenerateField() ?? IsForPeople;
                    break;
                case DisplayNameAttribute { DisplayName.Length: > 0 } name: Label = name.DisplayName; break;
                case DescriptionAttribute { Description.Length: > 0 } text: Help ??= text.Description; break;
                case RequiredAttribute required: (Missing, MayBeEmpty) = (required.ErrorMessage ?? "Please type something", false); break;
                case System.Runtime.CompilerServices.RequiredMemberAttribute: (Missing, MayBeEmpty) = (Missing ?? "Please type something", false); break;
                // Words of the program win, so then it is a check like all others.
                case RangeAttribute { ErrorMessage: null, ErrorMessageResourceName: null, Minimum: int or double } range: Range = (range.Minimum, range.Maximum); break;
                case DataTypeAttribute { DataType: DataType.Password }: IsSecret = true; break;
                case DataTypeAttribute { DataType: DataType.MultilineText }: IsLong = true; break;
                case ValidationAttribute { RequiresValidationContext: false } check: _checks.Add(check); break;
            }
        }
    }
}
