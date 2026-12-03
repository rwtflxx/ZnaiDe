using LostFound.Data;

namespace LostFound.Tests;
public class ReturnReminderRulesTests
{
    private static readonly DateTime Start = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
    [Theory]
    [InlineData(0, 1, true)]
    [InlineData(0, 25, false)]
    [InlineData(24, 23, false)]
    [InlineData(24, 24, true)]
    [InlineData(24, 71, true)]
    [InlineData(24, 72, false)]
    [InlineData(72, 71, false)]
    [InlineData(72, 72, true)]
    [InlineData(123, 72, false)]
    public void RemindersUseCorrectWindows(int stage, int hours, bool expected) =>
        Assert.Equal(expected, ReturnReminderRules.IsDue(stage, Start, Start.AddHours(hours), true));

    [Fact]
    public void ConfirmedReturnReceivesNoReminder() =>
        Assert.False(ReturnReminderRules.IsDue(72, Start, Start.AddDays(5), false));
}
