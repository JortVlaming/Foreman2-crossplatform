using System.Collections.Generic;
using System.Linq;

namespace Foreman.Graph {
    /// <summary>
    /// Works out which nodes count as "done" for the completed-node display.
    /// A node is effectively completed when the user marked it, or when it has at least one output link and every
    /// output link goes into an effectively completed node (i.e. it only exists to feed finished production).
    /// This propagates upstream until it reaches nodes that also feed something unfinished (or the raw sources).
    /// </summary>
    public static class NodeCompletion {
        public static HashSet<NodeId> ComputeEffectivelyCompleted(IGraphViewModel view) {
            var completed = new HashSet<NodeId>();
            var queue = new Queue<INodeViewModel>();

            foreach (INodeViewModel node in view.Nodes) {
                if (node.Completed && completed.Add(node.Id))
                    queue.Enqueue(node);
            }

            // Least fixpoint: each node is enqueued at most once, so cycles terminate and stay un-completed
            // unless something outside the cycle settles them.
            while (queue.Count > 0) {
                INodeViewModel node = queue.Dequeue();
                foreach (INodeLinkViewModel inputLink in node.InputLinks) {
                    if (completed.Contains(inputLink.SupplierId))
                        continue;
                    if (!view.TryGetNode(inputLink.SupplierId, out INodeViewModel? supplier) || supplier is null)
                        continue;
                    if (supplier.OutputLinks.Count > 0 && supplier.OutputLinks.All(l => completed.Contains(l.ConsumerId))) {
                        completed.Add(supplier.Id);
                        queue.Enqueue(supplier);
                    }
                }
            }

            return completed;
        }
    }
}
