using System.Diagnostics.CodeAnalysis;

namespace GitcgEngine.Model;

/// <summary>
/// Explicitly represents a value that may be hidden (unknown) under partial information
/// and revealed retrospectively once observed.
/// </summary>
public readonly record struct MaybeKnown<T>
{
    public bool IsKnown { get; }
    public T? Value { get; }

    private MaybeKnown(bool isKnown, T? value)
    {
        IsKnown = isKnown;
        Value = value;
    }

    public static MaybeKnown<T> Known(T value) => new(true, value);

    public static MaybeKnown<T> Unknown => new(false, default);

    public bool TryGetValue([MaybeNullWhen(false)] out T value)
    {
        if (IsKnown && Value is not null)
        {
            value = Value;
            return true;
        }

        value = default;
        return false;
    }

    public MaybeKnown<TResult> Map<TResult>(Func<T, TResult> selector)
    {
        ArgumentNullException.ThrowIfNull(selector);
        return IsKnown && Value is not null
            ? MaybeKnown<TResult>.Known(selector(Value))
            : MaybeKnown<TResult>.Unknown;
    }

    public T GetValueOrDefault(T fallback) =>
        IsKnown && Value is not null ? Value : fallback;

    public override string ToString() => IsKnown ? Value?.ToString() ?? string.Empty : "?";
}
