using System.Globalization;

namespace LuauEngine.Introducer;

public static class IntroducerCommandLine
{
    public const string Usage = "Usage: LuauEngine.Introducer [--port 7777]";
    public const int DefaultPort = 7777;

    private const string PortOption = "--port";
    private const int MinimumPort = 1;
    private const int MaximumPort = 65535;

    public static int ParsePort(IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(args);
        if (args.Count == 0)
        {
            return DefaultPort;
        }

        bool isPortOption = args.Count == 2 && args[0] == PortOption;
        if (!isPortOption)
        {
            throw new ArgumentException(Usage);
        }

        bool parsed = int.TryParse(args[1], NumberStyles.None, CultureInfo.InvariantCulture, out int port);
        if (!parsed || port < MinimumPort || port > MaximumPort)
        {
            throw new ArgumentException($"{PortOption} must be a whole number from {MinimumPort} to {MaximumPort}.");
        }

        return port;
    }
}
