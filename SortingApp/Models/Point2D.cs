using System;
using System.Globalization;

namespace SortingApp.Models
{
  /// <summary>
  /// Точка с вещественными координатами (x, y).
  /// </summary>
  public class Point2D
  {
    public double X { get; set; }
    public double Y { get; set; }

    public Point2D()
    {
    }

    public Point2D(double x, double y)
    {
      X = x;
      Y = y;
    }

    public override string ToString()
    {
      return string.Format(
          CultureInfo.InvariantCulture,
          "({0:G8}; {1:G8})", X, Y);
    }
  }
}
