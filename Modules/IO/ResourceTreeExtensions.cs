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

        if (target.IsLast)
        {
            return ResolveLeaf(node, current.Value, target, 0, advance);
        }

        var firstNodeTask = node.TryGetNodeAsync(current.Value);

        if (!firstNodeTask.IsCompletedSuccessfully)
        {
            return ContinueNodeAsync(firstNodeTask, target, default, hasSegment: false, cursor: 0, depth: 0, advance);
        }

        var childNode = firstNodeTask.Result;

        if (childNode is null)
        {
            return default;
        }

        node = childNode;

        var cursor = 0;

        if (!target.TryPeekNext(ref cursor, out var segment))
        {
            return new((node, null));
        }

        var depth = 1;

        while (target.TryPeekNext(ref cursor, out var next))
        {
            var childTask = node.TryGetNodeAsync(segment);

            if (!childTask.IsCompletedSuccessfully)
            {
                return ContinueNodeAsync(childTask, target, next, hasSegment: true, cursor, depth + 1, advance);
            }

            childNode = childTask.Result;

            if (childNode is null)
            {
                return default;
            }

            node = childNode;
            segment = next;
            depth++;
        }

        return ResolveLeaf(node, segment, target, depth, advance);
    }

    private static ValueTask<(IResourceContainer? node, IResource? resource)> ResolveLeaf(IResourceContainer node, PathSegment segment, IRequestTarget target, int depth, bool advance)
    {
        var resourceTask = node.TryGetResourceAsync(segment);

        if (!resourceTask.IsCompletedSuccessfully)
        {
            return ContinueResourceAsync(resourceTask, node, segment, target, depth, advance);
        }

        var resource = resourceTask.Result;

        if (resource is not null)
        {
            if (advance && depth > 0)
            {
                target.Advance(depth);
            }

            return new((node, resource));
        }

        var nodeTask = node.TryGetNodeAsync(segment);

        if (!nodeTask.IsCompletedSuccessfully)
        {
            return ContinueFinalNodeAsync(nodeTask, target, depth, advance);
        }

        var foundNode = nodeTask.Result;

        if (foundNode is not null && advance && depth > 0)
        {
            target.Advance(depth);
        }

        return new((foundNode, null));
    }

    private static async ValueTask<(IResourceContainer? node, IResource? resource)> ContinueNodeAsync(ValueTask<IResourceNode?> pending, IRequestTarget target, PathSegment segment, bool hasSegment, int cursor, int depth, bool advance)
    {
        var childNode = await pending;

        if (childNode is null)
        {
            return (null, null);
        }

        IResourceContainer node = childNode;

        if (!hasSegment)
        {
            if (!target.TryPeekNext(ref cursor, out segment))
            {
                return (node, null);
            }

            depth++;
        }

        while (target.TryPeekNext(ref cursor, out var next))
        {
            childNode = await node.TryGetNodeAsync(segment);

            if (childNode is null)
            {
                return (null, null);
            }

            node = childNode;
            segment = next;
            depth++;
        }

        var resource = await node.TryGetResourceAsync(segment);

        if (resource is not null)
        {
            if (advance && depth > 0)
            {
                target.Advance(depth);
            }

            return (node, resource);
        }

        var foundNode = await node.TryGetNodeAsync(segment);

        if (foundNode is not null && advance && depth > 0)
        {
            target.Advance(depth);
        }

        return (foundNode, null);
    }

    private static async ValueTask<(IResourceContainer? node, IResource? resource)> ContinueResourceAsync(ValueTask<IResource?> pending, IResourceContainer node, PathSegment segment, IRequestTarget target, int depth, bool advance)
    {
        var resource = await pending;

        if (resource is not null)
        {
            if (advance && depth > 0)
            {
                target.Advance(depth);
            }

            return (node, resource);
        }

        var foundNode = await node.TryGetNodeAsync(segment);

        if (foundNode is not null && advance && depth > 0)
        {
            target.Advance(depth);
        }

        return (foundNode, null);
    }

    private static async ValueTask<(IResourceContainer? node, IResource? resource)> ContinueFinalNodeAsync(ValueTask<IResourceNode?> pending, IRequestTarget target, int depth, bool advance)
    {
        var foundNode = await pending;

        if (foundNode is not null && advance && depth > 0)
        {
            target.Advance(depth);
        }

        return (foundNode, null);
    }

}
