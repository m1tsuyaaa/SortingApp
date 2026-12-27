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
  /// Данные для графика покоординатного спуска.
  /// </summary>
  public class CoordinateDescentPlotData
  {
    public Func<double, double, double> Function { get; set; }
    public CoordinateDescentResult Result { get; set; }
    public bool ShowContours { get; set; }
    public bool ShowTrajectory { get; set; }
  }

  /// <summary>
  /// Отрисовка линий уровня функции f(x, y) и траектории покоординатного спуска.
  /// </summary>
  public class CoordinateDescentVisualizer
  {
    public Color BackgroundColor = Color.White;
    public Color GridColor = Color.FromArgb(232, 235, 240);
    public Color AxisColor = Color.FromArgb(90, 95, 105);
    public Color TextColor = Color.FromArgb(40, 40, 50);
    public Color MutedTextColor = Color.FromArgb(115, 115, 125);
    public Color XStepColor = Color.FromArgb(35, 105, 200);
    public Color YStepColor = Color.FromArgb(228, 135, 30);
    public Color StartColor = Color.FromArgb(45, 150, 90);
    public Color FinishColor = Color.FromArgb(205, 55, 65);
    public Color ContourLowColor = Color.FromArgb(65, 125, 195);
    public Color ContourHighColor = Color.FromArgb(212, 90, 72);

    private const int ContourColumns = 72;
    private const int ContourRows = 52;
    private const int ContourLevels = 9;

    public void Draw(
        Graphics graphics, Rectangle bounds, CoordinateDescentPlotData data)
    {
      if (graphics == null)
        return;

      using (var background = new SolidBrush(BackgroundColor))
        graphics.FillRectangle(background, bounds);

      if (bounds.Width < 100 || bounds.Height < 100)
        return;

      if (data == null || data.Function == null || data.Result == null)
      {
        DrawMessage(graphics, bounds,
            "Введите функцию f(x, y), начальную точку\n" +
            "и нажмите «Расчёт → Рассчитать» (F5).");
        return;
      }

      graphics.SmoothingMode = SmoothingMode.AntiAlias;
      graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

      Rectangle plot = new Rectangle(
          bounds.Left + 66,
          bounds.Top + 40,
          Math.Max(40, bounds.Width - 92),
          Math.Max(40, bounds.Height - 92));

      double xMin, xMax, yMin, yMax;
      if (!CalculateRange(data.Result, out xMin, out xMax, out yMin, out yMax))
      {
        DrawMessage(graphics, bounds,
            "Диапазон значений слишком велик для отображения.\n" +
            "Проверьте начальную точку и функцию.");
        return;
      }

      Func<double, float> toPx = value =>
          (float)(plot.Left + (value - xMin) / (xMax - xMin) * plot.Width);
      Func<double, float> toPy = value =>
          (float)(plot.Bottom - (value - yMin) / (yMax - yMin) * plot.Height);

      DrawGridAndTicks(graphics, plot, xMin, xMax, yMin, yMax, toPx, toPy);

      if (data.ShowContours)
      {
        DrawContours(graphics, plot, data.Function,
            xMin, xMax, yMin, yMax, toPx, toPy);
      }

      DrawAxes(graphics, plot, xMin, xMax, yMin, yMax, toPx, toPy);

      if (data.ShowTrajectory)
        DrawTrajectory(graphics, plot, data.Result, toPx, toPy);

      DrawLegend(graphics, plot, data);
    }

    private static bool CalculateRange(
        CoordinateDescentResult result,
        out double xMin, out double xMax, out double yMin, out double yMax)
    {
      xMin = result.InitialX;
      xMax = result.InitialX;
      yMin = result.InitialY;
      yMax = result.InitialY;

      bool anyPoint = IsFinite(result.InitialX) && IsFinite(result.InitialY);

      if (result.Steps != null)
      {
        foreach (CoordinateDescentStep step in result.Steps)
        {
          anyPoint |= IncludePoint(step.XStart, step.YStart,
              ref xMin, ref xMax, ref yMin, ref yMax);
          anyPoint |= IncludePoint(step.XAfterX, step.YAfterX,
              ref xMin, ref xMax, ref yMin, ref yMax);
          anyPoint |= IncludePoint(step.XEnd, step.YEnd,
              ref xMin, ref xMax, ref yMin, ref yMax);
        }
      }

      if (!anyPoint)
      {
        xMin = yMin = 0;
        xMax = yMax = 1;
      }

      if (!IsFinite(xMin) || !IsFinite(xMax) ||
          !IsFinite(yMin) || !IsFinite(yMax))
        return false;

      if (!ExpandRange(ref xMin, ref xMax) ||
          !ExpandRange(ref yMin, ref yMax))
        return false;

      double xSpan = xMax - xMin;
      double ySpan = yMax - yMin;
      if (!IsFinite(xSpan) || !IsFinite(ySpan) ||
          xSpan <= 0 || ySpan <= 0)
        return false;

      // Слишком большой диапазон не помещается в линейное преобразование
      // координат и делает график бессмысленным.
      if (xSpan > 1e150 || ySpan > 1e150 ||
          Math.Abs(xMin) > 1e150 || Math.Abs(xMax) > 1e150 ||
          Math.Abs(yMin) > 1e150 || Math.Abs(yMax) > 1e150)
        return false;

      return true;
    }

    private static bool IncludePoint(
        double x, double y,
        ref double xMin, ref double xMax, ref double yMin, ref double yMax)
    {
      if (!IsFinite(x) || !IsFinite(y))
        return false;

      if (x < xMin) xMin = x;
      if (x > xMax) xMax = x;
      if (y < yMin) yMin = y;
      if (y > yMax) yMax = y;
      return true;
    }

    private static bool ExpandRange(ref double min, ref double max)
    {
      double span = max - min;
      double scale = Math.Max(1.0, Math.Max(Math.Abs(min), Math.Abs(max)));

      if (!IsFinite(span))
        return false;

      if (span < 1e-12 * scale)
      {
        double pad = Math.Max(0.5, scale * 0.35);
        min -= pad;
        max += pad;
      }
      else
      {
        double pad = span * 0.25;
        min -= pad;
        max += pad;
      }

      return IsFinite(min) && IsFinite(max) && max > min;
    }

    private void DrawMessage(
        Graphics graphics, Rectangle bounds, string text)
    {
      using (var font = new Font("Segoe UI", 12))
      using (var brush = new SolidBrush(MutedTextColor))
      using (var format = new StringFormat
      {
        Alignment = StringAlignment.Center,
        LineAlignment = StringAlignment.Center
      })
      {
        graphics.DrawString(text, font, brush,
            new RectangleF(bounds.Left + 20, bounds.Top + 20,
                Math.Max(1, bounds.Width - 40), Math.Max(1, bounds.Height - 40)),
            format);
      }
    }

    private void DrawGridAndTicks(
        Graphics graphics, Rectangle plot,
        double xMin, double xMax, double yMin, double yMax,
        Func<double, float> toPx, Func<double, float> toPy)
    {
      using (var gridPen = new Pen(GridColor, 1))
      using (var tickFont = new Font("Segoe UI", 7.5f))
      using (var tickBrush = new SolidBrush(MutedTextColor))
      {
        const int divisions = 5;

        for (int i = 0; i <= divisions; i++)
        {
          double xValue = xMin + (xMax - xMin) * i / divisions;
          float px = toPx(xValue);
          graphics.DrawLine(gridPen, px, plot.Top, px, plot.Bottom);

          string label = FormatAxis(xValue);
          SizeF size = graphics.MeasureString(label, tickFont);
          float labelX = px - size.Width / 2f;
          labelX = Math.Max(labelX, plot.Left - 56f);
          labelX = Math.Min(labelX, plot.Right - size.Width + 8f);
          graphics.DrawString(label, tickFont, tickBrush,
              labelX, plot.Bottom + 5f);
        }

        for (int i = 0; i <= divisions; i++)
        {
          double yValue = yMax - (yMax - yMin) * i / divisions;
          float py = toPy(yValue);
          graphics.DrawLine(gridPen, plot.Left, py, plot.Right, py);

          string label = FormatAxis(yValue);
          SizeF size = graphics.MeasureString(label, tickFont);
          float labelY = py - size.Height / 2f;
          labelY = Math.Max(labelY, plot.Top - 4f);
          labelY = Math.Min(labelY, plot.Bottom - size.Height + 4f);
          graphics.DrawString(label, tickFont, tickBrush,
              plot.Left - 7f - size.Width, labelY);
        }
      }
    }

    private void DrawContours(
        Graphics graphics, Rectangle plot,
        Func<double, double, double> function,
        double xMin, double xMax, double yMin, double yMax,
        Func<double, float> toPx, Func<double, float> toPy)
    {
      var values = new double[ContourColumns, ContourRows];
      var finiteValues = new List<double>(ContourColumns * ContourRows);

      for (int i = 0; i < ContourColumns; i++)
      {
        double x = xMin + (xMax - xMin) * i / (ContourColumns - 1);
        for (int j = 0; j < ContourRows; j++)
        {
          double y = yMin + (yMax - yMin) * j / (ContourRows - 1);
          double value = SafeEvaluate(function, x, y);
          values[i, j] = value;
          if (IsFinite(value))
            finiteValues.Add(value);
        }
      }

      if (finiteValues.Count < 8)
        return;

      finiteValues.Sort();
      double vMin = finiteValues[(int)((finiteValues.Count - 1) * 0.02)];
      double vMax = finiteValues[(int)((finiteValues.Count - 1) * 0.98)];

      if (!(vMax > vMin))
      {
        vMin = finiteValues[0];
        vMax = finiteValues[finiteValues.Count - 1];
        if (!(vMax > vMin))
          return;
      }

      Region oldClip = graphics.Clip;
      graphics.SetClip(plot);
      try
      {
        for (int levelIndex = 1; levelIndex <= ContourLevels; levelIndex++)
        {
          double ratio = (double)levelIndex / (ContourLevels + 1);
          double level = vMin + (vMax - vMin) * ratio;
          Color color = Blend(ContourLowColor, ContourHighColor, ratio);
          using (var pen = new Pen(Color.FromArgb(150, color), 1.05f))
            DrawContourLevel(graphics, plot, values, level, pen);
        }
      }
      finally
      {
        graphics.Clip = oldClip;
      }
    }

    private static void DrawContourLevel(
        Graphics graphics, Rectangle plot,
        double[,] values, double level, Pen pen)
    {
      // Значения в узлах сетки; переводим индексы в пиксели графика.
      Func<int, double, float> gridX = (i, t) =>
          (float)(plot.Left + plot.Width * (i + t) / (ContourColumns - 1));
      Func<int, double, float> gridY = (j, t) =>
          (float)(plot.Bottom - plot.Height * (j + t) / (ContourRows - 1));

      for (int i = 0; i < ContourColumns - 1; i++)
      {
        for (int j = 0; j < ContourRows - 1; j++)
        {
          double v00 = values[i, j];
          double v10 = values[i + 1, j];
          double v01 = values[i, j + 1];
          double v11 = values[i + 1, j + 1];

          if (!IsFinite(v00) || !IsFinite(v10) ||
              !IsFinite(v01) || !IsFinite(v11))
            continue;

          double min = Math.Min(Math.Min(v00, v10), Math.Min(v01, v11));
          double max = Math.Max(Math.Max(v00, v10), Math.Max(v01, v11));
          if (level < min || level > max)
            continue;

          var crossings = new List<PointF>(4);

          PointF p00 = new PointF(gridX(i, 0), gridY(j, 0));
          PointF p10 = new PointF(gridX(i + 1, 0), gridY(j, 0));
          PointF p01 = new PointF(gridX(i, 0), gridY(j + 1, 0));
          PointF p11 = new PointF(gridX(i + 1, 0), gridY(j + 1, 0));

          AddCrossing(crossings, p00, p10, v00, v10, level);
          AddCrossing(crossings, p10, p11, v10, v11, level);
          AddCrossing(crossings, p01, p11, v01, v11, level);
          AddCrossing(crossings, p00, p01, v00, v01, level);

          if (crossings.Count == 2)
          {
            graphics.DrawLine(pen, crossings[0], crossings[1]);
          }
          else if (crossings.Count == 4)
          {
            graphics.DrawLine(pen, crossings[0], crossings[1]);
            graphics.DrawLine(pen, crossings[2], crossings[3]);
          }
        }
      }
    }

    private static void AddCrossing(
        List<PointF> points, PointF start, PointF end,
        double startValue, double endValue, double level)
    {
      if ((startValue < level) == (endValue < level))
        return;

      double denominator = endValue - startValue;
      if (denominator == 0)
        return;

      double t = (level - startValue) / denominator;
      if (t < 0) t = 0;
      if (t > 1) t = 1;

      points.Add(new PointF(
          (float)(start.X + (end.X - start.X) * t),
          (float)(start.Y + (end.Y - start.Y) * t)));
    }

    private void DrawAxes(
        Graphics graphics, Rectangle plot,
        double xMin, double xMax, double yMin, double yMax,
        Func<double, float> toPx, Func<double, float> toPy)
    {
      using (var axisPen = new Pen(Color.FromArgb(190, AxisColor), 1.4f))
      using (var axisBrush = new SolidBrush(AxisColor))
      using (var font = new Font("Segoe UI", 9, FontStyle.Bold | FontStyle.Italic))
      {
        if (xMin < 0 && xMax > 0)
        {
          float px = toPx(0);
          graphics.DrawLine(axisPen, px, plot.Top, px, plot.Bottom);
        }

        if (yMin < 0 && yMax > 0)
        {
          float py = toPy(0);
          graphics.DrawLine(axisPen, plot.Left, py, plot.Right, py);
        }

        graphics.DrawString("x", font, axisBrush, plot.Right - 4f, plot.Bottom + 22f);
        graphics.DrawString("y", font, axisBrush, plot.Left - 12f, plot.Top - 20f);
      }

      using (var borderPen = new Pen(Color.FromArgb(190, 200, 212), 1))
        graphics.DrawRectangle(borderPen, plot);
    }

    private void DrawTrajectory(
        Graphics graphics, Rectangle plot,
        CoordinateDescentResult result,
        Func<double, float> toPx, Func<double, float> toPy)
    {
      PointF previous = new PointF(
          toPx(result.InitialX), toPy(result.InitialY));
      PointF startPoint = previous;
      int stepCount = result.Steps != null ? result.Steps.Count : 0;
      bool drawArrows = stepCount <= 30;
      bool drawDots = stepCount <= 45;

      using (var xPen = new Pen(XStepColor, 2.2f)
      {
        StartCap = LineCap.Round,
        EndCap = LineCap.Round,
        LineJoin = LineJoin.Round
      })
      using (var yPen = new Pen(YStepColor, 2.2f)
      {
        StartCap = LineCap.Round,
        EndCap = LineCap.Round,
        LineJoin = LineJoin.Round
      })
      using (var xDot = new SolidBrush(XStepColor))
      using (var yDot = new SolidBrush(YStepColor))
      {
        if (result.Steps != null)
        {
          foreach (CoordinateDescentStep step in result.Steps)
          {
            PointF afterX = new PointF(toPx(step.XAfterX), toPy(step.YAfterX));
            if (afterX.X != previous.X || afterX.Y != previous.Y)
            {
              DrawSegment(graphics, xPen, previous, afterX,
                  drawArrows && stepCount <= 12);
              if (drawDots)
                FillCircle(graphics, xDot, afterX, 2.6f);
              previous = afterX;
            }

            PointF end = new PointF(toPx(step.XEnd), toPy(step.YEnd));
            if (end.X != previous.X || end.Y != previous.Y)
            {
              DrawSegment(graphics, yPen, previous, end,
                  drawArrows && stepCount <= 12);
              if (drawDots)
                FillCircle(graphics, yDot, end, 2.6f);
              previous = end;
            }
          }
        }

        // Старт и финиш поверх линий траектории.
        DrawMarker(graphics, startPoint, StartColor, 5.2f);
        DrawMarker(graphics, previous, FinishColor, 6.0f);
      }
    }

    private static void DrawSegment(
        Graphics graphics, Pen pen, PointF from, PointF to, bool arrow)
    {
      graphics.DrawLine(pen, from, to);
      if (!arrow)
        return;

      float dx = to.X - from.X;
      float dy = to.Y - from.Y;
      float length = (float)Math.Sqrt(dx * dx + dy * dy);
      if (length < 16f)
        return;

      float ux = dx / length;
      float uy = dy / length;
      float size = Math.Min(9f, length * 0.24f);
      float wing = size * 0.5f;

      PointF left = new PointF(
          to.X - ux * size - uy * wing,
          to.Y - uy * size + ux * wing);
      PointF right = new PointF(
          to.X - ux * size + uy * wing,
          to.Y - uy * size - ux * wing);

      graphics.DrawLine(pen, to, left);
      graphics.DrawLine(pen, to, right);
    }

    private static void DrawMarker(
        Graphics graphics, PointF point, Color color, float radius)
    {
      using (var fill = new SolidBrush(color))
      using (var outline = new Pen(Color.White, 2f))
      {
        FillCircle(graphics, fill, point, radius);
        graphics.DrawEllipse(outline,
            point.X - radius + 1f, point.Y - radius + 1f,
            (radius - 1f) * 2f, (radius - 1f) * 2f);
      }
    }

    private static void FillCircle(
        Graphics graphics, Brush brush, PointF center, float radius)
    {
      graphics.FillEllipse(brush,
          center.X - radius, center.Y - radius,
          radius * 2f, radius * 2f);
    }

    private void DrawLegend(
        Graphics graphics, Rectangle plot, CoordinateDescentPlotData data)
    {
      var rows = new List<string>();
      if (data.ShowTrajectory)
      {
        rows.Add("шаг по X");
        rows.Add("шаг по Y");
        rows.Add("старт");
        rows.Add("финиш");
      }
      else if (data.ShowContours)
      {
        rows.Add("линии уровня f(x, y)");
      }

      if (rows.Count == 0)
        return;

      using (var font = new Font("Segoe UI", 8f))
      {
        float rowHeight = 17f;
        float padding = 9f;
        float sampleWidth = data.ShowTrajectory ? 25f : 13f;
        float textWidth = 0f;
        foreach (string row in rows)
          textWidth = Math.Max(textWidth, graphics.MeasureString(row, font).Width);

        float boxWidth = padding * 2f + sampleWidth + 6f + textWidth;
        float boxHeight = padding * 2f + rows.Count * rowHeight;

        RectangleF box = new RectangleF(
            plot.Right - boxWidth - 10f,
            plot.Top + 10f,
            boxWidth,
            boxHeight);

        using (var boxPath = RoundedRect(box, 5f))
        using (var boxBrush = new SolidBrush(Color.FromArgb(235, 255, 255, 255)))
        using (var boxPen = new Pen(Color.FromArgb(205, 212, 222), 1f))
        {
          graphics.FillPath(boxBrush, boxPath);
          graphics.DrawPath(boxPen, boxPath);
        }

        using (var textBrush = new SolidBrush(TextColor))
        using (var xPen = new Pen(XStepColor, 2.2f))
        using (var yPen = new Pen(YStepColor, 2.2f))
        using (var startBrush = new SolidBrush(StartColor))
        using (var finishBrush = new SolidBrush(FinishColor))
        using (var contourLow = new Pen(Color.FromArgb(160, ContourLowColor), 1.4f))
        {
          for (int i = 0; i < rows.Count; i++)
          {
            float cy = box.Top + padding + rowHeight * i + rowHeight / 2f;
            float sampleLeft = box.Left + padding;
            float textLeft = sampleLeft + sampleWidth + 6f;

            if (data.ShowTrajectory)
            {
              if (i == 0)
                graphics.DrawLine(xPen, sampleLeft, cy, sampleLeft + sampleWidth, cy);
              else if (i == 1)
                graphics.DrawLine(yPen, sampleLeft, cy, sampleLeft + sampleWidth, cy);
              else if (i == 2)
                FillCircle(graphics, startBrush,
                    new PointF(sampleLeft + sampleWidth / 2f, cy), 4.2f);
              else if (i == 3)
                FillCircle(graphics, finishBrush,
                    new PointF(sampleLeft + sampleWidth / 2f, cy), 4.6f);
            }
            else if (i == 0)
            {
              graphics.DrawLine(contourLow,
                  sampleLeft, cy - 3f, sampleLeft + 8f, cy - 3f);
              graphics.DrawLine(contourLow,
                  sampleLeft, cy + 1f, sampleLeft + 8f, cy + 1f);
            }

            graphics.DrawString(rows[i], font, textBrush,
                textLeft, cy - rowHeight / 2f + 1f);
          }
        }
      }
    }

    private static GraphicsPath RoundedRect(RectangleF rect, float radius)
    {
      float diameter = radius * 2f;
      var path = new GraphicsPath();
      path.AddArc(rect.Left, rect.Top, diameter, diameter, 180, 90);
      path.AddArc(rect.Right - diameter, rect.Top, diameter, diameter, 270, 90);
      path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
      path.AddArc(rect.Left, rect.Bottom - diameter, diameter, diameter, 90, 90);
      path.CloseFigure();
      return path;
    }

    private static Color Blend(Color low, Color high, double ratio)
    {
      ratio = Math.Max(0, Math.Min(1, ratio));
      return Color.FromArgb(
          (int)Math.Round(low.R + (high.R - low.R) * ratio),
          (int)Math.Round(low.G + (high.G - low.G) * ratio),
          (int)Math.Round(low.B + (high.B - low.B) * ratio));
    }

    private static double SafeEvaluate(
        Func<double, double, double> function, double x, double y)
    {
      try
      {
        double value = function(x, y);
        return IsFinite(value) ? value : double.NaN;
      }
      catch
      {
        return double.NaN;
      }
    }

    private static string FormatAxis(double value)
    {
      if (Math.Abs(value) < 1e-12)
        return "0";

      double abs = Math.Abs(value);
      if (abs >= 1e5 || abs < 1e-3)
        return value.ToString("G3", CultureInfo.InvariantCulture);

      return value.ToString("0.####", CultureInfo.InvariantCulture);
    }

    private static bool IsFinite(double value)
    {
      return !double.IsNaN(value) && !double.IsInfinity(value);
    }
  }
}
