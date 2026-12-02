namespace Rakushu.Domain.Common;

public abstract class StronglyTypedId<TValue> : ValueObject
	where TValue : notnull
{
	// Constructors
	protected StronglyTypedId(TValue value)
	{
		Value = value;
	}

	// Properties
	public TValue Value { get; }

	// Methods
	protected override IEnumerable<object?> GetEqualityComponents()
	{
		yield return Value;
	}

	protected override bool EqualsCore(ValueObject other)
	{
		return EqualityComparer<TValue>.Default.Equals(Value, ((StronglyTypedId<TValue>)other).Value);
	}

	protected override int GetHashCodeCore()
	{
		return HashCode.Combine(default(int), Value.GetHashCode());
	}

	public override string ToString() => Value.ToString() ?? string.Empty;
}

