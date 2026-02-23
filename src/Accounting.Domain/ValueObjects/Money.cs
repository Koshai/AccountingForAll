namespace Accounting.Domain.ValueObjects;

/// <summary>
/// Encapsulates a monetary amount with its currency.
/// Uses decimal to avoid floating-point rounding errors with financial data.
/// </summary>
public record Money(decimal Amount, string Currency = "USD")
{
    public static Money Zero(string currency = "USD") => new(0m, currency);

    public static Money operator +(Money a, Money b)
    {
        if (a.Currency != b.Currency)
            throw new InvalidOperationException($"Cannot add {a.Currency} and {b.Currency}");
        return new Money(a.Amount + b.Amount, a.Currency);
    }

    public static Money operator -(Money a, Money b)
    {
        if (a.Currency != b.Currency)
            throw new InvalidOperationException($"Cannot subtract {a.Currency} and {b.Currency}");
        return new Money(a.Amount - b.Amount, a.Currency);
    }

    public override string ToString() => $"{Amount:N2} {Currency}";
}
