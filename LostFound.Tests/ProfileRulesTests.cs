using LostFound.Data;
using Xunit;

namespace LostFound.Tests;

public sealed class ProfileRulesTests
{
    [Theory]
    [InlineData("Ірина", true)]
    [InlineData(" Тім ", true)]
    [InlineData(" ", false)]
    [InlineData("Я", false)]
    public void DisplayName_validation(string name, bool result) =>
        Assert.Equal(result, ProfileRules.IsValidDisplayName(name));

    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("+380 (67) 123-45-67", true)]
    [InlineData("0671234567", true)]
    [InlineData("+38abc", false)]
    [InlineData("123", false)]
    public void Phone_validation(string? phone, bool result) =>
        Assert.Equal(result, ProfileRules.TryNormalizePhone(phone, out _));

    [Fact]
    public void Png_signature_is_detected()
    {
        byte[] img = [137, 80, 78, 71, 13, 10, 26, 10, 1, 2];
        Assert.Equal("image/png", ProfileRules.DetectAvatarMime(img));
    }

    [Fact]
    public void Spoofed_image_is_rejected() =>
        Assert.Null(ProfileRules.DetectAvatarMime("<svg>bad</svg>"u8));

    [Fact]
    public void Oversized_image_is_rejected() =>
        Assert.Null(ProfileRules.DetectAvatarMime(new byte[ProfileRules.MaxAvatarBytes + 1]));
}
