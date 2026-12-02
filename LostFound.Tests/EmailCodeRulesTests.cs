using LostFound.Data;
using Xunit;

namespace LostFound.Tests;

public class EmailCodeRulesTests
{
    [Theory]
    [InlineData("000000", true)]
    [InlineData("123456", true)]
    [InlineData("999999", true)]
    [InlineData("12345", false)]
    [InlineData("1234567", false)]
    [InlineData("12345a", false)]
    [InlineData("１２３４５６", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void CodeMustBeExactlySixAsciiDigits(string? code, bool expected) =>
        Assert.Equal(expected, EmailCodeRules.HasValidFormat(code));

    [Fact]
    public void LimitsMatchDesign()
    {
        Assert.Equal(5, EmailCodeRules.MaxAttempts);
        Assert.Equal(TimeSpan.FromMinutes(10), EmailCodeRules.Lifetime);
        Assert.Equal(TimeSpan.FromSeconds(60), EmailCodeRules.ResendDelay);
    }
}
