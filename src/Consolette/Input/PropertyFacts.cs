using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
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

    /// <summary>The name of a property for people, the same one in a form, a table and a list: <c>[Display(Name = "…")]</c>, else its name as words.</summary>
    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Without the constructor, for example after trimming, only the attributes of the property count.")]
    public static string LabelOf(PropertyInfo property)
    {
        ParameterInfo? parameter = null;
        foreach (ConstructorInfo maker in property.DeclaringType?.GetConstructors() ?? [])
        {
            parameter ??= Array.Find(maker.GetParameters(), one => one.Name == property.Name);
        }

        return SaysSomething(property.GetCustomAttributes(inherit: true)) || (parameter is not null && SaysSomething(parameter.GetCustomAttributes(inherit: true)))
            ? new PropertyFacts(property, parameter, null).Label
            : EnumNames.Words(property.Name);
    }

    /// <summary>Most properties have no words of their own. Then the part of .NET with <c>[Display]</c> is not loaded at all.</summary>
    private static bool SaysSomething(object[] attributes)
    {
        foreach (object attribute in attributes)
        {
            for (Type? type = attribute.GetType(); type is not null && type != typeof(Attribute); type = type.BaseType)
            {
                if (type.Namespace?.StartsWith("System.ComponentModel", StringComparison.Ordinal) == true) return true;
            }
        }

        return false;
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

    /// <summary>Turns the answer of the question into the value of the property, for example some flags into one. Null: they are the same.</summary>
    public Func<object?, object?>? Become { get; set; }

    /// <summary>Gives a question the help and the checks of the property.</summary>
    public TPrompt On<TPrompt, TAnswer>(Prompt<TPrompt, TAnswer> question) where TPrompt : Prompt<TPrompt, TAnswer>
    {
        if (Help is not null) question.Help(Help);
        if (_checks.Count > 0) question.Validate(answer => Problem(Become is null ? answer : Become(answer)));
        return (TPrompt)question;
    }

    /// <summary>What is wrong with an answer as far as one field can say it, or null.</summary>
    private string? Problem(object? answer)
    {
        if (answer is "") answer = null; // an empty field is no answer, and only [Required] has something against that
        foreach (ValidationAttribute check in _checks)
        {
            if (check is RequiredAttribute || check.RequiresValidationContext) continue;
            try
            {
                if (check.IsValid(answer)) continue;
            }
            catch (Exception e) when (e is NullReferenceException or ArgumentNullException)
            {
                continue; // it wants to see the whole object, which is there only at the end
            }

            return TextOf(check, check.GetValidationResult(answer, new ValidationContext(new object(), Label, null, null)));
        }

        return null;
    }

    /// <summary>What is wrong with the property of a whole object, or null.</summary>
    public string? ProblemIn(object item)
    {
        object? value = Property.GetValue(item);
        if (value is "") value = null;
        foreach (ValidationAttribute check in _checks)
        {
            if (check.GetValidationResult(value, new ValidationContext(item, Label, null, null) { MemberName = Property.Name }) is { } wrong) return TextOf(check, wrong);
        }

        return null;
    }

    private string TextOf(ValidationAttribute check, ValidationResult? wrong) =>
        check is RequiredAttribute ? Missing! : wrong?.ErrorMessage ?? check.FormatErrorMessage(Label);

    private void Read(object[] attributes)
    {
        foreach (object one in attributes)
        {
            if (one is ValidationAttribute check and not DataTypeAttribute { DataType: DataType.Password or DataType.MultilineText }) _checks.Add(check);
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
                case RequiredAttribute required: (Missing, MayBeEmpty) = (required.ErrorMessage ?? Said("Please type something"), false); break;
                case System.Runtime.CompilerServices.RequiredMemberAttribute: (Missing, MayBeEmpty) = (Missing ?? Said("Please type something"), false); break;
                // The question has simple words and stops at the limits. Words of the program win, and a limit that is not possible itself needs the check.
                case RangeAttribute { ErrorMessage: null, ErrorMessageResourceName: null, Minimum: int or double, MinimumIsExclusive: false, MaximumIsExclusive: false } range: Range = (range.Minimum, range.Maximum); break;
                case DataTypeAttribute { DataType: DataType.Password }: IsSecret = true; break;
                case DataTypeAttribute { DataType: DataType.MultilineText }: IsLong = true; break;
            }
        }
    }
}
