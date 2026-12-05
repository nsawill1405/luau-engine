using LuauEngine.Mcp.Workspace;

namespace LuauEngine.Mcp;

public static class McpCommandLine
{
    private const string RootOption = "--root";
    private const string Usage = "Usage: LuauEngine.Mcp [--root <dir>]";

    public static WorkspaceRoot ParseWorkspaceRoot(IReadOnlyList<string> args, string defaultRoot)
    {
        string rootPath = defaultRoot;
        int index = 0;
        while (index < args.Count)
        {
            string argument = args[index];
            if (argument != RootOption)
            {
                throw new ArgumentException("Unknown argument '" + argument + "'. " + Usage);
            }

            bool hasValue = index + 1 < args.Count;
            if (!hasValue)
            {
                throw new ArgumentException(RootOption + " needs a directory.");
            }

            rootPath = args[index + 1];
            index += 2;
        }

        return new WorkspaceRoot(rootPath);
    }
}
