using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using SortingApp.Numeric;

namespace SortingApp.Visualization
{
  /// <summary>
  /// Данные, необходимые для построения графика интеграла.
  /// </summary>
  public class IntegralPlotData
  {
    public Func<double, double> Function { get; set; }
    public double A { get; set; }
    public double B { get; set; }
    public double Epsilon { get; set; }
    public string Expression { get; set; }
    public IntegralMethod Method { get; set; }
    public int N { get; set; }
    public double Value { get; set; }
    public bool IsOptimal { get; set; }
    public IList<PartitionHistoryEntry> History { get; set; }
    public int PreviewIndex { get; set; }
    public bool ShowHistory { get; set; }
  }

  /// <summary>
  /// Отрисовка графика функции, осей, разбиений и истории подбора n.
  /// </summary>
  public class IntegralVisualizer
  {
    public Color BackgroundColor = Color.White;
    public Color GridColor = Color.FromArgb(232, 235, 240);
    public Color AxisColor = Color.FromArgb(90, 95, 105);
    public Color FunctionColor = Color.FromArgb(38, 100, 190);
    public Color PartitionColor = Color.FromArgb(230, 140, 45);
    public Color TextColor = Color.FromArgb(40, 40, 50);
    public Color MutedTextColor = Color.FromArgb(110, 110, 120);

    private static readonly Color[] HistoryColors =
    {
      Color.FromArgb(220, 70, 70),
      Color.FromArgb(50, 160, 90),
      Color.FromArgb(150, 80, 200),
      Color.FromArgb(30, 150, 170),
      Color.FromArgb(200, 80, 170),
      Color.FromArgb(160, 120, 40),
      Color.FromArgb(80, 90, 200),
      Color.FromArgb(120, 140, 40)
    };

    /// <summary>
    /// Полная отрисовка графика.
    /// </summary>
    public void Draw(Graphics graphics, Rectangle bounds, IntegralPlotData data)
    {
      if (graphics == null)
        return;

      using (var background = new SolidBrush(BackgroundColor))
        graphics.FillRectangle(background, bounds);

      if (bounds.Width < 80 || bounds.Height < 80)
        return;

      if (data == null || data.Function == null)
      {
        DrawPlaceholder(graphics, bounds);
        return;
      }

      graphics.SmoothingMode = SmoothingMode.AntiAlias;
      graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

      Rectangle plot = new Rectangle(
          bounds.Left + 64,
          bounds.Top + 48,
          Math.Max(40, bounds.Width - 86),
          Math.Max(40, bounds.Height - 96));

      double yMin, yMax;
      CalculateYRange(data, out yMin, out yMax);

      Func<double, double> toPx = x =>
          plot.Left + (x - data.A) / (data.B - data.A) * plot.Width;
      Func<double, double> toPy = y =>
          plot.Bottom - (y - yMin) / (yMax - yMin) * plot.Height;

      DrawGridAndTicks(graphics, plot, data, yMin, yMax, toPx, toPy);
      DrawHistory(graphics, plot, data, toPx, toPy);
      DrawPartitions(graphics, plot, data, toPx, toPy);
      DrawFunction(graphics, plot, data, toPx, toPy);
      DrawAxes(graphics, plot, data, yMin, yMax, toPx, toPy);
      DrawCaption(graphics, bounds, plot, data);
    }

    private void DrawPlaceholder(Graphics graphics, Rectangle bounds)
    {
      using (var font = new Font("Segoe UI", 12))
      using (var brush = new SolidBrush(MutedTextColor))
      {
        const string text =
            "Введите функцию, границы и точность,\n" +
            "выберите методы и нажмите «Рассчитать».";
        SizeF size = graphics.MeasureString(text, font);
        graphics.DrawString(text, font, brush,
            bounds.Left + (bounds.Width - size.Width) / 2,
            bounds.Top + (bounds.Height - size.Height) / 2);
      }
    }

    private void CalculateYRange(
        IntegralPlotData data, out double yMin, out double yMax)
    {
      yMin = double.MaxValue;
      yMax = double.MinValue;
      int count = 0;

      const int samples = 600;
      for (int i = 0; i <= samples; i++)
      {
        double x = data.A + (data.B - data.A) * i / samples;
        double y = SafeEvaluate(data.Function, x);
        if (double.IsNaN(y) || double.IsInfinity(y))
          continue;

        if (y < yMin) yMin = y;
        if (y > yMax) yMax = y;
        count++;
      }

      if (count == 0)
      {
        yMin = -1;
        yMax = 1;
        return;
      }

      // Ось Ox должна быть видна всегда.
      yMin = Math.Min(yMin, 0);
      yMax = Math.Max(yMax, 0);

      double span = yMax - yMin;
      if (span < 1e-9)
      {
        yMin -= 1;
        yMax += 1;
        return;
      }

      double padding = span * 0.08;
      yMin -= padding;
      yMax += padding;
    }

    private void DrawGridAndTicks(
        Graphics graphics, Rectangle plot, IntegralPlotData data,
        double yMin, double yMax,
        Func<double, double> toPx, Func<double, double> toPy)
    {
      using (var gridPen = new Pen(GridColor, 1))
      using (var tickFont = new Font("Segoe UI", 7.5f))
      using (var tickBrush = new SolidBrush(MutedTextColor))
      {
        const int divisions = 5;

        for (int i = 0; i <= divisions; i++)
        {
          double xValue = data.A + (data.B - data.A) * i / divisions;
          float px = (float)toPx(xValue);
          graphics.DrawLine(gridPen, px, plot.Top, px, plot.Bottom);

          string label = FormatAxis(xValue);
          SizeF size = graphics.MeasureString(label, tickFont);
          graphics.DrawString(label, tickFont, tickBrush,
              px - size.Width / 2f, plot.Bottom + 4);
        }

        for (int i = 0; i <= divisions; i++)
        {
          double yValue = yMax - (yMax - yMin) * i / divisions;
          float py = (float)toPy(yValue);
          graphics.DrawLine(gridPen, plot.Left, py, plot.Right, py);

          string label = FormatAxis(yValue);
          SizeF size = graphics.MeasureString(label, tickFont);
          graphics.DrawString(label, tickFont, tickBrush,
              plot.Left - size.Width - 5, py - size.Height / 2f);
        }
      }
    }

    private void DrawHistory(
        Graphics graphics, Rectangle plot, IntegralPlotData data,
        Func<double, double> toPx, Func<double, double> toPy)
    {
      if (!data.ShowHistory || data.History == null || data.History.Count == 0)
        return;

      int labelIndex = 0;

      for (int historyIndex = 0;
           historyIndex < data.History.Count && historyIndex < HistoryColors.Length;
           historyIndex++)
      {
        PartitionHistoryEntry entry = data.History[historyIndex];
        if (entry.N <= 0)
          continue;

        Color color = HistoryColors[historyIndex % HistoryColors.Length];
        bool highlighted = historyIndex == data.PreviewIndex;

        using (var pen = new Pen(
            Color.FromArgb(highlighted ? 170 : 70, color), highlighted ? 1.7f : 1f))
        {
          pen.DashStyle = DashStyle.Dash;

          int n = entry.N;
          int stride = Math.Max(1, n / 160);
          for (int j = 0; j <= n; j += stride)
          {
            double x = data.A + (data.B - data.A) * j / n;
            float px = (float)toPx(x);
            graphics.DrawLine(pen, px, plot.Top, px, plot.Bottom);
          }
        }

        // Подпись истории под графиком, чтобы не перекрывать заголовок.
        float lx = plot.Left + 4 + labelIndex * 58;
        float ly = plot.Bottom + 20;
        using (var brush = new SolidBrush(color))
          graphics.FillRectangle(brush, lx, ly + 2, 9, 9);
        using (var font = new Font("Segoe UI", 7.5f))
        using (var brush = new SolidBrush(MutedTextColor))
          graphics.DrawString("n=" + entry.N, font, brush, lx + 12, ly);

        labelIndex++;
      }
    }

    private void DrawPartitions(
        Graphics graphics, Rectangle plot, IntegralPlotData data,
        Func<double, double> toPx, Func<double, double> toPy)
    {
      int n = data.N > 0 ? data.N : 1;
      double h = (data.B - data.A) / n;

      using (var fillBrush = new SolidBrush(Color.FromArgb(58, PartitionColor)))
      using (var linePen = new Pen(Color.FromArgb(190, PartitionColor), 1f))
      using (var nodeBrush = new SolidBrush(Color.FromArgb(225, PartitionColor)))
      {
        GraphicsState state = graphics.Save();
        graphics.SetClip(plot);

        if (data.Method == IntegralMethod.Simpson)
        {
          DrawSimpsonPartitions(graphics, plot, data, n, h,
              toPx, toPy, fillBrush, linePen, nodeBrush);
        }
        else
        {
          int stride = Math.Max(1, (int)Math.Ceiling(n / 400.0));

          for (int i = 0; i < n; i += stride)
          {
            double x0 = data.A + i * h;
            double x1 = Math.Min(data.B, data.A + (i + 1) * h);
            if (x1 <= x0)
              continue;

            if (data.Method == IntegralMethod.Rectangle)
            {
              double middle = (x0 + x1) / 2.0;
              double f = SafeEvaluate(data.Function, middle);
              if (double.IsNaN(f))
                continue;

              float px0 = (float)toPx(x0);
              float px1 = (float)toPx(x1);
              float py = (float)toPy(f);
              float py0 = (float)toPy(0);

              PointF[] points =
              {
                new PointF(px0, py0),
                new PointF(px0, py),
                new PointF(px1, py),
                new PointF(px1, py0)
              };

              graphics.FillPolygon(fillBrush, points);
              graphics.DrawPolygon(linePen, points);
            }
            else
            {
              double f0 = SafeEvaluate(data.Function, x0);
              double f1 = SafeEvaluate(data.Function, x1);
              if (double.IsNaN(f0) || double.IsNaN(f1))
                continue;

              PointF[] points =
              {
                new PointF((float)toPx(x0), (float)toPy(0)),
                new PointF((float)toPx(x0), (float)toPy(f0)),
                new PointF((float)toPx(x1), (float)toPy(f1)),
                new PointF((float)toPx(x1), (float)toPy(0))
              };

              graphics.FillPolygon(fillBrush, points);
              graphics.DrawPolygon(linePen, points);
            }
          }

          if (n <= 300)
          {
            for (int i = 0; i <= n; i++)
            {
              float px = (float)toPx(data.A + i * h);
              float py = (float)toPy(0);
              graphics.FillEllipse(nodeBrush, px - 2, py - 2, 4, 4);
            }
          }
        }

        graphics.Restore(state);
      }
    }

    private void DrawSimpsonPartitions(
        Graphics graphics, Rectangle plot, IntegralPlotData data,
        int n, double h,
        Func<double, double> toPx, Func<double, double> toPy,
        Brush fillBrush, Pen linePen, Brush nodeBrush)
    {
      if (n % 2 != 0)
        n--;

      if (n <= 300)
      {
        // Каждая пара отрезков заменяется параболой через три точки.
        for (int j = 0; j + 2 <= n; j += 2)
        {
          double x0 = data.A + j * h;
          double x1 = data.A + (j + 1) * h;
          double x2 = data.A + (j + 2) * h;

          double y0 = SafeEvaluate(data.Function, x0);
          double y1 = SafeEvaluate(data.Function, x1);
          double y2 = SafeEvaluate(data.Function, x2);
          if (double.IsNaN(y0) || double.IsNaN(y1) || double.IsNaN(y2))
            continue;

          const int steps = 12;
          PointF[] polygon = new PointF[steps + 3];
          polygon[0] = new PointF((float)toPx(x0), (float)toPy(0));

          for (int k = 0; k <= steps; k++)
          {
            double x = x0 + (x2 - x0) * k / steps;
            double y = Parabola(x0, y0, x1, y1, x2, y2, x);
            polygon[k + 1] = new PointF(
                (float)toPx(x), (float)toPy(y));
          }

          polygon[steps + 2] = new PointF((float)toPx(x2), (float)toPy(0));

          graphics.FillPolygon(fillBrush, polygon);

          PointF[] curve = new PointF[steps + 1];
          for (int k = 0; k <= steps; k++)
            curve[k] = polygon[k + 1];
          graphics.DrawLines(linePen, curve);
        }

        for (int i = 0; i <= n; i++)
        {
          float px = (float)toPx(data.A + i * h);
          float py = (float)toPy(0);
          graphics.FillEllipse(nodeBrush, px - 2.5f, py - 2.5f, 5, 5);
        }
      }
      else
      {
        int stride = Math.Max(1, n / 400);
        for (int i = 0; i <= n; i += stride)
        {
          float px = (float)toPx(data.A + i * h);
          graphics.DrawLine(linePen, px, plot.Top, px, plot.Bottom);
        }
      }
    }

    private void DrawFunction(
        Graphics graphics, Rectangle plot, IntegralPlotData data,
        Func<double, double> toPx, Func<double, double> toPy)
    {
      using (var pen = new Pen(FunctionColor, 2.4f))
      {
        GraphicsState state = graphics.Save();
        graphics.SetClip(plot);

        PointF? previous = null;
        const int samples = 700;

        for (int i = 0; i <= samples; i++)
        {
          double x = data.A + (data.B - data.A) * i / samples;
          double y = SafeEvaluate(data.Function, x);

          if (double.IsNaN(y) || double.IsInfinity(y))
          {
            previous = null;
            continue;
          }

          float px = (float)toPx(x);
          float py = (float)toPy(y);

          if (py < plot.Top - plot.Height * 3 ||
              py > plot.Bottom + plot.Height * 3)
          {
            previous = null;
            continue;
          }

          var point = new PointF(px, py);
          if (previous.HasValue)
            graphics.DrawLine(pen, previous.Value, point);
          previous = point;
        }

        graphics.Restore(state);
      }
    }

    private void DrawAxes(
        Graphics graphics, Rectangle plot, IntegralPlotData data,
        double yMin, double yMax,
        Func<double, double> toPx, Func<double, double> toPy)
    {
      using (var axisPen = new Pen(AxisColor, 1.5f))
      using (var labelFont = new Font("Segoe UI", 8, FontStyle.Bold))
      using (var labelBrush = new SolidBrush(AxisColor))
      {
        if (yMin <= 0 && yMax >= 0)
        {
          float py = (float)toPy(0);
          graphics.DrawLine(axisPen, plot.Left, py, plot.Right, py);
          graphics.DrawString("x", labelFont, labelBrush,
              plot.Right - 12, py - 18);
        }

        if (data.A <= 0 && data.B >= 0)
        {
          float px = (float)toPx(0);
          graphics.DrawLine(axisPen, px, plot.Top, px, plot.Bottom);
          graphics.DrawString("y", labelFont, labelBrush,
              px + 5, plot.Top - 2);
        }

        using (var framePen = new Pen(Color.FromArgb(190, AxisColor), 1))
          graphics.DrawRectangle(framePen, plot);
      }
    }

    private void DrawCaption(
        Graphics graphics, Rectangle bounds, Rectangle plot, IntegralPlotData data)
    {
      string methodName = IntegralSolver.GetMethodName(data.Method);
      string optimal = data.IsOptimal ? " (оптимальное)" : "";
      string value = FormatValue(data.Value);

      string caption = string.Format(
          CultureInfo.InvariantCulture,
          "{0}   n = {1}{2}   I ≈ {3}",
          methodName, data.N, optimal, value);

      int stride = Math.Max(1, (int)Math.Ceiling(data.N / 400.0));
      if (stride > 1)
        caption += "   (показаны не все разбиения)";

      using (var titleFont = new Font("Segoe UI", 9.5f, FontStyle.Bold))
      using (var titleBrush = new SolidBrush(TextColor))
        graphics.DrawString(caption, titleFont, titleBrush,
            bounds.Left + 10, bounds.Top + 6);

      string expression = string.IsNullOrWhiteSpace(data.Expression)
          ? "f(x)"
          : "f(x) = " + data.Expression;
      string subtitle = string.Format(
          CultureInfo.InvariantCulture,
          "{0}   [{1}; {2}]   ε = {3}",
          expression, FormatAxis(data.A), FormatAxis(data.B),
          FormatValue(data.Epsilon));

      using (var subtitleFont = new Font("Segoe UI", 8))
      using (var subtitleBrush = new SolidBrush(MutedTextColor))
        graphics.DrawString(subtitle, subtitleFont, subtitleBrush,
            bounds.Left + 10, bounds.Top + 27);
    }

    private static double Parabola(
        double x0, double y0,
        double x1, double y1,
        double x2, double y2,
        double x)
    {
      double l0 = (x - x1) * (x - x2) / ((x0 - x1) * (x0 - x2));
      double l1 = (x - x0) * (x - x2) / ((x1 - x0) * (x1 - x2));
      double l2 = (x - x0) * (x - x1) / ((x2 - x0) * (x2 - x1));
      return y0 * l0 + y1 * l1 + y2 * l2;
    }

    private static double SafeEvaluate(Func<double, double> function, double x)
    {
      try
      {
        double y = function(x);
        if (double.IsNaN(y) || double.IsInfinity(y))
          return double.NaN;
        return y;
      }
      catch
      {
        return double.NaN;
      }
    }

    private static string FormatAxis(double value)
    {
      if (Math.Abs(value) < 1e-10)
        return "0";
      if (Math.Abs(value) >= 100000 || Math.Abs(value) < 0.001)
        return value.ToString("E1", CultureInfo.InvariantCulture);
      return value.ToString("0.###", CultureInfo.InvariantCulture);
    }

    private static string FormatValue(double value)
    {
      if (double.IsNaN(value) || double.IsInfinity(value))
        return "—";
      return value.ToString("G9", CultureInfo.InvariantCulture);
    }
  }
}
