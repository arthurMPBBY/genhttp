using System.Threading.Tasks.Sources;

using BenchmarkDotNet.Attributes;

using GenHTTP.Api.Content.IO;
using GenHTTP.Api.Protocol;
using GenHTTP.Engine.Shared.Types;
using GenHTTP.Modules.IO;

namespace GenHTTP.Benchmarks.Benchmarks.IO;

[MemoryDiagnoser]
public class ResourceTreeFindBenchmark
{
    private static readonly ByteString RootPath = new("/");
    private static readonly ByteString SingleFilePath = new("/file.txt");
    private static readonly ByteString ShallowFilePath = new("/one/file.txt");
    private static readonly ByteString DeepFilePath = new("/one/two/three/four/file.txt");
    private static readonly ByteString DeepFolderPath = new("/one/two/three/four/");
    private static readonly ByteString MissFirstPath = new("/missing/two/three/four/file.txt");
    private static readonly ByteString MissLeafPath = new("/one/two/three/four/missing.txt");

    private IResourceTree _tree = default!;
    private IResourceContainer _asyncTree = default!;
    private RequestTarget _target = default!;
    private Gate _gate = default!;

    [GlobalSetup]
    public void Setup()
    {
        var leaf = Resource.FromString("Content").Name("file.txt").Build();

        var four = VirtualTree.Create()
                              .Add("file.txt", leaf);

        var three = VirtualTree.Create()
                               .Add("four", four);

        var two = VirtualTree.Create()
                             .Add("three", three);

        var one = VirtualTree.Create()
                             .Add("file.txt", leaf)
                             .Add("two", two);

        _tree = VirtualTree.Create()
                           .Add("file.txt", leaf)
                           .Add("one", one)
                           .Build();

        _gate = new Gate();
        _asyncTree = BuildAsyncTree(_tree, _gate);
        _target = new RequestTarget();
    }

    private static AsyncNode BuildAsyncTree(IResourceContainer container, Gate gate)
    {
        var nodes = new Dictionary<PathSegment, IResourceNode>();

        foreach (var child in container.GetNodes().Result)
        {
            nodes.Add(new PathSegment(child.Name), BuildAsyncTree(child, gate));
        }

        var resources = new Dictionary<PathSegment, IResource>();

        foreach (var resource in container.GetResources().Result)
        {
            resources.Add(new PathSegment(resource.Name!), resource);
        }

        return new AsyncNode(nodes, resources, gate);
    }

    [Benchmark]
    public ValueTask<(IResourceContainer?, IResource?)> Root()
    {
        _target.Apply(RootPath);
        return _tree.FindAsync(_target);
    }

    [Benchmark]
    public ValueTask<(IResourceContainer?, IResource?)> SingleFile_Advance()
    {
        _target.Apply(SingleFilePath);
        return _tree.FindAsync(_target, advance: true);
    }

    [Benchmark]
    public ValueTask<(IResourceContainer?, IResource?)> ShallowFile_NoAdvance()
    {
        _target.Apply(ShallowFilePath);
        return _tree.FindAsync(_target, advance: false);
    }

    [Benchmark]
    public ValueTask<(IResourceContainer?, IResource?)> DeepFile_Advance()
    {
        _target.Apply(DeepFilePath);
        return _tree.FindAsync(_target, advance: true);
    }

    [Benchmark]
    public ValueTask<(IResourceContainer?, IResource?)> DeepFile_NoAdvance()
    {
        _target.Apply(DeepFilePath);
        return _tree.FindAsync(_target, advance: false);
    }

    [Benchmark]
    public ValueTask<(IResourceContainer?, IResource?)> DeepFolder_Advance()
    {
        _target.Apply(DeepFolderPath);
        return _tree.FindAsync(_target, advance: true);
    }

    [Benchmark]
    public ValueTask<(IResourceContainer?, IResource?)> MissFirstSegment()
    {
        _target.Apply(MissFirstPath);
        return _tree.FindAsync(_target, advance: false);
    }

    [Benchmark]
    public ValueTask<(IResourceContainer?, IResource?)> MissLeaf()
    {
        _target.Apply(MissLeafPath);
        return _tree.FindAsync(_target, advance: false);
    }

    [Benchmark]
    public async ValueTask<(IResourceContainer?, IResource?)> DeepFile_AsyncContainer()
    {
        _target.Apply(DeepFilePath);

        var pending = _asyncTree.FindAsync(_target, advance: true);

        while (!pending.IsCompleted)
        {
            _gate.Open();
        }

        return await pending;
    }

    private sealed class AsyncNode(Dictionary<PathSegment, IResourceNode> nodes, Dictionary<PathSegment, IResource> resources, Gate gate) : IResourceNode
    {

        public string Name => string.Empty;

        public IResourceContainer Parent => this;

        public DateTime? Modified => null;

        public ValueTask<IReadOnlyCollection<IResourceNode>> GetNodes() => new(nodes.Values);

        public ValueTask<IReadOnlyCollection<IResource>> GetResources() => new(resources.Values);

        public async ValueTask<IResourceNode?> TryGetNodeAsync(PathSegment segment)
        {
            await gate.WaitAsync();

            return nodes.GetValueOrDefault(segment);
        }

        public async ValueTask<IResource?> TryGetResourceAsync(PathSegment segment)
        {
            await gate.WaitAsync();

            return resources.GetValueOrDefault(segment);
        }

    }

    private sealed class Gate : IValueTaskSource
    {
        private ManualResetValueTaskSourceCore<bool> _core;

        public ValueTask WaitAsync() => new(this, _core.Version);

        public void Open() => _core.SetResult(true);

        public void GetResult(short token)
        {
            _core.GetResult(token);
            _core.Reset();
        }

        public ValueTaskSourceStatus GetStatus(short token) => _core.GetStatus(token);

        public void OnCompleted(Action<object?> continuation, object? state, short token, ValueTaskSourceOnCompletedFlags flags)
            => _core.OnCompleted(continuation, state, token, flags);

    }

}
