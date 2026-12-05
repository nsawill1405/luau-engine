using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class NetworkStateViewModelTests
{
    [Fact]
    public void NetworkStatusTextDefaultsToOffline()
    {
        var viewModel = new MainWindowViewModel();

        Assert.Equal(NetworkSessionMode.Offline, viewModel.NetworkMode);
        Assert.Equal("Offline", viewModel.NetworkStatusText);
        Assert.False(viewModel.IsNetworkActive);
    }

    [Fact]
    public void NetworkStatusTextDescribesHostMode()
    {
        var viewModel = new MainWindowViewModel();

        viewModel.NetworkMode = NetworkSessionMode.Host;

        Assert.Equal("Hosting", viewModel.NetworkStatusText);
        Assert.True(viewModel.IsNetworkActive);
    }

    [Fact]
    public void NetworkStatusTextDescribesClientModeWithAndWithoutPing()
    {
        var viewModel = new MainWindowViewModel();
        viewModel.NetworkMode = NetworkSessionMode.Client;

        Assert.Equal("Client", viewModel.NetworkStatusText);

        viewModel.NetworkPingMs = 42;

        Assert.Equal("Client · 42 ms", viewModel.NetworkStatusText);
        Assert.True(viewModel.IsNetworkActive);
    }

    [Fact]
    public void NetworkInputsRaiseNetworkStatusTextPropertyChanged()
    {
        var viewModel = new MainWindowViewModel();
        var changedProperties = new List<string>();
        viewModel.PropertyChanged += (_, args) => changedProperties.Add(args.PropertyName ?? string.Empty);

        viewModel.NetworkMode = NetworkSessionMode.Client;
        viewModel.NetworkPingMs = 42;

        Assert.Equal(2, changedProperties.Count(property => property == nameof(MainWindowViewModel.NetworkStatusText)));
        Assert.Contains(nameof(MainWindowViewModel.IsNetworkActive), changedProperties);
    }

    [Fact]
    public void SceneNodeOwnerTextReflectsOwnerPeerId()
    {
        var node = new SceneNode("Player", SceneNodeKind.Mesh);

        Assert.False(node.HasOwner);
        Assert.Equal("Unassigned", node.OwnerText);

        node.OwnerPeerId = 7;

        Assert.True(node.HasOwner);
        Assert.Equal("Player 7", node.OwnerText);
        Assert.Equal("P7", node.OwnerBadgeText);
    }

    [Fact]
    public void CloneDoesNotCopyOwnerPeerId()
    {
        var node = new SceneNode("Player", SceneNodeKind.Mesh);
        node.OwnerPeerId = 7;

        var clone = node.Clone("Player Copy");

        Assert.Null(clone.OwnerPeerId);
        Assert.False(clone.HasOwner);
    }
}
