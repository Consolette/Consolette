namespace Consolette;

/// <summary>The kinds of lines that frames and tables are drawn with.</summary>
public enum LineKind
{
    /// <summary>No line.</summary>
    None,

    /// <summary>A thin line.</summary>
    Light,

    /// <summary>A thick line.</summary>
    Heavy,

    /// <summary>Two thin lines.</summary>
    Double,

    /// <summary>A thin dashed line.</summary>
    Dashed,

    /// <summary>A thin dotted line.</summary>
    Dotted,
}

/// <summary>
/// Finds the character where lines meet. Every line that ends in a cell has a kind, so any mix of thin, thick and
/// double lines gets the right corner, and a line that is missing (a cell over two columns) is never drawn.
/// </summary>
internal static class BoxLines
{
    // One character for every mix of up, right, down and left: none, thin, thick or double.
    private const string Joints =
        " ╴╸╴╷┐┑╕╻┒┓┒╷╖┑╗╶─╾─┌┬┭┬┎┰┱┰╓╥┭╥╺╼━╼┍┮┯┮┏┲┳┲┍┮┯┮╶─╾═╒┬┭╤┎┰┱┰╔╥┭╦" +
        "╵┘┙╛│┤┥╡╽┧┪┧│┤┥╡└┴┵┴├┼┽┼┟╁╅╁├┼┽┼┕┶┷┶┝┾┿┾┢╆╈╆┝┾┿┾╘┴┵╧╞┼┽╪┟╁╅╁╞┼┽╪" +
        "╹┚┛┚╿┦┩┦┃┨┫┨╿┦┩┦┖┸┹┸┞╀╃╀┠╂╉╂┞╀╃╀┗┺┻┺┡╄╇╄┣╊╋╊┡╄╇╄┖┸┹┸┞╀╃╀┠╂╉╂┞╀╃╬" +
        "╵╜┙╝│┤┥╡╽┧┪┧║╢┥╣╙╨┵╨├┼┽┼┟╁╅╁╟╫┽╫┕┶┷┶┝┾┿┾┢╆╈╆┝┾┿╬╚╨┵╩╞┼┽╪┟╁╅╬╠╫╬╬";

    private static int Weight(LineKind kind) => kind switch { LineKind.None => 0, LineKind.Heavy => 2, LineKind.Double => 3, _ => 1 };

    /// <summary>The character of a cell where these lines end.</summary>
    public static char Joint(LineKind up, LineKind right, LineKind down, LineKind left, bool round = false)
    {
        int index = Weight(up) * 64 + Weight(right) * 16 + Weight(down) * 4 + Weight(left);
        char joint = Joints[index];
        return !round ? joint : joint switch { '┌' => '╭', '┐' => '╮', '└' => '╰', '┘' => '╯', _ => joint };
    }

    public static char Horizontal(LineKind kind) => kind switch
    {
        LineKind.None => ' ', LineKind.Heavy => '━', LineKind.Double => '═', LineKind.Dashed => '╌', LineKind.Dotted => '┈', _ => '─',
    };

    public static char Vertical(LineKind kind) => kind switch
    {
        LineKind.None => ' ', LineKind.Heavy => '┃', LineKind.Double => '║', LineKind.Dashed => '╎', LineKind.Dotted => '┊', _ => '│',
    };
}
