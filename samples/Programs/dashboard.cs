#:package Consolette@*

// A dashboard in the whole window: cards, a chart, a table and a clock. The numbers are made up, yours go into Read().
//   dotnet run dashboard.cs

using Consolette;

UI.CatchErrors();
Server[] servers =
[
    new("api-1", "London", 41, 310), new("api-2", "Leeds", 63, 280), new("db-1", "London", 58, 90),
    new("mail", "Durham", 17, 45), new("shop", "Leeds", 72, 640),
];
double[] orders = []; // of all servers, the last twenty seconds
bool stands = false;

var load = new LineChart().Style(LineChartStyles.Braille).Last(60).Min(0).Max(100).Unit("%").Limit(85, "too much");
var table = new DataGrid<Server>(servers)
    .Column("Name", s => s.Name)
    .Column("City", s => s.City)
    .Column("Load", s => s.Load, c => c.Format("0 '%'").ToneWhen(s => s.Load > 85, Tone.Error))
    .Column("Orders", s => s.Orders, c => c.Format("N0"))
    .Id(s => s.Name) // the cursor stays on its server, whatever the numbers are
    .SortByDescending("Load")
    .OnAnswer(Restart, "restart");

var board = new Split("head", "cards", "middle")
    .Area("head", a => a.Size(1))
    .Area("cards", a => a.Size(4))
    .Area("middle", a => a.Columns("load", "servers"))
    .Area("load", a => a.Title("Load").Show(load))
    .Area("servers", a => a.Title("Servers").Size(36).Show(table)); // the four columns need 36, the chart gets the rest

for (int i = 0; i < 60; i++) Read(); // the last minute
Draw();
new Thread(Work) { IsBackground = true }.Start();

UI.FullScreen(board, keys => keys.Mouse()
    .On("p", "pause", () => stands = !stands)
    .On("c", "copy the name", () => UI.Copy(table.CurrentItem?.Name ?? "")));

// Works beside the window, so the keys answer at once, also while your server needs a moment.
void Work()
{
    while (true)
    {
        Thread.Sleep(1000 - DateTime.Now.Millisecond); // until the next second
        if (!stands) Read();
        Draw();
    }
}

// Your numbers: ask a database, a server or a file here. It is called once a second.
void Read()
{
    servers = [.. servers.Select(s => s with
    {
        Load = Math.Clamp(s.Load + Random.Shared.Next(-7, 8) + (55 - s.Load) / 12, 2, 100),
        Orders = Math.Max(10, s.Orders + Random.Shared.Next(-6, 7)),
    })];
    orders = [.. orders.TakeLast(19), servers.Sum(s => s.Orders)];
    foreach (Server s in servers.Take(3)) load.Add(s.Name, s.Load); // with more lines nobody could tell them apart
    table.Replace(servers);
}

void Draw()
{
    Server busy = servers.MaxBy(s => s.Load)!;
    board.Show("head", UI.Line().Accent("Shop").Muted($"  {DateTime.Now:dddd, HH:mm:ss}{(stands ? "  paused" : "")}"));
    board.Show("cards", new Columns(
        new StatCard("Orders", orders[^1]).Trend(orders).Expand(),
        new StatCard("Load", $"{servers.Average(s => s.Load):0} %").Note("of all servers").Expand(),
        new StatCard("Busiest", busy.Name).Note($"{busy.Load} %").Expand()));
}

void Restart(Server server)
{
    if (UI.Dialog($"Restart {server.Name}?", $"It has {server.Orders} orders now.", "Restart", "Cancel"))
        UI.Toast($"{server.Name} starts again");
}

record Server(string Name, string City, int Load, int Orders);
