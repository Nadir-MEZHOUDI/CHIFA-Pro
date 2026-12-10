namespace CHIFA.Pro.Views
{
    partial class HomeUc
    {
        /// <summary> 
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary> 
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Component Designer generated code

        /// <summary> 
        /// Required method for Designer support - do not modify 
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            var xyDiagram1 = new DevExpress.XtraCharts.XYDiagram();
            var xyDiagramPane1 = new DevExpress.XtraCharts.XYDiagramPane();
            var xyDiagramPane2 = new DevExpress.XtraCharts.XYDiagramPane();
            var secondaryAxisy1 = new DevExpress.XtraCharts.SecondaryAxisY();
            var secondaryAxisy2 = new DevExpress.XtraCharts.SecondaryAxisY();
            var series1 = new DevExpress.XtraCharts.Series();
            var sideBySideBarSeriesLabel1 = new DevExpress.XtraCharts.SideBySideBarSeriesLabel();
            var sideBySideBarSeriesView1 = new DevExpress.XtraCharts.SideBySideBarSeriesView();
            var series2 = new DevExpress.XtraCharts.Series();
            var sideBySideBarSeriesLabel2 = new DevExpress.XtraCharts.SideBySideBarSeriesLabel();
            var sideBySideBarSeriesView2 = new DevExpress.XtraCharts.SideBySideBarSeriesView();
            var series4 = new DevExpress.XtraCharts.Series();
            var stackedBarLabelMarge = new DevExpress.XtraCharts.StackedBarSeriesLabel();
            var stackedBarMarge = new DevExpress.XtraCharts.StackedBarSeriesView();
            var series5 = new DevExpress.XtraCharts.Series();
            var stackedBarLabelMaj = new DevExpress.XtraCharts.StackedBarSeriesLabel();
            var stackedBarMaj = new DevExpress.XtraCharts.StackedBarSeriesView();
            weekStatBindingSource = new BindingSource(components);
            chartControl1 = new DevExpress.XtraCharts.ChartControl();
            ((System.ComponentModel.ISupportInitialize)weekStatBindingSource).BeginInit();
            ((System.ComponentModel.ISupportInitialize)chartControl1).BeginInit();
            ((System.ComponentModel.ISupportInitialize)xyDiagram1).BeginInit();
            ((System.ComponentModel.ISupportInitialize)xyDiagramPane1).BeginInit();
            ((System.ComponentModel.ISupportInitialize)xyDiagramPane2).BeginInit();
            ((System.ComponentModel.ISupportInitialize)secondaryAxisy1).BeginInit();
            ((System.ComponentModel.ISupportInitialize)secondaryAxisy2).BeginInit();
            ((System.ComponentModel.ISupportInitialize)series1).BeginInit();
            ((System.ComponentModel.ISupportInitialize)sideBySideBarSeriesLabel1).BeginInit();
            ((System.ComponentModel.ISupportInitialize)sideBySideBarSeriesView1).BeginInit();
            ((System.ComponentModel.ISupportInitialize)series2).BeginInit();
            ((System.ComponentModel.ISupportInitialize)sideBySideBarSeriesLabel2).BeginInit();
            ((System.ComponentModel.ISupportInitialize)sideBySideBarSeriesView2).BeginInit();
            ((System.ComponentModel.ISupportInitialize)series4).BeginInit();
            ((System.ComponentModel.ISupportInitialize)stackedBarLabelMarge).BeginInit();
            ((System.ComponentModel.ISupportInitialize)stackedBarMarge).BeginInit();
            ((System.ComponentModel.ISupportInitialize)series5).BeginInit();
            ((System.ComponentModel.ISupportInitialize)stackedBarLabelMaj).BeginInit();
            ((System.ComponentModel.ISupportInitialize)stackedBarMaj).BeginInit();
            SuspendLayout();
            // 
            // weekStatBindingSource
            // 
            weekStatBindingSource.DataSource = typeof(CHIFA.Services.Statistics.ThisWeekStat);
            // 
            // 
            // chartControl1
            // 
            chartControl1.AnimationStartMode = DevExpress.XtraCharts.ChartAnimationMode.OnDataChanged;
            chartControl1.DataSource = weekStatBindingSource;
            xyDiagram1.AxisX.Label.TextPattern = "{A:ddd dd/MM}";
            xyDiagram1.AxisX.VisibleInPanesSerializable = "-1;0;1";
            xyDiagram1.AxisY.Title.Text = "Montant (DA)";
            xyDiagram1.AxisY.Title.Visibility = DevExpress.Utils.DefaultBoolean.True;
            xyDiagram1.AxisY.VisibleInPanesSerializable = "-1";
            xyDiagram1.DefaultPane.Title.Text = "Montant par jour";
            xyDiagramPane1.Name = "Pane 1";
            xyDiagramPane1.PaneID = 0;
            xyDiagramPane1.Title.Text = "Nombre de factures par jour";
            xyDiagramPane2.Name = "Pane 2";
            xyDiagramPane2.PaneID = 1;
            xyDiagramPane2.StackedBarTotalLabel.TextPattern = "{TV:N0}";
            xyDiagramPane2.StackedBarTotalLabel.Visible = true;
            xyDiagramPane2.Title.Text = "Marge + majoration par jour";
            xyDiagram1.Panes.AddRange(new DevExpress.XtraCharts.XYDiagramPane[] { xyDiagramPane1, xyDiagramPane2 });
            secondaryAxisy1.Alignment = DevExpress.XtraCharts.AxisAlignment.Near;
            secondaryAxisy1.AxisID = 0;
            secondaryAxisy1.Name = "Secondary AxisY 1";
            secondaryAxisy1.Title.Text = "Factures";
            secondaryAxisy1.Title.Visibility = DevExpress.Utils.DefaultBoolean.True;
            secondaryAxisy1.VisibleInPanesSerializable = "0";
            secondaryAxisy2.Alignment = DevExpress.XtraCharts.AxisAlignment.Near;
            secondaryAxisy2.AxisID = 1;
            secondaryAxisy2.Name = "Secondary AxisY 2";
            secondaryAxisy2.Title.Text = "DA";
            secondaryAxisy2.Title.Visibility = DevExpress.Utils.DefaultBoolean.True;
            secondaryAxisy2.VisibleInPanesSerializable = "1";
            xyDiagram1.SecondaryAxesY.AddRange(new DevExpress.XtraCharts.SecondaryAxisY[] { secondaryAxisy1, secondaryAxisy2 });
            chartControl1.Diagram = xyDiagram1;
            chartControl1.Dock = DockStyle.Fill;
            chartControl1.Legend.Border.Visibility = DevExpress.Utils.DefaultBoolean.False;
            chartControl1.Legend.AlignmentHorizontal = DevExpress.XtraCharts.LegendAlignmentHorizontal.Right;
            chartControl1.Legend.AlignmentVertical = DevExpress.XtraCharts.LegendAlignmentVertical.TopOutside;
            chartControl1.Legend.Direction = DevExpress.XtraCharts.LegendDirection.LeftToRight;
            chartControl1.Location = new Point(395, 0);
            chartControl1.Name = "chartControl1";
            series1.ArgumentDataMember = "Date";
            sideBySideBarSeriesLabel1.TextPattern = "{V:N0}";
            series1.Label = sideBySideBarSeriesLabel1;
            series1.LabelsVisibility = DevExpress.Utils.DefaultBoolean.True;
            series1.Name = "Montant";
            series1.SeriesID = 0;
            series1.ShowInLegend = false;
            series1.ToolTipHintDataMember = "Day";
            series1.ValueDataMembersSerializable = "Montant";
            sideBySideBarSeriesView1.Border.Visibility = DevExpress.Utils.DefaultBoolean.False;
            sideBySideBarSeriesView1.Color = Color.FromArgb(22, 163, 74);
            sideBySideBarSeriesView1.ColorEach = false;
            sideBySideBarSeriesView1.FillStyle.FillMode = DevExpress.XtraCharts.FillMode.Gradient;
            series1.View = sideBySideBarSeriesView1;
            series2.ArgumentDataMember = "Date";
            sideBySideBarSeriesLabel2.TextPattern = "{V:N0}";
            series2.Label = sideBySideBarSeriesLabel2;
            series2.LabelsVisibility = DevExpress.Utils.DefaultBoolean.True;
            series2.Name = "Factures";
            series2.SeriesID = 6;
            series2.ShowInLegend = false;
            series2.ToolTipHintDataMember = "Day";
            series2.ValueDataMembersSerializable = "Count";
            sideBySideBarSeriesView2.AxisYName = "Secondary AxisY 1";
            sideBySideBarSeriesView2.Color = Color.FromArgb(37, 99, 235);
            sideBySideBarSeriesView2.ColorEach = false;
            sideBySideBarSeriesView2.PaneName = "Pane 1";
            series2.View = sideBySideBarSeriesView2;
            series4.ArgumentDataMember = "Date";
            stackedBarLabelMarge.TextPattern = "{V:N0}";
            series4.Label = stackedBarLabelMarge;
            series4.LabelsVisibility = DevExpress.Utils.DefaultBoolean.True;
            series4.LegendText = "Marge estimée";
            series4.Name = "Marge";
            series4.SeriesID = 8;
            series4.ToolTipHintDataMember = "Day";
            series4.ValueDataMembersSerializable = "Marge";
            stackedBarMarge.AxisYName = "Secondary AxisY 2";
            stackedBarMarge.Border.Visibility = DevExpress.Utils.DefaultBoolean.False;
            stackedBarMarge.Color = Color.FromArgb(13, 148, 136);
            stackedBarMarge.FillStyle.FillMode = DevExpress.XtraCharts.FillMode.Solid;
            stackedBarMarge.PaneName = "Pane 2";
            series4.View = stackedBarMarge;
            series5.ArgumentDataMember = "Date";
            stackedBarLabelMaj.TextPattern = "{V:N0}";
            series5.Label = stackedBarLabelMaj;
            series5.LabelsVisibility = DevExpress.Utils.DefaultBoolean.True;
            series5.LegendText = "Majorations";
            series5.Name = "Maj";
            series5.SeriesID = 5;
            series5.ToolTipHintDataMember = "Day";
            series5.ValueDataMembersSerializable = "Maj";
            stackedBarMaj.AxisYName = "Secondary AxisY 2";
            stackedBarMaj.Border.Visibility = DevExpress.Utils.DefaultBoolean.False;
            stackedBarMaj.Color = Color.FromArgb(217, 119, 6);
            stackedBarMaj.FillStyle.FillMode = DevExpress.XtraCharts.FillMode.Solid;
            stackedBarMaj.PaneName = "Pane 2";
            series5.View = stackedBarMaj;
            chartControl1.SeriesSerializable = new DevExpress.XtraCharts.Series[]
    {
    series1,
    series2,
    series4,
    series5
    };
            chartControl1.Size = new Size(822, 658);
            chartControl1.TabIndex = 2;
            // 
            // HomeUc
            // 
            AutoScaleDimensions = new SizeF(8F, 17F);
            AutoScaleMode = AutoScaleMode.Font;
            BackColor = Color.FromArgb(243, 244, 246);
            Controls.Add(chartControl1);
            Margin = new Padding(4, 3, 4, 3);
            Name = "HomeUc";
            Size = new Size(1217, 658);
            Load += HomeUc_Load;
            ((System.ComponentModel.ISupportInitialize)weekStatBindingSource).EndInit();
            ((System.ComponentModel.ISupportInitialize)xyDiagramPane1).EndInit();
            ((System.ComponentModel.ISupportInitialize)xyDiagramPane2).EndInit();
            ((System.ComponentModel.ISupportInitialize)secondaryAxisy1).EndInit();
            ((System.ComponentModel.ISupportInitialize)secondaryAxisy2).EndInit();
            ((System.ComponentModel.ISupportInitialize)xyDiagram1).EndInit();
            ((System.ComponentModel.ISupportInitialize)sideBySideBarSeriesLabel1).EndInit();
            ((System.ComponentModel.ISupportInitialize)sideBySideBarSeriesView1).EndInit();
            ((System.ComponentModel.ISupportInitialize)series1).EndInit();
            ((System.ComponentModel.ISupportInitialize)sideBySideBarSeriesLabel2).EndInit();
            ((System.ComponentModel.ISupportInitialize)sideBySideBarSeriesView2).EndInit();
            ((System.ComponentModel.ISupportInitialize)series2).EndInit();
            ((System.ComponentModel.ISupportInitialize)stackedBarLabelMarge).EndInit();
            ((System.ComponentModel.ISupportInitialize)stackedBarMarge).EndInit();
            ((System.ComponentModel.ISupportInitialize)series4).EndInit();
            ((System.ComponentModel.ISupportInitialize)stackedBarLabelMaj).EndInit();
            ((System.ComponentModel.ISupportInitialize)stackedBarMaj).EndInit();
            ((System.ComponentModel.ISupportInitialize)series5).EndInit();
            ((System.ComponentModel.ISupportInitialize)chartControl1).EndInit();
            ResumeLayout(false);
        }

        #endregion
        private DevExpress.XtraCharts.ChartControl chartControl1;
        private BindingSource weekStatBindingSource;
    }
}
