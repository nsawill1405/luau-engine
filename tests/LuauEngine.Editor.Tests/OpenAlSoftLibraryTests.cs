using LuauEngine.Audio;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class OpenAlSoftLibraryTests
{
    [Fact]
    public void ResolvePathFindsTheBundledNativeLibrary()
    {
        string path = OpenAlSoftLibrary.ResolvePath();

        Assert.True(File.Exists(path), "The resolved OpenAL Soft library does not exist: " + path);
        Assert.True(Path.IsPathFullyQualified(path));
    }
}
