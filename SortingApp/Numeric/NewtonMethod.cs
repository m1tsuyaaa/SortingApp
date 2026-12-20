using System;
using System.Collections.Generic;

namespace SortingApp.Numeric
{
  public class NewtonIteration
  {
    public int Number { get; set; }
    public double X { get; set; }
    public double FX { get; set; }
    public double DFX { get; set; }
    public double D2FX { get; set; }
    public double DeltaX { get; set; }
    public double XNext { get; set; }
    public string Comment { get; set; } = "";
  }

  /// <summary>Стационарная точка, найденная при глобальном поиске.</summary>
  public class NewtonStationaryPoint
  {
    public double X { get; set; }
    public double FX { get; set; }
    public double D2FX { get; set; }
    public bool IsMaximum { get; set; }
    public bool IsBoundary { get; set; }
    public bool IsGlobal { get; set; }
  }

  public class NewtonResult
  {
    public double XResult { get; set; }
    public double FResult { get; set; }
    public int Iterations { get; set; }
    public bool IsMaximum { get; set; }
    public bool IsRoot { get; set; }

    /// <summary>Экстремум достигнут на границе отрезка, а не в стационарной точке.</summary>
    public bool AtBoundary { get; set; }

    public double LeftBound { get; set; }
    public double RightBound { get; set; }

    /// <summary>Все стационарные точки отрезка (для наглядности на графике).</summary>
    public List<NewtonStationaryPoint> StationaryPoints { get; set; } = new List<NewtonStationaryPoint>();

    public List<NewtonIteration> Steps { get; set; } = new List<NewtonIteration>();

    public string Note { get; set; } = "";
  }

  public static class NewtonMethod
  {
    private const double MachineEps = 2.2204460492503131e-16;

    // Оптимальные шаги для центральных разностей:
    //   первая производная  ~ eps^(1/3)
    //   вторая производная  ~ eps^(1/4)
    private static readonly double FirstDiffStep = Math.Pow(MachineEps, 1.0 / 3.0);
    private static readonly double SecondDiffStep = Math.Pow(MachineEps, 1.0 / 4.0);

    private static bool IsFinite(double value)
    {
      return !double.IsNaN(value) && !double.IsInfinity(value);
    }

    /// <summary>Численная первая производная (центральная разность).</summary>
    public static double Derivative(Func<double, double> func, double x)
    {
      if (func == null) throw new ArgumentNullException(nameof(func));

      double h = FirstDiffStep * Math.Max(1.0, Math.Abs(x));
      return (func(x + h) - func(x - h)) / (2.0 * h);
    }

    /// <summary>Численная вторая производная (центральная разность).</summary>
    public static double SecondDerivative(Func<double, double> func, double x)
    {
      if (func == null) throw new ArgumentNullException(nameof(func));

      double h = SecondDiffStep * Math.Max(1.0, Math.Abs(x));
      return (func(x + h) - 2.0 * func(x) + func(x - h)) / (h * h);
    }

    /// <summary>
    /// Первая производная с учётом границ отрезка: вблизи края используется
    /// односторонняя разность, чтобы не выходить за область определения.
    /// </summary>
    private static double DerivativeInside(
        Func<double, double> func, double x, double left, double right)
    {
      double h = FirstDiffStep * Math.Max(1.0, Math.Abs(x));
      double roomLeft = x - left;
      double roomRight = right - x;

      if (roomLeft >= h && roomRight >= h)
        return (func(x + h) - func(x - h)) / (2.0 * h);

      if (roomRight > 0 && (roomLeft < h || roomLeft <= roomRight))
      {
        double hf = Math.Min(h, roomRight * 0.5);
        if (hf > 0)
          return (-3.0 * func(x) + 4.0 * func(x + hf) - func(x + 2.0 * hf)) / (2.0 * hf);
      }

      if (roomLeft > 0)
      {
        double hb = Math.Min(h, roomLeft * 0.5);
        if (hb > 0)
          return (3.0 * func(x) - 4.0 * func(x - hb) + func(x - 2.0 * hb)) / (2.0 * hb);
      }

      throw new InvalidOperationException("Не удалось вычислить производную на границе отрезка.");
    }

    /// <summary>
    /// Поиск экстремума методом Ньютона.
    /// Если заданы left и right — ищется ТОЛЬКО глобальный экстремум на [left; right]:
    /// отрезок сканируется, для каждой смены знака f'(x) запускается метод Ньютона,
    /// затем среди найденных точек выбирается самая «выгодная» (а не ближайшая к x0).
    /// Без границ выполняется обычный локальный поиск от x0.
    /// </summary>
    public static NewtonResult FindExtremum(
        Func<double, double> func,
        double x0, double epsilon,
        bool findMaximum = false,
        int maxIterations = 200,
        double? left = null,
        double? right = null)
    {
      if (func == null) throw new ArgumentNullException(nameof(func));
      if (!IsFinite(x0)) throw new ArgumentException("Начальная точка x₀ должна быть числом.");
      if (!IsFinite(epsilon) || epsilon <= 0)
        throw new ArgumentException("Точность ε должна быть положительным числом.");

      if (left.HasValue != right.HasValue)
        throw new ArgumentException("Нужно задать обе границы отрезка: a и b.");

      if (left.HasValue && right.HasValue)
        return FindGlobalExtremum(func, left.Value, right.Value, epsilon,
                                  findMaximum, maxIterations, 2000, x0);

      return FindLocalExtremum(func, x0, epsilon, findMaximum, maxIterations);
    }

    /// <summary>Локальный поиск экстремума от начальной точки (старое поведение).</summary>
    private static NewtonResult FindLocalExtremum(
        Func<double, double> func, double x0, double epsilon,
        bool findMaximum, int maxIterations)
    {
      double span = Math.Max(1.0, Math.Abs(x0)) * 10.0;
      double left = x0 - span;
      double right = x0 + span;

      var result = new NewtonResult
      {
        LeftBound = left,
        RightBound = right,
        IsMaximum = findMaximum
      };

      var steps = new List<NewtonIteration>();
      double xStar;
      int iterations;
      string failure;

      if (!TryNewtonLocal(func, x0, left, right, epsilon, maxIterations,
                          out xStar, out iterations, out steps, out failure))
        throw new Exception("Метод Ньютона не сошёлся.\n" + failure);

      double d2 = SecondDerivative(func, xStar);
      if (!IsFinite(d2) || Math.Abs(d2) < 1e-10)
        throw new Exception("В найденной точке вторая производная близка к нулю.\n" +
                            "Это не минимум и не максимум (возможно, точка перегиба).");

      bool actuallyMax = d2 < 0;
      if (actuallyMax != findMaximum)
      {
        throw new Exception(
            $"Найден {(actuallyMax ? "МАКСИМУМ" : "МИНИМУМ")}, " +
            $"но запрашивался {(findMaximum ? "МАКСИМУМ" : "МИНИМУМ")}.\n" +
            $"f''(x) = {d2:F4}\n\n" +
            "Попробуйте другую начальную точку x₀.");
      }

      result.XResult = xStar;
      result.FResult = func(xStar);
      result.Iterations = iterations;
      result.IsMaximum = actuallyMax;
      result.Steps = steps;
      result.StationaryPoints.Add(new NewtonStationaryPoint
      {
        X = xStar,
        FX = result.FResult,
        D2FX = d2,
        IsMaximum = actuallyMax,
        IsGlobal = true
      });

      return result;
    }

    /// <summary>
    /// Глобальный поиск экстремума на отрезке [left; right].
    /// Локальные экстремумы находятся только как промежуточный шаг и никогда
    /// не возвращаются в качестве ответа.
    /// </summary>
    public static NewtonResult FindGlobalExtremum(
        Func<double, double> func, double left, double right, double epsilon,
        bool findMaximum = false, int maxIterations = 200, int scanSamples = 2000,
        double displayStart = double.NaN)
    {
      if (func == null) throw new ArgumentNullException(nameof(func));
      if (!IsFinite(left) || !IsFinite(right))
        throw new ArgumentException("Границы отрезка должны быть числами.");
      if (left >= right)
        throw new ArgumentException("Должно выполняться a < b.");
      if (!IsFinite(epsilon) || epsilon <= 0)
        throw new ArgumentException("Точность ε должна быть положительным числом.");

      double width = right - left;
      double leftValue, rightValue;
      try
      {
        leftValue = func(left);
        rightValue = func(right);
      }
      catch (Exception ex)
      {
        throw new Exception("Функция не определена на границах отрезка: " + ex.Message);
      }

      if (!IsFinite(leftValue) || !IsFinite(rightValue))
        throw new Exception("Функция не определена на границах отрезка [a; b].");

      // ---------- 1. Сканируем отрезок и ищем смены знака f'(x) ----------
      int samples = Math.Max(200, Math.Min(scanSamples, 20000));
      var xs = new double[samples + 1];
      var fs = new double[samples + 1];
      var ds = new double[samples + 1];
      var ok = new bool[samples + 1];
      double maxAbsDerivative = 0.0;
      int definedCount = 0;

      for (int i = 0; i <= samples; i++)
      {
        double xi = left + width * i / samples;
        xs[i] = xi;

        double fi, di;
        try
        {
          fi = func(xi);
          di = DerivativeInside(func, xi, left, right);
        }
        catch
        {
          ok[i] = false;
          continue;
        }

        if (!IsFinite(fi) || !IsFinite(di))
        {
          ok[i] = false;
          continue;
        }

        fs[i] = fi;
        ds[i] = di;
        ok[i] = true;
        definedCount++;

        if (Math.Abs(di) > maxAbsDerivative)
          maxAbsDerivative = Math.Abs(di);
      }

      if (definedCount == 0)
        throw new Exception("Функция не определена на отрезке [a; b].\n" +
                            "Глобального минимума и максимума не существует.");

      // Внутри отрезка функция должна быть определена на всём промежутке,
      // иначе глобального экстремума на [a; b] может не существовать.
      for (int i = 1; i < samples; i++)
      {
        if (!ok[i])
        {
          throw new Exception(
              $"Функция не определена или имеет разрыв внутри отрезка (x ≈ {xs[i]:F4}).\n" +
              "Глобального минимума/максимума на всём отрезке может не существовать.\n" +
              "Сузьте отрезок [a; b] так, чтобы функция была непрерывна.");
        }
      }

      // Признак вертикальной асимптоты: функция меняет знак, а значения
      // рядом с точкой разрыва во много раз больше значений на границах.
      double boundaryScale = Math.Max(1.0,
          Math.Max(Math.Abs(leftValue), Math.Abs(rightValue)));

      for (int i = 0; i < samples; i++)
      {
        if (!ok[i] || !ok[i + 1]) continue;

        if (fs[i] * fs[i + 1] < 0 &&
            Math.Abs(fs[i]) + Math.Abs(fs[i + 1]) > 100.0 * boundaryScale)
        {
          throw new Exception(
              $"Похоже, на отрезке есть точка разрыва (асимптота) около x ≈ {(xs[i] + xs[i + 1]) / 2:F4}.\n" +
              "На таком отрезке глобального минимума/максимума может не быть.\n" +
              "Сузьте отрезок [a; b].");
        }
      }

      double derivativeTolerance = 1e-9 * Math.Max(1.0, maxAbsDerivative);

      var brackets = new List<double[]>();
      for (int i = 0; i < samples; i++)
      {
        if (!ok[i] || !ok[i + 1]) continue;

        // f'(x) прошла через ноль — рядом стационарная точка.
        if (ds[i] * ds[i + 1] < 0)
          brackets.Add(new[] { xs[i], xs[i + 1] });

        // Производная попала точно в ноль в узле.
        if (Math.Abs(ds[i]) <= derivativeTolerance && !IsNearBoundary(xs[i], left, right, width))
        {
          double h = Math.Max(width / samples, epsilon);
          brackets.Add(new[] { Math.Max(left, xs[i] - h), Math.Min(right, xs[i] + h) });
        }
      }

      // Убираем пересекающиеся отрезки-дубликаты.
      brackets = MergeBrackets(brackets, width / samples * 0.5);

      // ---------- 2. Уточняем каждую стационарную точку методом Ньютона ----------
      var stationary = new List<NewtonStationaryPoint>();
      var stationarySteps = new Dictionary<NewtonStationaryPoint, List<NewtonIteration>>();
      double dedupeTolerance = Math.Max(epsilon * 2.0, width * 1e-7);
      int rejectedRuns = 0;

      foreach (double[] bracket in brackets)
      {
        double lo = Math.Max(left, bracket[0]);
        double hi = Math.Min(right, bracket[1]);
        if (hi - lo <= 0) continue;

        double xStar;
        int iterations;
        List<NewtonIteration> runSteps;
        string failure;

        if (!TryNewtonStationary(func, (lo + hi) / 2.0, lo, hi, epsilon,
                                 maxIterations, out xStar, out iterations,
                                 out runSteps, out failure))
        {
          rejectedRuns++;
          continue;
        }

        // Ньютон мог выйти за пределы исходного отрезка — это недопустимо.
        if (xStar < left - dedupeTolerance || xStar > right + dedupeTolerance)
        {
          rejectedRuns++;
          continue;
        }

        double fStar;
        double d2Star;
        try
        {
          fStar = func(xStar);
          d2Star = SecondDerivative(func, xStar);
        }
        catch
        {
          rejectedRuns++;
          continue;
        }

        if (!IsFinite(fStar) || !IsFinite(d2Star))
        {
          rejectedRuns++;
          continue;
        }

        // Тип точки определяем по смене знака f'(x) слева и справа.
        // Это надёжнее, чем знак f'' в почти плоском экстремуме.
        int kind = ClassifyStationary(func, xStar, left, right, width, epsilon);
        if (kind == 0)
          continue; // перегиб или не экстремум

        bool duplicate = false;
        foreach (var existing in stationary)
        {
          if (Math.Abs(existing.X - xStar) <= dedupeTolerance)
          {
            duplicate = true;
            break;
          }
        }
        if (duplicate) continue;

        var point = new NewtonStationaryPoint
        {
          X = xStar,
          FX = fStar,
          D2FX = d2Star,
          IsMaximum = kind > 0,
          IsBoundary = false
        };

        stationary.Add(point);
        stationarySteps[point] = runSteps;
      }

      // ---------- 3. Выбираем именно ГЛОБАЛЬНЫЙ экстремум ----------
      NewtonStationaryPoint best = null;
      List<NewtonIteration> bestSteps = null;
      int iterationsBest = 0;

      foreach (var point in stationary)
      {
        if (point.IsMaximum != findMaximum) continue;

        bool better = best == null ||
            (findMaximum ? point.FX > best.FX : point.FX < best.FX);

        if (better)
        {
          best = point;
          bestSteps = stationarySteps[point];
          iterationsBest = bestSteps.Count - 1;
        }
      }

      // Границы тоже могут давать глобальный экстремум (ограничение [a; b]).
      bool boundaryWins = false;
      double boundaryX, boundaryF;
      if (TryGetBetterBoundary(left, right, leftValue, rightValue, findMaximum,
                               best, out boundaryX, out boundaryF))
      {
        best = new NewtonStationaryPoint
        {
          X = boundaryX,
          FX = boundaryF,
          D2FX = 0.0,
          IsMaximum = findMaximum,
          IsBoundary = true
        };
        boundaryWins = true;
        bestSteps = null;
      }

      if (best == null)
      {
        throw new Exception("На отрезке не найдено ни одного экстремума.\n" +
                            "Проверьте, что функция определена и не постоянна.");
      }

      foreach (var point in stationary)
        point.IsGlobal = !boundaryWins && ReferenceEquals(point, best);

      var result = new NewtonResult
      {
        LeftBound = left,
        RightBound = right,
        XResult = best.X,
        FResult = best.FX,
        IsMaximum = findMaximum,
        AtBoundary = best.IsBoundary,
        IsRoot = false,
        StationaryPoints = stationary
      };

      if (best.IsBoundary)
      {
        // Для границы итераций Ньютона нет — показываем одну точку.
        var steps = new List<NewtonIteration>
        {
          new NewtonIteration
          {
            Number = 0,
            X = best.X,
            FX = best.FX,
            DFX = 0.0,
            D2FX = 0.0,
            DeltaX = 0.0,
            XNext = best.X,
            Comment = "Граница отрезка (метод Ньютона внутри не дал лучшего значения)"
          }
        };

        result.Steps = steps;
        result.Iterations = 0;
        result.Note = "Глобальный " + (findMaximum ? "максимум" : "минимум") +
                      " достигается на границе отрезка.";
      }
      else
      {
        result.Steps = bestSteps ?? new List<NewtonIteration>();
        result.Iterations = Math.Max(0, bestSteps != null ? bestSteps.Count - 1 : iterationsBest);

        if (stationary.Count > 1)
          result.Note = $"Найдено стационарных точек: {stationary.Count}. " +
                        "Показан только глобальный экстремум.";

        // Для наглядности показываем путь Ньютона от введённого x₀,
        // но только если он сходится именно к глобальному экстремуму.
        if (IsFinite(displayStart) && displayStart >= left && displayStart <= right)
        {
          double xDisplay;
          int iterationsDisplay;
          List<NewtonIteration> stepsDisplay;
          string displayFailure;

          if (TryNewtonLocal(func, displayStart, left, right, epsilon,
                             maxIterations, out xDisplay, out iterationsDisplay,
                             out stepsDisplay, out displayFailure) &&
              Math.Abs(xDisplay - best.X) <= Math.Max(epsilon * 10.0, width * 1e-6))
          {
            result.Steps = stepsDisplay;
            result.Iterations = iterationsDisplay;
          }
        }
      }

      if (rejectedRuns > 0 && string.IsNullOrEmpty(result.Note))
        result.Note = $"Часть запусков Ньютона не сошлась ({rejectedRuns}).";

      // Превращаем внутренние точки в глобальные пометки для графика.
      foreach (var point in result.StationaryPoints)
      {
        if (!best.IsBoundary && Math.Abs(point.X - best.X) <= dedupeTolerance)
          point.IsGlobal = true;
      }

      return result;
    }

    private static bool IsNearBoundary(double x, double left, double right, double width)
    {
      double margin = width * 1e-6;
      return x - left <= margin || right - x <= margin;
    }

    private static List<double[]> MergeBrackets(List<double[]> brackets, double tolerance)
    {
      var merged = new List<double[]>();
      brackets.Sort((a, b) => a[0].CompareTo(b[0]));

      foreach (var bracket in brackets)
      {
        if (merged.Count == 0)
        {
          merged.Add(bracket);
          continue;
        }

        var last = merged[merged.Count - 1];
        if (bracket[0] <= last[1] + tolerance)
        {
          if (bracket[1] > last[1]) last[1] = bracket[1];
        }
        else
        {
          merged.Add(bracket);
        }
      }

      return merged;
    }

    /// <summary>Проверяет, даёт ли один из концов отрезка значение лучше найденного.</summary>
    private static bool TryGetBetterBoundary(
        double left, double right, double leftValue, double rightValue,
        bool findMaximum, NewtonStationaryPoint current,
        out double x, out double f)
    {
      x = 0.0;
      f = 0.0;
      bool found = false;

      // Небольшой допуск: если граница даёт практически то же значение,
      // что и стационарная точка, предпочитаем стационарную точку.
      double tolerance = current == null
          ? 0.0
          : 1e-9 * Math.Max(1.0, Math.Abs(current.FX));

      Func<double, bool> betterThanCurrent = value =>
          current == null ||
          (findMaximum ? value > current.FX + tolerance : value < current.FX - tolerance);

      if (IsFinite(leftValue) && betterThanCurrent(leftValue))
      {
        x = left;
        f = leftValue;
        found = true;
      }

      if (IsFinite(rightValue) && betterThanCurrent(rightValue) &&
          (!found || (findMaximum ? rightValue > f : rightValue < f)))
      {
        x = right;
        f = rightValue;
        found = true;
      }

      return found;
    }

    /// <summary>
    /// Определяет тип стационарной точки по знаку f'(x) слева и справа:
    /// 1 — максимум, -1 — минимум, 0 — перегиб (экстремума нет).
    /// </summary>
    private static int ClassifyStationary(
        Func<double, double> func, double x, double left, double right,
        double width, double epsilon)
    {
      double h = Math.Min(
          Math.Max(epsilon * 10.0, width * 1e-5),
          width * 0.01);

      h = Math.Min(h, Math.Min(x - left, right - x) * 0.5);

      if (h <= 0)
        return 0;

      double dLeft, dRight;
      try
      {
        dLeft = DerivativeInside(func, x - h, left, right);
        dRight = DerivativeInside(func, x + h, left, right);
      }
      catch
      {
        return 0;
      }

      if (!IsFinite(dLeft) || !IsFinite(dRight))
        return 0;

      if (dLeft < 0 && dRight > 0) return -1; // f' меняет - на + : минимум
      if (dLeft > 0 && dRight < 0) return 1;  // f' меняет + на - : максимум

      return 0;
    }

    /// <summary>
    /// Локальный запуск метода Ньютона от x0 без поиска по всему отрезку.
    /// Используется только если границы не заданы явно.
    /// </summary>
    private static bool TryNewtonLocal(
        Func<double, double> func, double x0, double left, double right,
        double epsilon, int maxIterations,
        out double xStar, out int iterations,
        out List<NewtonIteration> steps, out string failure)
    {
      xStar = x0;
      iterations = 0;
      steps = new List<NewtonIteration>();
      failure = "";

      double x = x0;

      for (int iter = 0; iter < maxIterations; iter++)
      {
        double fx, d1, d2;
        try
        {
          fx = func(x);
          d1 = Derivative(func, x);
          d2 = SecondDerivative(func, x);
        }
        catch (Exception ex)
        {
          failure = "Ошибка вычисления функции: " + ex.Message;
          return false;
        }

        if (!IsFinite(fx) || !IsFinite(d1) || !IsFinite(d2))
        {
          failure = "Значения функции или производных не конечны.";
          return false;
        }

        if (Math.Abs(d2) < 1e-12 * Math.Max(1.0, Math.Abs(d1)))
        {
          failure = $"Вторая производная близка к нулю (f'' = {d2:E3}) в точке x = {x:F4}.";
          return false;
        }

        double delta = d1 / d2;
        if (!IsFinite(delta))
        {
          failure = "Шаг метода Ньютона не конечен.";
          return false;
        }

        // Ограничиваем слишком большой шаг, чтобы не улететь в бесконечность.
        while (Math.Abs(delta) > 1e4 && IsFinite(delta))
          delta *= 0.5;

        double xNext = x - delta;
        if (!IsFinite(xNext) || xNext <= left || xNext >= right)
        {
          failure = "Метод Ньютона вышел за допустимую область.";
          return false;
        }

        steps.Add(new NewtonIteration
        {
          Number = iter,
          X = x,
          FX = fx,
          DFX = d1,
          D2FX = d2,
          DeltaX = delta,
          XNext = xNext,
          Comment = "шаг Ньютона"
        });

        x = xNext;
        iterations = iter + 1;

        if (Math.Abs(delta) <= epsilon)
        {
          xStar = x;
          steps.Add(new NewtonIteration
          {
            Number = iterations,
            X = xStar,
            FX = func(xStar),
            DFX = Derivative(func, xStar),
            D2FX = SecondDerivative(func, xStar),
            DeltaX = 0.0,
            XNext = xStar,
            Comment = "сходимость достигнута"
          });
          return true;
        }
      }

      failure = $"Метод не сошёлся за {maxIterations} итераций.";
      return false;
    }

    /// <summary>
    /// Один запуск метода Ньютона для поиска стационарной точки f'(x) = 0
    /// внутри отрезка [left; right]. Если шаг Ньютона выходит за отрезок или
    /// ухудшает |f'|, используется деление отрезка (страховка от расходимости).
    /// </summary>
    private static bool TryNewtonStationary(
        Func<double, double> func, double start, double left, double right,
        double epsilon, int maxIterations,
        out double xStar, out int iterations,
        out List<NewtonIteration> steps, out string failure)
    {
      xStar = start;
      iterations = 0;
      steps = new List<NewtonIteration>();
      failure = "";

      double lo = left;
      double hi = right;
      double gl, gh, g;

      try
      {
        gl = DerivativeInside(func, lo, left, right);
        gh = DerivativeInside(func, hi, left, right);
        g = DerivativeInside(func, start, left, right);
      }
      catch (Exception ex)
      {
        failure = "Не удалось вычислить производную: " + ex.Message;
        return false;
      }

      if (!IsFinite(gl) || !IsFinite(gh) || !IsFinite(g))
      {
        failure = "Производная не определена на выбранном отрезке.";
        return false;
      }

      // Внутри отрезка должна быть смена знака производной, иначе
      // гарантировать сходимость к стационарной точке нельзя.
      if (gl * gh > 0)
      {
        failure = "На отрезке нет смены знака производной.";
        return false;
      }

      double x = start;

      for (int iter = 0; iter < maxIterations; iter++)
      {
        double fx, d1, d2;
        try
        {
          fx = func(x);
          d1 = DerivativeInside(func, x, left, right);
          d2 = SecondDerivative(func, x);
        }
        catch (Exception ex)
        {
          failure = "Ошибка вычисления функции: " + ex.Message;
          return false;
        }

        if (!IsFinite(fx) || !IsFinite(d1) || !IsFinite(d2))
        {
          failure = "Значения функции или производных не конечны.";
          return false;
        }

        double xNext;
        bool usedBisection = false;

        bool canUseNewton = Math.Abs(d2) > 1e-12 * Math.Max(1.0, Math.Abs(d1));
        if (canUseNewton)
        {
          double delta = d1 / d2;
          xNext = x - delta;

          if (!IsFinite(xNext) || xNext <= lo || xNext >= hi)
          {
            usedBisection = true;
            xNext = (lo + hi) / 2.0;
          }
          else
          {
            double gNext;
            try { gNext = DerivativeInside(func, xNext, left, right); }
            catch { gNext = double.NaN; }

            if (!IsFinite(gNext) || Math.Abs(gNext) > Math.Abs(d1))
            {
              usedBisection = true;
              xNext = (lo + hi) / 2.0;
            }
          }
        }
        else
        {
          usedBisection = true;
          xNext = (lo + hi) / 2.0;
        }

        double fNext, gNextValue;
        try
        {
          fNext = func(xNext);
          gNextValue = DerivativeInside(func, xNext, left, right);
        }
        catch (Exception ex)
        {
          failure = "Ошибка вычисления функции: " + ex.Message;
          return false;
        }

        if (!IsFinite(fNext) || !IsFinite(gNextValue))
        {
          failure = "Значения функции или производной не конечны.";
          return false;
        }

        double step = xNext - x;
        steps.Add(new NewtonIteration
        {
          Number = iter,
          X = x,
          FX = fx,
          DFX = d1,
          D2FX = d2,
          DeltaX = step,
          XNext = xNext,
          Comment = usedBisection
              ? "деление отрезка (страховка от расходимости)"
              : "шаг Ньютона"
        });

        // Сужаем отрезок, содержащий корень f'(x) = 0.
        if (gl * gNextValue <= 0)
          hi = xNext;
        else
          lo = xNext;

        double oldX = x;
        x = xNext;
        iterations = iter + 1;

        if (Math.Abs(step) <= epsilon || hi - lo <= epsilon)
        {
          xStar = x;

          double finalFx, finalD1, finalD2;
          try
          {
            finalFx = func(xStar);
            finalD1 = DerivativeInside(func, xStar, left, right);
            finalD2 = SecondDerivative(func, xStar);
          }
          catch
          {
            finalFx = fNext;
            finalD1 = gNextValue;
            finalD2 = 0.0;
          }

          steps.Add(new NewtonIteration
          {
            Number = iterations,
            X = xStar,
            FX = finalFx,
            DFX = finalD1,
            D2FX = finalD2,
            DeltaX = 0.0,
            XNext = xStar,
            Comment = "сходимость достигнута"
          });

          return true;
        }

        // Защита от «залипания» в точке, где шаг перестал менять x.
        if (xNext == oldX)
        {
          failure = "Шаг метода Ньютона обратился в ноль.";
          return false;
        }
      }

      failure = $"Метод не сошёлся за {maxIterations} итераций.";
      return false;
    }

    /// <summary>Поиск корня f(x) = 0 методом Ньютона.</summary>
    public static NewtonResult FindRoot(
        Func<double, double> func,
        double x0, double epsilon,
        int maxIterations = 200)
    {
      if (func == null) throw new ArgumentNullException(nameof(func));
      if (!IsFinite(x0)) throw new ArgumentException("Начальная точка x₀ должна быть числом.");
      if (!IsFinite(epsilon) || epsilon <= 0)
        throw new ArgumentException("Точность ε должна быть положительным числом.");

      var result = new NewtonResult
      {
        IsMaximum = false,
        IsRoot = true
      };

      double x = x0;
      double f0;
      try { f0 = func(x0); }
      catch (Exception ex)
      {
        throw new Exception("Функция не определена в точке x₀: " + ex.Message);
      }

      bool converged = false;
      int iter = 0;

      while (iter < maxIterations)
      {
        double fx, dfx;
        try
        {
          fx = func(x);
          dfx = Derivative(func, x);
        }
        catch (Exception ex)
        {
          throw new Exception($"Ошибка вычисления в точке x = {x:F6}: {ex.Message}");
        }

        if (!IsFinite(fx) || !IsFinite(dfx) || !IsFinite(x))
          throw new Exception("Метод разошёлся: значение ушло в бесконечность.\n" +
                              "Попробуйте другое начальное приближение x₀.");

        // Если x уже является корнем (или почти корнем), производная
        // может быть равна нулю — это не ошибка.
        if (Math.Abs(fx) <= epsilon)
        {
          converged = true;
          break;
        }

        if (Math.Abs(dfx) < 1e-12 * Math.Max(1.0, Math.Abs(fx)))
          throw new Exception($"Производная близка к нулю (f' = {dfx:E3}) в точке x = {x:F4}.\n" +
                              "Метод Ньютона не может продолжить (деление на ноль).");

        double deltaX = fx / dfx;
        double xNext = x - deltaX;

        if (!IsFinite(xNext) || Math.Abs(xNext) > 1e12)
          throw new Exception("Метод разошёлся: следующая точка ушла в бесконечность.\n" +
                              "Попробуйте другое начальное приближение x₀.");

        result.Steps.Add(new NewtonIteration
        {
          Number = iter,
          X = x,
          FX = fx,
          DFX = dfx,
          D2FX = SecondDerivative(func, x),
          DeltaX = x - xNext,
          XNext = xNext,
          Comment = "шаг Ньютона"
        });

        x = xNext;
        iter++;

        if (Math.Abs(deltaX) <= epsilon)
        {
          converged = true;
          break;
        }
      }

      if (!converged)
        throw new Exception($"Метод не сошёлся за {maxIterations} итераций.\n" +
                            "Попробуйте изменить x₀ или увеличить лимит.");

      double finalFx, finalDfx;
      try
      {
        finalFx = func(x);
        finalDfx = Derivative(func, x);
      }
      catch (Exception ex)
      {
        throw new Exception("Не удалось вычислить функцию в найденной точке: " + ex.Message);
      }

      if (!IsFinite(finalFx) || !IsFinite(finalDfx))
        throw new Exception("В найденной точке функция не определена.");

      // Защита от сходимости к полюсу (1/x, tan и т.п.).
      double scale = Math.Max(1.0, Math.Abs(f0));
      double residualTolerance = Math.Max(
          1e-3 * scale,
          Math.Max(1e-6, 10.0 * epsilon * Math.Max(1.0, Math.Abs(finalDfx))));

      if (Math.Abs(finalFx) > residualTolerance)
        throw new Exception("Метод сошёлся к точке разрыва, а не к корню.\n" +
                            $"f(x*) = {finalFx:E3}. Попробуйте другое x₀.");

      result.Steps.Add(new NewtonIteration
      {
        Number = iter,
        X = x,
        FX = finalFx,
        DFX = finalDfx,
        D2FX = SecondDerivative(func, x),
        DeltaX = 0.0,
        XNext = x,
        Comment = "сходимость достигнута"
      });

      result.XResult = x;
      result.FResult = finalFx;
      result.Iterations = iter;

      return result;
    }
  }
}
