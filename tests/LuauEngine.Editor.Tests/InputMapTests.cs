using System.Numerics;
using LuauEngine.Runtime;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class InputMapTests
{
    private const int Precision = 5;

    [Fact]
    public void DefaultMapHasMoveJumpFireInteractAndPause()
    {
        InputMap map = InputMap.Default;

        Assert.Contains("move", map.AxisNames);
        Assert.Equal(new[] { "jump", "fire", "interact", "pause" }, map.ActionNames);
    }

    [Fact]
    public void DefaultActionsUseTheirBindings()
    {
        InputState input = new();
        input.KeyDown(Key.Space);
        input.MouseButtonDown(MouseButton.Left);
        input.KeyDown(Key.E);
        input.BeginFrame();

        Assert.True(InputMap.Default.ActionDown(input, "jump"));
        Assert.True(InputMap.Default.ActionPressed(input, "fire"));
        Assert.True(InputMap.Default.ActionPressedSinceLastFixedStep(input, "interact"));
        Assert.False(InputMap.Default.ActionDown(input, "pause"));
        Assert.False(InputMap.Default.ActionReleased(input, "jump"));
    }

    [Fact]
    public void ActionReleaseEdgesSurviveUntilTheNextFixedStep()
    {
        InputState input = new();
        input.KeyDown(Key.Space);
        input.KeyUp(Key.Space);

        Assert.True(InputMap.Default.ActionReleased(input, "jump"));
        Assert.True(InputMap.Default.ActionReleasedSinceLastFixedStep(input, "jump"));
        input.EndFixedStep();
        Assert.False(InputMap.Default.ActionReleasedSinceLastFixedStep(input, "jump"));
    }

    [Fact]
    public void AxisReadsBothWasdAndArrows()
    {
        InputState input = new();
        input.KeyDown(Key.D);
        input.KeyDown(Key.Down);

        Vector2 move = InputMap.Default.Axis(input, "move");

        Assert.Equal(MathF.Sqrt(0.5f), move.X, Precision);
        Assert.Equal(-MathF.Sqrt(0.5f), move.Y, Precision);
    }

    [Fact]
    public void AxisDiagonalIsNormalisedAndOppositesCancel()
    {
        InputState input = new();
        input.KeyDown(Key.W);
        input.KeyDown(Key.A);
        input.KeyDown(Key.D);

        Vector2 move = InputMap.Default.Axis(input, "move");

        Assert.Equal(new Vector2(0f, 1f), move);
        input.KeyUp(Key.D);
        Vector2 diagonal = InputMap.Default.Axis(input, "move");
        Assert.Equal(1f, diagonal.Length(), Precision);
        Assert.True(diagonal.X < 0f);
    }

    [Fact]
    public void UnknownNamesThrowWithTheName()
    {
        InputState input = new();

        KeyNotFoundException action = Assert.Throws<KeyNotFoundException>(
            () => InputMap.Default.ActionDown(input, "dash"));
        KeyNotFoundException axis = Assert.Throws<KeyNotFoundException>(
            () => InputMap.Default.Axis(input, "look"));

        Assert.Contains("'dash'", action.Message);
        Assert.Contains("'look'", axis.Message);
    }


    [Fact]
    public void InputMapJsonRoundTripsCustomBindings()
    {
        InputAction jump = new("jump", new[]
        {
            InputBinding.FromKey(Key.Space),
            InputBinding.FromMouseButton(MouseButton.Right)
        });
        InputAxis move = new(
            "move",
            new[] { InputBinding.FromKey(Key.H) },
            new[] { InputBinding.FromKey(Key.K) },
            new[] { InputBinding.FromKey(Key.J) },
            new[] { InputBinding.FromKey(Key.U) });
        InputMap map = new(new[] { jump }, new[] { move });

        InputMap loaded = InputMapSerializer.Deserialize(InputMapSerializer.Serialize(map));

        InputAction loadedJump = Assert.Single(loaded.Actions);
        InputAxis loadedMove = Assert.Single(loaded.Axes);
        Assert.Equal("jump", loadedJump.Name);
        Assert.Equal("Space", loadedJump.Bindings[0].ToString());
        Assert.Equal("MouseRight", loadedJump.Bindings[1].ToString());
        Assert.Equal("H", loadedMove.NegativeX[0].ToString());
        Assert.Equal("U", loadedMove.PositiveY[0].ToString());
    }

    [Fact]
    public void MouseBackAndForwardBindingsRoundTrip()
    {
        InputBinding back = InputMapSerializer.ParseBinding("MouseBack");
        InputBinding forward = InputMapSerializer.ParseBinding("MouseForward");

        Assert.Equal(MouseButton.Back, back.MouseButton);
        Assert.Equal(MouseButton.Forward, forward.MouseButton);
        Assert.Equal("MouseBack", back.ToString());
        Assert.Equal("MouseForward", forward.ToString());
    }

    [Fact]
    public void InputMapJsonRejectsUnknownFieldsAndBindings()
    {
        string unknownField = InputMapSerializer.DefaultJson().Replace(
            "\"formatVersion\": 1",
            "\"formatVersion\": 1,\"oops\": true");
        Assert.Throws<InvalidOperationException>(() => InputMapSerializer.Deserialize(unknownField));
        Assert.Throws<InvalidOperationException>(() => InputMapSerializer.ParseBinding("NotAKey"));
    }

    [Fact]
    public void DuplicateNamesAndEmptyActionsAreRejected()
    {
        InputAction jump = new("jump", new[] { InputBinding.FromKey(Key.Space) });

        Assert.Throws<ArgumentException>(() => new InputMap(new[] { jump, jump }, Array.Empty<InputAxis>()));
        Assert.Throws<ArgumentException>(() => new InputAction("jump", Array.Empty<InputBinding>()));
        Assert.Throws<ArgumentOutOfRangeException>(() => InputBinding.FromKey(Key.Unknown));
    }
}
