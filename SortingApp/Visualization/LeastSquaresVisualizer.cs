using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using SortingApp.Models;
using SortingApp.Numeric;

namespace SortingApp.Visualization
{
  /// <summary>
  /// Данные для графика МНК.
  /// </summary>
  public class LeastSquaresPlotData
  {
    public IList<Point2D> Points { get; set; }
    public LeastSquaresResult Linear { get; set; }
    public LeastSquaresResult Quadratic { get; set; }
    public bool ShowLinear { get; set; }
    public bool ShowQuadratic { get; set; }
  }

  /// <summary>
  /// Отрисовка точек и аппроксимирующих кривых на PictureBox.
  /// </summary>
  public class LeastSquaresVisualizer
  {
    public Color BackgroundColor = Color.White;
    public Color GridColor = Color.FromArgb(232, 235, 240);
    public Color AxisColor = Color.FromArgb(90, 95, 105);
    public Color TextColor = Color.FromArgb(40, 40, 50);
    public Color MutedTextColor = Color.FromArgb(110, 110, 120);
    public Color PointColor = Color.FromArgb(205, 60, 70);
    public Color LinearColor = Color.FromArgb(38, 100, 190);
    public Color QuadraticColor = Color.FromArgb(235, 140, 35);

    public void Draw(Graphics graphics, Rectangle bounds, LeastSquaresPlotData data)
    {
      if (graphics == null)
        return;

      using (var background = new SolidBrush(BackgroundColor))
        graphics.FillRectangle(background, bounds);

      if (bounds.Width < 80 || bounds.Height < 80)
        return;

      if (data == null || data.Points == null || data.Points.Count == 0)
      {
        DrawPlaceholder(graphics, bounds);
        return;
      }

      graphics.SmoothingMode = SmoothingMode.AntiAlias;
      graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

      Rectangle plot = new Rectangle(
          bounds.Left + 64,
          bounds.Top + 52,
          Math.Max(40, bounds.Width - 88),
          Math.Max(40, bounds.Height - 104));

      double xMin, xMax, yMin, yMax;
      CalculateRange(data, plot, out xMin, out xMax, out yMin, out yMax);

      if (!IsFinite(xMin) || !IsFinite(xMax) ||
          !IsFinite(yMin) || !IsFinite(yMax) ||
          !IsFinite(xMax - xMin) || !IsFinite(yMax - yMin) ||
          xMax - xMin <= 0 || yMax - yMin <= 0)
      {
        DrawMessage(graphics, bounds,
            "Диапазон значений слишком велик для отображения.\n" +
            "Уменьшите масштаб исходных данных.");
        return;
      }

      Func<double, double> toPx = x =>
          plot.Left + (x - xMin) / (xMax - xMin) * plot.Width;
      Func<double, double> toPy = y =>
          plot.Bottom - (y - yMin) / (yMax - yMin) * plot.Height;

      DrawGridAndTicks(graphics, plot, xMin, xMax, yMin, yMax, toPx, toPy);
      DrawCurves(graphics, plot, data, xMin, xMax, toPx, toPy);
      DrawPoints(graphics, plot, data, toPx, toPy);
      DrawAxes(graphics, plot, xMin, xMax, yMin, yMax, toPx, toPy);
      DrawTitle(graphics, bounds, data);
      DrawLegend(graphics, plot, data);
    }

    private void DrawPlaceholder(Graphics graphics, Rectangle bounds)
    {
      DrawMessage(graphics, bounds,
          "Добавьте точки (x, y) в таблицу или загрузите данные,\n" +
          "затем нажмите «Рассчитать».");
    }

    private void DrawMessage(
        Graphics graphics, Rectangle bounds, string text)
    {
      using (var font = new Font("Segoe UI", 12))
      using (var brush = new SolidBrush(MutedTextColor))
      {
        SizeF size = graphics.MeasureString(text, font);
        graphics.DrawString(text, font, brush,
            bounds.Left + (bounds.Width - size.Width) / 2,
            bounds.Top + (bounds.Height - size.Height) / 2);
      }
    }

    private void CalculateRange(
        LeastSquaresPlotData data, Rectangle plot,
        out double xMin, out double xMax,
        out double yMin, out double yMax)
    {
      xMin = double.MaxValue;
      xMax = double.MinValue;
      yMin = double.MaxValue;
      yMax = double.MinValue;

      foreach (Point2D point in data.Points)
      {
        xMin = Math.Min(xMin, point.X);
        xMax = Math.Max(xMax, point.X);
        yMin = Math.Min(yMin, point.Y);
        yMax = Math.Max(yMax, point.Y);
      }

      if (xMax - xMin < 1e-12)
      {
        xMin -= 1;
        xMax += 1;
      }

      // Учитываем значения кривых на всём диапазоне x.
      const int samples = 200;
      if (data.ShowLinear && data.Linear != null && data.Linear.Success)
      {
        IncludeCurve(data.Linear, xMin, xMax, samples, ref yMin, ref yMax);
      }

      if (data.ShowQuadratic && data.Quadratic != null && data.Quadratic.Success)
      {
        IncludeCurve(data.Quadratic, xMin, xMax, samples, ref yMin, ref yMax);
      }

      if (yMax - yMin < 1e-12)
      {
        yMin -= 1;
        yMax += 1;
      }

      double xSpan = xMax - xMin;
      double ySpan = yMax - yMin;

      // Оси координат показываем, если нуль не слишком далеко.
      if (xMin > 0 && xMin < xSpan * 1.5)
        xMin = 0;
      if (xMax < 0 && -xMax < xSpan * 1.5)
        xMax = 0;
      if (yMin > 0 && yMin < ySpan * 1.5)
        yMin = 0;
      if (yMax < 0 && -yMax < ySpan * 1.5)
        yMax = 0;

      xSpan = xMax - xMin;
      ySpan = yMax - yMin;

      xMin -= xSpan * 0.06;
      xMax += xSpan * 0.06;
      yMin -= ySpan * 0.08;
      yMax += ySpan * 0.08;
    }

    private static void IncludeCurve(
        LeastSquaresResult result, double xMin, double xMax, int samples,
        ref double yMin, ref double yMax)
    {
      for (int i = 0; i <= samples; i++)
      {
        double x = xMin + (xMax - xMin) * i / samples;
        double y = result.Evaluate(x);
        if (double.IsNaN(y) || double.IsInfinity(y))
          continue;

        yMin = Math.Min(yMin, y);
        yMax = Math.Max(yMax, y);
      }
    }

    private void DrawGridAndTicks(
        Graphics graphics, Rectangle plot,
        double xMin, double xMax, double yMin, double yMax,
        Func<double, double> toPx, Func<double, double> toPy)
    {
      using (var gridPen = new Pen(GridColor, 1))
      using (var tickFont = new Font("Segoe UI", 7.5f))
      using (var tickBrush = new SolidBrush(MutedTextColor))
      {
        const int divisions = 5;

        for (int i = 0; i <= divisions; i++)
        {
          double xValue = xMin + (xMax - xMin) * i / divisions;
          float px = (float)toPx(xValue);
          graphics.DrawLine(gridPen, px, plot.Top, px, plot.Bottom);

          string label = FormatAxis(xValue);
          SizeF size = graphics.MeasureString(label, tickFont);
          float labelX = px - size.Width / 2f;
          labelX = Math.Max(labelX, plot.Left - 60f);
          labelX = Math.Min(labelX, plot.Right - size.Width + 12f);
          graphics.DrawString(label, tickFont, tickBrush,
              labelX, plot.Bottom + 4);
        }

        for (int i = 0; i <= divisions; i++)
        {
          double yValue = yMax - (yMax - yMin) * i / divisions;
          float py = (float)toPy(yValue);
          graphics.DrawLine(gridPen, plot.Left, py, plot.Right, py);

          string label = FormatAxis(yValue);
          SizeF size = graphics.MeasureString(label, tickFont);
          float labelY = Math.Max(plot.Left - size.Width - 5f, 2f);
          graphics.DrawString(label, tickFont, tickBrush,
              labelY, py - size.Height / 2f);
        }
      }
    }

    private void DrawCurves(
        Graphics graphics, Rectangle plot, LeastSquaresPlotData data,
        double xMin, double xMax,
        Func<double, double> toPx, Func<double, double> toPy)
    {
      GraphicsState state = graphics.Save();
      graphics.SetClip(plot);

      if (data.ShowLinear && data.Linear != null && data.Linear.Success)
      {
        using (var pen = new Pen(LinearColor, 2.8f))
          DrawCurve(graphics, pen, data.Linear, xMin, xMax, toPx, toPy);
      }

      if (data.ShowQuadratic && data.Quadratic != null && data.Quadratic.Success)
      {
        using (var pen = new Pen(QuadraticColor, 2.4f))
        {
          pen.DashStyle = DashStyle.Dash;
          pen.DashPattern = new float[] { 6f, 3f };
          DrawCurve(graphics, pen, data.Quadratic, xMin, xMax, toPx, toPy);
        }
      }

      graphics.Restore(state);
    }

    private static void DrawCurve(
        Graphics graphics, Pen pen, LeastSquaresResult result,
        double xMin, double xMax,
        Func<double, double> toPx, Func<double, double> toPy)
    {
      const int samples = 400;
      PointF? previous = null;

      for (int i = 0; i <= samples; i++)
      {
        double x = xMin + (xMax - xMin) * i / samples;
        double y = result.Evaluate(x);

        if (double.IsNaN(y) || double.IsInfinity(y))
        {
          previous = null;
          continue;
        }

        var point = new PointF((float)toPx(x), (float)toPy(y));
        if (previous.HasValue)
          graphics.DrawLine(pen, previous.Value, point);
        previous = point;
      }
    }

    private void DrawPoints(
        Graphics graphics, Rectangle plot, LeastSquaresPlotData data,
        Func<double, double> toPx, Func<double, double> toPy)
    {
      using (var brush = new SolidBrush(PointColor))
      using (var outline = new Pen(Color.White, 1.5f))
      {
        GraphicsState state = graphics.Save();
        graphics.SetClip(plot);

        foreach (Point2D point in data.Points)
        {
          if (double.IsNaN(point.X) || double.IsNaN(point.Y))
            continue;

          float px = (float)toPx(point.X);
          float py = (float)toPy(point.Y);

          graphics.FillEllipse(brush, px - 4, py - 4, 8, 8);
          graphics.DrawEllipse(outline, px - 4, py - 4, 8, 8);
        }

        graphics.Restore(state);
      }
    }

    private void DrawAxes(
        Graphics graphics, Rectangle plot,
        double xMin, double xMax, double yMin, double yMax,
        Func<double, double> toPx, Func<double, double> toPy)
    {
      using (var axisPen = new Pen(AxisColor, 1.5f))
      using (var framePen = new Pen(Color.FromArgb(190, AxisColor), 1))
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

        if (xMin <= 0 && xMax >= 0)
        {
          float px = (float)toPx(0);
          graphics.DrawLine(axisPen, px, plot.Top, px, plot.Bottom);
          graphics.DrawString("y", labelFont, labelBrush,
              px + 5, plot.Top - 2);
        }

        graphics.DrawRectangle(framePen, plot);
      }
    }

    private void DrawTitle(
        Graphics graphics, Rectangle bounds, LeastSquaresPlotData data)
    {
      using (var font = new Font("Segoe UI", 10, FontStyle.Bold))
      using (var brush = new SolidBrush(TextColor))
      {
        graphics.DrawString("Метод наименьших квадратов", font, brush,
            bounds.Left + 10, bounds.Top + 7);
      }

      using (var font = new Font("Segoe UI", 8))
      using (var brush = new SolidBrush(MutedTextColor))
      {
        string text = string.Format(
            CultureInfo.InvariantCulture,
            "Исходных точек: {0}", data.Points.Count);
        graphics.DrawString(text, font, brush,
            bounds.Left + 10, bounds.Top + 29);
      }
    }

    private void DrawLegend(
        Graphics graphics, Rectangle plot, LeastSquaresPlotData data)
    {
      var lines = new List<string>();
      lines.Add("● Исходные точки");

      if (data.ShowLinear && data.Linear != null && data.Linear.Success)
      {
        lines.Add("━━ Линейная (n=1), SSE=" +
            FormatValue(data.Linear.SSE));
      }

      if (data.ShowQuadratic && data.Quadratic != null && data.Quadratic.Success)
      {
        lines.Add("┅┅ Квадратичная (n=2), SSE=" +
            FormatValue(data.Quadratic.SSE));
      }

      using (var font = new Font("Segoe UI", 8.5f))
      using (var textBrush = new SolidBrush(TextColor))
      using (var background = new SolidBrush(Color.FromArgb(235, 255, 255, 255)))
      using (var border = new Pen(Color.FromArgb(180, 190, 200), 1))
      {
        float width = 0;
        foreach (string line in lines)
          width = Math.Max(width, graphics.MeasureString(line, font).Width);

        float height = lines.Count * 18 + 12;
        float left = plot.Left + 10;
        float top = plot.Top + 10;

        RectangleF box = new RectangleF(
            left, top, width + 24, height);
        graphics.FillRectangle(background, box);
        graphics.DrawRectangle(border,
            box.Left, box.Top, box.Width, box.Height);

        for (int i = 0; i < lines.Count; i++)
        {
          Color color = PointColor;
          if (lines[i].StartsWith("━━"))
            color = LinearColor;
          else if (lines[i].StartsWith("┅┅"))
            color = QuadraticColor;

          using (var brush = new SolidBrush(color))
          {
            graphics.FillRectangle(brush,
                left + 6, top + 8 + i * 18, 8, 8);
          }

          graphics.DrawString(lines[i], font, textBrush,
              left + 20, top + 4 + i * 18);
        }
      }
    }

    private static bool IsFinite(double value)
    {
      return !double.IsNaN(value) && !double.IsInfinity(value);
    }

    private static string FormatAxis(double value)
    {
      if (Math.Abs(value) < 1e-10)
        return "0";
      // Для очень больших и очень малых значений сохраняем
      // значащие цифры, иначе соседние деления оси при большом
      // смещении (например, 1e8 ± 5) выглядели бы одинаково.
      if (Math.Abs(value) >= 100000 || Math.Abs(value) < 0.001)
        return value.ToString("G10", CultureInfo.InvariantCulture);
      return value.ToString("0.###", CultureInfo.InvariantCulture);
    }

    private static string FormatValue(double value)
    {
      if (double.IsNaN(value) || double.IsInfinity(value))
        return "—";
      return value.ToString("G8", CultureInfo.InvariantCulture);
    }
  }
}
