using System.ComponentModel.DataAnnotations;

namespace Consolette;

/// <summary>
/// The checks that need the whole object, for example <c>[Compare]</c> and <see cref="IValidatableObject"/>. They run in the order of .NET: the
/// properties, the type, the object itself.
/// </summary>
internal static class ObjectCheck
{
    /// <summary>The first problem and the property that it is about, or null when all is good.</summary>
    public static (string? Property, string Text)? Of(object item, IReadOnlyCollection<PropertyFacts> asked)
    {
        foreach (PropertyFacts facts in asked)
        {
            if (facts.ProblemIn(item) is { } wrong) return (facts.Property.Name, wrong);
        }

        string name = EnumNames.Words(item.GetType().Name);
        foreach (ValidationAttribute check in item.GetType().GetCustomAttributes(typeof(ValidationAttribute), inherit: true))
        {
            if (check.GetValidationResult(item, new ValidationContext(item, name, null, null)) is { } wrong) return At(wrong, check.FormatErrorMessage(name));
        }

        if (item is not IValidatableObject own) return null;
        foreach (ValidationResult? wrong in own.Validate(new ValidationContext(item, name, null, null)))
        {
            if (wrong is not null) return At(wrong, Said("Please check the answers")); // null is ValidationResult.Success
        }

        return null;

        (string?, string) At(ValidationResult wrong, string otherwise) =>
            (wrong.MemberNames.FirstOrDefault(member => asked.Any(facts => facts.Property.Name == member)), wrong.ErrorMessage ?? otherwise);
    }
}
