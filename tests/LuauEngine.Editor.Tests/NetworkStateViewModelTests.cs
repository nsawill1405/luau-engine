using LuauEngine.Editor.Core.Models;
using LuauEngine.Editor.Core.ViewModels;
using LuauEngine.Scene;
using Xunit;

namespace LuauEngine.Editor.Tests;

public sealed class NetworkStateViewModelTests
{
    [Fact]
    public void NetworkStatusTextDefaultsToOffline()
    {
        var viewModel = new MainWindowViewModel(new FakeSceneFileDialog());

        Assert.Equal(NetworkSessionMode.Offline, viewModel.NetworkMode);
        Assert.Equal("Offline", viewModel.NetworkStatusText);
        Assert.False(viewModel.IsNetworkActive);
    }

    [Fact]
    public void NetworkStatusTextDescribesHostMode()
    {
        var viewModel = new MainWindowViewModel(new FakeSceneFileDialog());

        viewModel.NetworkMode = NetworkSessionMode.Host;
        viewModel.NetworkPlayerCount = 1;

        Assert.Equal("Hosting · 1 player", viewModel.NetworkStatusText);
        Assert.True(viewModel.IsNetworkActive);
    }

    [Fact]
    public void NetworkStatusTextDescribesClientModeWithAndWithoutPing()
    {
        var viewModel = new MainWindowViewModel(new FakeSceneFileDialog());
        viewModel.NetworkMode = NetworkSessionMode.Client;

        Assert.Equal("Client", viewModel.NetworkStatusText);

        viewModel.NetworkPingMs = 42;

        Assert.Equal("Client · 42 ms", viewModel.NetworkStatusText);
        Assert.True(viewModel.IsNetworkActive);
    }

    [Fact]
    public void NetworkInputsRaiseNetworkStatusTextPropertyChanged()
    {
        var viewModel = new MainWindowViewModel(new FakeSceneFileDialog());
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
        SceneNode node = CreateMeshNode("Player");

        Assert.False(node.HasOwner);
        Assert.Equal("Unassigned", node.OwnerText);

        node.OwnerPeerId = 7;

        Assert.True(node.HasOwner);
        Assert.Equal("Player 7", node.OwnerText);
        Assert.Equal("P7", node.OwnerBadgeText);
    }

    [Fact]
    public void DuplicateDoesNotCopyOwnerPeerId()
    {
        MainWindowViewModel viewModel = new(new FakeSceneFileDialog());
        SceneNode player = viewModel.RootNodes[0].Children[3];
        player.OwnerPeerId = 7;
        viewModel.SelectedNode = player;

        viewModel.DuplicateSelectionCommand.Execute(null);

        SceneNode clone = viewModel.SelectedNode!;
        Assert.Equal("Player Copy", clone.Name);
        Assert.Null(clone.OwnerPeerId);
        Assert.False(clone.HasOwner);
        Assert.Equal(7, player.OwnerPeerId);
    }

    [Fact]
    public void OwnerPeerIdIsNotWrittenToTheSceneDocument()
    {
        SceneNode node = CreateMeshNode("Player");

        node.OwnerPeerId = 7;

        string json = SceneSerializer.Serialize(CreateDocumentWith(node.RequireSceneObject()));
        Assert.DoesNotContain("owner", json, StringComparison.OrdinalIgnoreCase);
    }

    private static SceneNode CreateMeshNode(string name)
    {
        SceneObject sceneObject = new(SceneObjectId.New(), name);
        sceneObject.AddComponent(new TransformComponent());
        sceneObject.AddComponent(new MeshRendererComponent());
        return new SceneNode(sceneObject);
    }

    private static SceneDocument CreateDocumentWith(SceneObject sceneObject)
    {
        SceneDocument document = new();
        document.AddObject(sceneObject);
        return document;
    }
}
