using LuauEngine.Scene;

namespace LuauEngine.Editor.Core.Models;

public static partial class ComponentFieldCatalog
{
    private const double MaximumGuiFontSize = 256.0;
    private const double MaximumGuiBorderThickness = 64.0;

    private static List<ComponentField> ScreenGuiFields(ScreenGuiComponent screenGui)
    {
        return new List<ComponentField>
        {
            ComponentField.Boolean(
                nameof(ScreenGuiComponent.Enabled),
                "Enabled",
                () => screenGui.Enabled,
                value => screenGui.Enabled = value),
            ComponentField.Integer(
                nameof(ScreenGuiComponent.DisplayOrder),
                "Display order",
                () => screenGui.DisplayOrder,
                value => screenGui.DisplayOrder = (int)value,
                int.MinValue,
                int.MaxValue),
            ComponentField.Number(
                nameof(ScreenGuiComponent.ReferenceWidth),
                "Reference width",
                () => screenGui.ReferenceWidth,
                value => screenGui.ReferenceWidth = value,
                minimum: 1.0),
            ComponentField.Number(
                nameof(ScreenGuiComponent.ReferenceHeight),
                "Reference height",
                () => screenGui.ReferenceHeight,
                value => screenGui.ReferenceHeight = value,
                minimum: 1.0)
        };
    }

    private static List<ComponentField> GuiElementFields(GuiElementComponent element)
    {
        return new List<ComponentField>
        {
            ComponentField.Enum(
                nameof(GuiElementComponent.Kind),
                "Kind",
                () => element.Kind,
                value => element.Kind = value),
            ComponentField.Enum(
                nameof(GuiElementComponent.Anchor),
                "Anchor",
                () => element.Anchor,
                value => element.Anchor = value),
            ComponentField.Vector2(
                nameof(GuiElementComponent.Position),
                "Position",
                () => element.Position,
                value => element.Position = value),
            ComponentField.Vector2(
                nameof(GuiElementComponent.Size),
                "Size",
                () => element.Size,
                value => element.Size = value),
            ComponentField.Boolean(
                nameof(GuiElementComponent.Visible),
                "Visible",
                () => element.Visible,
                value => element.Visible = value),
            ComponentField.Integer(
                nameof(GuiElementComponent.ZIndex),
                "Z-Index",
                () => element.ZIndex,
                value => element.ZIndex = (int)value,
                int.MinValue,
                int.MaxValue),
            ComponentField.Color(
                nameof(GuiElementComponent.BackgroundColor),
                "Background",
                () => element.BackgroundColor,
                value => element.BackgroundColor = value),
            ComponentField.Number(
                nameof(GuiElementComponent.BackgroundOpacity),
                "Opacity",
                () => element.BackgroundOpacity,
                value => element.BackgroundOpacity = value,
                minimum: 0.0,
                maximum: 1.0),
            ComponentField.Color(
                nameof(GuiElementComponent.BorderColor),
                "Border color",
                () => element.BorderColor,
                value => element.BorderColor = value),
            ComponentField.Number(
                nameof(GuiElementComponent.BorderThickness),
                "Border width",
                () => element.BorderThickness,
                value => element.BorderThickness = value,
                minimum: 0.0,
                maximum: MaximumGuiBorderThickness),
            ComponentField.Text(
                nameof(GuiElementComponent.Text),
                "Text",
                () => element.Text,
                value => element.Text = value),
            ComponentField.Color(
                nameof(GuiElementComponent.TextColor),
                "Text color",
                () => element.TextColor,
                value => element.TextColor = value),
            ComponentField.Number(
                nameof(GuiElementComponent.FontSize),
                "Font size",
                () => element.FontSize,
                value => element.FontSize = value,
                minimum: 1.0,
                maximum: MaximumGuiFontSize),
            ComponentField.Number(
                nameof(GuiElementComponent.Progress),
                "Progress",
                () => element.Progress,
                value => element.Progress = value,
                minimum: 0.0,
                maximum: 1.0),
            ComponentField.Color(
                nameof(GuiElementComponent.FillColor),
                "Fill color",
                () => element.FillColor,
                value => element.FillColor = value)
        };
    }
}
