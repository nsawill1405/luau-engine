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
            new KeyInputEvent(2, Key.Space, true),
            new KeyInputEvent(5, Key.Space, false)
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
    public void ParsesMouseButtonMoveAndWheelEvents()
    {
        string json =
            "[{\"frame\": 1, \"mouse\": \"left\", \"down\": true}, " +
            "{\"frame\": 2, \"move\": [320, 180.5]}, " +
            "{\"frame\": 3, \"wheel\": -2}, " +
            "{\"frame\": 4, \"mouse\": \"middle\", \"down\": false}]";

        InputScript script = InputScript.Parse(json);

        InputScriptEvent[] expected =
        {
            new MouseButtonInputEvent(1, MouseButton.Left, true),
            new MouseMoveInputEvent(2, new System.Numerics.Vector2(320f, 180.5f)),
            new WheelInputEvent(3, -2.0),
            new MouseButtonInputEvent(4, MouseButton.Middle, false)
        };
        Assert.Equal(expected, script.Events);
    }

    [Fact]
    public void ApplyFrameFeedsMouseEvents()
    {
        InputScript script = InputScript.Parse(
            "[{\"frame\": 0, \"move\": [10, 20]}, {\"frame\": 0, \"mouse\": \"right\", \"down\": true}, " +
            "{\"frame\": 0, \"wheel\": 1.5}]");
        InputState input = new();

        script.ApplyFrame(0, input);

        Assert.Equal(new System.Numerics.Vector2(10f, 20f), input.MousePosition);
        Assert.True(input.IsDown(MouseButton.Right));
        Assert.Equal(1.5, input.WheelDelta);
    }

    [Theory]
    [InlineData("[{\"frame\": 0, \"down\": true}]", "exactly one of")]
    [InlineData("[{\"frame\": 0, \"key\": \"Space\", \"mouse\": \"left\", \"down\": true}]", "exactly one of")]
    [InlineData("[{\"frame\": 0, \"move\": [1, 2], \"wheel\": 1}]", "exactly one of")]
    [InlineData("[{\"key\": \"Space\", \"down\": true}]", "needs a frame")]
    [InlineData("[{\"frame\": 0, \"mouse\": \"left\"}]", "frame, mouse and down")]
    [InlineData("[{\"frame\": 0, \"mouse\": \"Left\", \"down\": true}]", "unknown mouse button 'Left'")]
    [InlineData("[{\"frame\": 0, \"mouse\": \"back\", \"down\": true}]", "unknown mouse button 'back'")]
    [InlineData("[{\"frame\": 0, \"mouse\": 1, \"down\": true}]", "mouse must be a string")]
    [InlineData("[{\"frame\": 0, \"move\": [1, 2], \"down\": true}]", "must not have a down field")]
    [InlineData("[{\"frame\": 0, \"wheel\": 1, \"down\": false}]", "must not have a down field")]
    [InlineData("[{\"frame\": 0, \"move\": [1]}]", "array of two numbers")]
    [InlineData("[{\"frame\": 0, \"move\": [1, 2, 3]}]", "array of two numbers")]
    [InlineData("[{\"frame\": 0, \"move\": {\"x\": 1}}]", "array of two numbers")]
    [InlineData("[{\"frame\": 0, \"move\": [1, \"2\"]}]", "move y must be a number")]
    [InlineData("[{\"frame\": 0, \"move\": [1e300, 2]}]", "move x is too large")]
    [InlineData("[{\"frame\": 0, \"wheel\": \"up\"}]", "wheel must be a number")]
    public void RejectsMalformedMouseEvents(string json, string expectedMessage)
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
