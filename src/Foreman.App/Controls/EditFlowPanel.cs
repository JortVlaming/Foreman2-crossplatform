using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Foreman.Graph;
using Foreman.Models.Nodes;
using System;
using static Foreman.Controls.EditPanelUi;

namespace Foreman.Controls {
    /// <summary>Edit panel for supplier / consumer / passthrough / spoil / plant nodes (port of EditFlowPanel).</summary>
    public class EditFlowPanel : FloatingPanel {
        private readonly ProductionGraphViewer myGraphViewer;
        private readonly BaseNodeController nodeController;
        private readonly INodeViewModel nodeData;

        private readonly ScrollViewer viewportHost;
        private readonly TextBlock RateLabel;
        private readonly RadioButton AutoOption;
        private readonly RadioButton FixedOption;
        private readonly NumericUpDown FixedFlowInput;
        private readonly CheckBox KeyNodeCheckBox;
        private readonly TextBlock KeyNodeTitleLabel;
        private readonly TextBox KeyNodeTitleInput;
        private readonly CheckBox SimplePassthroughNodesCheckBox;
        private bool viewerResizeAttached;

        public EditFlowPanel(INodeViewModel node, ProductionGraphViewer graphViewer) {
            nodeData = node;
            if (graphViewer.Session.Editor.RequestNodeController(node.Id) is not BaseNodeController controller)
                throw new InvalidOperationException("Node has no controller.");
            nodeController = controller;
            myGraphViewer = graphViewer;

            //------------------------------------------------------------------------------------------------------layout (Designer)
            Background = Brushes.Black;
            RateLabel = Label("Item Flowrate (per 1 hour):", true, TitleFontSize);
            AutoOption = Radio("Auto");
            FixedOption = Radio("Fixed");
            FixedFlowInput = Numeric(1000000000, 4, 1, thousands: true, width: 150);
            KeyNodeCheckBox = Check("Key Node");
            KeyNodeTitleLabel = Label("Title:");
            KeyNodeTitleInput = new TextBox { FontSize = UiFontSize, MinHeight = 26, Margin = new Thickness(2), VerticalAlignment = VerticalAlignment.Center };
            SimplePassthroughNodesCheckBox = Check("Simplify throughput node");
            SimplePassthroughNodesCheckBox.IsVisible = false;

            Grid table = MakeGrid("Auto,Auto,Auto,*", 4);
            table.Background = DarkBack;
            table.Margin = new Thickness(3);
            table.MinWidth = 260;
            table.Children.Add(RateLabel.At(0, 0, 4));
            table.Children.Add(AutoOption.At(1, 0));
            table.Children.Add(FixedOption.At(1, 1));
            table.Children.Add(FixedFlowInput.At(1, 2, 2));
            table.Children.Add(KeyNodeCheckBox.At(2, 0));
            table.Children.Add(KeyNodeTitleLabel.At(2, 1));
            table.Children.Add(KeyNodeTitleInput.At(2, 2, 2));
            table.Children.Add(SimplePassthroughNodesCheckBox.At(3, 0, 4));
            viewportHost = Host(this, table);

            //------------------------------------------------------------------------------------------------------logic
            RateLabel.Text = node.SetValueDescription;
            FixedFlowInput.Maximum = (decimal)(node.MaxDesiredSetValue * graphViewer.Graph.GetRateMultipler());

            if (node is IPassthroughNodeViewModel pNode) {
                SimplePassthroughNodesCheckBox.IsChecked = pNode.SimpleDraw;
                SimplePassthroughNodesCheckBox.IsVisible = true;
            }

            KeyNodeCheckBox.IsChecked = nodeData.KeyNode;
            KeyNodeTitleLabel.IsVisible = nodeData.KeyNode;
            KeyNodeTitleInput.IsVisible = nodeData.KeyNode;
            KeyNodeTitleInput.Text = nodeData.KeyNodeTitle;

            InitializeRates();

            FixedOption.IsCheckedChanged += FixedOption_CheckChanged;
            FixedFlowInput.ValueChanged += FixedFlowInput_ValueChanged;
            SimplePassthroughNodesCheckBox.IsCheckedChanged += SimplePassthroughNodesCheckBox_CheckedChanged;
            KeyNodeCheckBox.IsCheckedChanged += KeyNodeCheckBox_CheckedChanged;
            KeyNodeTitleInput.TextChanged += KeyNodeTitleInput_TextChanged;

            ApplyViewportBounds();
        }

        public void ApplyViewportBounds() {
            ApplyViewport(this, viewportHost, myGraphViewer);
            if (!viewerResizeAttached) {
                viewerResizeAttached = true;
                AttachViewerResize(this, viewportHost, myGraphViewer);
            }
        }

        private void InitializeRates() {
            if (nodeData.RateType == RateType.Auto) {
                AutoOption.IsChecked = true;
                FixedFlowInput.IsEnabled = false;
                FixedFlowInput.Value = Math.Min(FixedFlowInput.Maximum, (decimal)nodeData.ActualSetValue);
            } else {
                FixedOption.IsChecked = true;
                FixedFlowInput.IsEnabled = true;
                FixedFlowInput.Value = Math.Min(FixedFlowInput.Maximum, (decimal)nodeData.DesiredSetValue);
            }
            UpdateDecimals(FixedFlowInput);
        }

        private void SetFixedRate() {
            double value = (double)ValueOf(FixedFlowInput);
            if (nodeData.DesiredSetValue != value) {
                nodeController.SetDesiredSetValue(value);
                myGraphViewer.Graph.UpdateNodeValues();
            }
            UpdateDecimals(FixedFlowInput);
        }

        private void FixedOption_CheckChanged(object? sender, EventArgs e) {
            bool isFixed = FixedOption.IsChecked == true;
            FixedFlowInput.IsEnabled = isFixed;
            RateType updatedRateType = isFixed ? RateType.Manual : RateType.Auto;

            if (nodeData.RateType != updatedRateType) {
                nodeController.SetRateType(updatedRateType);
                myGraphViewer.Graph.UpdateNodeValues();
            }
        }

        private void FixedFlowInput_ValueChanged(object? sender, NumericUpDownValueChangedEventArgs e) => SetFixedRate();

        private void SimplePassthroughNodesCheckBox_CheckedChanged(object? sender, EventArgs e) {
            (nodeController as PassthroughNodeController)?.SetSimpleDraw(SimplePassthroughNodesCheckBox.IsChecked == true);
            myGraphViewer.Invalidate();
        }

        private void KeyNodeCheckBox_CheckedChanged(object? sender, EventArgs e) {
            nodeController.SetKeyNode(KeyNodeCheckBox.IsChecked == true);
            KeyNodeTitleLabel.IsVisible = nodeData.KeyNode;
            KeyNodeTitleInput.IsVisible = nodeData.KeyNode;
            KeyNodeTitleInput.Text = nodeData.KeyNodeTitle;
            myGraphViewer.Invalidate();
            ApplyViewportBounds();
        }

        private void KeyNodeTitleInput_TextChanged(object? sender, TextChangedEventArgs e) {
            nodeController.SetKeyNodeTitle(KeyNodeTitleInput.Text ?? "");
            myGraphViewer.Invalidate();
        }
    }
}
