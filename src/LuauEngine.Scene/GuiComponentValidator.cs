namespace LuauEngine.Scene;

internal static class GuiComponentValidator
{
    private const double MaximumFontSize = 256.0;
    private const double MaximumBorderThickness = 64.0;

    public static void Validate(SceneObject sceneObject)
    {
        ScreenGuiComponent? screenGui = sceneObject.GetComponent<ScreenGuiComponent>();
        if (screenGui is not null)
        {
            ValidateScreenGui(sceneObject.Name, screenGui);
        }

        GuiElementComponent? element = sceneObject.GetComponent<GuiElementComponent>();
        if (element is not null)
        {
            ValidateElement(sceneObject.Name, element);
        }
    }

    private static void ValidateScreenGui(string objectName, ScreenGuiComponent screenGui)
    {
        bool validWidth = double.IsFinite(screenGui.ReferenceWidth) && screenGui.ReferenceWidth > 0.0;
        if (!validWidth)
        {
            throw new SceneSerializationException(
                $"Scene object '{objectName}' has ScreenGui ReferenceWidth {screenGui.ReferenceWidth}; " +
                "it must be finite and positive.");
        }

        bool validHeight = double.IsFinite(screenGui.ReferenceHeight) && screenGui.ReferenceHeight > 0.0;
        if (!validHeight)
        {
            throw new SceneSerializationException(
                $"Scene object '{objectName}' has ScreenGui ReferenceHeight {screenGui.ReferenceHeight}; " +
                "it must be finite and positive.");
        }
    }

    private static void ValidateElement(string objectName, GuiElementComponent element)
    {
        if (!Enum.IsDefined(element.Kind))
        {
            throw new SceneSerializationException(
                $"Scene object '{objectName}' has unsupported GuiElement kind {element.Kind}.");
        }

        if (!Enum.IsDefined(element.Anchor))
        {
            throw new SceneSerializationException(
                $"Scene object '{objectName}' has unsupported GuiElement anchor {element.Anchor}.");
        }

        bool validPosition = double.IsFinite(element.Position.X) && double.IsFinite(element.Position.Y);
        if (!validPosition)
        {
            throw new SceneSerializationException(
                $"Scene object '{objectName}' has a non-finite GuiElement position.");
        }

        bool validSize = double.IsFinite(element.Size.X) &&
            double.IsFinite(element.Size.Y) &&
            element.Size.X >= 0.0 &&
            element.Size.Y >= 0.0;
        if (!validSize)
        {
            throw new SceneSerializationException(
                $"Scene object '{objectName}' has an invalid GuiElement size; " +
                "width and height must be finite and non-negative.");
        }

        bool validOpacity = double.IsFinite(element.BackgroundOpacity) &&
            element.BackgroundOpacity >= 0.0 &&
            element.BackgroundOpacity <= 1.0;
        if (!validOpacity)
        {
            throw new SceneSerializationException(
                $"Scene object '{objectName}' has GuiElement BackgroundOpacity {element.BackgroundOpacity}; " +
                "it must be between 0 and 1.");
        }

        bool validBorder = double.IsFinite(element.BorderThickness) &&
            element.BorderThickness >= 0.0 &&
            element.BorderThickness <= MaximumBorderThickness;
        if (!validBorder)
        {
            throw new SceneSerializationException(
                $"Scene object '{objectName}' has GuiElement BorderThickness {element.BorderThickness}; " +
                $"it must be between 0 and {MaximumBorderThickness}.");
        }

        bool validFontSize = double.IsFinite(element.FontSize) &&
            element.FontSize > 0.0 &&
            element.FontSize <= MaximumFontSize;
        if (!validFontSize)
        {
            throw new SceneSerializationException(
                $"Scene object '{objectName}' has GuiElement FontSize {element.FontSize}; " +
                $"it must be between 0 and {MaximumFontSize}.");
        }

        bool validProgress = double.IsFinite(element.Progress) &&
            element.Progress >= 0.0 &&
            element.Progress <= 1.0;
        if (!validProgress)
        {
            throw new SceneSerializationException(
                $"Scene object '{objectName}' has GuiElement Progress {element.Progress}; " +
                "it must be between 0 and 1.");
        }

        ValidateColor(objectName, nameof(GuiElementComponent.BackgroundColor), element.BackgroundColor);
        ValidateColor(objectName, nameof(GuiElementComponent.BorderColor), element.BorderColor);
        ValidateColor(objectName, nameof(GuiElementComponent.TextColor), element.TextColor);
        ValidateColor(objectName, nameof(GuiElementComponent.FillColor), element.FillColor);
    }

    private static void ValidateColor(string objectName, string fieldName, string? color)
    {
        if (!IsHexColor(color))
        {
            throw new SceneSerializationException(
                $"Scene object '{objectName}' has invalid hex color '{color}' on {fieldName}; expected #RRGGBB.");
        }
    }

    private static bool IsHexColor(string? text)
    {
        if (text is null || text.Length != 7 || text[0] != '#')
        {
            return false;
        }

        for (int index = 1; index < 7; index += 1)
        {
            char character = text[index];
            bool isDigit = character is >= '0' and <= '9';
            bool isLower = character is >= 'a' and <= 'f';
            bool isUpper = character is >= 'A' and <= 'F';
            if (!isDigit && !isLower && !isUpper)
            {
                return false;
            }
        }

        return true;
    }
}
