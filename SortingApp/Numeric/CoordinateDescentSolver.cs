using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;

namespace SortingApp.Numeric
{
  /// <summary>
  /// Один полный шаг (итерация) покоординатного спуска:
  /// минимизация по X при фиксированном Y, затем по Y при фиксированном X.
  /// </summary>
  public class CoordinateDescentStep
  {
    public int Iteration { get; set; }
    public double XStart { get; set; }
    public double YStart { get; set; }
    public double FStart { get; set; }
    public double XAfterX { get; set; }
    public double YAfterX { get; set; }
    public double FAfterX { get; set; }
    public double XEnd { get; set; }
    public double YEnd { get; set; }
    public double FEnd { get; set; }
    public double DeltaX { get; set; }
    public double DeltaY { get; set; }
  }

  /// <summary>
  /// Результат поиска минимума функции двух переменных
  /// методом покоординатного спуска.
  /// </summary>
  public class CoordinateDescentResult
  {
    public double InitialX { get; set; }
    public double InitialY { get; set; }
    public double InitialFunctionValue { get; set; }
    public double X { get; set; }
    public double Y { get; set; }
    public double FunctionValue { get; set; }
    public int Iterations { get; set; }
    public int FunctionEvaluations { get; set; }
    public bool Converged { get; set; }
    public string StopReason { get; set; }
    public double ElapsedMs { get; set; }
    public List<CoordinateDescentStep> Steps { get; set; } =
        new List<CoordinateDescentStep>();
  }

  /// <summary>
  /// Метод покоординатного спуска (Гаусса — Зейделя) для минимизации f(x, y).
  /// На каждой итерации поочерёдно выполняется точная (в пределах допуска)
  /// минимизация вдоль оси X, затем вдоль оси Y. Одномерный поиск вдоль
  /// координаты — метод золотого сечения по локализованному интервалу.
  /// </summary>
  public static class CoordinateDescentSolver
  {
    public const int DefaultMaxIterations = 200;
    public const int DefaultMaxLineIterations = 100;
    private const double InvPhi = 0.61803398874989484820;
    private const double MachineTolerance = 1e-13;
    private const int MaxBracketExpansions = 80;

    public static CoordinateDescentResult Minimize(
        Func<double, double, double> func,
        double x0, double y0, double epsilon,
        double initialStep = 1.0,
        int maxIterations = DefaultMaxIterations,
        int maxLineIterations = DefaultMaxLineIterations)
    {
      if (func == null)
        throw new ArgumentNullException(nameof(func));

      if (!IsFinite(x0) || !IsFinite(y0))
        throw new ArgumentException(
            "Начальная точка должна задаваться конечными числами.");
      if (!IsFinite(epsilon) || epsilon <= 0)
        throw new ArgumentException(
            "Точность ε должна быть положительным конечным числом.");
      if (!IsFinite(initialStep) || initialStep <= 0)
        throw new ArgumentException(
            "Начальный шаг h должен быть положительным конечным числом.");
      if (maxIterations <= 0)
        throw new ArgumentException(
            "Максимальное число итераций должно быть положительным.");
      if (maxLineIterations <= 0)
        throw new ArgumentException(
            "Максимальное число шагов одномерного поиска должно быть положительным.");

      var watch = Stopwatch.StartNew();
      int evaluations = 0;

      Func<double, double, double> evaluate = (px, py) =>
      {
        double value;
        try
        {
          value = func(px, py);
        }
        catch (Exception ex)
        {
          throw new InvalidOperationException(
              string.Format(CultureInfo.InvariantCulture,
                  "Не удалось вычислить функцию в точке ({0:G8}; {1:G8}): {2}",
                  px, py, ex.Message), ex);
        }

        if (!IsFinite(value))
        {
          throw new InvalidOperationException(
              string.Format(CultureInfo.InvariantCulture,
                  "Функция не определена или не является конечной " +
                  "в точке ({0:G8}; {1:G8}).", px, py));
        }

        evaluations++;
        return value;
      };

      double x = x0;
      double y = y0;
      double currentValue = evaluate(x, y);

      var result = new CoordinateDescentResult
      {
        InitialX = x0,
        InitialY = y0,
        InitialFunctionValue = currentValue,
        X = x0,
        Y = y0,
        FunctionValue = currentValue,
        StopReason = "Расчёт не выполнялся"
      };

      for (int iteration = 1; iteration <= maxIterations; iteration++)
      {
        double xStart = x;
        double yStart = y;
        double fStart = currentValue;

        double fixedY = y;
        Func<double, double> alongX = t => evaluate(t, fixedY);
        double lineToleranceX = Math.Max(
            epsilon * 0.05, MachineTolerance * Math.Max(1.0, Math.Abs(x)));
        double fAfterX;
        double xNew = MinimizeLine(
            alongX, x, fStart, initialStep, lineToleranceX,
            maxLineIterations, "X", out fAfterX);

        double fixedX = xNew;
        Func<double, double> alongY = t => evaluate(fixedX, t);
        double lineToleranceY = Math.Max(
            epsilon * 0.05, MachineTolerance * Math.Max(1.0, Math.Abs(y)));
        double fAfterY;
        double yNew = MinimizeLine(
            alongY, y, fAfterX, initialStep, lineToleranceY,
            maxLineIterations, "Y", out fAfterY);

        double deltaX = xNew - xStart;
        double deltaY = yNew - yStart;

        x = xNew;
        y = yNew;
        currentValue = fAfterY;

        result.Steps.Add(new CoordinateDescentStep
        {
          Iteration = iteration,
          XStart = xStart,
          YStart = yStart,
          FStart = fStart,
          XAfterX = xNew,
          YAfterX = yStart,
          FAfterX = fAfterX,
          XEnd = xNew,
          YEnd = yNew,
          FEnd = fAfterY,
          DeltaX = deltaX,
          DeltaY = deltaY
        });

        result.Iterations = iteration;
        result.X = xNew;
        result.Y = yNew;
        result.FunctionValue = fAfterY;

        if (Math.Abs(deltaX) <= epsilon && Math.Abs(deltaY) <= epsilon)
        {
          result.Converged = true;
          result.StopReason = "Достигнута заданная точность ε";
          break;
        }
      }

      if (!result.Converged)
        result.StopReason =
            "Достигнут лимит итераций (" + maxIterations + ")";

      watch.Stop();
      result.FunctionEvaluations = evaluations;
      result.ElapsedMs = watch.Elapsed.TotalMilliseconds;
      return result;
    }

    /// <summary>
    /// Одномерная минимизация g(t) вдоль одной координаты:
    /// локализация интервала с расширяющимся шагом, затем золотое сечение.
    /// </summary>
    private static double MinimizeLine(
        Func<double, double> g, double center, double centerValue,
        double initialStep, double tolerance, int maxIterations,
        string axisName, out double bestValue)
    {
      double left = center - initialStep;
      double fLeft = g(left);
      double right = center + initialStep;
      double fRight = g(right);

      double a;
      double b;

      if (centerValue <= fLeft && centerValue <= fRight)
      {
        // Минимум уже заключён между соседними точками.
        a = left;
        b = right;
      }
      else if (fLeft <= fRight)
      {
        // Спускаемся влево, пока функция убывает.
        double rightEnd = center;
        double inner = left;
        double fInner = fLeft;
        double offset = initialStep;
        bool bracketed = false;
        a = left;
        b = center;

        for (int k = 0; k < MaxBracketExpansions; k++)
        {
          offset *= 2.0;
          double candidate = inner - offset;
          if (!IsFinite(candidate))
            break;

          double fCandidate = g(candidate);
          if (fCandidate >= fInner)
          {
            a = candidate;
            b = rightEnd;
            bracketed = true;
            break;
          }

          rightEnd = inner;
          inner = candidate;
          fInner = fCandidate;
        }

        if (!bracketed)
        {
          throw new InvalidOperationException(
              "Не удалось локализовать минимум вдоль координаты " +
              axisName + ": функция, возможно, не ограничена снизу " +
              "или не определена на всей числовой оси.");
        }
      }
      else
      {
        // Спускаемся вправо, пока функция убывает.
        double leftEnd = center;
        double inner = right;
        double fInner = fRight;
        double offset = initialStep;
        bool bracketed = false;
        a = center;
        b = right;

        for (int k = 0; k < MaxBracketExpansions; k++)
        {
          offset *= 2.0;
          double candidate = inner + offset;
          if (!IsFinite(candidate))
            break;

          double fCandidate = g(candidate);
          if (fCandidate >= fInner)
          {
            a = leftEnd;
            b = candidate;
            bracketed = true;
            break;
          }

          leftEnd = inner;
          inner = candidate;
          fInner = fCandidate;
        }

        if (!bracketed)
        {
          throw new InvalidOperationException(
              "Не удалось локализовать минимум вдоль координаты " +
              axisName + ": функция, возможно, не ограничена снизу " +
              "или не определена на всей числовой оси.");
        }
      }

      double x1 = b - InvPhi * (b - a);
      double x2 = a + InvPhi * (b - a);
      double f1 = g(x1);
      double f2 = g(x2);

      double bestX = center;
      bestValue = centerValue;
      Consider(x1, f1, ref bestX, ref bestValue);
      Consider(x2, f2, ref bestX, ref bestValue);

      for (int i = 0; i < maxIterations && (b - a) > tolerance; i++)
      {
        if (f1 <= f2)
        {
          b = x2;
          x2 = x1;
          f2 = f1;
          double next = b - InvPhi * (b - a);
          if (!(next > a && next < b))
            break;
          x1 = next;
          f1 = g(x1);
          Consider(x1, f1, ref bestX, ref bestValue);
        }
        else
        {
          a = x1;
          x1 = x2;
          f1 = f2;
          double next = a + InvPhi * (b - a);
          if (!(next > a && next < b))
            break;
          x2 = next;
          f2 = g(x2);
          Consider(x2, f2, ref bestX, ref bestValue);
        }
      }

      double middle = a + (b - a) / 2.0;
      if (IsFinite(middle))
      {
        double fMiddle = g(middle);
        Consider(middle, fMiddle, ref bestX, ref bestValue);
      }

      return bestX;
    }

    private static void Consider(
        double x, double value, ref double bestX, ref double bestValue)
    {
      if (value < bestValue)
      {
        bestValue = value;
        bestX = x;
      }
    }

    private static bool IsFinite(double value)
    {
      return !double.IsNaN(value) && !double.IsInfinity(value);
    }
  }
}
