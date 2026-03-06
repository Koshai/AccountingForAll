using Accounting.Infrastructure.Services;

namespace Accounting.Domain.Tests;

public class DateTimeUtcHelperTests
{
    [Fact]
    public void EnsureUtc_WhenUnspecified_ReturnsUtcWithSameClockTime()
    {
        var value = new DateTime(2026, 2, 21, 9, 30, 0, DateTimeKind.Unspecified);

        var result = DateTimeUtcHelper.EnsureUtc(value);

        Assert.Equal(DateTimeKind.Utc, result.Kind);
        Assert.Equal(2026, result.Year);
        Assert.Equal(2, result.Month);
        Assert.Equal(21, result.Day);
        Assert.Equal(9, result.Hour);
        Assert.Equal(30, result.Minute);
    }

    [Fact]
    public void EnsureUtc_WhenAlreadyUtc_ReturnsSameValue()
    {
        var value = new DateTime(2026, 2, 21, 9, 30, 0, DateTimeKind.Utc);

        var result = DateTimeUtcHelper.EnsureUtc(value);

        Assert.Equal(value, result);
        Assert.Equal(DateTimeKind.Utc, result.Kind);
    }

    [Fact]
    public void EnsureUtc_WhenLocal_ConvertsToUtc()
    {
        var value = new DateTime(2026, 2, 21, 9, 30, 0, DateTimeKind.Local);

        var result = DateTimeUtcHelper.EnsureUtc(value);

        Assert.Equal(DateTimeKind.Utc, result.Kind);
    }

    [Fact]
    public void EnsureUtc_Nullable_WhenNull_ReturnsNull()
    {
        DateTime? value = null;

        var result = DateTimeUtcHelper.EnsureUtc(value);

        Assert.Null(result);
    }
}
