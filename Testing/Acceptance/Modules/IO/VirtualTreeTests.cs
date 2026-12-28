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
    
}
