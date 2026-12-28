using System.Net;
using GenHTTP.Api.Infrastructure;
using GenHTTP.Modules.Files;
using GenHTTP.Modules.IO;
using GenHTTP.Modules.Layouting;
using GenHTTP.Testing.Acceptance.Utilities;

namespace GenHTTP.Testing.Acceptance.Modules.Files;

[TestClass]
public sealed class AssetsTreeTests
{

    [TestMethod]
    [MultiEngineTest]
    public async Task TestFileDownload(ServerEngine engine)
    {
        await using var runner = await TestHost.RunAsync(Assets.From(ResourceTree.FromAssembly()), engine: engine);

        using var response = await runner.GetResponseAsync("/Resources/File.txt");

        await response.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("This is text!", await response.GetContentAsync());
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestSubdirectoryFileDownload(ServerEngine engine)
    {
        await using var runner = await TestHost.RunAsync(Assets.From(ResourceTree.FromAssembly()), engine: engine);

        using var response = await runner.GetResponseAsync("/Resources/Subdirectory/AnotherFile.txt");

        await response.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("This is another text!", await response.GetContentAsync());
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestNoFileDownload(ServerEngine engine)
    {
        await using var runner = await TestHost.RunAsync(Assets.From(ResourceTree.FromAssembly()), engine: engine);

        using var response = await runner.GetResponseAsync("/Resources/nah.txt");

        await response.AssertStatusAsync(HttpStatusCode.NotFound);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestNoSubdirectoryFileDownload(ServerEngine engine)
    {
        await using var runner = await TestHost.RunAsync(Assets.From(ResourceTree.FromAssembly()), engine: engine);

        using var response = await runner.GetResponseAsync("/Resources/nah/File.txt");

        await response.AssertStatusAsync(HttpStatusCode.NotFound);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestRootDownload(ServerEngine engine)
    {
        await using var runner = await TestHost.RunAsync(Assets.From(ResourceTree.FromAssembly("Resources")), engine: engine);

        using var response = await runner.GetResponseAsync("/File.txt");

        await response.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("This is text!", await response.GetContentAsync());
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestDirectory(ServerEngine engine)
    {
        await using var runner = await TestHost.RunAsync(Assets.From(ResourceTree.FromAssembly()), engine: engine);

        using var response = await runner.GetResponseAsync("/Resources/nah/");

        await response.AssertStatusAsync(HttpStatusCode.NotFound);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestNonExistingDirectory(ServerEngine engine)
    {
        await using var runner = await TestHost.RunAsync(Assets.From(ResourceTree.FromAssembly()), engine: engine);

        using var response = await runner.GetResponseAsync("/Resources/nah/");

        await response.AssertStatusAsync(HttpStatusCode.NotFound);
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestTreesWithSameFolder(ServerEngine engine)
    {
        var first = VirtualTree.Create()
                               .Add("assets", VirtualTree.Create().Add("a.js", Resource.FromString("A")));

        var second = VirtualTree.Create()
                                .Add("assets", VirtualTree.Create().Add("b.js", Resource.FromString("B")));

        var layout = Layout.Create()
                           .Add(Assets.From(first))
                           .Add(Assets.From(second));

        await using var runner = await TestHost.RunAsync(layout, engine: engine);

        using var firstResponse = await runner.GetResponseAsync("/assets/a.js");

        await firstResponse.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("A", await firstResponse.GetContentAsync());

        using var secondResponse = await runner.GetResponseAsync("/assets/b.js");

        await secondResponse.AssertStatusAsync(HttpStatusCode.OK);
        Assert.AreEqual("B", await secondResponse.GetContentAsync());
    }

    [TestMethod]
    [MultiEngineTest]
    public async Task TestLargeFileDownload(ServerEngine engine)
    {
        var directory = Directory.CreateTempSubdirectory();

        var content = new byte[1024 * 1024];
        new Random(42).NextBytes(content);

        await File.WriteAllBytesAsync(Path.Combine(directory.FullName, "large.bin"), content);

        await using var runner = await TestHost.RunAsync(Assets.From(ResourceTree.FromDirectory(directory)), engine: engine);

        using var response = await runner.GetResponseAsync("/large.bin");

        await response.AssertStatusAsync(HttpStatusCode.OK);
        CollectionAssert.AreEqual(content, await response.Content.ReadAsByteArrayAsync());
    }

    [TestMethod]
    public void TestChaining() => Chain.Works(Assets.From(ResourceTree.FromDirectory("./")));

}
