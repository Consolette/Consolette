using System.Runtime.InteropServices;

namespace Consolette;

/// <summary>
/// Keys and clicks from the records of a Windows console. .NET reads the same records, but it throws away what the mouse does, so a window that
/// wants clicks reads them here.
/// </summary>
/// <param name="input">The input of the console, or 0 when there is none.</param>
/// <param name="output">Its output. It knows which part of a long history is in the window.</param>
internal sealed unsafe partial class WindowsKeys(nint input, nint output)
{
    private const uint MouseInput = 0x0010, QuickEdit = 0x0040, Extended = 0x0080;

    private static WindowsKeys? _console; // made for the first window with a mouse

    private readonly Queue<ConsoleKeyInfo> _keys = new();
    private ConsoleKeyInfo _newest; // the last one in the queue, when there is one
    private bool _tellsMouse, _left, _right;
    private (int Column, int Row) _at; // where the pointer was last
    private uint _before;

    /// <summary>The keys of the normal console as long as a window there wants clicks, else null and .NET reads them.</summary>
    public static WindowsKeys? Console => _console is { _tellsMouse: true } keys ? keys : null;

    /// <summary>A window in the normal console wants clicks, or does not want them any more. What nobody has read stays for the next question.</summary>
    public static void Listen(bool on)
    {
        if (_console is null && !on) return;
        _console ??= new WindowsKeys(GetStdHandle(-10), GetStdHandle(-11));
        _console.TellsMouse = on;
        if (on || _console._keys.Count == 0) return;
        TypedAhead.PutBack([.. _console._keys]);
        _console._keys.Clear();
    }

    /// <summary>True while movements without a button are keys too. The console always tells them, and nobody needs so many for nothing.</summary>
    public bool TellsMoves { get; set; }

    /// <summary>The same for the normal console.</summary>
    public static void Follow(bool on)
    {
        _console?.TellsMoves = on;
    }

    /// <summary>
    /// True while clicks are keys too. The console sends them only when it does not mark text with the mouse itself, so that is off meanwhile.
    /// </summary>
    public bool TellsMouse
    {
        get => _tellsMouse;
        set
        {
            if (_tellsMouse == value) return;
            (_tellsMouse, _left, _right) = (value, false, false);
            if (input == 0) return;
            if (value && GetConsoleMode(input, out _before) == 0) _before = 0;
            if (_before != 0) _ = SetConsoleMode(input, value ? ModeFor(_before) : _before | Extended);
        }
    }

    /// <summary>The same settings of the console, but with messages about the mouse.</summary>
    internal static uint ModeFor(uint mode) => (mode | MouseInput | Extended) & ~QuickEdit;

    /// <summary>True when a key or a click waits.</summary>
    public bool Any()
    {
        while (_keys.Count == 0 && input != 0 && GetNumberOfConsoleInputEvents(input, out uint waiting) != 0 && waiting > 0)
        {
            InputRecord record;
            if (ReadConsoleInput(input, &record, 1, out uint count) == 0 || count == 0) return false;
            Take(record, _tellsMouse && record.Type == InputRecord.Mouse ? Corner() : default);
        }

        return _keys.Count > 0;
    }

    /// <summary>The next one. Only after <see cref="Any"/>.</summary>
    public ConsoleKeyInfo Next() => _keys.TryDequeue(out ConsoleKeyInfo key) ? key : default;

    /// <summary>Makes keys of a record. Most of them are none: a key that goes up, Shift alone, a movement without a button, a new size.</summary>
    /// <param name="record">What the console says.</param>
    /// <param name="corner">The place in the history that is at the top left of the window.</param>
    internal void Take(in InputRecord record, (int Column, int Row) corner = default)
    {
        const uint alt = 0x0003, control = 0x000C, shift = 0x0010;
        if (record.Type == InputRecord.Mouse)
        {
            if (!_tellsMouse) return;
            bool was = _left, right = _right, wheel = record.Flags == 4;
            if (!wheel) (_left, _right) = ((record.Buttons & 1) != 0, (record.Buttons & 2) != 0);
            (int column, int row) = (record.Column - corner.Column, record.Row - corner.Row);
            if (was && !wheel) (column, row) = (Math.Max(0, column), Math.Max(0, row)); // with the button down the pointer can leave the window
            MouseAction? action = record.Flags switch
            {
                4 => (int)record.Buttons > 0 ? MouseAction.WheelUp : MouseAction.WheelDown, // the upper half says how far, and to which side
                _ when was && !_left => MouseAction.Release,
                0 or 2 when _left && !was => MouseAction.Press, // 2 is the second one of two quick clicks
                0 or 2 when _right && !right && !_left => MouseAction.Menu,
                1 when _left && was && (column, row) != _at => MouseAction.Drag,
                1 when !_left && TellsMoves && (column, row) != _at => MouseAction.Move,
                _ => null,
            };
            if (action is not { } done || column < 0 || row < 0) return;
            if (!wheel) _at = (column, row);
            ConsoleModifiers held = ((record.Held & shift) != 0 ? ConsoleModifiers.Shift : 0) | ((record.Held & alt) != 0 ? ConsoleModifiers.Alt : 0)
                | ((record.Held & control) != 0 ? ConsoleModifiers.Control : 0);
            var report = new MouseReport(done, column, row, held);
            if (_keys.Count == 0 || !report.Replaces(_newest)) Add(report.ToKey());
            return;
        }

        if (record.Type != InputRecord.Typed) return;
        // Alt with numbers types a character: it comes when Alt goes up.
        bool typedWithAlt = record is { Down: 0, Key: 18, Character: not 0 };
        bool only = record.Character == 0 && record.Key is >= 16 and <= 18 or 20 or 91 or 92 or 144 or 145; // Shift, Ctrl, Alt, locks
        if (!typedWithAlt && (record.Down == 0 || only)) return;
        var key = typedWithAlt
            ? new ConsoleKeyInfo((char)record.Character, KeyDecoder.KeyOf((char)record.Character), false, false, false)
            : new ConsoleKeyInfo((char)record.Character, (ConsoleKey)record.Key, (record.State & shift) != 0, (record.State & alt) != 0, (record.State & control) != 0);
        for (int i = 0; i < Math.Max((ushort)1, record.Repeat); i++) Add(key);
    }

    private void Add(ConsoleKeyInfo key)
    {
        _keys.Enqueue(key);
        _newest = key;
    }

    private (int Column, int Row) Corner()
    {
        ScreenInfo info;
        return GetConsoleScreenBufferInfo(output, &info) == 0 ? default : (info.Left, info.Top);
    }

    /// <summary>INPUT_RECORD with the fields of a key and of the mouse, which share their places.</summary>
    [StructLayout(LayoutKind.Explicit, Size = 20)]
    internal struct InputRecord
    {
        public const ushort Typed = 1, Mouse = 2;

        [FieldOffset(0)] public ushort Type;

        [FieldOffset(4)] public int Down;
        [FieldOffset(8)] public ushort Repeat;
        [FieldOffset(10)] public ushort Key;
        [FieldOffset(14)] public ushort Character;
        [FieldOffset(16)] public uint State;

        [FieldOffset(4)] public short Column;
        [FieldOffset(6)] public short Row;
        [FieldOffset(8)] public uint Buttons;
        [FieldOffset(12)] public uint Held;
        [FieldOffset(16)] public uint Flags;
    }

    /// <summary>CONSOLE_SCREEN_BUFFER_INFO.</summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct ScreenInfo
    {
        public short SizeX, SizeY, CursorX, CursorY;
        public ushort Attributes;
        public short Left, Top, Right, Bottom, LargestX, LargestY;
    }

    [LibraryImport("kernel32.dll")]
    private static partial nint GetStdHandle(int number);

    [LibraryImport("kernel32.dll")]
    private static partial int GetConsoleMode(nint handle, out uint mode);

    [LibraryImport("kernel32.dll")]
    private static partial int SetConsoleMode(nint handle, uint mode);

    [LibraryImport("kernel32.dll")]
    private static partial int GetNumberOfConsoleInputEvents(nint handle, out uint count);

    [LibraryImport("kernel32.dll", EntryPoint = "ReadConsoleInputW")]
    private static partial int ReadConsoleInput(nint handle, InputRecord* record, uint length, out uint count);

    [LibraryImport("kernel32.dll")]
    internal static partial int GetConsoleScreenBufferInfo(nint handle, ScreenInfo* info);
}
