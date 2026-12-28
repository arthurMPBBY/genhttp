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
    /// If a node or resource is found, the target is advanced to its last
    /// segment. Otherwise the target is left as it is, so that other handlers
    /// can still route the request.
    /// </remarks>
    /// <param name="node">The node used to resolve the target</param>
    /// <param name="target">The target to be resolved</param>
    /// <returns>A tuple of the node and resource resolved from the container (or both null, if they could not be resolved)</returns>
    public static async ValueTask<(IResourceContainer? node, IResource? resource)> FindAsync(this IResourceContainer node, IRequestTarget target)
    {
        var (found, resource, depth) = await ResolveAsync(node, target);

        if (found is not null)
        {
            target.Advance(depth);
        }

        return (found, resource);
    }

    /// <summary>
    /// Resolves the same node and/or resource as <see cref="FindAsync" />,
    /// but never advances the target.
    /// </summary>
    /// <remarks>
    /// To be used by handlers that might still pass on the request after
    /// a node has been found, e.g. because it does not contain an index file.
    /// </remarks>
    /// <param name="node">The node used to resolve the target</param>
    /// <param name="target">The target to be resolved</param>
    /// <returns>A tuple of the node and resource resolved from the container (or both null, if they could not be resolved)</returns>
    public static async ValueTask<(IResourceContainer? node, IResource? resource)> PeekAsync(this IResourceContainer node, IRequestTarget target)
    {
        var (found, resource, _) = await ResolveAsync(node, target);

        return (found, resource);
    }

    private static async ValueTask<(IResourceContainer? node, IResource? resource, int depth)> ResolveAsync(IResourceContainer node, IRequestTarget target)
    {
        var current = target.Next(0);

        if (current is null)
        {
            return (node, null, 0);
        }

        var depth = 0;

        var next = target.Next(depth + 1);

        while (next is not null)
        {
            var childNode = await node.TryGetNodeAsync(current.Value);

            if (childNode is null)
            {
                return (null, null, depth);
            }

            node = childNode;
            current = next;
            next = target.Next(++depth + 1);
        }

        var resource = await node.TryGetResourceAsync(current.Value);

        if (resource is not null)
        {
            return (node, resource, depth);
        }

        return (await node.TryGetNodeAsync(current.Value), null, depth);
    }

}
