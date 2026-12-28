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
    public static async ValueTask<(IResourceContainer? node, IResource? resource)> FindAsync(this IResourceContainer node, IRequestTarget target, bool advance = true)
    {
        var current = target.Next(0);

        if (current is null)
        {
            return (node, null);
        }

        var depth = 0;

        var next = target.Next(depth + 1);

        while (next is not null)
        {
            var childNode = await node.TryGetNodeAsync(current.Value);

            if (childNode is null)
            {
                return (null, null);
            }

            node = childNode;
            current = next;
            next = target.Next(++depth + 1);
        }

        var resource = await node.TryGetResourceAsync(current.Value);

        if (resource is not null)
        {
            if (advance && depth > 0)
            {
                target.Advance(depth);
            }

            return (node, resource);
        }

        var foundNode = await node.TryGetNodeAsync(current.Value);

        if (foundNode is not null && advance && depth > 0)
        {
            target.Advance(depth);
        }

        return (foundNode, null);
    }

}
