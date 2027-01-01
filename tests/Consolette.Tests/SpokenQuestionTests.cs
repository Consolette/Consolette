namespace Consolette.Tests;

/// <summary>A question in a window of <see cref="UI.Plain"/> says its value after every key, because the keys work there. In a talk <c>[Down]</c> is a key.</summary>
public sealed class SpokenQuestionTests : IDisposable
{
    private static readonly DateOnly Monday = new(2027, 1, 4);

    public SpokenQuestionTests() => UI.Plain = true;

    public void Dispose() => UI.Plain = false;


    [Fact]
    public void A_text_is_said_with_every_letter() => Heard.Is("""
        Town:
        F1: all keys, Esc: close
        ["York"]
        Town: Y
        Town: Yo
        Town: Yor
        Town: York
        [Backspace]
        Town: Yor
        """, new TextBox("Town"));

    [Fact]
    public void Suggestions_are_a_list() => Heard.Is("""
        Fruit:
        up/down: choose
        F1: all keys, Esc: close
        ["ap"]
        Fruit: a
        apple
        apricot
        Fruit: ap
        [Down]
        Fruit: apple
        > apple
        [Down]
        Fruit: apricot
        > apricot
        [Tab]
        Fruit: apple
        > apple
        """, new TextBox("Fruit").Suggest("apple", "apricot", "banana"));

    [Fact]
    public void A_long_text_says_the_row_with_the_cursor() => Heard.Is("""
        Note
        >
        F1: all keys, Esc: close
        ["One"]
        > O
        > On
        > One
        [Enter]
        >
        ["Two"]
        > T
        > Tw
        > Two
        [Up]
        > One
        """, new TextArea("Note"));

    [Fact]
    public void A_password_is_said_in_stars() => Heard.Is("""
        Password:
        F1: all keys, Esc: close
        ["a"]
        Password: *
        ["b"]
        Password: **
        [Backspace]
        Password: *
        [Backspace]
        Password:
        """, new PasswordBox("Password"));

    [Fact]
    public void Yes_and_No_say_what_is_chosen() => Heard.Is("""
        Go on? No
        left/right: move
        ?: all keys, q: close
        [Right]
        Go on? Yes
        [Left]
        Go on? No
        ["n"]
        """, new Confirm("Go on?"));

    [Fact]
    public void A_switch_says_what_it_is() => Heard.Is("""
        Mail: off
        Space: switch
        ?: all keys, q: close
        [Space]
        Mail: on
        [Space]
        Mail: off
        """, new Toggle("Mail"));

    [Fact]
    public void Stars_are_a_number() => Heard.Is("""
        Service:
        left/right: choose
        ?: all keys, q: close
        [Right]
        Service: 1 of 5
        [Right]
        Service: 2 of 5
        ["5"]
        Service: 5 of 5
        """, new Rating("Service"));

    [Fact]
    public void A_slider_says_its_value() => Heard.Is("""
        Volume: 3
        left/right: change
        ?: all keys, q: close
        [Right]
        Volume: 4
        [PgUp]
        Volume: 6
        [End]
        Volume: 10
        """, new Slider("Volume").Range(0, 10).Default(3));

    [Fact]
    public void A_range_says_which_end_moves() => Heard.Is("""
        Price: 0 - 100, the upper one
        left/right: change, Space: other end
        ?: all keys, q: close
        [Left]
        Price: 0 - 99, the upper one
        [Space]
        Price: 0 - 99, the lower one
        [Right]
        Price: 1 - 99, the lower one
        ["7"]
        Price: 7, the lower one
        """, new RangeSlider("Price").Range(0, 100));

    [Fact]
    public void A_time_says_its_part() => Heard.Is("""
        Time: 09:30, hours
        up/down: change, left/right: next part, 0-9: type
        ?: all keys, q: close
        [Up]
        Time: 10:30, hours
        [Right]
        Time: 10:30, minutes
        ["45"]
        Time: 10:04, minutes
        Time: 10:45, minutes
        """, new TimePicker("Time").Default(new TimeOnly(9, 30)));

    [Fact]
    public void A_day_says_its_name() => Heard.Is("""
        Day: Mon, 4 Jan 2027
        left/right: day, up/down: week, PgUp/PgDn: month, 0-9: type
        ?: all keys, q: close
        [Right]
        Day: Tue, 5 Jan 2027
        [Down]
        Day: Tue, 12 Jan 2027
        [PgDn]
        Day: Fri, 12 Feb 2027
        ["8"]
        Day: 8  Mon, 8 Feb 2027
        left/right: day, up/down: week, PgUp/PgDn: month, 0-9: type, Esc: back
        F1: all keys
        [Esc]
        Day: Fri, 12 Feb 2027
        left/right: day, up/down: week, PgUp/PgDn: month, 0-9: type
        ?: all keys, q: close
        """, new DatePicker("Day").Default(Monday));

    [Fact]
    public void Two_days_say_both_ends() => Heard.Is("""
        Holiday: Mon, 4 Jan - Fri, 8 Jan 2027  5 days
        left/right: day, up/down: week, PgUp/PgDn: month, 0-9: type
        ?: all keys, q: close
        [Right]
        Holiday: Tue, 5 Jan 2027 - ...
        [Enter]
        Holiday: Tue, 5 Jan - Tue, 5 Jan 2027  1 day
        [Down]
        Holiday: Tue, 5 Jan - Tue, 12 Jan 2027  8 days
        """, new DateSpanPicker("Holiday").Default(Monday, Monday.AddDays(4)));

    [Fact]
    public void A_day_with_a_time_says_both() => Heard.Is("""
        Start: Mon, 4 Jan 2027, 09:30
        left/right: day, up/down: week, PgUp/PgDn: month, 0-9: type
        ?: all keys, q: close
        [Right]
        Start: Tue, 5 Jan 2027, 09:30
        [Enter]
        Start: Tue, 5 Jan 2027, 09:30, hours
        up/down: change, left/right: next part, 0-9: type
        [Up]
        Start: Tue, 5 Jan 2027, 10:30, hours
        [Right]
        Start: Tue, 5 Jan 2027, 10:30, minutes
        [Up]
        Start: Tue, 5 Jan 2027, 10:31, minutes
        """, new DateTimePicker("Start").Default(new DateTime(2027, 1, 4, 9, 30, 0)));

    [Fact]
    public void A_color_has_a_name() => Heard.Is("""
        Color: indigo  #7c7cff
        up/down: choose
        ?: all keys, q: close
        [Right]
        Color: violet  #a371f7
        ["red"]
        Color: r, red  #f85149
        up/down: choose, Esc: back
        F1: all keys
        Color: re, red  #f85149
        Color: red, red  #f85149
        [Esc]
        Color: red  #f85149
        up/down: choose
        ?: all keys, q: close
        """, new ColorPicker("Color"));

    [Fact]
    public void A_question_of_a_program_says_what_it_shows() => Heard.Is("""
        PIN: ----
        F1: all keys, Esc: close
        ["1"]
        PIN: *---
        ["2"]
        PIN: **--
        [Enter]
        error: Please type 4 digits
        ["34"]
        PIN: ***-
        PIN: ****
        """, new PinBox());

    [Fact]
    public void A_part_of_a_program_says_what_it_shows() => Heard.Is("""
        > small 0
          large 0
        +: one more
        Tab: next part, ?: all keys, q: close
        ["+"]
        > small 1
        [Tab]
        > large 0
        ["+"]
        > large 1
        ["+"]
        > large 2
        """, new Stack(new Counter("small"), new Counter("large")));

    [Fact]
    public void A_dialog_reads_its_buttons() => Heard.Is("""
        Delete it?
        It cannot come back.
        > Yes
        No
        left/right: move, Esc: No
        ?: all keys, q: close
        [Right]
        > No
        [Left]
        > Yes
        """, new Dialog("Delete it?").Show("It cannot come back.").Button("Yes").Button("No"));

    [Fact]
    public void A_dialog_with_a_form_says_the_field_and_the_button() => Heard.Is("""
        New town
        > Name:
        Big: off
        Save
        Leave
        Tab: next, Enter: next, Esc: Leave
        F1: all keys
        ["Ann"]
        > Name: A
        > Name: An
        > Name: Ann
        [Tab]
        > Big: off
        Space: switch, Tab: next, Enter: next, Esc: Leave
        ?: all keys, q: close
        [Space]
        > Big: on
        [Tab]
        > Save
        left/right: move, Esc: Leave
        [Right]
        > Leave
        [Shift+Tab]
        > Save
        [Shift+Tab]
        > Big: on
        Space: switch, Tab: next, Enter: next, Esc: Leave
        """, new Dialog("New town").Show(new Form().Text("name", "Name").Toggle("big", "Big")).Button("Save").Button("Leave"));

    [Fact]
    public void A_form_says_the_field_its_keys_and_what_is_wrong() => Heard.Is("""
        Settings
        > Name:
        Send mail? No
        Town: London
        Age
        Submit
        Tab: next, Enter: next field
        F1: all keys, Esc: close
        ["A"]
        > Name: A
        [Enter]
        > Send mail? No
        left/right: move, Tab: next, Enter: next field
        ?: all keys, q: close
        ["y"]
        > Send mail? Yes
        [Enter]
        > Town
        >   London
          Leeds
          York
        up/down: choose, Tab: next, Enter: next field
        [Down]
        >   Leeds
        [Enter]
        Town: Leeds
        > Age:
        Tab: next, Enter: next field
        F1: all keys, Esc: close
        ["0"]
        > Age: 0
        [Enter]
        error: Please type a number from 18 to 99
        """, new Form("Settings").Text("name", "Name").Confirm("mail", "Send mail?").Select("town", "Town", ["London", "Leeds", "York"]).Number("age", "Age", x => x.Range(18, 99)));

    [Fact]
    public void A_form_with_pages_says_the_page() => Heard.Is("""
        Order
        Page 1 of 2: Who
        > Name:
        Next
        Tab: next, Enter: next page
        F1: all keys, Esc: close
        ["Ann"]
        > Name: A
        > Name: An
        > Name: Ann
        [Enter]
        Page 2 of 2: What
        > Note
        >
        Extras: (nothing)
        Submit
        Tab: next, Enter: new line
        ["Hi"]
        >   H
        >   Hi
        [Tab]
        Note: Hi
        > Extras
        >   Milk
          Sugar
        Space: choose, Tab: next, Enter: next field
        ?: all keys, q: close
        [Space]
        >   Milk, chosen
        [Tab]
        Extras: Milk
        > Submit
        Tab: next
        """, new Form("Order").Page("Who").Text("name", "Name").Page("What").Question("note", new TextArea("Note")).SelectMany("extras", "Extras", ["Milk", "Sugar"]));

    [Fact]
    public void A_range_in_a_form_says_which_end_moves() => Heard.Is("""
        Shop
        > Price: 0 - 100, the upper one
        Name: (empty)
        Submit
        left/right: change, Space: other end, Tab: next, Enter: next field
        ?: all keys, q: close
        [Left]
        > Price: 0 - 99, the upper one
        [Space]
        > Price: 0 - 99, the lower one
        [Right]
        > Price: 1 - 99, the lower one
        [Tab]
        Price: 1 - 99
        > Name:
        Tab: next, Enter: next field
        F1: all keys, Esc: close
        """, new Form("Shop").Question("price", new RangeSlider("Price").Range(0, 100)).Text("name", "Name"));

    private sealed class PinBox() : CustomPrompt<string>("PIN")
    {
        private string _typed = "";

        protected override bool Key(ConsoleKeyInfo key)
        {
            if (!char.IsAsciiDigit(key.KeyChar) || _typed.Length == 4) return false;
            _typed += key.KeyChar;
            return true;
        }

        protected override UiComponent Draw() => new string('●', _typed.Length) + new string('○', 4 - _typed.Length);

        protected override string? Check(out string pin) => (pin = _typed).Length == 4 ? null : "Please type 4 digits";
    }

    private sealed class Counter(string name) : UiPart, IKeyTaker
    {
        private int _count;

        public bool HasFocus { get; set; }

        public bool TakeKey(ConsoleKeyInfo key)
        {
            if (key.KeyChar != '+') return false;
            _count++;
            return true;
        }

        public IEnumerable<(string Key, string Text)> Keys => [("+", "one more")];

        protected override UiComponent Build() => UI.Line($"{(HasFocus ? "▸" : " ")} {name} {_count}");
    }
}
