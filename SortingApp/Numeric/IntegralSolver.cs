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

    /// <summary>
    /// Оценка погрешности |I_{N/2} - I_N| — отличие от предыдущего
    /// (вдвое более грубого) разбиения. Для первого разбиения не определена.
    /// </summary>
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
      CheckFiniteBounds(a, b);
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
    /// Перед признанием сходимости значение контролируется на независимых
    /// сетках nextN+2, nextN+4, nextN+6 (защита от алиасинга на
    /// осциллирующих функциях).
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
      CheckFiniteBounds(a, b);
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

        // Разность относится к новой строке (текущему n): она показывает
        // отличие от предыдущего разбиения n/2. Предыдущую строку не
        // перезаписываем, иначе в колонке Δ смешивались бы пары сеток.
        result.History.Add(new PartitionHistoryEntry
        {
          N = nextN,
          Value = current,
          Difference = difference
        });

        result.Iterations = iteration + 1;

        if (difference < epsilon)
        {
          // Дополнительная контрольная проверка на независимых сетках
          // nextN + 2, +4, +6: при кратности частоты колебаний функции
          // числу разбиений значения I_n и I_2n могут случайно совпасть
          // (алиасинг), и критерий преждевременно объявит о достижении
          // точности. Сетки, не кратные двойке разбиений, вскрывают
          // такое совпадение. Для гладких функций разность с контролем
          // заведомо меньше |I_n - I_2n|, поэтому проверка не мешает.
          bool controlFailed = false;
          for (int offset = 2; offset <= 6; offset += 2)
          {
            int controlN = nextN + offset;
            if (controlN > MaxPartitions)
              continue;

            if (method == IntegralMethod.Simpson && controlN % 2 != 0)
              controlN++;

            double control = Compute(func, a, b, method, controlN);
            if (Math.Abs(control - current) >= epsilon)
            {
              controlFailed = true;
              break;
            }
          }

          if (controlFailed)
          {
            // Совпадение было случайным — продолжаем удвоение n.
            previous = current;
            n = nextN;
            continue;
          }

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
    /// Суммирование компенсационное (Кэхэна) — уменьшает накопление
    /// ошибок округления при большом числе разбиений.
    /// </summary>
    public static double ComputeRectangle(
        Func<double, double> func, double a, double b, int n)
    {
      if (func == null)
        throw new ArgumentNullException(nameof(func));
      CheckPartitions(n);

      double h = (b - a) / n;
      double sum = 0;
      double compensation = 0;

      for (int i = 0; i < n; i++)
      {
        double x = a + (i + 0.5) * h;
        AddCompensated(ref sum, ref compensation, SafeEvaluate(func, x));
      }

      return EnsureFinite(sum * h);
    }

    /// <summary>
    /// Метод трапеций.
    /// </summary>
    public static double ComputeTrapezoid(
        Func<double, double> func, double a, double b, int n)
    {
      if (func == null)
        throw new ArgumentNullException(nameof(func));
      CheckPartitions(n);

      double h = (b - a) / n;
      double sum = 0;
      double compensation = 0;

      AddCompensated(ref sum, ref compensation,
          0.5 * SafeEvaluate(func, a));

      for (int i = 1; i < n; i++)
        AddCompensated(ref sum, ref compensation,
            SafeEvaluate(func, a + i * h));

      AddCompensated(ref sum, ref compensation,
          0.5 * SafeEvaluate(func, b));

      return EnsureFinite(sum * h);
    }

    /// <summary>
    /// Метод парабол (Симпсона). Число разбиений приводится к чётному.
    /// </summary>
    public static double ComputeSimpson(
        Func<double, double> func, double a, double b, int n)
    {
      if (func == null)
        throw new ArgumentNullException(nameof(func));
      CheckPartitions(n);

      if (n < 2)
        n = 2;
      if (n % 2 != 0)
        n++;

      double h = (b - a) / n;
      double sum = 0;
      double compensation = 0;

      AddCompensated(ref sum, ref compensation, SafeEvaluate(func, a));
      AddCompensated(ref sum, ref compensation, SafeEvaluate(func, b));

      for (int i = 1; i < n; i++)
      {
        double value = SafeEvaluate(func, a + i * h);
        AddCompensated(ref sum, ref compensation,
            (i % 2 == 0) ? 2.0 * value : 4.0 * value);
      }

      return EnsureFinite(sum * h / 3.0);
    }

    /// <summary>
    /// Компенсированное суммирование Кэхэна: возвращает сумму, в которой
    /// ошибка округления существенно меньше, чем при наивном накоплении.
    /// </summary>
    private static void AddCompensated(
        ref double sum, ref double compensation, double value)
    {
      double y = value - compensation;
      double next = sum + y;
      compensation = (next - sum) - y;
      sum = next;
    }

    /// <summary>
    /// Проверяет, что итог вычислений конечен.
    /// </summary>
    private static double EnsureFinite(double value)
    {
      if (double.IsNaN(value) || double.IsInfinity(value))
        throw new IntegralEvaluationException(
            "Результат интегрирования получился неопределённым или " +
            "переполненным (значения функции слишком велики).",
            double.NaN);

      return value;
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

    private static void CheckFiniteBounds(double a, double b)
    {
      if (double.IsNaN(a) || double.IsInfinity(a) ||
          double.IsNaN(b) || double.IsInfinity(b))
        throw new ArgumentException(
            "Границы интегрирования a и b должны быть конечными числами.");
    }

    private static void CheckPartitions(int n)
    {
      if (n < 1)
        throw new ArgumentException("Число разбиений n должно быть положительным.");
    }
  }
}
