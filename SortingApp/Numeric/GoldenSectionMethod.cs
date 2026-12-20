using System;
using System.Collections.Generic;

namespace SortingApp.Numeric
{
  public class GoldenIteration
  {
    public int Number { get; set; }
    public double A { get; set; }
    public double B { get; set; }
    public double X1 { get; set; }
    public double X2 { get; set; }
    public double F1 { get; set; }
    public double F2 { get; set; }
    public double Interval => B - A;
  }

  public class GoldenResult
  {
    public double XExtremum { get; set; }
    public double FExtremum { get; set; }
    public int Iterations { get; set; }
    public double FinalInterval { get; set; }
    public bool IsMaximum { get; set; }
    public List<GoldenIteration> Steps { get; set; } = new List<GoldenIteration>();
  }

  public static class GoldenSectionMethod
  {
    // Коэффициент золотого сечения — обратная величина к Φ:
    // Φ = (1 + √5)/2 ≈ 1.6180339887 — золотое сечение,
    // φ = 1/Φ = (√5 − 1)/2 ≈ 0.6180339887 — доля длины отрезка.
    private const double PHI = 0.61803398874989484820;

    /// <summary>
    /// Поиск экстремума (минимума или максимума) методом золотого сечения.
    /// </summary>
    public static GoldenResult FindExtremum(
        Func<double, double> func,
        double a, double b, double epsilon,
        bool findMaximum = false,
        int maxIterations = 10000)
    {
      if (func == null) throw new ArgumentNullException(nameof(func));

      if (double.IsNaN(a) || double.IsInfinity(a) ||
          double.IsNaN(b) || double.IsInfinity(b))
        throw new ArgumentException(
            "Границы a и b должны быть конечными числами.");

      if (a >= b) throw new ArgumentException("a должно быть < b");

      if (double.IsNaN(epsilon) || double.IsInfinity(epsilon) ||
          epsilon <= 0)
        throw new ArgumentException(
            "ε должно быть положительным конечным числом.");

      if (maxIterations <= 0)
        throw new ArgumentException(
            "Число итераций должно быть положительным.");

      // Проверяем определённость функции на всём отрезке и заодно
      // обнаруживаем постоянную функцию: у неё любая точка — экстремум,
      // поэтому метод не может выбрать единственную точку.
      if (IsConstantOnInterval(func, a, b))
        throw new InvalidOperationException(
            string.Format(
                "Функция постоянна на отрезке [{0:G6}; {1:G6}].\n" +
                "Любая точка отрезка является {2}, поэтому " +
                "единственный экстремум определить нельзя.",
                a, b,
                findMaximum ? "максимумом" : "минимумом"));

      // Проверка унимодальности.
      // Монотонная функция (без критических точек внутри отрезка) тоже
      // унимодальна: её экстремум достигается на границе отрезка.
      var criticalPoints = DichotomyMethod.FindCriticalPoints(func, a, b, 1000);
      int minCount = 0, maxCount = 0;
      foreach (var cp in criticalPoints)
      {
        if (cp.Type == CriticalPointType.Minimum) minCount++;
        else if (cp.Type == CriticalPointType.Maximum) maxCount++;
      }

      // Для поиска минимума допускается не более одного минимума и ни одного
      // максимума; для максимума — наоборот.
      bool isUnimodal = findMaximum
          ? (maxCount <= 1 && minCount == 0)
          : (minCount <= 1 && maxCount == 0);

      if (!isUnimodal)
      {
        throw new NotUnimodalException(
            $"На интервале [{a}; {b}] функция НЕ УНИМОДАЛЬНА для поиска " +
            $"{(findMaximum ? "МАКСИМУМА" : "МИНИМУМА")}.\n" +
            $"Найдено: {minCount} минимумов, {maxCount} максимумов.",
            minCount,
            new List<double>(),
            criticalPoints);
      }

      var result = new GoldenResult
      {
        IsMaximum = findMaximum
      };

      int iterations = 0;

      // Начальные точки
      double x1 = b - PHI * (b - a);
      double x2 = a + PHI * (b - a);
      double f1 = Evaluate(func, x1);
      double f2 = Evaluate(func, x2);

      result.Steps.Add(new GoldenIteration
      {
        Number = 0,
        A = a,
        B = b,
        X1 = x1,
        X2 = x2,
        F1 = f1,
        F2 = f2
      });

      while ((b - a) > epsilon && iterations < maxIterations)
      {
        bool chooseLeft = findMaximum ? (f1 > f2) : (f1 < f2);

        if (chooseLeft)
        {
          b = x2;
          x2 = x1;
          f2 = f1;
          x1 = b - PHI * (b - a);
          f1 = Evaluate(func, x1);
        }
        else
        {
          a = x1;
          x1 = x2;
          f1 = f2;
          x2 = a + PHI * (b - a);
          f2 = Evaluate(func, x2);
        }

        iterations++;

        result.Steps.Add(new GoldenIteration
        {
          Number = iterations,
          A = a,
          B = b,
          X1 = x1,
          X2 = x2,
          F1 = f1,
          F2 = f2
        });
      }

      // Уточняем ответ: у монотонной функции экстремум лежит на границе,
      // поэтому сравниваем середину финального интервала с концами [a; b].
      double bestX = (a + b) / 2.0;
      double bestF = Evaluate(func, bestX);
      ConsiderCandidate(func, a, findMaximum, ref bestX, ref bestF);
      ConsiderCandidate(func, b, findMaximum, ref bestX, ref bestF);

      result.XExtremum = bestX;
      result.FExtremum = bestF;
      result.Iterations = iterations;
      result.FinalInterval = b - a;

      return result;
    }

    /// <summary>
    /// Проверяет, что функция определена во всех точках отрезка,
    /// и определяет, является ли она постоянной.
    /// </summary>
    private static bool IsConstantOnInterval(
        Func<double, double> func, double a, double b,
        int intervals = 200)
    {
      double first = Evaluate(func, a);
      double min = first;
      double max = first;

      for (int i = 1; i <= intervals; i++)
      {
        double x = a + (b - a) * i / intervals;
        double y = Evaluate(func, x);
        if (y < min) min = y;
        if (y > max) max = y;
      }

      double scale = Math.Max(1.0,
          Math.Max(Math.Abs(min), Math.Abs(max)));
      return (max - min) <= 1e-12 * scale;
    }

    /// <summary>
    /// Вычисляет функцию и превращает NaN/Infinity/исключение в понятную ошибку.
    /// </summary>
    private static double Evaluate(Func<double, double> func, double x)
    {
      double y;
      try
      {
        y = func(x);
      }
      catch (Exception ex)
      {
        throw new InvalidOperationException(
            string.Format("Не удалось вычислить f(x) в точке x = {0:G8}.", x),
            ex);
      }

      if (double.IsNaN(y) || double.IsInfinity(y))
        throw new InvalidOperationException(
            string.Format("Функция не определена в точке x = {0:G8}.", x));

      return y;
    }

    /// <summary>
    /// Учитывает граничную точку как кандидата на экстремум.
    /// </summary>
    private static void ConsiderCandidate(
        Func<double, double> func, double x, bool findMaximum,
        ref double bestX, ref double bestF)
    {
      double y;
      try
      {
        y = func(x);
      }
      catch
      {
        return;
      }

      if (double.IsNaN(y) || double.IsInfinity(y))
        return;

      if (findMaximum ? y > bestF : y < bestF)
      {
        bestX = x;
        bestF = y;
      }
    }
  }
}