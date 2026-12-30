using System.Globalization;

namespace Consolette.Tests;

/// <summary>Clicks that choose a value: sliders, stars, days, times, colors, files, and the cursor in a typed text.</summary>
public sealed class MouseValueTests
{
    private static readonly DateOnly Friday = new(2027, 1, 15);

    private static void Try(UiComponent part, Action<UiKeys> keys, int width = 60, int height = 24) =>
        UI.Test(() => UI.FullScreen(screen =>
        {
            screen.Mouse();
            screen.Run(() => part);
        }), keys, width, height);

    /// <summary>Clicks on every column of the first rows and collects what the question says after every click.</summary>
    private static List<List<T>> Sweep<T>(UiComponent part, Func<T> value, int rows, int width, int height = 24)
    {
        var all = new List<List<T>>();
        Try(part, keys =>
        {
            for (int y = 0; y < rows; y++)
            {
                var row = new List<T>();
                all.Add(row);
                for (int x = 0; x < width; x++) keys.Click(x, y).Look(_ => row.Add(value()));
            }

            keys.Escape();
        }, width, height);
        return all;
    }

    // ---------- sliders ----------

    [Theory]
    [InlineData(24)]
    [InlineData(80)]
    public void A_click_on_the_line_of_a_slider_goes_to_the_value_in_every_look(int width)
    {
        foreach (SliderStyle style in SliderStyles.All)
        {
            if (style == SliderStyles.Dial || style == SliderStyles.Needle) continue; // a dial has no line
            var slider = new Slider("Volume").Default(50).Style(style);
            List<int>? line = Sweep(slider, () => slider.Value, 4, width).Find(row => row.Contains(0) && row.Contains(100));
            Assert.True(line is not null, $"{style}: no row goes from 0 to 100");
            line = line[line.IndexOf(0)..];
            Assert.Equal(line.Order(), line);
            Assert.True(line.Distinct().Count() > 6, $"{style}: {string.Join(' ', line)}");
        }
    }

    [Fact]
    public void A_click_on_a_slider_goes_to_the_next_step()
    {
        var slider = new Slider("Size").Range(10, 110).Step(25);
        Assert.Equal([10, 35, 60, 85, 110], Sweep(slider, () => slider.Value, 1, 60)[0].Distinct().Order());
        var fine = new Slider<decimal>("Rate").Range(0, 2).Step(0.5m);
        Assert.Equal([0, 0.5m, 1, 1.5m, 2], Sweep(fine, () => fine.Value, 1, 60)[0].Distinct().Order());
    }

    [Fact]
    public void A_click_on_a_range_moves_the_nearer_end()
    {
        (int, int) answer = default;
        RangeSlider range = new RangeSlider("Price").Default(20, 80).OnAnswer(value => answer = value);
        // The first knob is the empty one. A click on it takes it, and the arrow moves it then.
        Try(range, keys => keys.Click("○").Right().Enter().Look(_ => Assert.Equal((21, 80), answer)).Click("○").Left().Enter().Look(_ => Assert.Equal((21, 79), answer)).Escape());
    }

    [Fact]
    public void A_range_never_turns_around()
    {
        (int From, int To) answer = default;
        RangeSlider range = new RangeSlider("Price").Default(50, 50).OnAnswer(value => answer = value);
        Sweep(range, () => 0, 1, 60);
        Try(range, keys => keys.Enter().Escape());
        Assert.True(answer.From <= answer.To && answer.To == 100, answer.ToString());
    }

    // ---------- stars ----------

    [Theory]
    [InlineData(16)]
    [InlineData(24)]
    [InlineData(80)]
    public void A_click_on_a_star_chooses_it_in_every_look(int width)
    {
        foreach (RatingStyle style in RatingStyles.All)
        {
            var rating = new Rating("Fun").Style(style);
            List<List<int>> rows = Sweep(rating, () => rating.Value, 9, width);
            List<int> all = [.. rows.SelectMany(row => row).Distinct().Order()];
            Assert.True(all.Count == 6 || width == 16, $"{style} at {width}: {string.Join(' ', all)}");
        }
    }

    [Fact]
    public void Two_clicks_on_a_star_answer()
    {
        var answers = new List<int>();
        Rating rating = new Rating("Fun").Style(RatingStyles.Rows).Words("bad", "poor", "okay", "good", "great").OnAnswer(answers.Add);
        Try(rating, keys => keys.Click("good").Look(_ => Assert.Empty(answers)).Click("poor", times: 2).Look(_ => Assert.Equal([2], answers)).Escape());
    }

    // ---------- days ----------

    [Theory]
    [InlineData(24, 6)] // some looks show no days when it is so narrow
    [InlineData(40, 9)]
    [InlineData(100, 9)]
    public void A_click_on_a_day_goes_there_in_every_look(int width, int looks)
    {
        foreach (DatePickerStyle style in DatePickerStyles.All)
        {
            var answers = new List<DateOnly>();
            DatePicker picker = new DatePicker("Day").Today(Friday).Style(style).OnAnswer(answers.Add);
            string shown = string.Empty;
            Try(picker, keys => keys.Look(window => shown = window.Text).Escape(), width);
            (int one, int other) = style.Shape == DatePickerShape.Week ? (13, 14) : (29, 30); // the second month has no such days
            if (style.Shape != DatePickerShape.Line && !shown.Contains($"{one}")) continue;
            looks--;
            if (style.Shape == DatePickerShape.Line)
            {
                Try(picker, keys => keys.Click("›").Look(_ => Assert.Equal(16, picker.Day.Day)).Click("‹", times: 3).Look(_ => Assert.Equal(13, picker.Day.Day)).Escape(), width);
                continue;
            }

            Try(picker, keys => keys.Click($"{one}").Look(window => Assert.True(picker.Day == new DateOnly(2027, 1, one), $"{style}: {picker.Day}\n{window.Text}"))
                .Look(_ => Assert.Empty(answers)).Click($"{other}", times: 2).Look(_ => Assert.Equal([new DateOnly(2027, 1, other)], answers)).Escape(), width);
        }

        Assert.True(looks <= 0, $"{looks} looks without days");
    }

    [Fact]
    public void A_click_on_the_sign_beside_the_month_turns_the_page()
    {
        foreach (DatePickerStyle style in DatePickerStyles.All.Where(style => style.Shape == DatePickerShape.Month))
        {
            DatePicker picker = new DatePicker("Day").Today(Friday).Style(style);
            Try(picker, keys => (style.Ascii ? keys.Click(22, 1) : keys.Click("›")).Look(window => Assert.True(picker.Day == new DateOnly(2027, 2, 15), $"{style}: {picker.Day}\n{window.Text}"))
                .Press(ConsoleKey.PageUp).Look(_ => Assert.True(picker.Day.Month == 1)).Escape(), 90);
        }
    }

    [Fact]
    public void A_click_beside_the_days_chooses_no_day()
    {
        DatePicker picker = new DatePicker("Day").Today(Friday);
        Try(picker, keys =>
        {
            for (int y = 0; y < 12; y++) keys.Click(58, y);
            keys.Click("January").Look(_ => Assert.Equal(Friday, picker.Day)).Escape();
        });
    }

    [Fact]
    public void A_day_that_is_not_possible_cannot_be_clicked()
    {
        DatePicker picker = new DatePicker("Day").Today(Friday).Range(new DateOnly(2027, 1, 10), new DateOnly(2027, 1, 20));
        Try(picker, keys => keys.Click("28").Look(_ => Assert.Equal(Friday, picker.Day)).Click("19").Look(_ => Assert.Equal(19, picker.Day.Day)).Escape());
    }

    [Fact]
    public void Two_clicks_choose_the_first_and_the_last_day()
    {
        DateSpan answer = default;
        DateSpanPicker picker = new DateSpanPicker("Holiday").Today(Friday).OnAnswer(span => answer = span);
        Try(picker, keys => keys.Click("12").Click("19").Click("18").Enter().Look(_ => Assert.Equal(new DateSpan(new(2027, 1, 12), new(2027, 1, 18)), answer)).Escape());
    }

    [Fact]
    public void A_click_begins_new_days_when_there_is_a_default()
    {
        DateSpan answer = default;
        DateSpanPicker picker = new DateSpanPicker("Holiday").Today(Friday).Default(new(2027, 1, 4), new(2027, 1, 8)).OnAnswer(span => answer = span);
        Try(picker, keys => keys.Click("25").Click("28", times: 2).Look(_ => Assert.Equal(new DateSpan(new(2027, 1, 25), new(2027, 1, 28)), answer)).Escape(), width: 40);
    }

    // ---------- times ----------

    [Fact]
    public void A_click_goes_to_a_part_of_the_time_in_every_look()
    {
        foreach (TimePickerStyle style in TimePickerStyles.All.Where(style => style.Shape != TimePickerShape.Big))
        {
            TimePicker picker = new TimePicker("Start").Default(new TimeOnly(14, 30)).Style(style);
            Try(picker, keys => keys.Click("30").Up().Look(window => Assert.True(picker.Time == new TimeOnly(14, 31), $"{style}: {picker.Time}\n{window.Text}"))
                .Click("14").Up().Look(_ => Assert.Equal(new TimeOnly(15, 31), picker.Time)).Escape());
        }
    }

    [Fact]
    public void A_click_on_large_digits_goes_to_their_part()
    {
        TimePicker picker = new TimePicker("Start").Default(new TimeOnly(14, 30)).Style(TimePickerStyles.Big);
        Try(picker, keys => keys.Click(20, 2).Up().Look(window => Assert.True(picker.Time == new TimeOnly(14, 31), window.Text)).Click(3, 2).Up().Look(_ => Assert.Equal(new TimeOnly(15, 31), picker.Time)).Escape());
    }

    [Fact]
    public void A_click_on_the_wheel_takes_the_value()
    {
        TimePicker picker = new TimePicker("Start").Default(new TimeOnly(14, 30)).Style(TimePickerStyles.Wheel);
        Try(picker, keys => keys.Click("32").Look(_ => Assert.Equal(new TimeOnly(14, 32), picker.Time)).Click("13").Look(_ => Assert.Equal(new TimeOnly(13, 32), picker.Time)).Escape());
    }

    [Fact]
    public void A_click_on_the_line_of_the_day_goes_to_that_time()
    {
        TimePicker picker = new TimePicker("Start").Step(15).Start(new TimeOnly(9, 0)).Style(TimePickerStyles.Day);
        List<TimeOnly> times = Sweep(picker, () => picker.Time, 3, 60).Find(row => row.Contains(new TimeOnly(0, 0)))!;
        times = times[times.IndexOf(new TimeOnly(0, 0))..];
        Assert.Equal(times.Order(), times);
        Assert.Equal(new TimeOnly(23, 45), times[^1]);
        Assert.All(times, time => Assert.Equal(0, time.Minute % 15));
    }

    [Fact]
    public void A_click_changes_between_the_days_and_the_time()
    {
        DateTime answer = default;
        DateTimePicker picker = new DateTimePicker("Meeting").Today(Friday).Default(new DateTime(2027, 1, 15, 14, 30, 0)).OnAnswer(moment => answer = moment);
        Try(picker, keys => keys.Click(":30").Click("30").Type("45").Click("13").Left().Enter().Enter().Look(_ => Assert.Equal(new DateTime(2027, 1, 12, 14, 45, 0), answer)).Escape(), width: 80);
    }

    // ---------- colors ----------

    [Theory]
    [InlineData(20)]
    [InlineData(80)]
    public void A_click_on_a_color_chooses_it_in_every_look(int width)
    {
        foreach (ColorPickerStyle style in ColorPickerStyles.All)
        {
            var picker = new ColorPicker("Color").Style(style);
            int found = Sweep(picker, () => picker.Color.ToString(), 10, width).SelectMany(row => row).Distinct().Count();
            Assert.True(found >= 8, $"{style} at {width}: {found} colors");
        }
    }

    [Fact]
    public void A_click_opens_a_page_of_colors()
    {
        var picker = new ColorPicker("Color");
        Try(picker, keys => keys.Click("Hues").Look(window => Assert.Contains("████████████", window.Text)).Click("Names").Look(window => Assert.DoesNotContain("████████████", window.Text)).Escape(), 80);
    }

    // ---------- typed text ----------

    [Theory]
    [InlineData("London", "n", "LoXndon")]
    [InlineData("東京と大阪", "と", "東京Xと大阪")]
    [InlineData("a👩‍👩‍👧b", "b", "a👩‍👩‍👧Xb")]
    public void A_click_puts_the_cursor_into_the_text(string typed, string on, string expected)
    {
        var box = new TextBox("Place");
        Try(box, keys => keys.Type(typed).Click(on).Type("X").Look(_ => Assert.Equal(expected, box.Text)).Click(50, 0).Type("Y").Look(_ => Assert.Equal(expected + "Y", box.Text)).Escape());
    }

    [Fact]
    public void A_click_works_in_a_text_that_is_longer_than_the_window()
    {
        var box = new TextBox("Town");
        string text = string.Concat(Enumerable.Range(0, 60).Select(i => (char)('a' + i % 26)));
        Try(box, keys => keys.Type(text).Click("def").Type("X").Look(_ => Assert.Contains("cXd", box.Text)).Click("…").Type("Y").Look(window => Assert.Contains("Y", box.Text[..^1])).Escape(), width: 30);
    }

    [Fact]
    public void A_click_puts_the_cursor_into_a_text_with_a_form()
    {
        var box = new TextBox("Card").Pattern("####-####");
        Try(box, keys => keys.Type("12345678").Click("6").Press(ConsoleKey.Delete).Look(_ => Assert.Equal("1234578", box.Text.Replace("-", string.Empty, StringComparison.Ordinal))).Escape());
    }

    [Fact]
    public void A_click_puts_the_cursor_into_a_password_without_showing_it()
    {
        string answer = string.Empty;
        PasswordBox box = new PasswordBox("Password").OnAnswer(text => answer = text);
        Try(box, keys => keys.Type("secret").Click("•").Type("X").Look(window => Assert.DoesNotContain("X", window.Text)).Enter().Look(_ => Assert.Equal("Xsecret", answer)).Escape());
    }

    [Fact]
    public void A_click_puts_the_cursor_into_a_long_text()
    {
        var area = new TextArea("Notes");
        Try(area, keys => keys.Type("Ann lives in London").Enter().Enter().Type("Evan lives in Leeds")
            .Click("London").Type("X").Look(_ => Assert.StartsWith("Ann lives in XLondon", area.Text))
            .Click("Ann").Press(ConsoleKey.End).Type("Y").Look(_ => Assert.StartsWith("Ann lives in XLondonY", area.Text))
            .Click("Leeds").Type("Z").Look(_ => Assert.EndsWith("in ZLeeds", area.Text)).Escape().Escape());
    }

    [Fact]
    public void A_click_works_in_a_long_text_with_rows_that_are_broken()
    {
        var area = new TextArea("Notes");
        string text = string.Join(' ', Enumerable.Range(100, 40));
        Try(area, keys => keys.Type(text).Click("127").Type("X").Look(_ => Assert.Contains("126 X127", area.Text)).Escape().Escape(), width: 30);
    }

    [Fact]
    public void A_click_takes_a_suggestion()
    {
        var box = new TextBox("Town").Suggest("London", "Leeds", "Leicester", "Lincoln");
        Try(box, keys => keys.Type("L").Click("Leicester").Look(_ => Assert.Equal("Leicester", box.Text)).Escape());
    }

    // ---------- files and the order of a list ----------

    [Fact]
    public void Two_clicks_open_a_folder_and_take_a_file()
    {
        var answers = new List<string>();
        FilePicker picker = new FilePicker("File").From("docs/guide.md", "docs/readme.md", "src/app.cs").OnAnswer(answers.Add);
        Try(picker, keys => keys.Click("docs").Look(_ => Assert.Empty(answers)).Click("docs", times: 2).See("guide.md").Click("readme.md").Look(_ => Assert.Empty(answers)).Click("readme.md", times: 2).Escape());
        Assert.EndsWith("docs/readme.md", Assert.Single(answers));
    }

    [Fact]
    public void A_click_switches_the_check_mark_of_a_file()
    {
        MultiFilePicker picker = new MultiFilePicker("Files").From("a.txt", "b.txt", "c/d.txt");
        Try(picker, keys => keys.Click("a.txt").See("1 chosen").Click("b.txt").See("2 chosen").Click("a.txt").See("1 chosen").Click("c", times: 2).See("d.txt").Click("d.txt").See("2 chosen").Escape());
    }

    [Fact]
    public void Two_clicks_take_an_item_and_the_next_one_puts_it_down()
    {
        var list = new Arrange<string>("Order").Items("Ann", "Evan", "Marty", "Zoe");
        Try(list, keys => keys.Click("Ann", times: 2).Look(_ => Assert.Equal(["Ann", "Evan", "Marty", "Zoe"], list.Order)).Click("Marty")
            .Look(_ => Assert.Equal(["Evan", "Marty", "Ann", "Zoe"], list.Order)).Click("Zoe").Look(_ => Assert.Equal(["Evan", "Marty", "Ann", "Zoe"], list.Order)).Escape());
    }

    [Fact]
    public void A_click_turns_one_of_many_switches()
    {
        Toggles toggles = new Toggles("Settings").Add("Dark mode", true).Add("Sounds");
        Try(toggles, keys => keys.Click("Sounds").Look(_ => Assert.True(toggles.IsOn("Sounds"))).Click("Dark").Look(_ => Assert.False(toggles.IsOn("Dark mode"))).Escape());
    }
}
