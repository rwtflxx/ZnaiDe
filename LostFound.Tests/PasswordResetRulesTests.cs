using LostFound.Data;

namespace LostFound.Tests;
public class PasswordResetRulesTests
{
    [Theory]
    [InlineData("123456", true)]
    [InlineData("000000", true)]
    [InlineData("12345", false)]
    [InlineData("1234567", false)]
    [InlineData("abc123", false)]
    [InlineData(null, false)]
    public void ResetCodeMustBeSixDigits(string? value, bool expected) =>
        Assert.Equal(expected, PasswordResetRules.HasValidCode(value));

    [Fact]
    public void ResetLimitsAreBounded()
    {
        Assert.Equal(5, PasswordResetRules.MaxAttempts);
        Assert.Equal(TimeSpan.FromMinutes(10), PasswordResetRules.CodeLifetime);
        Assert.Equal(TimeSpan.FromSeconds(60), PasswordResetRules.ResendDelay);
    }
}
