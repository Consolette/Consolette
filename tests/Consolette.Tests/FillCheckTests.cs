using System.ComponentModel.DataAnnotations;
using Xunit;

namespace Consolette.Tests;

/// <summary>UI.Fill keeps what nobody changes and runs every check that .NET runs.</summary>
public sealed class FillCheckTests
{
    [Flags]
    public enum Rights
    {
        None = 0,
        Read = 1,
        Write = 2,
        Delete = 4,
        All = 7,
    }

    public enum Level
    {
        Low = 1,
        High = 2,
    }

    public sealed class Person
    {
        public string Name { get; set; } = "Ann";

        public Rights Rights { get; set; } = Rights.Read | Rights.Write;

        public Rights? Later { get; set; }
    }

    public sealed class Leveled
    {
        public Level Level { get; set; }
    }

    public sealed class Account
    {
        public string Password { get; set; } = "";

        [Compare(nameof(Password), ErrorMessage = "Both have to be the same")]
        public string Repeat { get; set; } = "";
    }

    public sealed class Part
    {
        [Range(0.0, 1.0, MinimumIsExclusive = true)]
        public double Share { get; set; } = 0.5;
    }

    public sealed class Span : IValidatableObject
    {
        public int From { get; set; }

        public int To { get; set; }

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (To < From) yield return new ValidationResult("To is before From", [nameof(To)]);
            if (From == 5) yield return new ValidationResult("Not on a Friday");
        }
    }

    /// <summary>An own check that looks at another property and does not say that it needs one.</summary>
    [AttributeUsage(AttributeTargets.Property)]
    private sealed class AfterFromAttribute : ValidationAttribute
    {
        protected override ValidationResult? IsValid(object? value, ValidationContext validationContext) =>
            (int)value! > ((Own)validationContext.ObjectInstance).From ? ValidationResult.Success : new ValidationResult("Too early");
    }

    public sealed class Own
    {
        public int From { get; set; }

        [AfterFrom]
        public int To { get; set; }
    }

    private static T Filled<T>(Func<T> ask, Action<UiKeys> keys)
    {
        T? result = default;
        UI.Test(() => result = ask(), keys);
        return result!;
    }

    [Fact]
    public void Several_flags_stay_when_nobody_changes_them()
    {
        Person person = Filled(() => UI.Fill(new Person(), "User"), keys => keys.Tab(3).See("Read, Write").Enter());
        Assert.Equal(Rights.Read | Rights.Write, person.Rights);
        Assert.Null(person.Later);
    }

    [Fact]
    public void Flags_are_chosen_one_by_one()
    {
        Person person = Filled(() => UI.Fill(new Person(), "User"), keys => keys.Tab().Space().Down(2).Space().Tab().Space().Tab().Enter());
        Assert.Equal(Rights.Write | Rights.Delete, person.Rights);
        Assert.Equal(Rights.Read, person.Later);
        PipeTests.With("Ann\nDelete, Read\n\n", () => Assert.Equal(Rights.Read | Rights.Delete, UI.Fill<Person>("User").Rights));
    }

    [Fact]
    public void A_flag_without_a_name_stays()
    {
        Person person = Filled(() => UI.Fill(new Person { Rights = Rights.Read | (Rights)64 }, "User"), keys => keys.Tab(3).Enter());
        Assert.Equal(Rights.Read | (Rights)64, person.Rights);
    }

    [Fact]
    public void A_value_without_a_name_is_an_item_of_its_own()
    {
        Assert.Equal(0, (int)Filled(() => UI.Fill(new Leveled(), "Item"), keys => keys.Enter().Enter()).Level);
        Assert.Equal(Level.Low, Filled(() => UI.Fill<Leveled>("Item"), keys => keys.Enter().Enter()).Level); // here nobody has chosen the 0
        Assert.Equal(Rights.Read | Rights.Write, Filled(() => UI.Ask("Rights", Rights.Read | Rights.Write), keys => keys.See("❯ Read, Write").Enter()));
        Assert.Equal(Rights.Read | Rights.Write, Filled(() => new Select<Rights>("Rights").Default(Rights.Read | Rights.Write).Ask(), keys => keys.Enter()));
        Assert.Equal(Rights.Read | Rights.Write, Filled(() => new Form<Person>(new Person(), "User").Select(p => p.Rights).Ask(), keys => keys.Tab().Enter()).Rights);
    }

    [Fact]
    public void The_default_may_stand_before_the_items()
    {
        Assert.Equal("b", new Select<string>("X").Default("b").Items("a", "b").Press(ConsoleKey.Enter).Answer);
        Assert.Equal(Level.High, new Select<Level>("X").Default(Level.High).Items(Level.Low, Level.High).Press(ConsoleKey.Enter).Answer);
        Assert.DoesNotContain("Low", new Select<Level>("X").Default(Level.High).Items(Level.High).ToText()); // the items of the program are the only ones
    }

    [Fact]
    public void Two_fields_that_have_to_be_the_same_are_compared()
    {
        Account account = Filled(() => UI.Fill<Account>("Account"), keys => keys.Type("secret1").Tab().Type("other").Tab().Enter()
            .See("Both have to be the same").Backspace(5).Type("secret1").Enter().Enter());
        Assert.Equal("secret1", account.Repeat);
    }

    [Fact]
    public void An_exclusive_limit_is_a_limit()
    {
        Part part = Filled(() => UI.Fill<Part>("Part"), keys => keys.Backspace(3).Type("0").Enter().See("✗").Backspace().Type("1").Enter().Enter());
        Assert.Equal(1, part.Share);
    }

    [Fact]
    public void The_check_of_the_whole_object_goes_to_its_field()
    {
        Span span = Filled(() => UI.Fill<Span>("Days"), keys => keys.Type("9").Tab().Type("3").Tab().Enter().See("To is before From")
            .Backspace().Type("12").Enter().Enter());
        Assert.Equal((9, 12), (span.From, span.To));
        Filled(() => UI.Fill<Span>("Days"), keys => keys.Type("5").Tab().Type("7").Tab().Enter().See("Not on a Friday").Tab().Type("0").Tab().Backspace().Type("80").Tab().Enter());
    }

    [Fact]
    public void An_own_check_sees_the_whole_object()
    {
        Own own = Filled(() => UI.Fill<Own>("Days"), keys => keys.Type("9").Enter().Type("3").Enter().Enter().See("Too early").Backspace().Type("12").Enter().Enter());
        Assert.Equal(12, own.To);
    }

    [Fact]
    public void A_pipe_says_what_is_wrong_with_the_whole_object()
    {
        InvalidOperationException? error = null;
        PipeTests.With("9\n3\n", () => error = Assert.Throws<InvalidOperationException>(() => UI.Fill<Span>("Days")));
        Assert.Contains("To is before From", error!.Message);
    }

    [Fact]
    public void A_range_counts_for_every_question()
    {
        var form = new Form<TypedFormTests.User>("User").Slider(u => u.Age, 0, 200);
        Assert.False(form.Type("5").Press(ConsoleKey.Enter).IsAnswered);
        Assert.Contains("✗", form.ToText());
    }
}
