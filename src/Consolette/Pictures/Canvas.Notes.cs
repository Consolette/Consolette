namespace Consolette;

public sealed partial class Canvas
{
    /// <summary>What can be drawn.</summary>
    private abstract class Shapes
    {
        /// <summary>Says how large the next shape is, for gradients.</summary>
        public abstract void Within(double left, double top, double right, double bottom);

        /// <summary>A rectangle. Without <paramref name="ink"/> it becomes empty.</summary>
        public abstract void Area(int x, int y, int wide, int high, Ink? ink);

        public abstract void Line(double x1, double y1, double x2, double y2, Ink ink);

        public abstract void Ellipse(double x, double y, double radius, Ink ink, bool filled);

        public abstract void Curve(Func<double, double> curve, Ink ink);

        public abstract void Paint(Func<int, int, UiColor> color);
    }

    /// <summary>
    /// Draws nothing and only notes what would be drawn. A window has a new canvas in every picture, and its pixels are made and sent only when this number is
    /// another one.
    /// </summary>
    private sealed class Notes : Shapes
    {
        private const int Fine = 8; // so many values of a curve for one pixel of the canvas

        private readonly int _width, _height;
        private readonly UiTheme _theme;
        private PicturePrint _print = new();

        public Notes(int width, int height, UiTheme theme)
        {
            (_width, _height, _theme) = (width, height, theme);
            Add(width);
            Add(height);
        }

        public ulong Value => _print.Value;

        public void Add(double number) => _print.Add(number);

        private void Add(int shape, double a, double b, double c, double d)
        {
            Add(shape);
            Add(a);
            Add(b);
            Add(c);
            Add(d);
        }

        public override void Within(double left, double top, double right, double bottom) => Add(1, left, top, right, bottom);

        public override void Area(int x, int y, int wide, int high, Ink? ink)
        {
            Add(ink is null ? 2 : 3, x, y, wide, high);
            ink?.AddTo(ref _print, _theme);
        }

        public override void Line(double x1, double y1, double x2, double y2, Ink ink)
        {
            Add(4, x1, y1, x2, y2);
            ink.AddTo(ref _print, _theme);
        }

        public override void Ellipse(double x, double y, double radius, Ink ink, bool filled)
        {
            Add(5, x, y, radius, filled ? 1 : 0);
            ink.AddTo(ref _print, _theme);
        }

        public override void Curve(Func<double, double> curve, Ink ink)
        {
            Add(6);
            for (int i = 0; i < _width * Fine; i++) Add(curve(i / (double)Fine - 0.5));
            ink.AddTo(ref _print, _theme);
        }

        public override void Paint(Func<int, int, UiColor> color)
        {
            Add(7);
            for (int y = 0; y < _height; y++)
            {
                for (int x = 0; x < _width; x++) _print.Add(color(x, y));
            }
        }
    }
}
