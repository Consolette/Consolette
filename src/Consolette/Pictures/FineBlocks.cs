using System.Numerics;
using Consolette.Rendering;

namespace Consolette;

/// <summary>
/// The finest look of a picture with blocks. A character is made of 8 × 8 fields. All blocks (halves, eighths and quarters) are tried on
/// them, each with one color for the fields that it covers and one for the others, and the one with the smallest error is taken.
/// </summary>
internal static class FineBlocks
{
    /// <summary>The fields of a character beside and below each other.</summary>
    public const int Fields = 8;

    private const int All = Fields * Fields;
    private const string Quarters = " ▘▝▀▖▌▞▛▗▚▐▜▄▙▟█";

    // The fields as bits: the first one is the upper left one.
    private const ulong Top = 0xFFFFFFFF, Left = 0x0F0F0F0F0F0F0F0F, FirstColumn = 0x0101010101010101;

    // Another sign than a half block must be better than it by so much in all fields together. Fonts draw halves best, and a smooth sky stays calm.
    private const float Clearly = 6 * All;

    // A color that covers less of its sign than that is only the rest of an edge.
    private const float LeastCover = 0.2f;

    // How much a wrong color counts: green is seen best. The last one is for a field that is not empty.
    private static readonly Vector4 Weights = new(0.95f, 1.33f, 0.57f, 1.7f);

    /// <summary>Draws the character at this place from the 8 × 8 pixels that it covers.</summary>
    public static void Draw(PixelMap map, ScreenBuffer buffer, int x, int y, UiColor page, bool plain)
    {
        Span<UiColor> colors = stackalloc UiColor[All];
        ulong solid = 0;
        bool same = true;
        for (int i = 0; i < All; i++)
        {
            colors[i] = map[x * Fields + i % Fields, y * Fields + i / Fields];
            same &= colors[i] == colors[0];
            if (colors[i].Kind != ColorKind.None) solid |= 1UL << i;
        }

        if (solid == 0) return;
        bool isFull = solid == ulong.MaxValue;
        if (same || (plain && isFull))
        {
            buffer.WriteCell(x, y, '█', colors[0]); // without colors everything is one block
            return;
        }

        Sign best = Find(colors, isFull ? colors[0] : page, isFull);
        if (!isFull)
        {
            if (BitOperations.PopCount(solid & best.Fields) >= LeastCover * BitOperations.PopCount(best.Fields)) buffer.WriteCell(x, y, best.Glyph, Mix(colors, best.Fields, page));
            return;
        }

        UiColor front = Mix(colors, best.Fields, page), back = Mix(colors, ~best.Fields, page);
        if (front == back) buffer.WriteCell(x, y, '█', front);
        else buffer.WriteCell(x, y, best.Glyph, UiStyle.Plain.Color(front).On(back));
    }

    /// <summary>The sign with the smallest error. What is empty must stay empty, so there it is only one color on <paramref name="start"/>.</summary>
    private static Sign Find(ReadOnlySpan<UiColor> colors, UiColor start, bool isFull)
    {
        // Every sign is made of whole rows, columns or quarters, so their sums are enough. All numbers are the distance to one color.
        Span<Vector4> rows = stackalloc Vector4[Fields], columns = stackalloc Vector4[Fields], quarters = stackalloc Vector4[4];
        rows.Clear();
        columns.Clear();
        quarters.Clear();
        Vector4 total = default;
        var (r0, g0, b0) = start.ToRgb();
        for (int i = 0; i < All; i++)
        {
            if (colors[i].Kind == ColorKind.None) continue;
            var (r, g, b) = colors[i].ToRgb();
            Vector4 value = new Vector4(r - r0, g - g0, b - b0, isFull ? 0 : 255) * Weights;
            rows[i / Fields] += value;
            columns[i % Fields] += value;
            quarters[(i % Fields / 4) + (i / Fields / 4 * 2)] += value;
            total += value;
        }

        var best = new Sign(isFull, total);
        best.Try('▀', Top, quarters[0] + quarters[1]);
        if (!isFull)
        {
            best.Try('▄', ~Top, quarters[2] + quarters[3]);
            best.Try('█', ulong.MaxValue, total);
        }

        best.Prefer(Clearly);
        Vector4 sum = default;
        for (int i = 1; i < Fields; i++)
        {
            sum += rows[Fields - i];
            best.Try((char)('▁' + i - 1), ulong.MaxValue << (All - i * Fields), sum);
        }

        sum = default;
        for (int i = 1; i < Fields; i++)
        {
            sum += columns[i - 1];
            best.Try((char)('▏' - i + 1), FirstColumn * ((1UL << i) - 1), sum);
        }

        for (int i = 1; i < 15; i++)
        {
            // Two colors can change their places, so the other half of the signs would look the same.
            if (isFull && (i & 1) == 0) continue;
            sum = default;
            ulong fields = 0;
            for (int k = 0; k < 4; k++)
            {
                if ((i >> k & 1) == 0) continue;
                sum += quarters[k];
                fields |= (k % 2 == 0 ? Left : ~Left) & (k < 2 ? Top : ~Top);
            }

            best.Try(Quarters[i], fields, sum);
        }

        if (!isFull)
        {
            best.Try('▔', 0xFF, rows[0]);
            best.Try('▕', FirstColumn << 7, columns[Fields - 1]);
        }

        return best;
    }

    /// <summary>The average of these fields, as light. What is empty has the color of the page.</summary>
    private static UiColor Mix(ReadOnlySpan<UiColor> colors, ulong fields, UiColor page)
    {
        UiColor first = UiColor.None;
        bool same = true;
        double r = 0, g = 0, b = 0;
        int count = BitOperations.PopCount(fields);
        for (; fields != 0; fields &= fields - 1)
        {
            UiColor color = colors[BitOperations.TrailingZeroCount(fields)] is { Kind: not ColorKind.None } own ? own : page;
            if (first.Kind == ColorKind.None) first = color;
            same &= color == first;
            var (red, green, blue) = color.ToRgb();
            (r, g, b) = (r + Gamma.Light[red], g + Gamma.Light[green], b + Gamma.Light[blue]);
        }

        return same ? first : UiColor.Rgb(Gamma.Number(r / count), Gamma.Number(g / count), Gamma.Number(b / count));
    }

    /// <summary>The best sign so far. The larger the part of the colors that it explains, the smaller is the error.</summary>
    private struct Sign(bool hasBack, Vector4 total)
    {
        private float _gain = -1;

        public char Glyph { get; private set; } = '█';
        public ulong Fields { get; private set; } = ulong.MaxValue;

        public void Try(char glyph, ulong fields, Vector4 front)
        {
            int count = BitOperations.PopCount(fields);
            float gain = Vector4.Dot(front, front) / count;
            if (hasBack) gain += Vector4.Dot(total - front, total - front) / (All - count);
            if (gain > _gain) (_gain, Glyph, Fields) = (gain, glyph, fields);
        }

        /// <summary>The signs after this one must be better by so much.</summary>
        public void Prefer(float more) => _gain += more;
    }
}
