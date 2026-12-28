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
    /// The target is not advanced, so that other handlers can still
    /// route the request if the container cannot serve it.
    /// </remarks>
    /// <param name="node">The node used to resolve the target</param>
    /// <param name="target">The target to be resolved</param>
    /// <returns>A tuple of the node and resource resolved from the container (or both null, if they could not be resolved)</returns>
    public static async ValueTask<(IResourceContainer? node, IResource? resource)> FindAsync(this IResourceContainer node, IRequestTarget target)
    {
        var current = target.Next(0);

        if (current is null)
        {
            return (node, null);
        }

        var offset = 1;

        var next = target.Next(offset);

        while (next is not null)
        {
            var childNode = await node.TryGetNodeAsync(current.Value);

            if (childNode is null)
            {
                return (null, null);
            }

            node = childNode;
            current = next;
            next = target.Next(++offset);
        }

        var resource = await node.TryGetResourceAsync(current.Value);

        if (resource is not null)
        {
            return (node, resource);
        }

        return (await node.TryGetNodeAsync(current.Value), null);
    }

}
