using StbImageSharp;

namespace LuauEngine.Assets.Importers;

internal static class TextureImporter
{
    internal static TextureData Import(string path)
    {
        try
        {
            byte[] source = File.ReadAllBytes(path);
            ImageResult image = ImageResult.FromMemory(source, ColorComponents.RedGreenBlueAlpha);
            if (image.Width <= 0 || image.Height <= 0 || image.Data.Length != image.Width * image.Height * 4)
            {
                throw new AssetImportException("Texture '" + path + "' decoded to invalid RGBA data.");
            }

            return new TextureData(image.Width, image.Height, image.Data);
        }
        catch (AssetImportException)
        {
            throw;
        }
        catch (Exception exception)
        {
            throw new AssetImportException(
                "Texture '" + path + "' could not be decoded: " + exception.Message,
                exception);
        }
    }
}
