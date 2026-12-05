using LuauEngine.Scene;

namespace LuauEngine.Rendering;

public readonly record struct ScreenGuiRect(float X, float Y, float Width, float Height)
{
    public float Right => X + Width;

    public float Bottom => Y + Height;

    public bool Contains(float pointX, float pointY)
    {
        return pointX >= X && pointX <= Right && pointY >= Y && pointY <= Bottom;
    }
}

public sealed record ResolvedGuiElement(
    Entity? Entity,
    SceneObjectId? SceneObjectId,
    GuiElementComponent Element,
    ScreenGuiRect Bounds,
    ScreenGuiRect ParentBounds,
    float Scale,
    int DisplayOrder,
    int DocumentOrder);
