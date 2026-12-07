using Foreman;
using Foreman.Graph;
using Foreman.Models;
using Foreman.Serialization;
using ForemanTest.support;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.ComponentModel;
using System.Drawing;
using System.Linq;
using System.Text.Json;

namespace ForemanTest.Graph {
    [TestClass]
    public class NodeCompletionTests : ForemanTestBase {
        private static (ProductionGraphSession session, GraphSessionTestHelper.TestContext ctx) NewSession() {
            var ctx = GraphSessionTestHelper.CreateContext();
            return (GraphSessionTestHelper.AttachSession(ctx.NewGraph()), ctx);
        }

        [TestMethod]
        public void MarkedConsumer_PropagatesUpTheWholeChain() {
            var (session, ctx) = NewSession();
            ItemQualityPair iron = ctx.Item("iron");
            NodeId s = session.Editor.CreateSupplierNode(iron, new Point(0, 0));
            NodeId p = session.Editor.CreatePassthroughNode(iron, new Point(0, 100));
            NodeId c = session.Editor.CreateConsumerNode(iron, new Point(0, 200));
            session.Editor.CreateLink(s, p, iron);
            session.Editor.CreateLink(p, c, iron);

            Assert.IsEmpty(NodeCompletion.ComputeEffectivelyCompleted(session.View));

            session.Editor.SetCompleted(c, true);
            var done = NodeCompletion.ComputeEffectivelyCompleted(session.View);
            CollectionAssert.AreEquivalent(new[] { s, p, c }, done.ToArray());

            session.Editor.SetCompleted(c, false);
            Assert.IsEmpty(NodeCompletion.ComputeEffectivelyCompleted(session.View));
        }

        [TestMethod]
        public void SupplierFeedingAnUnfinishedNode_IsNotCompleted() {
            var (session, ctx) = NewSession();
            ItemQualityPair iron = ctx.Item("iron");
            NodeId s = session.Editor.CreateSupplierNode(iron, new Point(0, 0));
            NodeId c1 = session.Editor.CreateConsumerNode(iron, new Point(-100, 100));
            NodeId c2 = session.Editor.CreateConsumerNode(iron, new Point(100, 100));
            session.Editor.CreateLink(s, c1, iron);
            session.Editor.CreateLink(s, c2, iron);

            session.Editor.SetCompleted(c1, true);
            CollectionAssert.AreEquivalent(new[] { c1 }, NodeCompletion.ComputeEffectivelyCompleted(session.View).ToArray());

            session.Editor.SetCompleted(c2, true);
            CollectionAssert.AreEquivalent(new[] { s, c1, c2 }, NodeCompletion.ComputeEffectivelyCompleted(session.View).ToArray());
        }

        [TestMethod]
        public void MarkedMiddleNode_DoesNotPropagateDownstream() {
            var (session, ctx) = NewSession();
            ItemQualityPair iron = ctx.Item("iron");
            NodeId s = session.Editor.CreateSupplierNode(iron, new Point(0, 0));
            NodeId p = session.Editor.CreatePassthroughNode(iron, new Point(0, 100));
            NodeId c = session.Editor.CreateConsumerNode(iron, new Point(0, 200));
            session.Editor.CreateLink(s, p, iron);
            session.Editor.CreateLink(p, c, iron);

            session.Editor.SetCompleted(p, true);
            CollectionAssert.AreEquivalent(new[] { s, p }, NodeCompletion.ComputeEffectivelyCompleted(session.View).ToArray());
        }

        [TestMethod]
        public void Cycle_FeedingOnlyCompletedNodes_IsCompleted() {
            var (session, ctx) = NewSession();
            ItemQualityPair iron = ctx.Item("iron");
            NodeId p1 = session.Editor.CreatePassthroughNode(iron, new Point(0, 0));
            NodeId p2 = session.Editor.CreatePassthroughNode(iron, new Point(0, 100));
            NodeId c = session.Editor.CreateConsumerNode(iron, new Point(0, 200));
            session.Editor.CreateLink(p1, p2, iron);
            session.Editor.CreateLink(p2, p1, iron);
            session.Editor.CreateLink(p2, c, iron);

            session.Editor.SetCompleted(c, true);
            CollectionAssert.AreEquivalent(new[] { p1, p2, c }, NodeCompletion.ComputeEffectivelyCompleted(session.View).ToArray());
        }

        [TestMethod]
        public void SelfLoop_IsCompletedWhenItsOtherOutputsAre() {
            var (session, ctx) = NewSession();
            ItemQualityPair iron = ctx.Item("iron");
            NodeId p = session.Editor.CreatePassthroughNode(iron, new Point(0, 0));
            NodeId c = session.Editor.CreateConsumerNode(iron, new Point(0, 100));
            session.Editor.CreateLink(p, p, iron);
            session.Editor.CreateLink(p, c, iron);

            Assert.IsEmpty(NodeCompletion.ComputeEffectivelyCompleted(session.View));
            session.Editor.SetCompleted(c, true);
            CollectionAssert.AreEquivalent(new[] { p, c }, NodeCompletion.ComputeEffectivelyCompleted(session.View).ToArray());
        }

        [TestMethod]
        public void Cycle_ThatAlsoFeedsUnfinishedNode_IsNotCompleted() {
            var (session, ctx) = NewSession();
            ItemQualityPair iron = ctx.Item("iron");
            NodeId p1 = session.Editor.CreatePassthroughNode(iron, new Point(0, 0));
            NodeId p2 = session.Editor.CreatePassthroughNode(iron, new Point(0, 100));
            NodeId done = session.Editor.CreateConsumerNode(iron, new Point(0, 200));
            NodeId open = session.Editor.CreateConsumerNode(iron, new Point(100, 0));
            session.Editor.CreateLink(p1, p2, iron);
            session.Editor.CreateLink(p2, p1, iron);
            session.Editor.CreateLink(p2, done, iron);
            session.Editor.CreateLink(p1, open, iron);

            session.Editor.SetCompleted(done, true);
            CollectionAssert.AreEquivalent(new[] { done }, NodeCompletion.ComputeEffectivelyCompleted(session.View).ToArray());
        }

        [TestMethod]
        public void UnlinkedNode_IsOnlyCompletedWhenMarked() {
            var (session, ctx) = NewSession();
            NodeId s = session.Editor.CreateSupplierNode(ctx.Item("iron"), new Point(0, 0));
            Assert.IsEmpty(NodeCompletion.ComputeEffectivelyCompleted(session.View));
            session.Editor.SetCompleted(s, true);
            CollectionAssert.AreEquivalent(new[] { s }, NodeCompletion.ComputeEffectivelyCompleted(session.View).ToArray());
        }

        [TestMethod]
        public void Completed_RaisesStateChangeOnViewModel() {
            var (session, ctx) = NewSession();
            NodeId s = session.Editor.CreateSupplierNode(ctx.Item("iron"), new Point(0, 0));
            INodeViewModel vm = session.View.Nodes.Single(n => n.Id == s);
            int changes = 0;
            ((INotifyPropertyChanged)vm).PropertyChanged += (_, e) => { if (e.PropertyName == nameof(INodeViewModel.Completed)) changes++; };

            session.Editor.SetCompleted(s, true);

            Assert.IsTrue(vm.Completed);
            Assert.IsGreaterThanOrEqualTo(1, changes);
        }

        [TestMethod]
        public void Completed_RoundTripsThroughSaveFile_AndIsOmittedWhenFalse() {
            GraphBuilder.BuiltData built = GraphSessionTestHelper.BuildSimpleChain();
            BaseNode consumer = built.Graph.Nodes.OfType<Foreman.Models.Nodes.ConsumerNode>().Single();

            string plain = GraphSaveCodec.WriteProductionGraphToString(built.Graph, writeIndented: false);
            Assert.DoesNotContain("\"Completed\"", plain);

            consumer.Controller.SetCompleted(true);
            string json = GraphSaveCodec.WriteProductionGraphToString(built.Graph, writeIndented: false);
            JsonElement nodes = JsonDocument.Parse(json).RootElement.GetProperty("Nodes");
            Assert.AreEqual(1, nodes.EnumerateArray().Count(n => n.TryGetProperty("Completed", out JsonElement v) && v.GetBoolean()));

            ProductionGraphSaveDocument document = GraphSaveCodec.ReadProductionGraph(json)
                ?? throw new AssertFailedException("Saved graph should parse.");
            foreach (var node in built.Graph.Nodes.ToList())
                built.Graph.DeleteNode(node);
            var imported = built.Graph.InsertNodesFromDocument(built.Cache, document, applySolverSettings: false);

            Assert.IsTrue(imported.NewNodes.OfType<Foreman.Models.Nodes.ConsumerNode>().Single().Completed);
            Assert.IsFalse(imported.NewNodes.OfType<Foreman.Models.Nodes.SupplierNode>().Single().Completed);
        }
    }
}
