using System.Runtime.InteropServices;
using Xunit;
using Record = Consolette.WindowsKeys.InputRecord;

namespace Consolette.Tests;

/// <summary>What a Windows console says about keys and the mouse.</summary>
public sealed class WindowsKeysTests
{
    private const uint Left = 1, Right = 2, Moved = 1, Second = 2, Wheel = 4;
    private const uint Up = 120u << 16, Down = unchecked((uint)(-120 << 16));

    private static Record Mouse(int column, int row, uint buttons, uint flags = 0, uint held = 0) =>
        new() { Type = Record.Mouse, Column = (short)column, Row = (short)row, Buttons = buttons, Flags = flags, Held = held };

    private static Record Key(ConsoleKey key, char character, bool down = true, uint state = 0, ushort times = 1) =>
        new() { Type = Record.Typed, Down = down ? 1 : 0, Key = (ushort)key, Character = character, State = state, Repeat = times };

    private static List<ConsoleKeyInfo> Read(bool mouse, params Record[] records) => Read(mouse, moves: false, records);

    private static List<ConsoleKeyInfo> Read(bool mouse, bool moves, Record[] records)
    {
        // Without a console nothing comes from the system, only what the test gives.
        var reader = new WindowsKeys(0, 0) { TellsMouse = mouse, TellsMoves = moves };
        foreach (Record record in records) reader.Take(record);
        var keys = new List<ConsoleKeyInfo>();
        while (reader.Any()) keys.Add(reader.Next());
        return keys;
    }

    private static string Clicks(params Record[] records) => Said(Read(mouse: true, records));

    /// <summary>The same while something shows what is below the pointer.</summary>
    private static string Moves(params Record[] records) => Said(Read(mouse: true, moves: true, records));

    private static string Said(List<ConsoleKeyInfo> keys) =>
        string.Join(' ', keys.Select(key => MouseReport.Of(key) is { } at ? $"{at.Action}{(at.Modifiers == 0 ? "" : "+" + at.Modifiers)}@{at.Column},{at.Row}" : key.Key.ToString()));

    [Fact]
    public void The_left_button_and_the_wheel_are_reports()
    {
        Assert.Equal("Press@4,2 Release@4,2", Clicks(Mouse(4, 2, Left), Mouse(4, 2, 0)));
        Assert.Equal("Press@4,2 Release@4,2 Press@4,2 Release@4,2", Clicks(Mouse(4, 2, Left), Mouse(4, 2, 0), Mouse(4, 2, Left, Second), Mouse(4, 2, 0)));
        Assert.Equal("WheelUp@0,0 WheelDown@79,24", Clicks(Mouse(0, 0, Up, Wheel), Mouse(79, 24, Down, Wheel)));
        Assert.Equal("Press+Control@1,1 Release@1,1 Press+Shift@1,1 Release@1,1 Press+Alt@1,1", Clicks(Mouse(1, 1, Left, held: 0x8), Mouse(1, 1, 0), Mouse(1, 1, Left, held: 0x10), Mouse(1, 1, 0), Mouse(1, 1, Left, held: 0x2)));
    }

    [Fact]
    public void Everything_else_of_the_mouse_is_nothing()
    {
        Assert.Equal("", Clicks(Mouse(4, 2, 0, Moved), Mouse(4, 2, 4), Mouse(4, 2, 0), Mouse(4, 2, 0, 8)));
        Assert.Empty(Read(mouse: false, Mouse(4, 2, Left), Mouse(4, 2, 0), Mouse(4, 2, Right), Mouse(4, 2, 0)));
    }

    [Fact]
    public void The_right_button_opens_a_menu_when_it_goes_down()
    {
        Assert.Equal("Menu@4,2 Menu@6,2", Clicks(Mouse(4, 2, Right), Mouse(5, 2, Right, Moved), Mouse(5, 2, 0), Mouse(6, 2, Right, Second), Mouse(6, 2, 0)));
        Assert.Equal("Menu+Control@1,1", Clicks(Mouse(1, 1, Right, held: 0x8), Mouse(1, 1, 0)));
        // While the left button marks something, the other one means nothing.
        Assert.Equal("Press@4,2 Release@4,2 Menu@4,2", Clicks(Mouse(4, 2, Left), Mouse(4, 2, Left | Right), Mouse(4, 2, Right), Mouse(4, 2, 0), Mouse(4, 2, Right)));
    }

    [Fact]
    public void A_movement_without_a_button_is_told_only_to_who_wants_it()
    {
        Record[] way = [Mouse(4, 2, 0, Moved), Mouse(5, 2, 0, Moved), Mouse(5, 2, Left), Mouse(6, 2, Left, Moved), Mouse(6, 2, 0), Mouse(7, 2, 0, Moved), Mouse(7, 2, 0, Moved)];
        Assert.Equal("Press@5,2 Drag@6,2 Release@6,2", Clicks(way));
        Assert.Equal("Move@5,2 Press@5,2 Drag@6,2 Release@6,2 Move@7,2", Moves(way));
    }

    [Fact]
    public void The_way_of_the_pointer_with_its_button_down_is_told()
    {
        // One press is one click, also when another button goes down meanwhile.
        Assert.Equal("Press@4,2 Drag@5,2 Release@5,2", Clicks(Mouse(4, 2, Left), Mouse(5, 2, Left, Moved), Mouse(5, 2, Left | Right), Mouse(5, 2, Left), Mouse(5, 2, 0)));
        // The system also tells movements inside of one place. Of the ones that nobody has read yet only the last one counts.
        Assert.Equal("Press@4,2 Release@4,2", Clicks(Mouse(4, 2, Left), Mouse(4, 2, Left, Moved), Mouse(4, 2, Left, Moved), Mouse(4, 2, 0)));
        Assert.Equal("Press@4,2 Drag@9,3 Release@9,3", Clicks(Mouse(4, 2, Left), Mouse(5, 2, Left, Moved), Mouse(8, 3, Left, Moved), Mouse(9, 3, Left, Moved), Mouse(9, 3, 0)));
        // It was let go outside of the console, and only the next movement says so.
        Assert.Equal("Press@4,2 Drag@5,2 Release@7,1", Clicks(Mouse(4, 2, Left), Mouse(5, 2, Left, Moved), Mouse(7, 1, 0, Moved), Mouse(8, 1, 0, Moved)));
        Assert.Equal("Press@4,2 WheelDown@4,2 Drag@4,3", Clicks(Mouse(4, 2, Left), Mouse(4, 2, Down, Wheel), Mouse(4, 3, Left, Moved)));
    }

    [Fact]
    public void A_click_that_nobody_has_read_goes_with_its_window()
    {
        var reader = new WindowsKeys(0, 0) { TellsMouse = true };
        foreach (Record record in (Record[])[Key(ConsoleKey.A, 'a'), Mouse(4, 2, Left), Mouse(4, 2, 0), Key(ConsoleKey.B, 'b')]) reader.Take(record);
        reader.TellsMouse = false;
        Assert.Equal(("a", "b", false), (reader.Next().KeyChar.ToString(), reader.Next().KeyChar.ToString(), reader.Any()));
    }

    [Fact]
    public void Keys_are_the_same_with_and_without_a_mouse()
    {
        Record[] typed = [Key(ConsoleKey.A, 'a'), Key(ConsoleKey.A, 'a', down: false), Key((ConsoleKey)16, '\0'), Key(ConsoleKey.UpArrow, '\0', times: 2), Key(ConsoleKey.C, '\x03', state: 0x8), Key((ConsoleKey)18, 'é', down: false)];
        foreach (bool mouse in new[] { false, true })
        {
            List<ConsoleKeyInfo> keys = Read(mouse, typed);
            Assert.Equal([ConsoleKey.A, ConsoleKey.UpArrow, ConsoleKey.UpArrow, ConsoleKey.C, ConsoleKey.None], keys.Select(key => key.Key));
            Assert.Equal((ConsoleModifiers.Control, 'é'), (keys[3].Modifiers, keys[4].KeyChar));
        }
    }

    [Fact]
    public void The_console_tells_the_mouse_only_when_it_does_not_mark_text_itself()
    {
        Assert.Equal(0x0099u, WindowsKeys.ModeFor(0x0049));
        Assert.Equal(0x0019u | 0x0080u, WindowsKeys.ModeFor(0x0009));
    }

    [Fact]
    public void A_real_console_gives_clicks_and_keys_in_their_order()
    {
        if (!OperatingSystem.IsWindows()) return; // there is only one there
        _ = AllocConsole(); // does nothing when there is one already
        nint input = CreateFile("CONIN$", 0xC0000000, 3, 0, 3, 0, 0), output = CreateFile("CONOUT$", 0xC0000000, 3, 0, 3, 0, 0);
        Assert.NotEqual(-1, input);
        Assert.NotEqual(0, GetConsoleMode(input, out uint before));
        var reader = new WindowsKeys(input, output);
        try
        {
            while (reader.Any()) _ = reader.Next();
            reader.TellsMouse = true;
            _ = GetConsoleMode(input, out uint mode);
            Assert.Equal(WindowsKeys.ModeFor(before), mode);

            Record[] records =
            [
                Key(ConsoleKey.A, 'a'), Key(ConsoleKey.A, 'a', down: false), Mouse(7, 3, Left), Mouse(8, 3, Left, Moved), Mouse(8, 3, 0), Key(ConsoleKey.B, 'b'), Mouse(7, 3, Down, Wheel),
            ];
            Assert.NotEqual(0, WriteConsoleInput(input, records, (uint)records.Length, out uint written));
            Assert.Equal((uint)records.Length, written);
            var all = new List<string>();
            while (reader.Any())
            {
                ConsoleKeyInfo key = reader.Next();
                all.Add(MouseReport.Of(key) is { } report ? $"{report.Action}@{report.Column}" : key.KeyChar.ToString());
            }

            Assert.Equal(["a", "Press@7", "Drag@8", "Release@8", "b", "WheelDown@7"], all);
        }
        finally
        {
            reader.TellsMouse = false;
            _ = GetConsoleMode(input, out uint after);
            Assert.Equal(before & 0x7Fu, after & 0x7Fu);
        }
    }

    [DllImport("kernel32.dll")]
    private static extern int AllocConsole();

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode)]
    private static extern nint CreateFile(string name, uint access, uint share, nint security, uint how, uint flags, nint template);

    [DllImport("kernel32.dll")]
    private static extern int GetConsoleMode(nint handle, out uint mode);

    [DllImport("kernel32.dll", EntryPoint = "WriteConsoleInputW")]
    private static extern int WriteConsoleInput(nint handle, [In] Record[] records, uint count, out uint written);
}
