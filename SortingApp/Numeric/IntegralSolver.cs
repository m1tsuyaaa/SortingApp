using System;
using System.Collections.Generic;
using System.Globalization;

namespace SortingApp.Numeric
{
  /// <summary>
  /// Методы численного интегрирования.
  /// </summary>
  public enum IntegralMethod
  {
    Rectangle,
    Trapezoid,
    Simpson
  }

  /// <summary>
  /// Одна строка истории подбора числа разбиений.
  /// </summary>
  public class PartitionHistoryEntry
  {
    /// <summary>Число разбиений n.</summary>
    public int N { get; set; }

    /// <summary>Значение интеграла при данном n.</summary>
    public double Value { get; set; }

    /// <summary>Оценка погрешности |I_n - I_2n|.</summary>
    public double Difference { get; set; }

    /// <summary>Является ли это разбиение итоговым (оптимальным).</summary>
    public bool IsOptimal { get; set; }
  }

  /// <summary>
  /// Результат работы одного численного метода.
  /// </summary>
  public class IntegralResult
  {
    public IntegralMethod Method { get; set; }
    public double A { get; set; }
    public double B { get; set; }
    public double Epsilon { get; set; }
    public double Value { get; set; }
    public int N { get; set; }
    public int Iterations { get; set; }
    public bool Converged { get; set; }
    public double ErrorEstimate { get; set; }

    /// <summary>История подбора числа разбиений.</summary>
    public List<PartitionHistoryEntry> History { get; set; }
        = new List<PartitionHistoryEntry>();

    /// <summary>Русское название метода.</summary>
    public string MethodName
    {
      get { return IntegralSolver.GetMethodName(Method); }
    }
  }

  /// <summary>
  /// Ошибка вычисления подынтегральной функции.
  /// </summary>
  public class IntegralEvaluationException : Exception
  {
    public double X { get; private set; }

    public IntegralEvaluationException(string message, double x, Exception inner = null)
        : base(message, inner)
    {
      X = x;
    }
  }

  /// <summary>
  /// Численное вычисление определённого интеграла.
  /// </summary>
  public static class IntegralSolver
  {
    /// <summary>Максимальное число разбиений, чтобы не «зависнуть».</summary>
    public const int MaxPartitions = 200000;

    /// <summary>Максимальное число удвоений n.</summary>
    public const int MaxIterations = 20;

    /// <summary>
    /// Русское название метода.
    /// </summary>
    public static string GetMethodName(IntegralMethod method)
    {
      switch (method)
      {
        case IntegralMethod.Rectangle:
          return "Метод прямоугольников";
        case IntegralMethod.Trapezoid:
          return "Метод трапеций";
        case IntegralMethod.Simpson:
          return "Метод парабол (Симпсона)";
        default:
          return method.ToString();
      }
    }

    /// <summary>
    /// Метод прямоугольников (средних точек) с автоматическим подбором n.
    /// </summary>
    public static IntegralResult RectangleMethod(
        Func<double, double> func, double a, double b, double epsilon)
    {
      return Solve(func, a, b, epsilon, IntegralMethod.Rectangle);
    }

    /// <summary>
    /// Метод трапеций с автоматическим подбором n.
    /// </summary>
    public static IntegralResult TrapezoidMethod(
        Func<double, double> func, double a, double b, double epsilon)
    {
      return Solve(func, a, b, epsilon, IntegralMethod.Trapezoid);
    }

    /// <summary>
    /// Метод парабол (Симпсона) с автоматическим подбором n.
    /// </summary>
    public static IntegralResult SimpsonMethod(
        Func<double, double> func, double a, double b, double epsilon)
    {
      return Solve(func, a, b, epsilon, IntegralMethod.Simpson);
    }

    /// <summary>
    /// Проверяет, что функция определена во всех контрольных точках отрезка.
    /// </summary>
    public static void ValidateFunction(
        Func<double, double> func, double a, double b, int samples = 257)
    {
      if (func == null)
        throw new ArgumentNullException(nameof(func));
      if (a >= b)
        throw new ArgumentException("Левая граница должна быть меньше правой.");

      if (samples < 2)
        samples = 2;

      for (int i = 0; i <= samples; i++)
      {
        double x = a + (b - a) * i / samples;
        SafeEvaluate(func, x);
      }
    }

    /// <summary>
    /// Основной алгоритм: удваиваем n, пока |I_n - I_2n| >= epsilon.
    /// </summary>
    public static IntegralResult Solve(
        Func<double, double> func,
        double a,
        double b,
        double epsilon,
        IntegralMethod method)
    {
      if (func == null)
        throw new ArgumentNullException(nameof(func));
      if (a >= b)
        throw new ArgumentException("Левая граница a должна быть меньше правой границы b.");
      if (double.IsNaN(epsilon) || double.IsInfinity(epsilon) || epsilon <= 0)
        throw new ArgumentException("Точность ε должна быть положительным числом.");

      // Предварительная проверка: функция должна быть определена на отрезке.
      ValidateFunction(func, a, b, 129);

      var result = new IntegralResult
      {
        Method = method,
        A = a,
        B = b,
        Epsilon = epsilon
      };

      int n = 2;
      double previous = Compute(func, a, b, method, n);

      result.History.Add(new PartitionHistoryEntry
      {
        N = n,
        Value = previous,
        Difference = double.NaN
      });

      for (int iteration = 0; iteration < MaxIterations; iteration++)
      {
        if (n >= MaxPartitions)
          break;

        int nextN = n * 2;
        if (nextN > MaxPartitions)
          nextN = MaxPartitions;
        if (nextN == n)
          break;

        // Для Симпсона число разбиений должно быть чётным.
        if (method == IntegralMethod.Simpson && nextN % 2 != 0)
          nextN++;

        double current = Compute(func, a, b, method, nextN);
        double difference = Math.Abs(current - previous);

        // Заполняем оценку погрешности для предыдущей строки истории.
        result.History[result.History.Count - 1].Difference = difference;

        result.History.Add(new PartitionHistoryEntry
        {
          N = nextN,
          Value = current,
          Difference = difference
        });

        result.Iterations = iteration + 1;

        if (difference < epsilon)
        {
          result.Converged = true;
          result.Value = current;
          result.N = nextN;
          result.ErrorEstimate = difference;
          result.History[result.History.Count - 1].IsOptimal = true;
          return result;
        }

        previous = current;
        n = nextN;
      }

      // Точность не достигнута за отведённое число шагов.
      result.Converged = false;
      result.Value = previous;
      result.N = n;
      result.ErrorEstimate = result.History.Count > 1
          ? result.History[result.History.Count - 1].Difference
          : double.NaN;
      return result;
    }

    /// <summary>
    /// Вычисляет интеграл для фиксированного n.
    /// </summary>
    public static double Compute(
        Func<double, double> func, double a, double b,
        IntegralMethod method, int n)
    {
      switch (method)
      {
        case IntegralMethod.Rectangle:
          return ComputeRectangle(func, a, b, n);
        case IntegralMethod.Trapezoid:
          return ComputeTrapezoid(func, a, b, n);
        case IntegralMethod.Simpson:
          return ComputeSimpson(func, a, b, n);
        default:
          throw new ArgumentOutOfRangeException(nameof(method));
      }
    }

    /// <summary>
    /// Метод прямоугольников (значение в середине каждого отрезка).
    /// </summary>
    public static double ComputeRectangle(
        Func<double, double> func, double a, double b, int n)
    {
      CheckPartitions(n);
      double h = (b - a) / n;
      double sum = 0;

      for (int i = 0; i < n; i++)
      {
        double x = a + (i + 0.5) * h;
        sum += SafeEvaluate(func, x);
      }

      return sum * h;
    }

    /// <summary>
    /// Метод трапеций.
    /// </summary>
    public static double ComputeTrapezoid(
        Func<double, double> func, double a, double b, int n)
    {
      CheckPartitions(n);
      double h = (b - a) / n;
      double sum = 0.5 * (SafeEvaluate(func, a) + SafeEvaluate(func, b));

      for (int i = 1; i < n; i++)
        sum += SafeEvaluate(func, a + i * h);

      return sum * h;
    }

    /// <summary>
    /// Метод парабол (Симпсона). Число разбиений приводится к чётному.
    /// </summary>
    public static double ComputeSimpson(
        Func<double, double> func, double a, double b, int n)
    {
      if (n < 2)
        n = 2;
      if (n % 2 != 0)
        n++;

      double h = (b - a) / n;
      double sum = SafeEvaluate(func, a) + SafeEvaluate(func, b);

      for (int i = 1; i < n; i++)
      {
        double value = SafeEvaluate(func, a + i * h);
        sum += (i % 2 == 0) ? 2 * value : 4 * value;
      }

      return sum * h / 3.0;
    }

    /// <summary>
    /// Безопасное вычисление функции с понятной ошибкой.
    /// </summary>
    private static double SafeEvaluate(Func<double, double> func, double x)
    {
      double y;
      try
      {
        y = func(x);
      }
      catch (Exception ex)
      {
        throw new IntegralEvaluationException(
            string.Format(CultureInfo.InvariantCulture,
                "Функция не определена в точке x = {0:G8}: {1}", x, ex.Message),
            x, ex);
      }

      if (double.IsNaN(y) || double.IsInfinity(y))
      {
        throw new IntegralEvaluationException(
            string.Format(CultureInfo.InvariantCulture,
                "Функция не определена в точке x = {0:G8} (получено {1}).", x, y),
            x);
      }

      return y;
    }

    private static void CheckPartitions(int n)
    {
      if (n < 1)
        throw new ArgumentException("Число разбиений n должно быть положительным.");
    }
  }
}
