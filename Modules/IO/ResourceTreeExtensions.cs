using GenHTTP.Api.Content.IO;
using GenHTTP.Api.Protocol;

namespace GenHTTP.Modules.IO;

public static class ResourceTreeExtensions
{

    /// <summary>
    /// Attempts to resolve the requested node and/or resource from
    /// the given container, according to the specified routing target.
    /// </summary>
    /// <remarks>
    /// If <paramref name="advance" /> is <c>true</c> and a node or resource is
    /// found, the target is advanced to its last segment. Otherwise the target
    /// is left as it is, so that other handlers can still route the request.
    /// </remarks>
    /// <param name="node">The node used to resolve the target</param>
    /// <param name="target">The target to be resolved</param>
    /// <param name="advance">Whether to advance the target if a node or resource is found</param>
    /// <returns>A tuple of the node and resource resolved from the container (or both null, if they could not be resolved)</returns>
    public static ValueTask<(IResourceContainer? node, IResource? resource)> FindAsync(this IResourceContainer node, IRequestTarget target, bool advance = true)
    {
        var current = target.Current;

        if (current is null)
        {
            return new((node, null));
        }

        var segment = current.Value;
        var cursor = 0;
        var depth = 0;

        while (target.TryPeekNext(ref cursor, out var next))
        {
            var childTask = node.TryGetNodeAsync(segment);

            if (!childTask.IsCompletedSuccessfully)
            {
                return FindSlowAsync(childTask, target, next, cursor, depth + 1, advance);
            }

            var childNode = childTask.Result;

            if (childNode is null)
            {
                return default;
            }

            node = childNode;
            segment = next;
            depth++;
        }

        var resourceTask = node.TryGetResourceAsync(segment);

        if (!resourceTask.IsCompletedSuccessfully)
        {
            return ResolveLeafSlowAsync(resourceTask, node, segment, target, depth, advance);
        }

        var resource = resourceTask.Result;

        if (resource is not null)
        {
            return new(Complete(node, resource, target, depth, advance));
        }

        var nodeTask = node.TryGetNodeAsync(segment);

        if (!nodeTask.IsCompletedSuccessfully)
        {
            return ResolveNodeSlowAsync(nodeTask, target, depth, advance);
        }

        return new(Complete(nodeTask.Result, null, target, depth, advance));
    }

    private static async ValueTask<(IResourceContainer? node, IResource? resource)> FindSlowAsync(
        ValueTask<IResourceNode?> pending, IRequestTarget target, PathSegment segment, int cursor, int depth, bool advance)
    {
        IResourceContainer? node = await pending;

        if (node is null)
        {
            return default;
        }

        while (target.TryPeekNext(ref cursor, out var next))
        {
            node = await node.TryGetNodeAsync(segment);

            if (node is null)
            {
                return default;
            }

            segment = next;
            depth++;
        }

        var resource = await node.TryGetResourceAsync(segment);

        if (resource is not null)
        {
            return Complete(node, resource, target, depth, advance);
        }

        return Complete(await node.TryGetNodeAsync(segment), null, target, depth, advance);
    }

    private static async ValueTask<(IResourceContainer? node, IResource? resource)> ResolveLeafSlowAsync(
        ValueTask<IResource?> pending, IResourceContainer node, PathSegment segment, IRequestTarget target, int depth, bool advance)
    {
        var resource = await pending;

        if (resource is not null)
        {
            return Complete(node, resource, target, depth, advance);
        }

        return Complete(await node.TryGetNodeAsync(segment), null, target, depth, advance);
    }

    private static async ValueTask<(IResourceContainer? node, IResource? resource)> ResolveNodeSlowAsync(
        ValueTask<IResourceNode?> pending, IRequestTarget target, int depth, bool advance)
        => Complete(await pending, null, target, depth, advance);

    private static (IResourceContainer? node, IResource? resource) Complete(
        IResourceContainer? node, IResource? resource, IRequestTarget target, int depth, bool advance)
    {
        if (node is not null && advance && depth > 0)
        {
            target.Advance(depth);
        }

        return (node, resource);
    }

}
