using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace KnxDebugger.Views.Controls
{
    public partial class TrendChart : UserControl
    {
        private List<SeriesData> _series = new List<SeriesData>();
        private const double LeftPadding = 50;
        private const double RightPadding = 20;
        private const double TopPadding = 20;
        private const double BottomPadding = 30;

        public TrendChart()
        {
            InitializeComponent();
            SizeChanged += (s, e) => Render();
        }

        /// <summary>设置数据并重绘</summary>
        public void SetData(List<SeriesData> seriesList)
        {
            _series = seriesList ?? new List<SeriesData>();
            Render();
        }

        /// <summary>清空图表</summary>
        public void Clear()
        {
            _series.Clear();
            Render();
        }

        private void Render()
        {
            chartCanvas.Children.Clear();

            if (_series == null || _series.Count == 0 || _series.All(s => s.Points.Count == 0))
            {
                txtEmpty.Visibility = Visibility.Visible;
                return;
            }
            txtEmpty.Visibility = Visibility.Collapsed;

            double width = ActualWidth > 0 ? ActualWidth : 600;
            double height = ActualHeight > 0 ? ActualHeight : 300;
            double chartW = width - LeftPadding - RightPadding;
            double chartH = height - TopPadding - BottomPadding;

            if (chartW <= 0 || chartH <= 0) return;

            // 计算 Y 轴范围
            double yMin = double.MaxValue, yMax = double.MinValue;
            DateTime xMin = DateTime.MaxValue, xMax = DateTime.MinValue;

            foreach (var s in _series)
            {
                foreach (var pt in s.Points)
                {
                    if (pt.value < yMin) yMin = pt.value;
                    if (pt.value > yMax) yMax = pt.value;
                    if (pt.time < xMin) xMin = pt.time;
                    if (pt.time > xMax) xMax = pt.time;
                }
            }

            if (yMin == yMax) { yMin -= 1; yMax += 1; }
            double yPad = (yMax - yMin) * 0.1;
            yMin -= yPad; yMax += yPad;
            if (xMin == xMax) xMax = xMin.AddMinutes(1);

            // 绘制坐标轴
            var axisBrush = (Brush)Application.Current.Resources["Brand.Border"];
            var labelBrush = (Brush)Application.Current.Resources["Brand.TextSecondary"];

            // Y 轴
            chartCanvas.Children.Add(new Line
            {
                X1 = LeftPadding, Y1 = TopPadding,
                X2 = LeftPadding, Y2 = TopPadding + chartH,
                Stroke = axisBrush, StrokeThickness = 1
            });
            // X 轴
            chartCanvas.Children.Add(new Line
            {
                X1 = LeftPadding, Y1 = TopPadding + chartH,
                X2 = LeftPadding + chartW, Y2 = TopPadding + chartH,
                Stroke = axisBrush, StrokeThickness = 1
            });

            // Y 轴刻度标签
            int yTicks = 5;
            for (int i = 0; i <= yTicks; i++)
            {
                double y = TopPadding + chartH - (chartH * i / yTicks);
                double val = yMin + (yMax - yMin) * i / yTicks;

                // 网格线
                chartCanvas.Children.Add(new Line
                {
                    X1 = LeftPadding, Y1 = y,
                    X2 = LeftPadding + chartW, Y2 = y,
                    Stroke = (Brush)Application.Current.Resources["Brand.Border"],
                    StrokeThickness = 1, Opacity = 0.25
                });

                var lbl = new TextBlock
                {
                    Text = val.ToString("F1"),
                    Foreground = labelBrush, FontSize = 10
                };
                Canvas.SetLeft(lbl, 5);
                Canvas.SetTop(lbl, y - 7);
                chartCanvas.Children.Add(lbl);
            }

            // X 轴刻度标签
            int xTicks = Math.Min(6, _series.Max(s => s.Points.Count));
            if (xTicks < 2) xTicks = 2;
            for (int i = 0; i <= xTicks; i++)
            {
                double x = LeftPadding + (chartW * i / xTicks);
                DateTime t = xMin.AddSeconds((xMax - xMin).TotalSeconds * i / xTicks);

                var lbl = new TextBlock
                {
                    Text = t.ToString("HH:mm"),
                    Foreground = labelBrush, FontSize = 10
                };
                Canvas.SetLeft(lbl, x - 16);
                Canvas.SetTop(lbl, TopPadding + chartH + 5);
                chartCanvas.Children.Add(lbl);
            }

            // 绘制每条折线
            double xRange = (xMax - xMin).TotalSeconds;
            if (xRange <= 0) xRange = 1;
            double yRange = yMax - yMin;
            if (yRange <= 0) yRange = 1;

            double legendX = LeftPadding + chartW - 120;
            double legendY = TopPadding + 5;

            for (int si = 0; si < _series.Count; si++)
            {
                var series = _series[si];
                if (series.Points.Count < 2) continue;

                var points = new PointCollection();
                foreach (var (time, value) in series.Points)
                {
                    double x = LeftPadding + chartW * (time - xMin).TotalSeconds / xRange;
                    double y = TopPadding + chartH - chartH * (value - yMin) / yRange;
                    points.Add(new Point(x, y));
                }

                chartCanvas.Children.Add(new Polyline
                {
                    Points = points,
                    Stroke = series.Color,
                    StrokeThickness = 2
                });

                // 图例
                var legendRect = new Rectangle
                {
                    Width = 12, Height = 3,
                    Fill = series.Color
                };
                Canvas.SetLeft(legendRect, legendX);
                Canvas.SetTop(legendRect, legendY + si * 18);
                chartCanvas.Children.Add(legendRect);

                var legendText = new TextBlock
                {
                    Text = series.Name,
                    Foreground = (Brush)Application.Current.Resources["Brand.TextSecondary"],
                    FontSize = 11
                };
                Canvas.SetLeft(legendText, legendX + 16);
                Canvas.SetTop(legendText, legendY + si * 18 - 6);
                chartCanvas.Children.Add(legendText);
            }
        }
    }

    /// <summary>折线图系列数据</summary>
    public class SeriesData
    {
        public string Name { get; set; }
        public SolidColorBrush Color { get; set; }
        public List<(DateTime time, double value)> Points { get; set; } = new List<(DateTime, double)>();
    }
}
