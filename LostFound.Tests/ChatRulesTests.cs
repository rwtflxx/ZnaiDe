using LostFound.Data;
using Xunit;

namespace LostFound.Tests;

public sealed class ChatRulesTests
{
    [Theory]
    [InlineData("Pending", false)]
    [InlineData("Rejected", false)]
    [InlineData("Accepted", true)]
    [InlineData("Completed", true)]
    [InlineData("Cancelled", false)]
    public void ChatIsVisibleOnlyAfterAcceptance(string status, bool expected)
    {
        Assert.Equal(expected, ChatRules.CanViewInStatus(status));
    }

    [Theory]
    [InlineData("Accepted", "Active", true)]
    [InlineData("Accepted", "Closed", false)]
    [InlineData("Completed", "Closed", false)]
    [InlineData("Pending", "Active", false)]
    public void SendingRequiresAcceptedActiveApplication(string application, string listing, bool expected)
    {
        Assert.Equal(expected, ChatRules.CanSendInStatus(application, listing));
    }

    [Fact]
    public void MessageMayContainTextOrPhotoButNotNeither()
    {
        Assert.False(ChatRules.IsValidMessage(" \t ", false));
        Assert.True(ChatRules.IsValidMessage("Привіт!", false));
        Assert.True(ChatRules.IsValidMessage(null, true));
        Assert.False(ChatRules.IsValidMessage(new string('а', 2001), true));
        Assert.Equal("Текст", ChatRules.NormalizeBody("  Текст  "));
    }

    [Fact]
    public void ImageRequiresMatchingSignatureContentTypeAndExtension()
    {
        var jpg = new byte[] { 0xFF, 0xD8, 0xFF, 0xEE };
        var png = new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 };
        var webp = new byte[] { 82, 73, 70, 70, 0, 0, 0, 0, 87, 69, 66, 80 };

        Assert.Equal(".jpg", ChatRules.GetImageExtension("image/jpeg", "photo.jpeg", jpg));
        Assert.Equal(".png", ChatRules.GetImageExtension("image/png", "photo.png", png));
        Assert.Equal(".webp", ChatRules.GetImageExtension("image/webp", "photo.webp", webp));
        Assert.Null(ChatRules.GetImageExtension("image/png", "photo.png", jpg));
        Assert.Null(ChatRules.GetImageExtension("image/jpeg", "photo.html", jpg));
        Assert.Null(ChatRules.GetImageExtension("text/html", "photo.jpg", jpg));
    }

    [Fact]
    public void StorageKeyDoesNotPermitDirectoryTraversal()
    {
        string valid = Guid.NewGuid().ToString("N") + ".jpg";
        Assert.True(ChatRules.IsSafeStorageKey(valid));
        Assert.False(ChatRules.IsSafeStorageKey("../" + valid));
        Assert.False(ChatRules.IsSafeStorageKey("..\\" + valid));
        Assert.False(ChatRules.IsSafeStorageKey("some-file.jpg"));
        Assert.False(ChatRules.IsSafeStorageKey(null));
    }
}
