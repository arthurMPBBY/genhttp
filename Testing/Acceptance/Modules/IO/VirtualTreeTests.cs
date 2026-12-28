using System.Net;
using GenHTTP.Api.Content.IO;
using GenHTTP.Api.Infrastructure;
using GenHTTP.Api.Protocol;

using GenHTTP.Engine.Shared.Types;

using GenHTTP.Modules.DirectoryBrowsing;
using GenHTTP.Modules.IO;

namespace GenHTTP.Testing.Acceptance.Modules.IO;

[TestClass]
public sealed class VirtualTreeTests
{

    [TestMethod]
    public async Task TestNestedTree()
    {
        var tree = ResourceTree.FromAssembly("Resources");

        var virt = VirtualTree.Create()
                              .Add("r", tree)
                              .Build();

        var (node, file) = await virt.FindAsync(GetTarget("/r/File.txt"));

        Assert.IsNotNull(node);
        Assert.IsNotNull(file);

        Assert.AreEqual(virt, (node as IResourceNode)?.Parent);

        Assert.IsNotNull(virt.Modified);
    }

    [TestMethod]
    public async Task TestResource()
    {
        var virt = VirtualTree.Create()
                              .Add("res.txt", Resource.FromString("Blubb"))
                              .Build();

        var (node, file) = await virt.FindAsync(GetTarget("/res.txt"));

        Assert.IsNotNull(node);
        Assert.IsNotNull(file);
    }

    [TestMethod]
    public async Task TestFindAdvancesOnMatch()
    {
        var tree = CreateNestedTree();

        var file = GetTarget("/one/two/file.txt");

        var (_, resource) = await tree.FindAsync(file);

        Assert.IsNotNull(resource);
        Assert.AreEqual("file.txt", file.Current?.ToString());

        var folder = GetTarget("/one/two/");

        var (node, _) = await tree.FindAsync(folder);

        Assert.IsNotNull(node);
        Assert.AreEqual("two", folder.Current?.ToString());
    }

    [TestMethod]
    public async Task TestFindKeepsTargetIfNotFound()
    {
        var target = GetTarget("/one/two/other.txt");

        var (node, resource) = await CreateNestedTree().FindAsync(target);

        Assert.IsNull(node);
        Assert.IsNull(resource);

        Assert.AreEqual("one", target.Current?.ToString());
    }

    [TestMethod]
    public async Task TestFindWithoutAdvanceKeepsTarget()
    {
        var tree = CreateNestedTree();

        var file = GetTarget("/one/two/file.txt");

        var (fileNode, resource) = await tree.FindAsync(file, advance: false);

        Assert.IsNotNull(fileNode);
        Assert.IsNotNull(resource);
        Assert.AreEqual("one", file.Current?.ToString());

        var folder = GetTarget("/one/two/");

        var (node, _) = await tree.FindAsync(folder, advance: false);

        Assert.IsNotNull(node);
        Assert.AreEqual("one", folder.Current?.ToString());
    }

    [TestMethod]
    public async Task TestFindAsyncContainer()
    {
        var tree = new AsyncResourceContainer(CreateNestedTree());

        var file = GetTarget("/one/two/file.txt");

        var (fileNode, resource) = await tree.FindAsync(file);

        Assert.IsNotNull(fileNode);
        Assert.IsNotNull(resource);
        Assert.AreEqual("file.txt", file.Current?.ToString());

        var folder = GetTarget("/one/two/");

        var (node, folderRes) = await tree.FindAsync(folder);

        Assert.IsNotNull(node);
        Assert.IsNull(folderRes);
        Assert.AreEqual("two", folder.Current?.ToString());

        var singleFile = GetTarget("/file.txt");

        var (singleNode, singleResource) = await new AsyncResourceContainer(VirtualTree.Create().Add("file.txt", Resource.FromString("x")).Build()).FindAsync(singleFile);

        Assert.IsNotNull(singleNode);
        Assert.IsNotNull(singleResource);

        var singleFolder = GetTarget("/one/");

        var (foundSingleFolder, _) = await tree.FindAsync(singleFolder);

        Assert.IsNotNull(foundSingleFolder);

        var missMid = GetTarget("/one/missing/file.txt");

        var (missMidNode, missMidRes) = await tree.FindAsync(missMid);

        Assert.IsNull(missMidNode);
        Assert.IsNull(missMidRes);
        Assert.AreEqual("one", missMid.Current?.ToString());

        var missFirst = GetTarget("/missing/two/file.txt");

        var (missFirstNode, _) = await tree.FindAsync(missFirst);

        Assert.IsNull(missFirstNode);
        Assert.AreEqual("missing", missFirst.Current?.ToString());
    }

    [TestMethod]
    public async Task TestFindWithDefaultTryPeekNextFallback()
    {
        var tree = CreateNestedTree();

        var target = new DelegatingTarget(GetTarget("/one/two/file.txt"));

        var (node, resource) = await tree.FindAsync(target);

        Assert.IsNotNull(node);
        Assert.IsNotNull(resource);
        Assert.AreEqual("file.txt", target.Current?.ToString());
    }

    [TestMethod]
    public void TestRequestTargetAdvanceMultiSegment()
    {
        var target = GetTarget("/one/two/three/four");

        target.Advance(0);
        Assert.AreEqual("one", target.Current?.ToString());

        target.Advance(2);
        Assert.AreEqual("three", target.Current?.ToString());

        target.Advance(5);
        Assert.IsNull(target.Current);

        var trailing = GetTarget("/one/two/");

        trailing.Advance(2);
        Assert.IsNull(trailing.Current);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestUsage(ServerEngine engine)
    {
        var tree = ResourceTree.FromAssembly("Resources");

        var virt = VirtualTree.Create()
                              .Add("r", tree)
                              .Add("res.txt", Resource.FromString("Blubb"));

        var handler = Listing.From(virt);

        await using var host = await TestHost.RunAsync(handler, engine: engine);

        using var response = await host.GetResponseAsync();

        await response.AssertStatusAsync(HttpStatusCode.OK);
    }

    private static IResourceTree CreateNestedTree()
    {
        var two = VirtualTree.Create().Add("file.txt", Resource.FromString("Content"));

        return VirtualTree.Create()
                          .Add("one", VirtualTree.Create().Add("two", two))
                          .Build();
    }

    private static IRequestTarget GetTarget(string path)
    {
        var target = new RequestTarget();
        target.Apply(new(path));

        return target;
    }

    private sealed class AsyncResourceContainer(IResourceContainer inner) : IResourceContainer
    {

        public DateTime? Modified => inner.Modified;

        public ValueTask<IReadOnlyCollection<IResourceNode>> GetNodes() => inner.GetNodes();

        public ValueTask<IReadOnlyCollection<IResource>> GetResources() => inner.GetResources();

        public async ValueTask<IResourceNode?> TryGetNodeAsync(PathSegment segment)
        {
            await Task.Yield();

            var node = await inner.TryGetNodeAsync(segment);

            return node is not null ? new AsyncResourceNode(node) : null;
        }

        public async ValueTask<IResource?> TryGetResourceAsync(PathSegment segment)
        {
            await Task.Yield();

            return await inner.TryGetResourceAsync(segment);
        }

    }

    private sealed class AsyncResourceNode(IResourceNode inner) : IResourceNode
    {

        public string Name => inner.Name;

        public IResourceContainer Parent => inner.Parent;

        public DateTime? Modified => inner.Modified;

        public ValueTask<IReadOnlyCollection<IResourceNode>> GetNodes() => inner.GetNodes();

        public ValueTask<IReadOnlyCollection<IResource>> GetResources() => inner.GetResources();

        public async ValueTask<IResourceNode?> TryGetNodeAsync(PathSegment segment)
        {
            await Task.Yield();

            var node = await inner.TryGetNodeAsync(segment);

            return node is not null ? new AsyncResourceNode(node) : null;
        }

        public async ValueTask<IResource?> TryGetResourceAsync(PathSegment segment)
        {
            await Task.Yield();

            return await inner.TryGetResourceAsync(segment);
        }

    }

    private sealed class DelegatingTarget(IRequestTarget inner) : IRequestTarget
    {

        public PathSegment? Current => inner.Current;

        public bool IsLast => inner.IsLast;

        public bool HasTrailingSlash => inner.HasTrailingSlash;

        public void Advance(int segments = 1) => inner.Advance(segments);

        public PathSegment? Next(int offset) => inner.Next(offset);

        public IRequestTarget CopyAndAppend(ReadOnlyMemory<byte> suffix) => inner.CopyAndAppend(suffix);

        public string AsString(bool decode = true, bool remainingOnly = false) => inner.AsString(decode, remainingOnly);

    }

}
