using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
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

    /// <summary>
    /// Коэффициенты многочлена в стандартном виде:
    /// f(x) = a0 + a1·x + a2·x².
    /// </summary>
    public double[] Coefficients { get; set; }

    public double SSE { get; set; }
    public bool Success { get; set; }
    public string ErrorMessage { get; set; }

    /// <summary>
    /// Признак переполнения SSE (сумма квадратов не помещается в double).
    /// Коэффициенты при этом остаются корректными.
    /// </summary>
    public bool SseOverflow { get; set; }

    // Модель во внутренней центрированной форме:
    // f(x) = b0 + b1·u + b2·u², где u = (x - Center) / Scale.
    // Такое представление устойчиво при больших смещениях x.
    internal double[] CenteredCoefficients { get; set; }
    internal double Center { get; set; }
    internal double Scale { get; set; }
    internal bool HasCenteredModel { get; set; }

    /// <summary>
    /// Значение аппроксимирующего многочлена в точке x.
    /// </summary>
    public double Evaluate(double x)
    {
      if (!Success)
        return double.NaN;

      if (HasCenteredModel && CenteredCoefficients != null &&
          Scale != 0 && !double.IsNaN(Scale) && !double.IsInfinity(Scale))
      {
        double u = (x - Center) / Scale;
        if (double.IsNaN(u) || double.IsInfinity(u))
          return double.NaN;
        return Horner(CenteredCoefficients, u);
      }

      if (Coefficients == null)
        return double.NaN;
      return Horner(Coefficients, x);
    }

    /// <summary>
    /// Строка с формулой многочлена.
    /// </summary>
    public string GetFormula()
    {
      if (!Success || Coefficients == null)
        return "—";

      var builder = new StringBuilder("f(x) = ");
      bool hasTerm = false;

      for (int i = 0; i < Coefficients.Length; i++)
      {
        double value = Coefficients[i];
        if (value == 0)
          continue;

        bool negative = value < 0;
        double abs = Math.Abs(value);

        if (!hasTerm)
        {
          if (negative)
            builder.Append("−");
        }
        else
        {
          builder.Append(negative ? " − " : " + ");
        }

        if (i == 0)
        {
          builder.Append(Format(abs));
        }
        else
        {
          if (abs != 1.0)
            builder.Append(Format(abs)).Append('·');

          builder.Append(i == 1 ? "x" : "x²");
        }

        hasTerm = true;
      }

      if (!hasTerm)
        builder.Append('0');

      return builder.ToString();
    }

    private static double Horner(double[] coefficients, double x)
    {
      double result = 0;
      for (int i = coefficients.Length - 1; i >= 0; i--)
        result = result * x + coefficients[i];
      return result;
    }

    private static string Format(double value)
    {
      if (value == 0)
        return "0";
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
    /// Перед построением системы x центрируется и масштабируется,
    /// а правая часть нормируется — это устраняет катастрофическую
    /// потерю точности при больших смещениях и малых диапазонах x.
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

      // Проверяем корректность значений и находим диапазон x,
      // а также максимальный |y| для нормировки правой части.
      double xMin = double.MaxValue;
      double xMax = double.MinValue;
      double maxAbsY = 0;

      foreach (Point2D point in points)
      {
        if (point == null ||
            double.IsNaN(point.X) || double.IsInfinity(point.X) ||
            double.IsNaN(point.Y) || double.IsInfinity(point.Y))
        {
          result.ErrorMessage = "Среди точек есть некорректные значения.";
          return result;
        }

        xMin = Math.Min(xMin, point.X);
        xMax = Math.Max(xMax, point.X);
        maxAbsY = Math.Max(maxAbsY, Math.Abs(point.Y));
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

      // Центр и полудлина диапазона. Вычисление через полусумму
      // не переполняется даже для границ порядка ±double.MaxValue.
      double center = 0.5 * xMin + 0.5 * xMax;
      double scale = Math.Max(xMax - center, center - xMin);

      if (!IsFinite(center) || !IsFinite(scale) || scale <= 0)
      {
        result.ErrorMessage =
            "Не удалось масштабировать значения x: диапазон слишком велик " +
            "или неразличим в double.";
        return result;
      }

      int size = degree + 1;
      int maxPower = degree * 2;
      double[] sums = new double[maxPower + 1];
      double[] right = new double[size];

      foreach (Point2D point in points)
      {
        double u = (point.X - center) / scale;
        if (!IsFinite(u))
        {
          result.ErrorMessage =
              "Не удалось вычислить нормированные значения x.";
          return result;
        }

        double normalizedY = maxAbsY == 0 ? 0 : point.Y / maxAbsY;
        double power = 1;

        for (int k = 0; k <= maxPower; k++)
        {
          sums[k] += power;
          if (k <= degree)
            right[k] += normalizedY * power;
          power *= u;
        }
      }

      // Переходим к средним значениям: матрица нормальной системы
      // имеет элементы порядка 1, порог вырожденности не зависит
      // от числа точек.
      for (int k = 0; k < sums.Length; k++)
        sums[k] /= points.Count;
      for (int k = 0; k < right.Length; k++)
        right[k] /= points.Count;

      var matrix = new double[size, size];
      for (int row = 0; row < size; row++)
      {
        for (int col = 0; col < size; col++)
          matrix[row, col] = sums[row + col];
      }

      double[] centered;
      string error;
      if (!SolveGauss(matrix, right, out centered, out error))
      {
        result.ErrorMessage = error;
        return result;
      }

      if (maxAbsY != 0)
      {
        for (int i = 0; i < centered.Length; i++)
          centered[i] *= maxAbsY;
      }

      for (int i = 0; i < centered.Length; i++)
      {
        if (!IsFinite(centered[i]))
        {
          result.ErrorMessage =
              "Коэффициенты модели выходят за пределы double. " +
              "Уменьшите масштаб значений x и y.";
          return result;
        }
      }

      double[] coefficients;
      if (!ConvertToPowerBasis(
          centered, center, scale, degree, out coefficients, out error))
      {
        result.ErrorMessage = error;
        return result;
      }

      result.Coefficients = coefficients;
      result.CenteredCoefficients = centered;
      result.Center = center;
      result.Scale = scale;
      result.HasCenteredModel = true;
      // Evaluate проверяет Success, поэтому флаг нужно выставить
      // до вычисления суммы квадратов отклонений.
      result.Success = true;
      result.SSE = CalculateSse(points, result);
      result.SseOverflow = double.IsNaN(result.SSE) ||
                           double.IsInfinity(result.SSE);
      return result;
    }

    /// <summary>
    /// Число различных значений x (точное сравнение double).
    /// </summary>
    private static int CountUniqueX(IList<Point2D> points)
    {
      var values = new HashSet<double>();
      foreach (Point2D point in points)
        values.Add(point.X);
      return values.Count;
    }

    /// <summary>
    /// Переводит коэффициенты центрированной модели
    /// b0 + b1·u + b2·u², u = (x - center) / scale,
    /// в стандартные коэффициенты a0 + a1·x + a2·x².
    /// </summary>
    private static bool ConvertToPowerBasis(
        double[] centered, double center, double scale, int degree,
        out double[] coefficients, out string error)
    {
      coefficients = null;
      error = null;

      double invScale = 1.0 / scale;
      double centerOverScale = center * invScale;

      var result = new double[degree + 1];
      result[0] = centered[0];

      if (degree >= 1)
      {
        result[0] -= centered[1] * centerOverScale;
        result[1] = centered[1] * invScale;
      }

      if (degree >= 2)
      {
        result[0] += centered[2] * centerOverScale * centerOverScale;
        result[1] -= 2.0 * centered[2] * centerOverScale * invScale;
        result[2] = centered[2] * invScale * invScale;
      }

      for (int i = 0; i < result.Length; i++)
      {
        if (!IsFinite(result[i]))
        {
          error = "Стандартная запись коэффициентов переполнена. " +
              "Значения x слишком велики; уменьшите их смещение.";
          return false;
        }
      }

      coefficients = result;
      return true;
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
          if (factor == 0)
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
        if (!IsFinite(solution[row]))
        {
          error = "При решении нормальной системы получено переполнение.";
          solution = null;
          return false;
        }
      }

      return true;
    }

    /// <summary>
    /// Сумма квадратов отклонений с компенсированным суммированием.
    /// Вычисляется по центрированной модели, чтобы не терять точность
    /// при больших смещениях x.
    /// </summary>
    private static double CalculateSse(
        IList<Point2D> points, LeastSquaresResult result)
    {
      double sum = 0;
      double correction = 0;

      foreach (Point2D point in points)
      {
        double predicted = result.Evaluate(point.X);
        double residual = point.Y - predicted;
        if (double.IsNaN(residual) || double.IsInfinity(residual))
          return double.NaN;

        double square = residual * residual;
        if (double.IsNaN(square))
          return double.NaN;

        double y = square - correction;
        double t = sum + y;
        correction = (t - sum) - y;
        sum = t;

        if (double.IsInfinity(sum))
          return double.PositiveInfinity;
      }

      return sum < 0 ? 0 : sum;
    }

    private static bool IsFinite(double value)
    {
      return !double.IsNaN(value) && !double.IsInfinity(value);
    }
  }
}
