namespace Consolette.Playground.Dashboards;

/// <summary>
/// Numbers that do not exist, for pictures and tests: every computer shows the same. After <see cref="Period"/> moments everything
/// begins again without a jump, so a film never ends.
/// </summary>
internal static class MadeUp
{
    /// <summary>The moments after which everything is as it was.</summary>
    public const int Period = 48;

    /// <summary>The time at the first moment.</summary>
    public static readonly DateTime Start = new(2026, 12, 30, 14, 32, 7);

    /// <summary>A line between 0 and 1 with this many waves in one period.</summary>
    public static double Wave(int t, int seed, int beats)
    {
        double turn = 2 * Math.PI * t / Period;
        return 0.5 + 0.31 * Math.Sin(beats * turn + seed) + 0.13 * Math.Sin((2 * beats + 1) * turn + 2.3 * seed) + 0.06 * Math.Sin((5 * beats + 2) * turn + 4.1 * seed);
    }

    /// <summary>A number between 0 and 1 that looks like chance and is always the same for the same place.</summary>
    public static double Chance(int t, int place)
    {
        uint x = (uint)(t * 73_856_093) ^ (uint)(place * 19_349_663);
        x = (x ^ (x >> 15)) * 2_246_822_519;
        x = (x ^ (x >> 13)) * 3_266_489_917;
        return (x ^ (x >> 16)) / (double)uint.MaxValue;
    }

    /// <summary>One of the items. The first ones come more often.</summary>
    public static T Pick<T>(IReadOnlyList<T> items, double chance) => items[Math.Min(items.Count - 1, (int)(items.Count * chance * chance))];
}

/// <summary>A computer with 12 cores that has a lot to do.</summary>
internal sealed class MadeUpComputer
{
    private static readonly (string Name, int Threads, double Memory, double Part)[] Running =
    [
        ("shop-web", 48, 1.9e9, 34), ("database", 37, 6.2e9, 26), ("search", 22, 3.1e9, 18), ("worker", 12, 0.8e9, 13), ("worker", 12, 0.7e9, 11),
        ("browser", 63, 2.8e9, 12), ("backup", 4, 0.2e9, 8), ("proxy", 16, 0.3e9, 7), ("editor", 41, 1.2e9, 6), ("cache", 6, 1.4e9, 5), ("metrics", 8, 0.5e9, 4),
        ("mail", 9, 0.4e9, 3), ("logs", 5, 0.6e9, 3), ("music", 14, 0.3e9, 2), ("shell", 2, 0.1e9, 1), ("clock", 1, 0.02e9, 0.4),
    ];

    private int _now;

    public ComputerMoment Read()
    {
        int t = _now++;
        double all = Math.Clamp(0.02 + 0.42 * MadeUp.Wave(t, 1, 1) + 0.66 * Math.Pow(MadeUp.Wave(t, 2, 2), 2) + 0.12 * MadeUp.Wave(t, 3, 7), 0.05, 0.98);
        // The work goes from core to core.
        double[] cores = [.. Enumerable.Range(0, 12).Select(core => Math.Clamp(100 * (0.85 * all + 0.75 * MadeUp.Wave(t + 2 * core, 4, 2) - 0.34 + 0.12 * MadeUp.Chance(t % MadeUp.Period, core)), 1, 100))];
        double[] parts = [.. Running.Select((p, i) => p.Part * (0.4 + MadeUp.Wave(t, i + 20, 3)))];
        return new ComputerMoment(
            MadeUp.Start.AddSeconds(t % MadeUp.Period),
            cores,
            [new("Used", (18.2 + 2.6 * MadeUp.Wave(t, 5, 1)) * 1e9, 32e9), new("Cache", (6.1 + 0.8 * MadeUp.Wave(t, 6, 2)) * 1e9, 32e9), new("Swap", 0.9e9, 8e9)],
            [new("system", 212e9, 494e9), new("data", (1620 + 12 * MadeUp.Wave(t, 8, 1)) * 1e9, 2000e9), new("backup", 1310e9, 4000e9)],
            2e6 + 46e6 * Math.Pow(MadeUp.Wave(t, 9, 3), 3), 0.4e6 + 9e6 * Math.Pow(MadeUp.Wave(t, 10, 5), 3),
            [.. Running.Select((p, i) => new ProcessRow(p.Name, 812 + 137 * i, p.Threads, p.Memory, parts[i] / parts.Sum() * cores.Average()))]);
    }
}

/// <summary>The access log of a shop.</summary>
internal sealed class MadeUpLog
{
    private static readonly string[] Pages =
        ["/", "/products", "/cart", "/products/lamp", "/search?q=chair", "/products/table", "/orders", "/login", "/products/rug", "/help", "/products/shelf", "/about", "/products/vase", "/old-page"];

    private int _now;

    public (DateTime Now, IReadOnlyList<WebRequest> Requests) Read()
    {
        int t = _now++, at = t % MadeUp.Period;
        DateTime now = MadeUp.Start.AddSeconds(t);
        int count = 14 + (int)(46 * MadeUp.Wave(t, 2, 2));
        return (now, [.. Enumerable.Range(0, count).Select(i => Request(now, at, i)).OrderBy(request => request.Time)]);
    }

    private static WebRequest Request(DateTime second, int at, int number)
    {
        double What(int question) => MadeUp.Chance(at, number * 8 + question);
        string page = MadeUp.Pick(Pages, What(0));
        bool sends = page is "/cart" or "/orders" or "/login" && What(1) < 0.4;
        int answer = page == "/old-page" && What(2) < 0.3 ? 404 : page == "/login" && !sends ? 302 : What(2) < 0.012 + 0.05 * Math.Pow(MadeUp.Wave(at, 7, 1), 4) ? 500 : What(3) < 0.12 ? 304 : sends ? 201 : 200;
        // Most answers are fast, some are slow, and all of them get slower when a lot happens.
        double chance = What(4) + What(5) + What(6) - 1.5;
        double time = Math.Exp(3.1 + 1.3 * MadeUp.Wave(at, 5, 1) + 1.35 * chance + (What(7) < 0.07 ? 2.2 : 0) + (answer == 500 ? 1.6 : 0));
        return new WebRequest(second.AddSeconds(What(1) - 1), sends ? "POST" : "GET", page, answer, Math.Clamp(time, 1, 1900), $"10.0.{number % 7}.{(int)(What(6) * 90)}");
    }
}

/// <summary>Nine services. One of them gets slow and is away for a while, and long ago others were.</summary>
internal sealed class MadeUpServices
{
    private static readonly double[] Speed = [84, 122, 46, 210, 18, 61, 390, 33, 21];

    public static IReadOnlyList<Service> All { get; } =
    [
        new("Shop", "shop.example.com"), new("Payments", "pay.example.com"), new("Search", "search.example.com"), new("Mail", "mail.example.com"), new("Pictures", "img.example.com"),
        new("Accounts", "id.example.com"), new("Reports", "reports.example.com"), new("Help", "help.example.com"), new("Status", "status.example.com"),
    ];

    /// <summary>So many moments pass before the first trouble. A picture needs a past.</summary>
    public const int Quiet = 19 * MadeUp.Period;

    private int _now;

    public IReadOnlyList<Answer> Read()
    {
        int t = _now++, at = t % MadeUp.Period;
        bool trouble = t >= Quiet;
        DateTime now = MadeUp.Start.AddSeconds(t - Quiet - MadeUp.Period);
        return [.. All.Select((service, i) =>
        {
            double time = Speed[i] * (0.7 + 0.6 * MadeUp.Wave(t, i + 3, 2 + i % 3) + 0.2 * MadeUp.Chance(at, i));
            if (trouble && service.Name == "Mail") time *= at switch { >= 20 and < 26 => 3.4, >= 26 and < 31 => 9, >= 31 and < 35 => 3, _ => 1 };
            bool away = trouble ? service.Name == "Mail" && at is >= 26 and < 31 : t % 131 < 2 && t / 131 * 5 % All.Count == i;
            return new Answer(now, time, away ? "no answer after 2 seconds" : null);
        })];
    }
}

/// <summary>The repository of the same shop, with a year of work by six people.</summary>
internal static class MadeUpRepository
{
    private static readonly string[] People = ["Ann", "Evan", "Marty", "Grace", "Oliver", "Ruby"];

    private static readonly string[] Titles =
    [
        "feat(cart): keep the cart after signing in", "fix(search): find words with accents", "feat(orders): show where the parcel is", "test(cart): add two people at the same time",
        "docs: say how to run it on your own computer", "perf(images): load small pictures first", "fix(login): stay signed in for a week", "feat(search): suggest words while typing",
        "refactor(orders): one class for every state", "fix(cart): never show a total below zero", "chore: use the new formatter everywhere", "feat(mail): send a summary every Monday",
        "ci: run the tests on three systems", "fix(orders): sort by day, not by text", "feat(products): compare up to four products", "docs(api): add examples for every call",
        "perf(database): ask once and not for every row", "fix(images): keep the right side of a photo", "feat(login): sign in with a key", "test(search): search in ten thousand products",
    ];

    private static readonly string[] Folders = ["src/Shop.Web/Pages", "src/Shop.Core", "src/Shop.Data", "tests/Shop.Tests", "docs"];

    /// <summary>All commits, the newest first.</summary>
    public static IReadOnlyList<Commit> Commits { get; } = [.. Make().OrderByDescending(commit => commit.Time)];

    /// <summary>The files of a commit.</summary>
    public static IReadOnlyList<ChangedFile> FilesOf(Commit commit)
    {
        int seed = Convert.ToInt32(commit.Id[..5], 16);
        string word = commit.Title.IndexOf('(') is > 0 and var open ? commit.Title[(open + 1)..commit.Title.IndexOf(')')] : "readme";
        string name = char.ToUpperInvariant(word[0]) + word[1..];
        return
        [
            .. Enumerable.Range(0, 2 + (int)(5 * MadeUp.Chance(seed, 1))).Select(i =>
            {
                string folder = Folders[(seed + i) % Folders.Length];
                string file = folder == "docs" ? $"{name.ToUpperInvariant()}.md" : folder.StartsWith("tests", StringComparison.Ordinal) ? $"{name}Tests.cs" : i < 3 ? $"{name}.cs" : $"{name}{i}.cs";
                return new ChangedFile($"{folder}/{file}", 2 + (int)(140 * Math.Pow(MadeUp.Chance(seed, i + 2), 2)), (int)(60 * Math.Pow(MadeUp.Chance(seed, i + 9), 3)));
            }),
        ];
    }

    private static IEnumerable<Commit> Make()
    {
        int number = 0;
        for (int day = 0; day < 364; day++)
        {
            DateTime date = MadeUp.Start.Date.AddDays(-day);
            bool free = date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;
            // Weeks with a lot of work and quiet ones, a holiday in August, and at the weekend only a little.
            double busy = (1.6 + 1.5 * Math.Sin(day / 11.0 + 1) + 1.1 * Math.Sin(day / 4.7)) * (free ? 0.25 : 1) * (date.Month == 8 && date.Day is > 6 and < 25 ? 0.1 : 1);
            int count = (int)Math.Round(Math.Max(0, busy * 2.2 * MadeUp.Chance(day, 1) + (free ? 0 : 0.6)));
            for (int i = 0; i < count; i++, number++)
            {
                double hour = 9 + 8.5 * (MadeUp.Chance(day, i * 5 + 2) + MadeUp.Chance(day, i * 5 + 3)) / 2 + (MadeUp.Chance(day, i * 5 + 4) < 0.15 ? 5 : 0);
                if (day == 0 && hour > 14.4) hour -= 5;
                string id = $"{(int)(MadeUp.Chance(number, 77) * 0xFFFFFFF):x7}";
                yield return new Commit(id, date.AddHours(hour), MadeUp.Pick(People, MadeUp.Chance(number, 5)), Titles[number * 7 % Titles.Length]);
            }
        }
    }
}
