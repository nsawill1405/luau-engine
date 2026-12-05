namespace LuauEngine.Rendering;

// no usable GPU device, for example a CI machine without Metal or a Vulkan driver
public sealed class RendererUnavailableException : Exception
{
    public RendererUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
