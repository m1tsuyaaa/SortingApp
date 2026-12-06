using System;
using System.Collections.Generic;
using System.Globalization;
using SortingApp.Models;

namespace SortingApp.Numeric
{
  /// <summary>
  /// Результат аппроксимации методом наименьших квадратов.
  /// </summary>
  public class LeastSquaresResult
  {
    public int Degree { get; set; }
    public int PointCount { get; set; }
    public double[] Coefficients { get; set; }
    public double SSE { get; set; }
    public bool Success { get; set; }
    public string ErrorMessage { get; set; }

    /// <summary>
    /// Значение аппроксимирующего многочлена в точке x.
    /// </summary>
    public double Evaluate(double x)
    {
      if (Coefficients == null || !Success)
        return double.NaN;

      double result = 0;
      double power = 1;

      for (int i = 0; i < Coefficients.Length; i++)
      {
        result += Coefficients[i] * power;
        power *= x;
      }

      return result;
    }

    /// <summary>
    /// Строка с формулой многочлена.
    /// </summary>
    public string GetFormula()
    {
      if (!Success || Coefficients == null)
        return "—";

      if (Coefficients.Length == 2)
      {
        return string.Format(
            CultureInfo.InvariantCulture,
            "f(x) = {0} + {1}·x",
            Format(Coefficients[0]), Format(Coefficients[1]));
      }

      if (Coefficients.Length == 3)
      {
        return string.Format(
            CultureInfo.InvariantCulture,
            "f(x) = {0} + {1}·x + {2}·x²",
            Format(Coefficients[0]),
            Format(Coefficients[1]),
            Format(Coefficients[2]));
      }

      return "—";
    }

    private static string Format(double value)
    {
      return value.ToString("G10", CultureInfo.InvariantCulture);
    }
  }

  /// <summary>
  /// Метод наименьших квадратов для линейной и квадратичной моделей.
  /// </summary>
  public static class LeastSquaresSolver
  {
    /// <summary>
    /// Линейная аппроксимация f(x) = a0 + a1*x.
    /// </summary>
    public static LeastSquaresResult FitLinear(IList<Point2D> points)
    {
      return Fit(points, 1);
    }

    /// <summary>
    /// Квадратичная аппроксимация f(x) = a0 + a1*x + a2*x².
    /// </summary>
    public static LeastSquaresResult FitQuadratic(IList<Point2D> points)
    {
      return Fit(points, 2);
    }

    /// <summary>
    /// Общий алгоритм МНК через нормальную систему уравнений.
    /// </summary>
    private static LeastSquaresResult Fit(IList<Point2D> points, int degree)
    {
      var result = new LeastSquaresResult
      {
        Degree = degree,
        PointCount = points == null ? 0 : points.Count,
        Success = false
      };

      if (points == null || points.Count == 0)
      {
        result.ErrorMessage = "Список точек пуст.";
        return result;
      }

      int requiredPoints = degree + 1;
      if (points.Count < requiredPoints)
      {
        result.ErrorMessage = string.Format(
            CultureInfo.InvariantCulture,
            "Для степени n={0} нужно минимум {1} точки, а задано {2}.",
            degree, requiredPoints, points.Count);
        return result;
      }

      // Проверяем корректность значений.
      foreach (Point2D point in points)
      {
        if (point == null ||
            double.IsNaN(point.X) || double.IsInfinity(point.X) ||
            double.IsNaN(point.Y) || double.IsInfinity(point.Y))
        {
          result.ErrorMessage = "Среди точек есть некорректные значения.";
          return result;
        }
      }

      int uniqueX = CountUniqueX(points);
      if (uniqueX < requiredPoints)
      {
        result.ErrorMessage = string.Format(
            CultureInfo.InvariantCulture,
            "Недостаточно различных значений x: {0}. " +
            "Для степени n={1} требуется минимум {2}.",
            uniqueX, degree, requiredPoints);
        return result;
      }

      int size = degree + 1;
      int maxPower = degree * 2;

      // Суммы степеней x и правые части нормальной системы.
      double[] sums = new double[maxPower + 1];
      double[] right = new double[size];

      foreach (Point2D point in points)
      {
        double power = 1;
        for (int k = 0; k <= maxPower; k++)
        {
          sums[k] += power;
          if (k <= degree)
            right[k] += point.Y * power;
          power *= point.X;
        }
      }

      double[,] matrix = new double[size, size];
      for (int row = 0; row < size; row++)
      {
        for (int col = 0; col < size; col++)
          matrix[row, col] = sums[row + col];
      }

      double[] coefficients;
      string error;
      if (!SolveGauss(matrix, right, out coefficients, out error))
      {
        result.ErrorMessage = error;
        return result;
      }

      for (int i = 0; i < coefficients.Length; i++)
      {
        if (double.IsNaN(coefficients[i]) ||
            double.IsInfinity(coefficients[i]))
        {
          result.ErrorMessage =
              "Система оказалась вырожденной: коэффициенты не определены.";
          return result;
        }
      }

      result.Coefficients = coefficients;
      result.SSE = CalculateSse(points, coefficients);
      result.Success = true;
      return result;
    }

    /// <summary>
    /// Число различных значений x (с учётом допуска).
    /// </summary>
    private static int CountUniqueX(IList<Point2D> points)
    {
      var values = new List<double>();
      foreach (Point2D point in points)
        values.Add(point.X);

      values.Sort();

      int count = 0;
      double last = 0;
      for (int i = 0; i < values.Count; i++)
      {
        if (i == 0 ||
            Math.Abs(values[i] - last) >
            1e-12 * Math.Max(1.0, Math.Abs(values[i])))
        {
          count++;
          last = values[i];
        }
      }

      return count;
    }

    /// <summary>
    /// Решение СЛАУ методом Гаусса с выбором главного элемента по столбцу.
    /// </summary>
    private static bool SolveGauss(
        double[,] matrix, double[] right,
        out double[] solution, out string error)
    {
      solution = null;
      error = null;

      int n = right.Length;
      double maxAbs = 0;
      for (int i = 0; i < n; i++)
        for (int j = 0; j < n; j++)
          maxAbs = Math.Max(maxAbs, Math.Abs(matrix[i, j]));

      double tolerance = 1e-12 * Math.Max(1.0, maxAbs);
      var a = (double[,])matrix.Clone();
      var b = (double[])right.Clone();

      for (int col = 0; col < n; col++)
      {
        int pivotRow = col;
        double pivotValue = Math.Abs(a[col, col]);

        for (int row = col + 1; row < n; row++)
        {
          double candidate = Math.Abs(a[row, col]);
          if (candidate > pivotValue)
          {
            pivotValue = candidate;
            pivotRow = row;
          }
        }

        if (pivotValue < tolerance)
        {
          error =
              "Нормальная система вырождена. " +
              "Проверьте, что значения x различны и точки не лежат " +
              "на прямой/параболе меньшей степени.";
          return false;
        }

        if (pivotRow != col)
        {
          for (int j = col; j < n; j++)
          {
            double tmp = a[col, j];
            a[col, j] = a[pivotRow, j];
            a[pivotRow, j] = tmp;
          }

          double tmpRight = b[col];
          b[col] = b[pivotRow];
          b[pivotRow] = tmpRight;
        }

        for (int row = col + 1; row < n; row++)
        {
          double factor = a[row, col] / a[col, col];
          if (Math.Abs(factor) < 1e-18)
            continue;

          for (int j = col; j < n; j++)
            a[row, j] -= factor * a[col, j];
          b[row] -= factor * b[col];
        }
      }

      solution = new double[n];
      for (int row = n - 1; row >= 0; row--)
      {
        double sum = b[row];
        for (int col = row + 1; col < n; col++)
          sum -= a[row, col] * solution[col];

        if (Math.Abs(a[row, row]) < tolerance)
        {
          error = "Нулевой диагональный элемент при обратном ходе.";
          solution = null;
          return false;
        }

        solution[row] = sum / a[row, row];
      }

      return true;
    }

    private static double CalculateSse(
        IList<Point2D> points, double[] coefficients)
    {
      double sse = 0;

      foreach (Point2D point in points)
      {
        double predicted = 0;
        double power = 1;

        for (int i = 0; i < coefficients.Length; i++)
        {
          predicted += coefficients[i] * power;
          power *= point.X;
        }

        double residual = point.Y - predicted;
        sse += residual * residual;
      }

      return sse;
    }
  }
}
