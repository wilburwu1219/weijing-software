using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using KnxDebugger.Services;

namespace KnxDebugger.Views.Controls
{
    /// <summary>
    /// 能耗图表控件 — 自定义 Canvas 绘制折线图和柱状图。
    /// 不依赖第三方图表库，支持深色主题、坐标轴、网格线、数据点标记和悬浮提示。
    /// </summary>
    public partial class EnergyChart : UserControl
    {
        // ═══════════════════════════════════════════════════════════════
        // Dependency Properties
        // ═══════════════════════════════════════════════════════════════

        public static readonly DependencyProperty ChartTypeProperty =
            DependencyProperty.Register(nameof(ChartType), typeof(string), typeof(EnergyChart),
                new PropertyMetadata("Line", OnDataChanged));

        public static readonly DependencyProperty DataPointsProperty =
            DependencyProperty.Register(nameof(DataPoints), typeof(ObservableCollection<ChartPoint>), typeof(EnergyChart),
                new PropertyMetadata(null, OnDataChanged));

        public static readonly DependencyProperty XAxisLabelsProperty =
            DependencyProperty.Register(nameof(XAxisLabels), typeof(System.Collections.Generic.List<string>), typeof(EnergyChart),
                new PropertyMetadata(null, OnDataChanged));

        public static readonly DependencyProperty YAxisTitleProperty =
            DependencyProperty.Register(nameof(YAxisTitle), typeof(string), typeof(EnergyChart),
                new PropertyMetadata("", OnDataChanged));

        public static readonly DependencyProperty TitleProperty =
            DependencyProperty.Register(nameof(Title), typeof(string), typeof(EnergyChart),
                new PropertyMetadata("--", OnTitleChanged));

        // ═══════════════════════════════════════════════════════════════
        // Property Wrappers
        // ═══════════════════════════════════════════════════════════════

        /// <summary>图表类型：Line 或 Bar</summary>
        public string ChartType
        {
            get => (string)GetValue(ChartTypeProperty);
            set => SetValue(ChartTypeProperty, value);
        }

        /// <summary>数据点集合</summary>
        public ObservableCollection<ChartPoint> DataPoints
        {
            get => (ObservableCollection<ChartPoint>)GetValue(DataPointsProperty);
            set => SetValue(DataPointsProperty, value);
        }

        /// <summary>X 轴标签</summary>
        public System.Collections.Generic.List<string> XAxisLabels
        {
            get => (System.Collections.Generic.List<string>)GetValue(XAxisLabelsProperty);
            set => SetValue(XAxisLabelsProperty, value);
        }

        /// <summary>Y 轴标题</summary>
        public string YAxisTitle
        {
            get => (string)GetValue(YAxisTitleProperty);
            set => SetValue(YAxisTitleProperty, value);
        }

        /// <summary>图表标题</summary>
        public string Title
        {
            get => (string)GetValue(TitleProperty);
            set => SetValue(TitleProperty, value);
        }

        // ═══════════════════════════════════════════════════════════════
        // 颜色常量
        // ═══════════════════════════════════════════════════════════════

        // 语义画刷：必须在 Application.Current 就绪后（构造函数内）解析，故使用实例字段。
        private Brush AxisColor = null!;
        private Brush GridColor = null!;
        private Brush LineColor = null!;
        private Brush FillColor = null!;
        private Brush BarColor = null!;
        private Brush LabelColor = null!;
        private Brush PointColor = null!;

        // ═══════════════════════════════════════════════════════════════
        // 构造
        // ═══════════════════════════════════════════════════════════════

        public EnergyChart()
        {
            InitializeComponent();
            InitBrushes();
            SizeChanged += (s, e) => DrawChart();
            MouseMove += OnMouseMove;
            MouseLeave += (s, e) => tooltip.Visibility = Visibility.Collapsed;
        }

        /// <summary>从应用资源字典解析语义画刷（需在 Application.Current 就绪后调用）。</summary>
        private void InitBrushes()
        {
            var res = Application.Current.Resources;
            AxisColor = (Brush)res["Brand.Border"];
            GridColor = (Brush)res["Brand.Border"];
            LineColor = (Brush)res["Brand.Primary"];
            var primaryColor = ((SolidColorBrush)res["Brand.Primary"]).Color;
            FillColor = new SolidColorBrush(primaryColor) { Opacity = 60.0 / 255.0 };
            BarColor = (Brush)res["Brand.Success"];
            LabelColor = (Brush)res["Brand.TextSecondary"];
            PointColor = (Brush)res["Brand.Primary"];
        }

        // ═══════════════════════════════════════════════════════════════
        // 属性变更回调
        // ═══════════════════════════════════════════════════════════════

        private static void OnDataChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is EnergyChart chart)
                chart.DrawChart();
        }

        private static void OnTitleChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is EnergyChart chart)
                chart.txtTitle.Text = e.NewValue?.ToString() ?? "--";
        }

        // ═══════════════════════════════════════════════════════════════
        // 图表绘制
        // ═══════════════════════════════════════════════════════════════

        /// <summary>绘制图表</summary>
        private void DrawChart()
        {
            chartCanvas.Children.Clear();

            double width = ActualWidth;
            double height = ActualHeight - 20; // 减去标题区域

            if (width <= 0 || height <= 0) return;

            double marginLeft = 50;
            double marginRight = 10;
            double marginTop = 10;
            double marginBottom = 30;
            double plotWidth = width - marginLeft - marginRight;
            double plotHeight = height - marginTop - marginBottom;

            if (plotWidth <= 0 || plotHeight <= 0) return;

            var points = DataPoints;
            if (points == null || points.Count == 0)
            {
                var empty = new TextBlock
                {
                    Text = Loc.Get("Energy.NoData"),
                    Foreground = LabelColor,
                    FontSize = 12,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                Canvas.SetLeft(empty, width / 2 - 30);
                Canvas.SetTop(empty, height / 2);
                chartCanvas.Children.Add(empty);
                return;
            }

            // 计算数据范围
            double maxVal = points.Max(p => p.Value);
            if (maxVal <= 0) maxVal = 1;
            double niceMax = NiceRoundUp(maxVal);

            int count = points.Count;
            double stepX = count > 1 ? plotWidth / (count - 1) : plotWidth;

            // ═══ 绘制网格线 + Y轴刻度 ═══
            int gridLines = 5;
            for (int i = 0; i <= gridLines; i++)
            {
                double y = marginTop + plotHeight - (plotHeight * i / gridLines);

                // 网格线
                var line = new Line
                {
                    X1 = marginLeft, Y1 = y,
                    X2 = marginLeft + plotWidth, Y2 = y,
                    Stroke = GridColor, StrokeThickness = 0.5
                };
                chartCanvas.Children.Add(line);

                // Y 轴标签
                double val = niceMax * i / gridLines;
                var label = new TextBlock
                {
                    Text = val.ToString("F1"),
                    Foreground = LabelColor,
                    FontSize = 9
                };
                Canvas.SetLeft(label, marginLeft - 35);
                Canvas.SetTop(label, y - 6);
                chartCanvas.Children.Add(label);
            }

            // ═══ 绘制坐标轴 ═══
            var yAxis = new Line
            {
                X1 = marginLeft, Y1 = marginTop,
                X2 = marginLeft, Y2 = marginTop + plotHeight,
                Stroke = AxisColor, StrokeThickness = 1
            };
            chartCanvas.Children.Add(yAxis);

            var xAxis = new Line
            {
                X1 = marginLeft, Y1 = marginTop + plotHeight,
                X2 = marginLeft + plotWidth, Y2 = marginTop + plotHeight,
                Stroke = AxisColor, StrokeThickness = 1
            };
            chartCanvas.Children.Add(xAxis);

            // ═══ 绘制数据 ═══
            if (ChartType == "Bar")
            {
                DrawBars(points, marginLeft, marginTop, plotWidth, plotHeight, niceMax, stepX);
            }
            else
            {
                DrawLine(points, marginLeft, marginTop, plotWidth, plotHeight, niceMax, stepX);
            }

            // ═══ 绘制 X 轴标签（稀疏显示） ═══
            int labelInterval = Math.Max(1, count / 8);
            var labels = XAxisLabels;
            for (int i = 0; i < count; i += labelInterval)
            {
                double x = marginLeft + (count > 1 ? stepX * i : plotWidth / 2);
                string labelText = labels != null && i < labels.Count ? labels[i] : points[i].Label;

                var label = new TextBlock
                {
                    Text = labelText,
                    Foreground = LabelColor,
                    FontSize = 9
                };
                Canvas.SetLeft(label, x - labelText.Length * 3);
                Canvas.SetTop(label, marginTop + plotHeight + 6);
                chartCanvas.Children.Add(label);
            }

            // Y 轴标题
            if (!string.IsNullOrEmpty(YAxisTitle))
            {
                var yTitle = new TextBlock
                {
                    Text = YAxisTitle,
                    Foreground = LabelColor,
                    FontSize = 9,
                    RenderTransform = new RotateTransform(-90)
                };
                Canvas.SetLeft(yTitle, 5);
                Canvas.SetTop(yTitle, marginTop + plotHeight / 2);
                chartCanvas.Children.Add(yTitle);
            }
        }

        /// <summary>绘制折线图</summary>
        private void DrawLines(ObservableCollection<ChartPoint> points,
            double marginLeft, double marginTop, double plotWidth, double plotHeight,
            double maxVal, double stepX)
        {
            DrawLine(points, marginLeft, marginTop, plotWidth, plotHeight, maxVal, stepX);
        }

        /// <summary>绘制折线图</summary>
        private void DrawLine(ObservableCollection<ChartPoint> points,
            double marginLeft, double marginTop, double plotWidth, double plotHeight,
            double maxVal, double stepX)
        {
            int count = points.Count;

            // 填充区域
            var fillPath = new System.Windows.Shapes.Path
            {
                Fill = FillColor,
                Data = new PathGeometry()
            };

            var geo = new PathGeometry();
            var figure = new PathFigure { IsClosed = true };

            for (int i = 0; i < count; i++)
            {
                double x = marginLeft + (count > 1 ? stepX * i : plotWidth / 2);
                double y = marginTop + plotHeight - (points[i].Value / maxVal * plotHeight);

                if (i == 0)
                    figure.StartPoint = new Point(x, marginTop + plotHeight);

                figure.Segments.Add(new LineSegment { Point = new Point(x, y) });
            }

            // 闭合到底部
            double lastX = marginLeft + (count > 1 ? stepX * (count - 1) : plotWidth / 2);
            figure.Segments.Add(new LineSegment { Point = new Point(lastX, marginTop + plotHeight) });
            geo.Figures.Add(figure);

            var fillPathShape = new System.Windows.Shapes.Path
            {
                Fill = FillColor,
                Data = geo
            };
            chartCanvas.Children.Add(fillPathShape);

            // 折线
            var lineGeo = new PathGeometry();
            var lineFigure = new PathFigure();

            for (int i = 0; i < count; i++)
            {
                double x = marginLeft + (count > 1 ? stepX * i : plotWidth / 2);
                double y = marginTop + plotHeight - (points[i].Value / maxVal * plotHeight);

                if (i == 0)
                    lineFigure.StartPoint = new Point(x, y);
                else
                    lineFigure.Segments.Add(new LineSegment { Point = new Point(x, y) });
            }

            lineGeo.Figures.Add(lineFigure);

            var linePath = new System.Windows.Shapes.Path
            {
                Stroke = LineColor,
                StrokeThickness = 2,
                Data = lineGeo
            };
            chartCanvas.Children.Add(linePath);

            // 数据点
            for (int i = 0; i < count; i++)
            {
                double x = marginLeft + (count > 1 ? stepX * i : plotWidth / 2);
                double y = marginTop + plotHeight - (points[i].Value / maxVal * plotHeight);

                var dot = new Ellipse
                {
                    Width = 5, Height = 5,
                    Fill = PointColor,
                    Tag = i // 存储索引用于悬浮提示
                };
                Canvas.SetLeft(dot, x - 2.5);
                Canvas.SetTop(dot, y - 2.5);
                chartCanvas.Children.Add(dot);
            }
        }

        /// <summary>绘制柱状图</summary>
        private void DrawBars(ObservableCollection<ChartPoint> points,
            double marginLeft, double marginTop, double plotWidth, double plotHeight,
            double maxVal, double stepX)
        {
            int count = points.Count;
            double barWidth = Math.Max(4, stepX * 0.6);

            for (int i = 0; i < count; i++)
            {
                double x = marginLeft + (count > 1 ? stepX * i : plotWidth / 2) - barWidth / 2;
                double barHeight = points[i].Value / maxVal * plotHeight;
                double y = marginTop + plotHeight - barHeight;

                var bar = new Rectangle
                {
                    Width = barWidth,
                    Height = Math.Max(1, barHeight),
                    Fill = BarColor,
                    RadiusX = 2, RadiusY = 2,
                    Tag = i
                };
                Canvas.SetLeft(bar, x);
                Canvas.SetTop(bar, y);
                chartCanvas.Children.Add(bar);
            }
        }

        // ═══════════════════════════════════════════════════════════════
        // 悬浮提示
        // ═══════════════════════════════════════════════════════════════

        private void OnMouseMove(object sender, MouseEventArgs e)
        {
            if (DataPoints == null || DataPoints.Count == 0) return;

            var pos = e.GetPosition(chartCanvas);
            double width = ActualWidth;
            double marginLeft = 50;
            double marginRight = 10;
            double plotWidth = width - marginLeft - marginRight;

            if (plotWidth <= 0) return;

            int count = DataPoints.Count;
            double stepX = count > 1 ? plotWidth / (count - 1) : plotWidth;

            // 找最近的点
            int nearestIdx = -1;
            double minDist = double.MaxValue;

            for (int i = 0; i < count; i++)
            {
                double x = marginLeft + (count > 1 ? stepX * i : plotWidth / 2);
                double dist = Math.Abs(pos.X - x);
                if (dist < minDist)
                {
                    minDist = dist;
                    nearestIdx = i;
                }
            }

            if (nearestIdx >= 0 && minDist < stepX)
            {
                var point = DataPoints[nearestIdx];
                tooltipText.Text = $"{point.Label}: {point.Value:F2}";
                tooltip.Visibility = Visibility.Visible;

                Canvas.SetLeft(tooltip, pos.X + 10);
                Canvas.SetTop(tooltip, pos.Y - 20);
            }
            else
            {
                tooltip.Visibility = Visibility.Collapsed;
            }
        }

        // ═══════════════════════════════════════════════════════════════
        // 辅助
        // ═══════════════════════════════════════════════════════════════

        /// <summary>向上取整到合适的刻度值</summary>
        private static double NiceRoundUp(double value)
        {
            if (value <= 0) return 1;

            double magnitude = Math.Pow(10, Math.Floor(Math.Log10(value)));
            double normalized = value / magnitude;

            double niceNorm;
            if (normalized <= 1) niceNorm = 1;
            else if (normalized <= 2) niceNorm = 2;
            else if (normalized <= 5) niceNorm = 5;
            else niceNorm = 10;

            return niceNorm * magnitude;
        }
    }

    /// <summary>图表数据点</summary>
    public class ChartPoint
    {
        public string Label { get; set; } = "";
        public double Value { get; set; }
    }
}
