using LuauEngine.Runtime;
using LuauEngine.RunScene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class InputScriptTests
{
    [Fact]
    public void ParsesEventsInOrder()
    {
        string json =
            "[{\"frame\": 2, \"key\": \"Space\", \"down\": true}, " +
            "{\"frame\": 5, \"key\": \"Space\", \"down\": false}]";

        InputScript script = InputScript.Parse(json);

        InputScriptEvent[] expected =
        {
            new(2, Key.Space, true),
            new(5, Key.Space, false)
        };
        Assert.Equal(expected, script.Events);
    }

    [Fact]
    public void ApplyFrameFeedsOnlyThatFramesEvents()
    {
        InputScript script = InputScript.Parse(
            "[{\"frame\": 0, \"key\": \"W\", \"down\": true}, {\"frame\": 1, \"key\": \"A\", \"down\": true}]");
        InputState input = new();

        script.ApplyFrame(0, input);

        Assert.True(input.IsDown(Key.W));
        Assert.False(input.IsDown(Key.A));
    }

    [Theory]
    [InlineData("{}", "JSON array")]
    [InlineData("[1]", "must be an object")]
    [InlineData("[{\"frame\": 0, \"key\": \"Space\"}]", "exactly the fields")]
    [InlineData("[{\"frame\": 0, \"key\": \"Space\", \"down\": true, \"extra\": 1}]", "unknown field 'extra'")]
    [InlineData("[{\"frame\": 0, \"frame\": 1, \"key\": \"Space\", \"down\": true}]", "twice")]
    [InlineData("[{\"frame\": -1, \"key\": \"Space\", \"down\": true}]", "frame must be")]
    [InlineData("[{\"frame\": 1.5, \"key\": \"Space\", \"down\": true}]", "frame must be")]
    [InlineData("[{\"frame\": 0, \"key\": \"space\", \"down\": true}]", "unknown key 'space'")]
    [InlineData("[{\"frame\": 0, \"key\": \"Unknown\", \"down\": true}]", "unknown key 'Unknown'")]
    [InlineData("[{\"frame\": 0, \"key\": \"Space\", \"down\": \"yes\"}]", "down must be")]
    [InlineData("[", "not valid JSON")]
    public void RejectsMalformedScripts(string json, string expectedMessage)
    {
        FormatException exception = Assert.Throws<FormatException>(() => InputScript.Parse(json));

        Assert.Contains(expectedMessage, exception.Message);
    }

    [Fact]
    public void EventsPastTheLastFrameAreRejected()
    {
        InputScript script = InputScript.Parse("[{\"frame\": 10, \"key\": \"E\", \"down\": true}]");

        ArgumentException exception = Assert.Throws<ArgumentException>(() => script.RequireWithin(10));

        Assert.Contains("frame 10", exception.Message);
    }
}
