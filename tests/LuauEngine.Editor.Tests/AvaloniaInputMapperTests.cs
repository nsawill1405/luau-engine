using Avalonia.Input;
using LuauEngine.Editor.Input;
using Xunit;
using AvaloniaKey = Avalonia.Input.Key;
using EngineKey = LuauEngine.Runtime.Key;
using EngineMouseButton = LuauEngine.Runtime.MouseButton;

namespace LuauEngine.Editor.Tests;

public sealed class AvaloniaInputMapperTests
{
    [Theory]
    [InlineData(AvaloniaKey.A, EngineKey.A)]
    [InlineData(AvaloniaKey.Z, EngineKey.Z)]
    [InlineData(AvaloniaKey.D0, EngineKey.Digit0)]
    [InlineData(AvaloniaKey.NumPad7, EngineKey.Digit7)]
    [InlineData(AvaloniaKey.Up, EngineKey.Up)]
    [InlineData(AvaloniaKey.Space, EngineKey.Space)]
    [InlineData(AvaloniaKey.Enter, EngineKey.Enter)]
    [InlineData(AvaloniaKey.Escape, EngineKey.Escape)]
    [InlineData(AvaloniaKey.Back, EngineKey.Backspace)]
    [InlineData(AvaloniaKey.LeftCtrl, EngineKey.LeftControl)]
    [InlineData(AvaloniaKey.RightAlt, EngineKey.RightAlt)]
    [InlineData(AvaloniaKey.F12, EngineKey.F12)]
    [InlineData(AvaloniaKey.VolumeMute, EngineKey.Unknown)]
    public void MapsKeys(AvaloniaKey avaloniaKey, EngineKey expected)
    {
        Assert.Equal(expected, AvaloniaInputMapper.MapKey(avaloniaKey));
    }

    [Fact]
    public void EveryEngineKeyHasAnAvaloniaSource()
    {
        HashSet<EngineKey> mapped = new();
        foreach (AvaloniaKey avaloniaKey in Enum.GetValues<AvaloniaKey>())
        {
            mapped.Add(AvaloniaInputMapper.MapKey(avaloniaKey));
        }

        foreach (EngineKey engineKey in Enum.GetValues<EngineKey>())
        {
            Assert.Contains(engineKey, mapped);
        }
    }

    [Fact]
    public void MapsPointerButtonChanges()
    {
        PointerButtonChange? leftDown = AvaloniaInputMapper.MapPointerUpdate(PointerUpdateKind.LeftButtonPressed);
        PointerButtonChange? rightUp = AvaloniaInputMapper.MapPointerUpdate(PointerUpdateKind.RightButtonReleased);
        PointerButtonChange? middleDown = AvaloniaInputMapper.MapPointerUpdate(PointerUpdateKind.MiddleButtonPressed);

        Assert.Equal(new PointerButtonChange(EngineMouseButton.Left, true), leftDown);
        Assert.Equal(new PointerButtonChange(EngineMouseButton.Right, false), rightUp);
        Assert.Equal(new PointerButtonChange(EngineMouseButton.Middle, true), middleDown);
        Assert.Equal(
            new PointerButtonChange(EngineMouseButton.Back, true),
            AvaloniaInputMapper.MapPointerUpdate(PointerUpdateKind.XButton1Pressed));
        Assert.Equal(
            new PointerButtonChange(EngineMouseButton.Forward, false),
            AvaloniaInputMapper.MapPointerUpdate(PointerUpdateKind.XButton2Released));
        Assert.Null(AvaloniaInputMapper.MapPointerUpdate(PointerUpdateKind.Other));
    }
}
