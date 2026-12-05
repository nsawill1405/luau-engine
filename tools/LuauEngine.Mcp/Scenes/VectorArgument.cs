using LuauEngine.Scene;
using ModelContextProtocol;

namespace LuauEngine.Mcp.Scenes;

public static class VectorArgument
{
    private const int ComponentCount = 3;

    public static Vector3 Parse(string argumentName, double[] values)
    {
        if (values.Length != ComponentCount)
        {
            throw new McpException(argumentName + " must be [x, y, z].");
        }

        foreach (double value in values)
        {
            if (!double.IsFinite(value))
            {
                throw new McpException(argumentName + " values must be finite numbers.");
            }
        }

        return new Vector3(values[0], values[1], values[2]);
    }
}
