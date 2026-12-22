namespace Consolette;

/// <summary>The values of one run.</summary>
internal sealed class CommandValues
{
    private readonly Dictionary<Parameter, object?> _values = [];

    public void Set(Parameter parameter, object? value) => _values[parameter] = value;

    public T Get<T>(Parameter<T> parameter) => parameter.Compute is { } compute ? compute(this) : _values.TryGetValue(parameter, out object? value) ? (T)value! : (T)parameter.Fallback!;
}
