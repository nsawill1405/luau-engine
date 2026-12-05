using LuauEngine.Networking;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class JoinCodeTests
{
    [Fact]
    public void GeneratedCodeRoundTripsThroughDisplayString()
    {
        var joinCode = JoinCode.Generate();

        var displayString = joinCode.ToDisplayString();
        var parsed = JoinCode.Parse(displayString);

        Assert.Equal(joinCode, parsed);
        Assert.Equal(displayString, parsed.ToDisplayString());
    }

    [Fact]
    public void DisplayStringUsesDashGroupsOfCrockfordCharacters()
    {
        var displayString = JoinCode.Generate().ToDisplayString();

        var groups = displayString.Split('-');
        Assert.Equal(7, groups.Length);
        Assert.All(groups[..6], group => Assert.Equal(4, group.Length));
        Assert.Equal(2, groups[6].Length);
        var characters = displayString.Replace("-", string.Empty, StringComparison.Ordinal);
        Assert.All(characters, character => Assert.Contains(character, "0123456789ABCDEFGHJKMNPQRSTVWXYZ"));
    }

    [Fact]
    public void ParseIgnoresCaseAndDashes()
    {
        var joinCode = JoinCode.Generate();
        var displayString = joinCode.ToDisplayString();

        var lowerWithoutDashes = displayString.Replace("-", string.Empty, StringComparison.Ordinal).ToLowerInvariant();
        var parsed = JoinCode.Parse(lowerWithoutDashes);

        Assert.Equal(joinCode, parsed);
    }

    [Fact]
    public void ParseReadsAmbiguousLettersAsDigits()
    {
        var allZeros = JoinCode.Parse("0000-0000-0000-0000-0000-0000-00");

        var lookAlikes = JoinCode.Parse("OOOO-oooo-0000-0000-0000-0000-00");

        Assert.Equal(allZeros, lookAlikes);
        var allOnes = JoinCode.Parse("1111-1111-1111-1111-1111-1111-10");
        Assert.Equal(allOnes, JoinCode.Parse("IIII-LLLL-iiii-llll-1111-1111-10"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("0000-0000-0000-0000-0000-0000-0")]
    [InlineData("0000-0000-0000-0000-0000-0000-000")]
    [InlineData("0000-0000-0000-0000-0000-0000-0U")]
    [InlineData("0000-0000-0000-0000-0000-0000-0*")]
    [InlineData("0000 0000 0000 0000 0000 0000 00")]
    [InlineData("0000-0000-0000-0000-0000-0000-01")]
    public void TryParseRejectsMalformedCodes(string text)
    {
        var parsed = JoinCode.TryParse(text, out var joinCode);

        Assert.False(parsed);
        Assert.Null(joinCode);
        Assert.Throws<FormatException>(() => JoinCode.Parse(text));
    }

    [Fact]
    public void TryParseRejectsNull()
    {
        Assert.False(JoinCode.TryParse(null, out _));
        Assert.Throws<ArgumentNullException>(() => JoinCode.Parse(null!));
    }

    [Fact]
    public void ToStringNeverRevealsTheCode()
    {
        var joinCode = JoinCode.Generate();

        var text = joinCode.ToString();

        Assert.DoesNotContain(joinCode.ToDisplayString(), text, StringComparison.Ordinal);
        Assert.Equal("JoinCode(hidden)", text);
    }

    [Fact]
    public void RoomIdIsSixteenLowercaseHexCharactersAndHidesTheCode()
    {
        var joinCode = JoinCode.Generate();
        var otherCode = JoinCode.Generate();

        var roomId = joinCode.RoomId;

        Assert.Equal(16, roomId.Length);
        Assert.All(roomId, character => Assert.True(char.IsAsciiHexDigitLower(character)));
        Assert.Equal(roomId, JoinCode.Parse(joinCode.ToDisplayString()).RoomId);
        Assert.NotEqual(roomId, otherCode.RoomId);
    }
}
