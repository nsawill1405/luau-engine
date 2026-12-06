using System.Globalization;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace LuauEngine.Editor.Core.ViewModels;

// editor card for one .material asset file; writes the same strict json schema MaterialImporter reads
public sealed partial class MaterialAssetEditorViewModel : ObservableObject
{
    private readonly string fullPath;
    private readonly Action onSaved;

    [ObservableProperty]
    private string assetName = string.Empty;

    [ObservableProperty]
    private string relativePath = string.Empty;

    [ObservableProperty]
    private string baseColor = "#ffffff";

    [ObservableProperty]
    private string roughnessText = "0.5";

    [ObservableProperty]
    private string metallicText = "0.0";

    [ObservableProperty]
    private string baseTextureAssetId = string.Empty;

    [ObservableProperty]
    private string shaderAssetId = string.Empty;

    [ObservableProperty]
    private string validationError = string.Empty;

    [ObservableProperty]
    private bool hasValidationError;

    private MaterialAssetEditorViewModel(string fullPath, string relativePath, Action onSaved)
    {
        this.fullPath = fullPath;
        RelativePath = relativePath;
        AssetName = Path.GetFileNameWithoutExtension(fullPath);
        this.onSaved = onSaved;
    }

    public static MaterialAssetEditorViewModel? Load(string fullPath, string relativePath, Action onSaved)
    {
        var editor = new MaterialAssetEditorViewModel(fullPath, relativePath, onSaved);
        try
        {
            editor.ReadFile();
        }
        catch (Exception ex) when (ex is JsonException or IOException or InvalidOperationException)
        {
            editor.ValidationError = ex.Message;
            editor.HasValidationError = true;
        }

        return editor;
    }

    [RelayCommand]
    private void Save()
    {
        if (!ValidateInputs(out double roughness, out double metallic, out string error))
        {
            ValidationError = error;
            HasValidationError = true;
            return;
        }

        ValidationError = string.Empty;
        HasValidationError = false;
        var document = new Dictionary<string, object?>
        {
            ["formatVersion"] = 1,
            ["baseColor"] = BaseColor,
            ["baseTexture"] = string.IsNullOrWhiteSpace(BaseTextureAssetId) ? null : BaseTextureAssetId.Trim(),
            ["roughness"] = roughness,
            ["metallic"] = metallic
        };
        if (!string.IsNullOrWhiteSpace(ShaderAssetId))
        {
            document["shader"] = ShaderAssetId.Trim();
        }

        var options = new JsonSerializerOptions { WriteIndented = true };
        File.WriteAllText(fullPath, JsonSerializer.Serialize(document, options) + "\n");
        onSaved();
    }

    private void ReadFile()
    {
        using JsonDocument document = JsonDocument.Parse(File.ReadAllText(fullPath));
        JsonElement root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidOperationException("Material must contain a JSON object.");
        }

        BaseColor = root.GetProperty("baseColor").GetString() ?? "#ffffff";
        JsonElement textureElement = root.GetProperty("baseTexture");
        BaseTextureAssetId = textureElement.ValueKind == JsonValueKind.String
            ? textureElement.GetString() ?? string.Empty
            : string.Empty;
        RoughnessText = root.GetProperty("roughness").GetDouble().ToString(CultureInfo.InvariantCulture);
        MetallicText = root.GetProperty("metallic").GetDouble().ToString(CultureInfo.InvariantCulture);
        bool hasShader = root.TryGetProperty("shader", out JsonElement shaderElement) &&
            shaderElement.ValueKind == JsonValueKind.String;
        if (hasShader)
        {
            ShaderAssetId = shaderElement.GetString() ?? string.Empty;
        }
    }

    private bool ValidateInputs(out double roughness, out double metallic, out string error)
    {
        roughness = 0.0;
        metallic = 0.0;
        if (!IsHexColor(BaseColor))
        {
            error = "Base color must be #RRGGBB.";
            return false;
        }

        bool roughnessParsed = double.TryParse(
            RoughnessText, NumberStyles.Float, CultureInfo.InvariantCulture, out roughness);
        if (!roughnessParsed || roughness < 0.0 || roughness > 1.0)
        {
            error = "Roughness must be a number between 0 and 1.";
            return false;
        }

        bool metallicParsed = double.TryParse(
            MetallicText, NumberStyles.Float, CultureInfo.InvariantCulture, out metallic);
        if (!metallicParsed || metallic < 0.0 || metallic > 1.0)
        {
            error = "Metallic must be a number between 0 and 1.";
            return false;
        }

        if (!string.IsNullOrWhiteSpace(BaseTextureAssetId) && !Guid.TryParse(BaseTextureAssetId.Trim(), out _))
        {
            error = "Base texture must be a guid asset id.";
            return false;
        }

        if (!string.IsNullOrWhiteSpace(ShaderAssetId) && !Guid.TryParse(ShaderAssetId.Trim(), out _))
        {
            error = "Shader must be a guid asset id.";
            return false;
        }

        error = string.Empty;
        return true;
    }

    private static bool IsHexColor(string value)
    {
        if (value.Length != 7 || value[0] != '#')
        {
            return false;
        }

        foreach (char c in value[1..])
        {
            bool hex = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f') || (c >= 'A' && c <= 'F');
            if (!hex)
            {
                return false;
            }
        }

        return true;
    }
}
