using UnityEngine;

public readonly struct LockedContext<T>
{
    private readonly T _value;

    public LockedContext(T value)
    {
        _value = value;
    }

    public readonly T Value => _value;

    public static implicit operator LockedContext<T>(T value) => new(value);
    public static implicit operator T(LockedContext<T> context) => context.Value;
}
