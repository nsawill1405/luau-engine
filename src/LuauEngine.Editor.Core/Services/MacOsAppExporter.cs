using System.Text;

namespace LuauEngine.Editor.Core.Services;

public sealed record MacOsExportOptions(
    string ProjectRoot,
    string EntrySceneRelativePath,
    string OutputDirectory,
    string AppName,
    string BundleIdentifier = "com.luauengine.game",
    string? RuntimeBinaryDirectory = null);

public sealed record MacOsExportResult(string AppBundlePath, int CopiedAssetFiles, int CopiedRuntimeFiles);

// packs a project into a double-clickable macOS bundle: the runtime next to the engine dlls,
// the game assets under Resources, and a tiny shell launcher as the executable
public static class MacOsAppExporter
{
    public static MacOsExportResult Export(MacOsExportOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (string.IsNullOrWhiteSpace(options.AppName))
        {
            throw new ArgumentException("The app name cannot be empty.", nameof(options));
        }

        string projectRoot = Path.GetFullPath(options.ProjectRoot);
        string assetsRoot = Path.Combine(projectRoot, "assets");
        if (!Directory.Exists(assetsRoot))
        {
            throw new InvalidOperationException(
                "Project root '" + projectRoot + "' has no assets folder.");
        }

        string entrySceneFullPath = Path.GetFullPath(Path.Combine(projectRoot, options.EntrySceneRelativePath));
        string rootWithSeparator = projectRoot.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        bool insideProject = entrySceneFullPath.StartsWith(rootWithSeparator, StringComparison.Ordinal);
        if (!insideProject || !File.Exists(entrySceneFullPath))
        {
            throw new InvalidOperationException(
                "Entry scene '" + options.EntrySceneRelativePath + "' does not exist inside the project.");
        }

        string safeAppName = SanitizeFileName(options.AppName.Trim());
        string bundlePath = Path.Combine(options.OutputDirectory, safeAppName + ".app");
        if (Directory.Exists(bundlePath))
        {
            Directory.Delete(bundlePath, recursive: true);
        }

        string contentsPath = Path.Combine(bundlePath, "Contents");
        string macOsPath = Path.Combine(contentsPath, "MacOS");
        string resourcesPath = Path.Combine(contentsPath, "Resources");
        string gameAssetsPath = Path.Combine(resourcesPath, "game", "assets");
        string runtimePath = Path.Combine(resourcesPath, "runtime");
        Directory.CreateDirectory(macOsPath);
        Directory.CreateDirectory(gameAssetsPath);
        Directory.CreateDirectory(runtimePath);

        int copiedAssets = CopyVisibleFiles(assetsRoot, gameAssetsPath);
        int copiedRuntime = CopyRuntime(options.RuntimeBinaryDirectory ?? AppContext.BaseDirectory, runtimePath);

        string plist = BuildInfoPlist(options.AppName.Trim(), safeAppName, options.BundleIdentifier);
        File.WriteAllText(Path.Combine(contentsPath, "Info.plist"), plist);

        string launcherPath = Path.Combine(macOsPath, safeAppName);
        File.WriteAllText(launcherPath, BuildLauncherScript(options.EntrySceneRelativePath));
        MakeExecutable(launcherPath);

        return new MacOsExportResult(bundlePath, copiedAssets, copiedRuntime);
    }

    private static string SanitizeFileName(string appName)
    {
        var safe = new StringBuilder(appName.Length);
        foreach (char character in appName)
        {
            bool keep = char.IsLetterOrDigit(character) || character is ' ' or '-' or '_';
            safe.Append(keep ? character : '_');
        }

        string result = safe.ToString().Trim();
        return result.Length > 0 ? result : "Game";
    }

    private static string BuildInfoPlist(string displayName, string executableName, string bundleIdentifier)
    {
        return """
            <?xml version="1.0" encoding="UTF-8"?>
            <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
            <plist version="1.0">
            <dict>
                <key>CFBundleName</key>
                <string>NAME</string>
                <key>CFBundleDisplayName</key>
                <string>NAME</string>
                <key>CFBundleIdentifier</key>
                <string>IDENTIFIER</string>
                <key>CFBundleVersion</key>
                <string>1.0</string>
                <key>CFBundleShortVersionString</key>
                <string>1.0</string>
                <key>CFBundleExecutable</key>
                <string>EXECUTABLE</string>
                <key>CFBundlePackageType</key>
                <string>APPL</string>
                <key>LSMinimumSystemVersion</key>
                <string>13.0</string>
                <key>NSHighResolutionCapable</key>
                <true/>
            </dict>
            </plist>
            """
            .Replace("NAME", EscapeXml(displayName))
            .Replace("IDENTIFIER", EscapeXml(bundleIdentifier))
            .Replace("EXECUTABLE", EscapeXml(executableName));
    }

    private static string BuildLauncherScript(string entrySceneRelativePath)
    {
        // forward slashes inside the bundle; the scene path never leaves Resources/game
        string scenePath = entrySceneRelativePath.Replace('\\', '/');
        return """
            #!/bin/sh
            DIR="$(cd "$(dirname "$0")" && pwd)"
            export DOTNET_ROLL_FORWARD=Major
            strip_env() {
                env | sed -n "s/^\($1_[A-Za-z_0-9]*\)=.*/\1/p"
            }
            for VAR in $(strip_env ELECTRON) $(strip_env VSCODE); do unset "$VAR"; done
            RUNTIME="$DIR/../Resources/runtime"
            SCENE="$DIR/../Resources/game/SCENEPATH"
            if [ -x "$RUNTIME/LuauEngine.Editor" ]; then
                exec "$RUNTIME/LuauEngine.Editor" --standalone "$SCENE"
            else
                exec dotnet "$RUNTIME/LuauEngine.Editor.dll" --standalone "$SCENE"
            fi
            """.Replace("SCENEPATH", scenePath).TrimStart() + "\n";
    }

    private static int CopyVisibleFiles(string sourceRoot, string targetRoot)
    {
        int copied = 0;
        foreach (string sourceFile in Directory.EnumerateFiles(sourceRoot, "*", SearchOption.AllDirectories))
        {
            string fileName = Path.GetFileName(sourceFile);
            if (fileName.StartsWith('.') || fileName.EndsWith("~"))
            {
                continue;
            }

            bool insideHiddenFolder = Path.GetRelativePath(sourceRoot, sourceFile)
                .Split(Path.DirectorySeparatorChar)
                .Any(segment => segment.StartsWith('.'));
            if (insideHiddenFolder)
            {
                continue;
            }

            string relativePath = Path.GetRelativePath(sourceRoot, sourceFile);
            string targetFile = Path.Combine(targetRoot, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(targetFile)!);
            File.Copy(sourceFile, targetFile, overwrite: true);
            copied++;
        }

        return copied;
    }

    private static int CopyRuntime(string runtimeSource, string runtimeTarget)
    {
        if (!Directory.Exists(runtimeSource))
        {
            return 0;
        }

        int copied = 0;
        foreach (string sourceFile in Directory.EnumerateFiles(runtimeSource, "*", SearchOption.AllDirectories))
        {
            string fileName = Path.GetFileName(sourceFile);
            if (fileName.StartsWith('.') || fileName.EndsWith(".pdb", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string relativePath = Path.GetRelativePath(runtimeSource, sourceFile);
            string targetFile = Path.Combine(runtimeTarget, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(targetFile)!);
            File.Copy(sourceFile, targetFile, overwrite: true);
            copied++;
        }

        return copied;
    }

    private static void MakeExecutable(string path)
    {
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(
                path,
                UnixFileMode.UserRead
                    | UnixFileMode.UserWrite
                    | UnixFileMode.UserExecute
                    | UnixFileMode.GroupRead
                    | UnixFileMode.GroupExecute
                    | UnixFileMode.OtherRead
                    | UnixFileMode.OtherExecute);
        }
    }

    private static string EscapeXml(string text)
    {
        return text
            .Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;")
            .Replace("\"", "&quot;");
    }
}
