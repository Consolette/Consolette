using Consolette.Cli;

[assembly: Xunit.CollectionBehavior(DisableTestParallelization = true)]

namespace Consolette.Cli.Tests;

/// <summary>Reading what comes through a pipe.</summary>
public class DataTests
{
    private static string Show(Data data) => string.Join("\n", [string.Join("|", data.Headers), .. data.Rows.Select(r => string.Join("|", r.Select(c => c ?? "(null)")))]);

    [Theory]
    [InlineData("[{\"a\":1}]", "json")]
    [InlineData("{\"a\":1}\n{\"a\":2}", "json")]
    [InlineData("a,b\n1,2", "csv")]
    [InlineData("a;b\n1;2", "csv")]
    [InlineData("a\tb\n1\t2", "tsv")]
    [InlineData("NAME   SIZE\nx      10", "columns")]
    [InlineData("one\ntwo\nthree", "lines")]
    [InlineData("[12:30] started\n[12:31] done, all good", "lines")]
    [InlineData("Hello, world\nThis is a text without, really, any columns", "lines")]
    [InlineData("", "lines")]
    [InlineData("name,load\napi,41\nworker,12,", "csv")]
    [InlineData("name;load\napi;41\nworker\ndb;7", "csv")]
    [InlineData("name\tload\napi\t41\nworker\ndb\t7", "tsv")]
    [InlineData("city,2024,2025\nLondon,1,2\nLeeds,3", "csv")]
    [InlineData("Hello all, this is\na text, with commas\nand more", "lines")]
    [InlineData("Dear Ann,\nthank you,\nsee you", "lines")]
    [InlineData("08:30,start\n08:31,build\n08:32 done", "lines")]
    [InlineData("name,load\napi,41\nx\ny", "lines")]
    public void The_format_is_found(string text, string format) => Assert.Equal(format, Data.Guess(text));

    [Fact]
    public void Csv_keeps_what_is_in_quotes() =>
        Assert.Equal("name|note\na,b|say \"hi\"\nc|two\nlines\nd|", Show(Data.Parse("name,note\r\n\"a,b\",\"say \"\"hi\"\"\"\r\nc,\"two\nlines\"\nd,\"\"\n")));

    [Fact]
    public void Spaces_before_a_tab_only_fill_the_column_up() => // "helm list" does it
        Assert.Equal("NAME|STATUS\nweb|deployed\n db|failed", Show(Data.Parse("NAME\tSTATUS  \nweb \tdeployed\n db \tfailed  \n")));

    [Theory]
    [InlineData("name,load\napi,41\nworker,12,\n", "name|load\napi|41\nworker|12", "Line 3 has 3 values, the head has 2")]
    [InlineData("name,load\n\"a\nb\",41\n\nworker\ndb,7,x\nweb,3\nx,1\n", "name|load|\na\nb|41|\nworker||\ndb|7|x\nweb|3|\nx|1|", "Line 5 has 1 value, the head has 2 (1 more like this)")]
    [InlineData("name,load\napi,41\n", "name|load\napi|41", null)]
    public void A_line_that_is_too_long_or_too_short_is_said(string text, string shown, string? said)
    {
        Data data = Data.Parse(text);
        Assert.Equal((shown, said), (Show(data), data.Uneven));
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("")]
    [InlineData("\n")]
    public void Nothing_is_an_empty_table_and_no_mistake(string text) => Cui.File(text, file =>
    {
        Assert.Equal("name  CPU\n─────────", Cui.Run("table", "--file", file, "--columns", "name,cpu:CPU", "--sort", "-cpu", "--limit", "10"));
        Assert.Equal("(no data)", Cui.Run("table", "--file", file));
        Assert.Equal("(no data)", Cui.Run("table", "--file", file, "--no-header", "--total", "--from", "json"));
        Assert.Equal("(no data)", Cui.Run("line", "--file", file));
        Assert.Equal("(no data)", Cui.Run("histogram", "--file", file));
        return 0;
    });

    [Fact]
    public void Json_keeps_numbers_as_they_are() =>
        Assert.Equal("name|cpu|tags|ok\napi|41.50|a, b|true\ndb|(null)|(null)|(null)",
            Show(Data.Parse("""[{"name":"api","cpu":41.50,"tags":["a","b"],"ok":true},{"name":"db","cpu":null}]""")));

    [Fact]
    public void One_json_object_becomes_names_and_values() => Assert.Equal("Name|Value\nhost|api-1\nport|80", Show(Data.Parse("""{"host":"api-1","port":80}""")));

    [Fact]
    public void Broken_json_says_where()
    {
        var error = Assert.Throws<UiAppException>(() => Data.Parse("[\n{\"a\":1,,}\n]", "json"));
        Assert.Contains("line 2", error.Message);
    }

    [Fact]
    public void Output_of_df() => Assert.Equal(
        "Filesystem|Size|Used|Avail|Capacity|Mounted on\n/dev/disk3s1|926Gi|13Gi|580Gi|3%|/\nmap auto_home|0Bi|0Bi|0Bi|100%|/System/Volumes/Data home",
        Show(Data.Parse("""
            Filesystem      Size   Used  Avail Capacity  Mounted on
            /dev/disk3s1   926Gi   13Gi  580Gi     3%    /
            map auto_home    0Bi    0Bi    0Bi   100%    /System/Volumes/Data home
            """)));

    [Fact]
    public void Output_of_ps() => Assert.Equal("PID|TTY|TIME|CMD\n1|??|0:01.10|/sbin/launchd\n4330|s001|12:03.00|node server.js --port 80",
        Show(Data.Parse("  PID TTY           TIME CMD\n    1 ??         0:01.10 /sbin/launchd\n 4330 s001      12:03.00 node server.js --port 80\n")));

    [Fact]
    public void Columns_are_picked_renamed_and_sorted()
    {
        Data data = Data.Parse("name,size\na,9\nb,10\nc,1.5");
        Assert.Equal("Size|name\n10|b\n9|a\n1.5|c", Show(data.Sort("-size").Pick("size:Size,name")));
        Assert.Equal("name|size\nc|1.5", Show(data.Sort("2").Take(1)));
        Assert.Contains("Did you mean size", Assert.Throws<UiAppException>(() => data.Pick("sise")).Message);
    }

    [Theory]
    [InlineData("41.5%", 41.5)]
    [InlineData("12Gi", 12 * 1024d * 1024 * 1024)]
    [InlineData("4.0K", 4096)]
    [InlineData("-3", -3)]
    [InlineData("text", 0)]
    [InlineData(null, 0)]
    public void Numbers_in_cells(string? cell, double number) => Assert.Equal(number, Data.ToNumber(cell));

    [Theory]
    [InlineData("\e[1mNAME\e[0m   SIZE\n\e[44;1mdocs\e[0m    320\nb\e[31m.\e[0mmd      5\n", "NAME|SIZE\ndocs|320\nb.md|5")]
    [InlineData("NAME\tTOWN\n\e[31mapi\e[0m\t\e[32mLondon\e[0m\n", "NAME|TOWN\napi|London")]
    [InlineData("\e[1;39m[{\e[0;34m\"name\"\e[0m:\e[0;32m\"api\"\e[0m}]", "name\napi")]
    [InlineData("""[{"name":"\u001b[44;1mdocs\u001b[0m"}]""", "name\ndocs")] // PowerShell writes the names of folders like this
    public void Colors_do_not_move_the_columns(string text, string shown) => Assert.Equal(shown, Show(Data.Parse(text)));

    [Theory]
    [InlineData("1,234.50", true)]
    [InlineData("1.234,50", true)]
    [InlineData("1 234 567", true)]
    [InlineData("1'234.5", true)]
    [InlineData("1,234", true)]
    [InlineData("-0,5", true)]
    [InlineData("41%", true)]
    [InlineData("12:30", false)]
    [InlineData("24.12.2026", false)]
    [InlineData("2026-12-24", false)]
    [InlineData("10.0.0.1", false)]
    [InlineData("1,2,3", false)]
    [InlineData("1,23.4", false)]
    [InlineData("1234,567.8", false)]
    [InlineData("v1.2", false)]
    public void Numbers_of_every_country_stand_on_the_right(string cell, bool right) => Assert.Equal(right, Data.Parse($$"""[{"x":"{{cell}}"}]""").StandsRight(0));

    [Fact]
    public void Numbers_with_groups_of_digits_stand_below_each_other() => Cui.File("name,price\nweb,\"1,234.50\"\ndb,12.00\ncache,\n", file =>
    {
        Assert.Equal("""
            name      price
            ───────────────
            web    1,234.50
            db        12.00
            cache
            """, Cui.Run("table", "--file", file));
        return 0;
    });

    [Fact]
    public void Rows_with_the_same_value_stand_under_one_heading() => Cui.File("name,region,load\nweb,London,41\ndb,Leeds,77\napi,London,5\ncache,,3\n", file =>
    {
        Assert.Equal("""
            name   load
            ───────────
            London
            web      41
            api       5

            Leeds
            db       77

            Other
            cache     3
            """, Cui.Run("table", "--file", file, "--group", "region"));
        // The heading can be a column that nobody has chosen, and the sum is the one of all rows.
        Assert.Equal("""
               Server  load
            ───────────────
            Leeds
            1  db        77

            London
            2  web       41
            3  api        5
            ───────────────
               Total    123
            """.Replace("   Server", "#  Server"), Cui.Run("table", "--file", file, "--columns", "name:Server,load", "--sort", "-load", "--limit", "3", "--group", "REGION", "--numbered", "--total"));
        Assert.Contains("There is no column \"town\"", Cui.Wrong("table", "--file", file, "--group", "town"));
        return 0;
    });

    [Fact]
    public void Headings_need_no_names_and_no_rows()
    {
        Cui.File("web,London\ndb,Leeds\n", file =>
        {
            Assert.Equal("London\nweb\n\nLeeds\ndb", Cui.Run("table", "--file", file, "--no-header", "--group", "2"));
            return 0;
        });
        Cui.File("name,region\n", file =>
        {
            Assert.Equal("name\n────", Cui.Run("table", "--file", file, "--group", "region"));
            return 0;
        });
        Assert.Equal("Name\n────\nLondon\nweb", Cui.Run("table", "Name,Town", "web,London", "--group", "Town"));
    }

    [Fact]
    public void Long_headings_wrap_in_a_narrow_window() => Assert.Equal("""
        name  load
        ──────────
        東京のとても長い名前
        の地域
        web     41

        A region with a very
        long name
        db       7
        """, DataCommands.TableOf(Data.Parse("name,load\nweb,41\ndb,7"), headings: ["東京のとても長い名前の地域", "A region with a very long name"]).ToText(20));

    [Fact]
    public void Sums_have_the_decimals_of_the_numbers()
    {
        Assert.Equal("53", Data.Parse("n,v\na,41\nb,12").Sum(1));
        Assert.Equal("1.75", Data.Parse("n,v\na,1.25\nb,0.5").Sum(1));
    }

    [Fact]
    public void A_long_number_in_ps_does_not_mix_the_columns()
    {
        Data data = Data.Parse("""
            USER    PID  %CPU    RSS   TT  STAT COMMAND
            ann   15373  91.0  15902496   ??  R    /usr/bin/model --big
            root    620  11.2 378176   ??  Ss   /sbin/launchd
            """);
        Assert.Equal(["USER", "PID", "%CPU", "RSS", "TT", "STAT", "COMMAND"], data.Headers);
        Assert.Equal("ann|15373|91.0|15902496|??|R|/usr/bin/model --big", string.Join("|", data.Rows[0]));
    }
}
