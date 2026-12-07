using System.Collections.Generic;
using System.Linq;

namespace Foreman.Graph {
    /// <summary>
    /// Works out which nodes count as "done" for the completed-node display.
    /// A node is effectively completed when the user marked it, or when it has at least one output link and every
    /// output link goes into an effectively completed node (i.e. it only exists to feed finished production).
    /// This propagates upstream until it reaches nodes that also feed something unfinished (or the raw sources).
    ///
    /// Loops (a node feeding its own input, or byproducts fed back upstream) are handled by computing the
    /// greatest fixpoint: start from every node upstream of a marked node and repeatedly drop nodes that feed
    /// something outside the set. A loop whose outputs only end up in completed production therefore stays completed.
    /// </summary>
    public static class NodeCompletion {
        public static HashSet<NodeId> ComputeEffectivelyCompleted(IGraphViewModel view) {
            var marked = new HashSet<NodeId>(view.Nodes.Where(n => n.Completed).Select(n => n.Id));
            if (marked.Count == 0)
                return [];

            // candidates: marked nodes and everything upstream of them
            var candidates = new HashSet<NodeId>(marked);
            var queue = new Queue<NodeId>(marked);
            while (queue.Count > 0) {
                if (!view.TryGetNode(queue.Dequeue(), out INodeViewModel? node) || node is null)
                    continue;
                foreach (INodeLinkViewModel link in node.InputLinks)
                    if (candidates.Add(link.SupplierId))
                        queue.Enqueue(link.SupplierId);
            }

            // prune: a non-marked candidate must have outputs, all of them going to candidates. Removing a node can
            // invalidate its suppliers, so re-check those (worklist; each removal is final, so this terminates).
            var check = new Queue<NodeId>(candidates.Where(id => !marked.Contains(id)));
            while (check.Count > 0) {
                NodeId id = check.Dequeue();
                if (!candidates.Contains(id))
                    continue;
                if (!view.TryGetNode(id, out INodeViewModel? node) || node is null) {
                    candidates.Remove(id);
                    continue;
                }
                if (node.OutputLinks.Count > 0 && node.OutputLinks.All(l => candidates.Contains(l.ConsumerId)))
                    continue;
                candidates.Remove(id);
                foreach (INodeLinkViewModel link in node.InputLinks)
                    if (candidates.Contains(link.SupplierId) && !marked.Contains(link.SupplierId))
                        check.Enqueue(link.SupplierId);
            }

            return candidates;
        }
    }
}
