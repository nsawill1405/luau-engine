using LuauEngine.Gameplay;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class ScriptUiApiTests
{
    [Fact]
    public void TextAndRectLandInTheHudFrame()
    {
        using ScriptTestHarness harness = new();
        string script = harness.AddScript("ui.luau", """
            local Script = {}

            function Script:update(dt)
                ui.color(1, 0, 0)
                ui.text("score 3", 10, 10, 32)
                ui.rect(10, 30, 100, 4, "top_right")
            end


            return Script
""");
        harness.AddEntity("hud", script);
        harness.Loop.Start();

        harness.TickFrames(1);

        HudText text = Assert.Single(harness.System.Hud.Texts);
        Assert.Equal("score 3", text.Text);
        Assert.Equal(32f, text.Size);
        Assert.Equal(HudAnchor.TopLeft, text.Anchor);
        Assert.Equal(1f, text.Color.R);
        Assert.Equal(0f, text.Color.G);
        HudRect rect = Assert.Single(harness.System.Hud.Rects);
        Assert.Equal(HudAnchor.TopRight, rect.Anchor);
    }

    [Fact]
    public void ColourResetsToWhiteAtTheStartOfEachScriptCall()
    {
        using ScriptTestHarness harness = new();
        string script = harness.AddScript("ui.luau", """
            local Script = {}

            function Script:update(dt)
                ui.text("one", 0, 0)
                ui.color(1, 0, 0)
                ui.text("two", 0, 0)
            end


            return Script
""");
        harness.AddEntity("hud", script);
        harness.Loop.Start();

        harness.TickFrames(1);

        Assert.Equal(1f, harness.System.Hud.Texts[0].Color.R);
        Assert.Equal(1f, harness.System.Hud.Texts[0].Color.G);
        Assert.Equal(0f, harness.System.Hud.Texts[1].Color.G);
    }

    [Fact]
    public void HudClearsAtTheStartOfEachUpdate()
    {
        using ScriptTestHarness harness = new();
        string script = harness.AddScript("ui.luau", """
            local Script = {}

            function Script:update(dt)
                if time.frame() < 2 then
                    ui.text("only early", 0, 0)
                end
            end


            return Script
""");
        harness.AddEntity("hud", script);
        harness.Loop.Start();

        harness.TickFrames(4);

        Assert.Empty(harness.System.Hud.Texts);
    }

    [Fact]
    public void UiCallsOutsideUpdateRaiseAnError()
    {
        using ScriptTestHarness harness = new();
        string script = harness.AddScript("ui.luau", """
            local Script = {}

            function Script:start()
                ui.text("too early", 0, 0)
            end


            return Script
""");
        harness.AddEntity("hud", script);

        harness.Loop.Start();

        Assert.Contains(harness.Logs, entry =>
            entry.Level == ScriptLogLevel.Error
            && entry.Message.Contains("only valid inside update()", StringComparison.Ordinal));
    }

    [Fact]
    public void UnknownAnchorRaisesNamingTheArgument()
    {
        using ScriptTestHarness harness = new();
        string script = harness.AddScript("ui.luau", """
            local Script = {}

            function Script:update(dt)
                ui.text("x", 0, 0, 32, "middle-ish")
            end


            return Script
""");
        harness.AddEntity("hud", script);
        harness.Loop.Start();

        harness.TickFrames(1);

        Assert.Contains(harness.Logs, entry =>
            entry.Level == ScriptLogLevel.Error
            && entry.Message.Contains("unknown anchor 'middle-ish'", StringComparison.Ordinal));
    }

    [Fact]
    public void NonFiniteNumbersRaise()
    {
        using ScriptTestHarness harness = new();
        string script = harness.AddScript("ui.luau", """
            local Script = {}

            function Script:update(dt)
                ui.rect(0 / 0, 0, 10, 10)
            end


            return Script
""");
        harness.AddEntity("hud", script);
        harness.Loop.Start();

        harness.TickFrames(1);

        Assert.Contains(harness.Logs, entry =>
            entry.Level == ScriptLogLevel.Error && entry.Message.Contains("finite number", StringComparison.Ordinal));
    }

    [Fact]
    public void EveryAnchorNameResolves()
    {
        using ScriptTestHarness harness = new();
        string script = harness.AddScript("ui.luau", """
            local Script = {}

            function Script:update(dt)
                local anchors = {
                    "top_left", "top", "top_right", "left", "center", "right", "bottom_left", "bottom", "bottom_right",
                }
                for _, anchor in ipairs(anchors) do
                    ui.text(anchor, 0, 0, 16, anchor)
                end
            end


            return Script
""");
        harness.AddEntity("hud", script);
        harness.Loop.Start();

        harness.TickFrames(1);

        Assert.Equal(9, harness.System.Hud.Texts.Count);
        Assert.DoesNotContain(harness.Logs, entry => entry.Level == ScriptLogLevel.Error);
    }
}
