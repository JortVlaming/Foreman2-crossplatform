using Foreman.ProductionGraphView.Elements;
using System;
using System.Linq;

namespace Foreman {
    /// <summary>
    /// Verification actions for completed-node display (see DebugAutoShot / PORTING.md).
    /// "mark-completed" marks the first consumer node of the loaded graph as completed;
    /// "mark-completed-hidden" does the same with the hide-completed-nodes option on.
    /// </summary>
    internal static class CompletedNodesDebugActions {
        [System.Runtime.CompilerServices.ModuleInitializer]
        internal static void Register() {
            DebugAutoShot.Actions["mark-completed"] = main => MarkFirstConsumer(main, hide: false);
            DebugAutoShot.Actions["mark-completed-hidden"] = main => MarkFirstConsumer(main, hide: true);
        }

        private static void MarkFirstConsumer(MainForm main, bool hide) {
            var viewer = main.GraphViewer;
            viewer.HideCompletedNodes = hide;
            if (viewer.NodeElementDictionary.Values.OfType<ConsumerNodeElement>().FirstOrDefault() is not ConsumerNodeElement consumer) {
                Console.WriteLine("[debug] no consumer node in graph");
                return;
            }
            viewer.SetNodesCompleted([consumer], true);
            int completed = viewer.NodeElementDictionary.Keys.Count(viewer.IsNodeCompleted);
            Console.WriteLine($"[debug] marked node {consumer.ViewModel.Id}; effectively completed: {completed} of {viewer.NodeElementDictionary.Count} nodes (hide={hide})");
        }
    }
}
