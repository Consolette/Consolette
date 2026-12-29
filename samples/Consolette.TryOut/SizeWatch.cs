namespace Consolette.TryOut;

/// <summary>Knows if the window was once smaller and once larger than at the beginning.</summary>
internal sealed class SizeWatch
{
    private (int Width, int Height) _first, _least, _most;
    private bool _begun;

    public bool WasSmaller => _begun && (_least.Width < _first.Width || _least.Height < _first.Height);

    public bool WasLarger => _begun && (_most.Width > _first.Width || _most.Height > _first.Height);

    public void See(int width, int height)
    {
        if (!_begun) (_begun, _first, _least, _most) = (true, (width, height), (width, height), (width, height));
        _least = (Math.Min(_least.Width, width), Math.Min(_least.Height, height));
        _most = (Math.Max(_most.Width, width), Math.Max(_most.Height, height));
    }

    public override string ToString() => $"from {_least.Width} × {_least.Height} to {_most.Width} × {_most.Height}";
}
