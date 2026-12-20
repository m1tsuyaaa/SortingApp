using System;
using System.Collections.Generic;

namespace SortingApp.Numeric
{
  // ============================================================
  //  ИТЕРАЦИЯ МЕТОДА ДИХОТОМИИ
  // ============================================================
  public class DichotomyIteration
  {
    public int Number { get; set; }
    public double A { get; set; }
    public double B { get; set; }
    public double C { get; set; }
    public double X1 { get; set; }
    public double X2 { get; set; }
    public double F1 { get; set; }
    public double F2 { get; set; }
    public string Comment { get; set; } = "";

    public double Interval => B - A;
  }

  // ============================================================
  //  РЕЗУЛЬТАТ МЕТОДА ДИХОТОМИИ
  // ============================================================
  public class DichotomyResult
  {
    /// <summary>Найденная точка экстремума (для совместимости — XMin).</summary>
    public double XMin { get; set; }

    /// <summary>Значение функции в точке экстремума (FMin).</summary>
    public double FMin { get; set; }

    public double XExtremum => XMin;
    public double FExtremum => FMin;

    public int Iterations { get; set; }
    public double FinalInterval { get; set; }

    public bool IsMaximum { get; set; }
    public bool AtBoundary { get; set; }

    public string Note { get; set; } = "";

    /// <summary>Сколько локальных экстремумов того же типа найдено на отрезке.</summary>
    public int LocalExtremaCount { get; set; }

    public List<DichotomyIteration> Steps { get; set; }
        = new List<DichotomyIteration>();

    /// <summary>Все найденные локальные экстремумы (для контекста).</summary>
    public List<CriticalPoint> LocalExtrema { get; set; }
        = new List<CriticalPoint>();
  }

  // ============================================================
  //  КРИТИЧЕСКАЯ ТОЧКА
  // ============================================================
  public enum CriticalPointType
  {
    Minimum,
    Maximum,
    Inflection
  }

  public class CriticalPoint
  {
    public double X { get; set; }
    public double F { get; set; }
    public CriticalPointType Type { get; set; }

    /// <summary>Точка лежит на границе отрезка.</summary>
    public bool IsBoundary { get; set; }
  }

  // ============================================================
  //  КОРЕНЬ ФУНКЦИИ (переход через ноль)
  // ============================================================
  public class RootPoint
  {
    public double X { get; set; }
    public double F { get; set; }

    /// <summary>
    /// Направление перехода:
    /// +1 — с минуса на плюс (↗)
    /// -1 — с плюса на минус (↘)
    /// </summary>
    public int Direction { get; set; }

    public int Iterations { get; set; }
  }

  // ============================================================
  //  ИСКЛЮЧЕНИЕ: НЕУНИМОДАЛЬНАЯ ФУНКЦИЯ
  // ============================================================
  public class NotUnimodalException : Exception
  {
    public int LocalMinimaCount { get; }
    public List<double> LocalMinima { get; }
    public List<CriticalPoint> AllCriticalPoints { get; }

    public NotUnimodalException(string message,
        int localMinimaCount,
        List<double> localMinima,
        List<CriticalPoint> allCriticalPoints = null)
        : base(message)
    {
      LocalMinimaCount = localMinimaCount;
      LocalMinima = localMinima;
      AllCriticalPoints = allCriticalPoints ?? new List<CriticalPoint>();
    }
  }

  // ============================================================
  //  МЕТОД ДИХОТОМИИ
  // ============================================================
  public static class DichotomyMethod
  {
    private const double MachineEps = 2.2204460492503131e-16;
    private const int DefaultSamples = 2000;

    // ------------------------------------------------------------
    //  ПОИСК ВСЕХ КРИТИЧЕСКИХ ТОЧЕК
    // ------------------------------------------------------------
    /// <summary>
    /// Находит все критические точки функции на интервале (a, b):
    /// минимумы, максимумы и точки перегиба.
    /// Положение каждой точки уточняется методом половинного деления.
    /// </summary>
    public static List<CriticalPoint> FindCriticalPoints(
        Func<double, double> func,
        double a, double b,
        int samples = DefaultSamples,
        double epsilon = 1e-7)
    {
      ValidateInterval(func, a, b, epsilon);
      if (samples < 20) samples = 20;

      double width = b - a;
      double step = width / samples;

      double[] xs;
      double[] fs;
      bool[] ok = BuildSamples(func, a, b, samples, out xs, out fs);

      int validCount = 0;
      for (int i = 0; i <= samples; i++)
        if (ok[i]) validCount++;

      if (validCount == 0)
        throw new InvalidOperationException(
            "Функция не определена ни в одной точке отрезка.");

      double robustScale = RobustScale(fs, ok);

      // Точность уточнения положения точки: не грубее ε и не грубее
      // тысячной доли шага сетки.
      double refineEps = Math.Max(1e-12,
          Math.Min(epsilon, Math.Max(step * 1e-3, MachineEps)));

      var candidates = new List<CriticalPoint>();

      // ------------------------------------------------------------
      //  Экстремумы: смена знака первой разности (f' ≈ Δf / h)
      // ------------------------------------------------------------
      for (int i = 1; i < samples; i++)
      {
        if (!ok[i - 1] || !ok[i] || !ok[i + 1])
          continue;

        double dLeft = fs[i] - fs[i - 1];
        double dRight = fs[i + 1] - fs[i];

        bool isMax;
        bool detected;

        if (dLeft < 0 && dRight > 0)
        {
          isMax = false;
          detected = true;
        }
        else if (dLeft > 0 && dRight < 0)
        {
          isMax = true;
          detected = true;
        }
        else if (dLeft <= 0 && dRight >= 0 &&
                 (dLeft < 0 || dRight > 0))
        {
          // Плоское плато: производная равна нулю на нескольких
          // соседних участках. Начало/конец плато тоже считаем
          // кандидатом, чтобы не потерять экстремум совсем.
          isMax = false;
          detected = true;
        }
        else if (dLeft >= 0 && dRight <= 0 &&
                 (dLeft > 0 || dRight < 0))
        {
          isMax = true;
          detected = true;
        }
        else
        {
          detected = false;
          isMax = false;
        }

        if (!detected) continue;

        double x;
        double fx;
        double finalInterval;
        var steps = new List<DichotomyIteration>();

        if (!RefineExtremum(func, xs[i - 1], xs[i + 1], isMax,
                refineEps, 240, steps, out x, out fx, out finalInterval))
          continue;

        if (double.IsNaN(x) || double.IsNaN(fx))
          continue;

        if (!IsLocalExtremum(func, x, isMax, a, b, epsilon))
          continue;

        if (LooksLikeDiscontinuity(func, x, a, b, epsilon, robustScale))
          continue;

        if (IsDivergentAt(func, x, a, b, epsilon))
          continue;

        candidates.Add(new CriticalPoint
        {
          X = x,
          F = fx,
          Type = isMax
              ? CriticalPointType.Maximum
              : CriticalPointType.Minimum
        });
      }

      // ------------------------------------------------------------
      //  Точки перегиба: смена знака второй разности (f'' ≈ Δ²f / h²)
      // ------------------------------------------------------------
      var second = new double[samples + 1];
      double secondScale = 0;

      for (int i = 1; i < samples; i++)
      {
        if (!ok[i - 1] || !ok[i] || !ok[i + 1])
          continue;

        double s = fs[i + 1] - 2.0 * fs[i] + fs[i - 1];
        second[i] = s;
        secondScale = Math.Max(secondScale, Math.Abs(s));
      }

      if (secondScale > 0)
      {
        double secondTol = Math.Max(1e-15, secondScale * 1e-12);
        int prevSignIndex = -1;

        for (int i = 1; i < samples; i++)
        {
          if (!ok[i - 1] || !ok[i] || !ok[i + 1])
          {
            prevSignIndex = -1;
            continue;
          }

          double s = second[i];
          if (Math.Abs(s) <= secondTol)
            continue;

          if (prevSignIndex >= 0 &&
              Math.Sign(second[prevSignIndex]) != Math.Sign(s))
          {
            double x = RefineInflectionDichotomy(
                func, xs[prevSignIndex], xs[i],
                a, b, refineEps, 240);

            if (!double.IsNaN(x) &&
                IsContinuousAt(func, x, a, b) &&
                !LooksLikeDiscontinuity(func, x, a, b, epsilon, robustScale) &&
                !IsDivergentAt(func, x, a, b, epsilon))
            {
              double f = SafeEval(func, x);
              if (!double.IsNaN(f))
              {
                candidates.Add(new CriticalPoint
                {
                  X = x,
                  F = f,
                  Type = CriticalPointType.Inflection
                });
              }
            }
          }

          prevSignIndex = i;
        }
      }

      // ------------------------------------------------------------
      //  Удаление дубликатов, отбрасывание граничных точек, сортировка
      // ------------------------------------------------------------
      double boundaryTol = Math.Max(1e-12, width * 1e-12);
      double mergeTol = Math.Max(
          Math.Max(epsilon * 0.25, step * 0.25),
          width * 1e-12);

      var unique = new List<CriticalPoint>();

      foreach (var cp in candidates)
      {
        // Критические точки ищем внутри (a, b), а не на концах отрезка.
        if (cp.X <= a + boundaryTol || cp.X >= b - boundaryTol)
          continue;

        bool merged = false;
        for (int j = 0; j < unique.Count; j++)
        {
          if (Math.Abs(unique[j].X - cp.X) <= mergeTol)
          {
            // Если в одной точке сработали и экстремум, и перегиб,
            // оставляем экстремум: это важнее для классификации.
            if (unique[j].Type == CriticalPointType.Inflection &&
                cp.Type != CriticalPointType.Inflection)
              unique[j] = cp;

            merged = true;
            break;
          }
        }

        if (!merged) unique.Add(cp);
      }

      unique.Sort((p, q) => p.X.CompareTo(q.X));
      return unique;
    }

    /// <summary>
    /// Находит локальные минимумы на отрезке.
    /// </summary>
    public static List<double> FindLocalMinima(
        Func<double, double> func,
        double a, double b,
        int samples = 1000)
    {
      var minima = new List<double>();
      var criticalPoints = FindCriticalPoints(func, a, b, samples);

      foreach (var cp in criticalPoints)
      {
        if (cp.Type == CriticalPointType.Minimum)
          minima.Add(cp.X);
      }

      return minima;
    }

    // ------------------------------------------------------------
    //  ГЛОБАЛЬНЫЙ ЭКСТРЕМУМ
    // ------------------------------------------------------------
    /// <summary>
    /// Ищет ГЛОБАЛЬНЫЙ минимум или максимум функции на всём отрезке [a; b].
    ///
    /// Метод дихотомии классически применим только к унимодальной функции.
    /// Поэтому сначала отрезок разбивается на участки, на каждом из которых
    /// функция унимодальна: точки смены знака производной дают границы этих
    /// участков. Затем на каждом участке выполняется обычная дихотомия,
    /// а из всех локальных экстремумов выбирается глобальный.
    /// Границы отрезка тоже участвуют в сравнении.
    /// </summary>
    public static DichotomyResult FindExtremum(
        Func<double, double> func,
        double a, double b, double epsilon,
        bool findMaximum = false,
        int maxIterations = 10000)
    {
      ValidateInterval(func, a, b, epsilon);

      if (maxIterations <= 0)
        throw new ArgumentException(
            "Число итераций должно быть положительным.");

      double width = b - a;
      int samples = ChooseSampleCount(a, b, epsilon);

      double[] xs;
      double[] fs;
      bool[] ok = BuildSamples(func, a, b, samples, out xs, out fs);

      // Внутри отрезка функция должна быть определена на всём промежутке,
      // иначе глобального экстремума на [a; b] может не существовать.
      for (int i = 1; i < samples; i++)
      {
        if (!ok[i])
        {
          throw new InvalidOperationException(
              $"Функция не определена или имеет разрыв внутри отрезка " +
              $"(x ≈ {xs[i]:G8}).\n" +
              "Глобального минимума/максимума на всём отрезке может " +
              "не существовать.\nСузьте отрезок [a; b] так, чтобы функция " +
              "была непрерывна.");
        }
      }

      if (!ok[0] && !ok[samples])
        throw new InvalidOperationException(
            "Функция не определена на границах отрезка.");

      double robustScale = RobustScale(fs, ok);
      string extremaName = findMaximum ? "максимум" : "минимум";

      // ------------------------------------------------------------
      //  Вертикальные асимптоты и разрывы: на таком отрезке
      //  глобального экстремума может не существовать.
      // ------------------------------------------------------------
      double asymptoteScale = Math.Max(1.0, robustScale);

      for (int i = 0; i < samples; i++)
      {
        if (!ok[i] || !ok[i + 1]) continue;

        if (fs[i] * fs[i + 1] < 0 &&
            Math.Min(Math.Abs(fs[i]), Math.Abs(fs[i + 1])) >
                100.0 * asymptoteScale)
        {
          throw new InvalidOperationException(
              $"Похоже, на отрезке есть точка разрыва (асимптота) около " +
              $"x ≈ {(xs[i] + xs[i + 1]) / 2.0:G6}.\n" +
              "На таком отрезке глобального минимума/максимума может " +
              "не быть.\nСузьте отрезок [a; b].");
        }
      }

      // ------------------------------------------------------------
      //  Постоянная функция: любая точка — экстремум.
      // ------------------------------------------------------------
      double sampleMin = double.MaxValue;
      double sampleMax = double.MinValue;

      for (int i = 0; i <= samples; i++)
      {
        if (!ok[i]) continue;
        if (fs[i] < sampleMin) sampleMin = fs[i];
        if (fs[i] > sampleMax) sampleMax = fs[i];
      }

      if (sampleMax - sampleMin <=
          1e-12 * Math.Max(1.0,
              Math.Max(Math.Abs(sampleMin), Math.Abs(sampleMax))))
      {
        double xConst = (a + b) / 2.0;
        double fConst = SafeEval(func, xConst);

        return new DichotomyResult
        {
          XMin = xConst,
          FMin = fConst,
          IsMaximum = findMaximum,
          AtBoundary = false,
          Iterations = 0,
          FinalInterval = width,
          LocalExtremaCount = 0,
          Note = "Функция постоянна на отрезке: любая точка является " +
                 $"{extremaName}ом, поэтому выбрана середина отрезка.",
          Steps =
          {
            new DichotomyIteration
            {
              Number = 0,
              A = a,
              B = b,
              C = xConst,
              X1 = a,
              X2 = b,
              F1 = SafeEval(func, a),
              F2 = SafeEval(func, b),
              Comment = "функция постоянна"
            }
          }
        };
      }

      // ------------------------------------------------------------
      //  Кандидаты: границы отрезка + локальные экстремумы
      // ------------------------------------------------------------
      var candidates = new List<ExtremumCandidate>();

      if (ok[0])
      {
        candidates.Add(new ExtremumCandidate
        {
          X = a,
          F = fs[0],
          IsBoundary = true,
          Steps = MakeBoundaryStep(func, a, b, a),
          FinalInterval = width,
          Type = findMaximum
              ? CriticalPointType.Maximum
              : CriticalPointType.Minimum
        });
      }

      if (ok[samples])
      {
        candidates.Add(new ExtremumCandidate
        {
          X = b,
          F = fs[samples],
          IsBoundary = true,
          Steps = MakeBoundaryStep(func, a, b, b),
          FinalInterval = width,
          Type = findMaximum
              ? CriticalPointType.Maximum
              : CriticalPointType.Minimum
        });
      }

      // ------------------------------------------------------------
      //  Сначала находим ВСЕ точки смены знака производной.
      //  Они задают границы участков унимодальности: между двумя
      //  соседними экстремумами функция ведёт себя унимодально.
      // ------------------------------------------------------------
      var rawExtrema = new List<CriticalPoint>();

      for (int i = 1; i < samples; i++)
      {
        if (!ok[i - 1] || !ok[i] || !ok[i + 1])
          continue;

        double dLeft = fs[i] - fs[i - 1];
        double dRight = fs[i + 1] - fs[i];

        bool isMax;
        bool detected;

        if (dLeft < 0 && dRight > 0)
        {
          isMax = false;
          detected = true;
        }
        else if (dLeft > 0 && dRight < 0)
        {
          isMax = true;
          detected = true;
        }
        else if (dLeft <= 0 && dRight >= 0 &&
                 (dLeft < 0 || dRight > 0))
        {
          isMax = false;
          detected = true;
        }
        else if (dLeft >= 0 && dRight <= 0 &&
                 (dLeft > 0 || dRight < 0))
        {
          isMax = true;
          detected = true;
        }
        else
        {
          isMax = false;
          detected = false;
        }

        if (!detected) continue;

        rawExtrema.Add(new CriticalPoint
        {
          X = xs[i],
          F = fs[i],
          Type = isMax
              ? CriticalPointType.Maximum
              : CriticalPointType.Minimum
        });
      }

      rawExtrema.Sort((p, q) => p.X.CompareTo(q.X));

      // Убираем повторные срабатывания на одном и том же экстремуме.
      var rawUnique = new List<CriticalPoint>();
      double rawMergeTol = Math.Max(
          (width / samples) * 0.5, width * 1e-12);

      foreach (var raw in rawExtrema)
      {
        if (rawUnique.Count > 0)
        {
          var last = rawUnique[rawUnique.Count - 1];

          if (last.Type == raw.Type &&
              Math.Abs(raw.X - last.X) <= rawMergeTol)
          {
            bool better = raw.Type == CriticalPointType.Maximum
                ? raw.F > last.F
                : raw.F < last.F;

            if (better) rawUnique[rawUnique.Count - 1] = raw;
            continue;
          }
        }

        rawUnique.Add(raw);
      }

      // ------------------------------------------------------------
      //  На каждом унимодальном участке запускаем классическую
      //  дихотомию и получаем локальный экстремум нужного типа.
      // ------------------------------------------------------------
      for (int r = 0; r < rawUnique.Count; r++)
      {
        var raw = rawUnique[r];

        if (findMaximum && raw.Type != CriticalPointType.Maximum)
          continue;
        if (!findMaximum && raw.Type != CriticalPointType.Minimum)
          continue;

        double segmentLeft = r == 0
            ? a
            : (rawUnique[r - 1].X + raw.X) / 2.0;

        double segmentRight = r == rawUnique.Count - 1
            ? b
            : (rawUnique[r + 1].X + raw.X) / 2.0;

        segmentLeft = Math.Max(a, Math.Min(b, segmentLeft));
        segmentRight = Math.Max(a, Math.Min(b, segmentRight));

        if (!(segmentRight > segmentLeft))
        {
          double gap = Math.Max(epsilon, width * 1e-9);
          segmentLeft = Math.Max(a, raw.X - gap);
          segmentRight = Math.Min(b, raw.X + gap);
        }

        double x;
        double fx;
        double finalInterval;
        var steps = new List<DichotomyIteration>();

        if (!RefineExtremum(func, segmentLeft, segmentRight, findMaximum,
                epsilon, maxIterations, steps, out x, out fx,
                out finalInterval))
          continue;

        if (double.IsNaN(x) || double.IsNaN(fx))
          continue;

        if (!IsLocalExtremum(func, x, findMaximum, a, b, epsilon))
          continue;

        if (LooksLikeDiscontinuity(func, x, a, b, epsilon, robustScale))
          continue;

        if (IsDivergentAt(func, x, a, b, epsilon))
        {
          throw new InvalidOperationException(
              $"Похоже, на отрезке есть точка разрыва (асимптота) около " +
              $"x ≈ {x:G6}.\n" +
              "На таком отрезке глобального минимума/максимума может " +
              "не быть.\nСузьте отрезок [a; b].");
        }

        candidates.Add(new ExtremumCandidate
        {
          X = x,
          F = fx,
          IsBoundary = false,
          Steps = steps,
          FinalInterval = finalInterval,
          Type = findMaximum
              ? CriticalPointType.Maximum
              : CriticalPointType.Minimum
        });
      }

      // ------------------------------------------------------------
      //  Удаление дубликатов
      // ------------------------------------------------------------
      double mergeTol = Math.Max(
          Math.Max(epsilon * 0.25, (width / samples) * 0.25),
          width * 1e-12);

      var unique = new List<ExtremumCandidate>();

      foreach (var c in candidates)
      {
        bool merged = false;

        for (int j = 0; j < unique.Count; j++)
        {
          if (Math.Abs(unique[j].X - c.X) <= mergeTol)
          {
            bool cBetter = findMaximum
                ? c.F > unique[j].F
                : c.F < unique[j].F;

            // При равенстве предпочитаем внутреннюю точку: для неё
            // можно показать настоящие итерации метода.
            bool cPreferred = cBetter ||
                (Math.Abs(c.F - unique[j].F) <=
                 1e-7 * Math.Max(1.0, Math.Abs(c.F)) &&
                 !c.IsBoundary && unique[j].IsBoundary);

            if (cPreferred) unique[j] = c;

            merged = true;
            break;
          }
        }

        if (!merged) unique.Add(c);
      }

      if (unique.Count == 0)
        throw new InvalidOperationException(
            "Не удалось найти ни одной точки-кандидата на экстремум.");

      // ------------------------------------------------------------
      //  Выбор глобального экстремума
      // ------------------------------------------------------------
      ExtremumCandidate best = unique[0];

      for (int i = 1; i < unique.Count; i++)
      {
        bool better = findMaximum
            ? unique[i].F > best.F
            : unique[i].F < best.F;

        // При равных значениях предпочитаем внутреннюю точку:
        // для неё можно показать настоящие итерации метода.
        bool equal = Math.Abs(unique[i].F - best.F) <=
            1e-7 * Math.Max(1.0, Math.Abs(best.F));
        bool preferInterior = equal && best.IsBoundary && !unique[i].IsBoundary;

        if (better || preferInterior) best = unique[i];
      }

      int interiorCount = 0;
      var localExtrema = new List<CriticalPoint>();

      foreach (var c in unique)
      {
        if (c.IsBoundary) continue;

        interiorCount++;
        localExtrema.Add(new CriticalPoint
        {
          X = c.X,
          F = c.F,
          Type = c.Type
        });
      }

      localExtrema.Sort((p, q) => p.X.CompareTo(q.X));

      var result = new DichotomyResult
      {
        XMin = best.X,
        FMin = best.F,
        IsMaximum = findMaximum,
        AtBoundary = best.IsBoundary,
        Iterations = best.IsBoundary
            ? 0
            : Math.Max(0, best.Steps.Count - 1),
        FinalInterval = best.FinalInterval,
        LocalExtremaCount = interiorCount,
        LocalExtrema = localExtrema,
        Steps = best.Steps
      };

      if (best.IsBoundary)
      {
        result.Note =
            $"Глобальный {extremaName} достигается на границе отрезка.";
      }
      else if (interiorCount > 1)
      {
        result.Note =
            $"Найдено локальных {extremaName}ов: {interiorCount}. " +
            "Показан только глобальный.";
      }

      return result;
    }

    /// <summary>Глобальный минимум на отрезке [a; b].</summary>
    public static DichotomyResult FindMinimum(
        Func<double, double> func,
        double a, double b, double epsilon,
        int maxIterations = 10000)
    {
      return FindExtremum(func, a, b, epsilon, false, maxIterations);
    }

    /// <summary>Глобальный максимум на отрезке [a; b].</summary>
    public static DichotomyResult FindMaximum(
        Func<double, double> func,
        double a, double b, double epsilon,
        int maxIterations = 10000)
    {
      return FindExtremum(func, a, b, epsilon, true, maxIterations);
    }

    // ------------------------------------------------------------
    //  ВСПОМОГАТЕЛЬНЫЕ СТРУКТУРЫ
    // ------------------------------------------------------------
    private class ExtremumCandidate
    {
      public double X;
      public double F;
      public bool IsBoundary;
      public double FinalInterval;
      public CriticalPointType Type;
      public List<DichotomyIteration> Steps = new List<DichotomyIteration>();
    }

    private static List<DichotomyIteration> MakeBoundaryStep(
        Func<double, double> func, double a, double b, double x)
    {
      return new List<DichotomyIteration>
      {
        new DichotomyIteration
        {
          Number = 0,
          A = a,
          B = b,
          C = x,
          X1 = a,
          X2 = b,
          F1 = SafeEval(func, a),
          F2 = SafeEval(func, b),
          Comment = "экстремум на границе"
        }
      };
    }

    // ------------------------------------------------------------
    //  УТОЧНЕНИЕ ЭКСТРЕМУМА КЛАССИЧЕСКОЙ ДИХОТОМИЕЙ
    // ------------------------------------------------------------
    /// <summary>
    /// Один шаг классического метода дихотомии:
    /// c = (A+B)/2, x1 = c−δ, x2 = c+δ;
    /// для минимума f(x1)&lt;f(x2) → B=x2, иначе A=x1
    /// (для максимума — наоборот).
    /// </summary>
    private static bool RefineExtremum(
        Func<double, double> func,
        double left, double right,
        bool isMax, double epsilon,
        int maxIterations,
        List<DichotomyIteration> steps,
        out double resultX, out double resultF, out double finalInterval)
    {
      resultX = double.NaN;
      resultF = double.NaN;
      finalInterval = double.NaN;

      if (!(right > left))
      {
        resultX = (left + right) / 2.0;
        resultF = SafeEval(func, resultX);
        finalInterval = 0;
        return !double.IsNaN(resultF);
      }

      double lo = left;
      double hi = right;

      double c = (lo + hi) / 2.0;
      double delta = Math.Min(epsilon * 0.25, (hi - lo) / 8.0);
      if (delta <= 0)
        delta = Math.Max((hi - lo) * 1e-6, MachineEps);

      double x1 = Math.Max(lo, c - delta);
      double x2 = Math.Min(hi, c + delta);

      double f1 = SafeEval(func, x1);
      double f2 = SafeEval(func, x2);

      if (double.IsNaN(f1) || double.IsNaN(f2))
        return false;

      steps.Add(new DichotomyIteration
      {
        Number = 0,
        A = lo,
        B = hi,
        C = c,
        X1 = x1,
        X2 = x2,
        F1 = f1,
        F2 = f2,
        Comment = "начальный интервал"
      });

      int iteration = 0;

      while ((hi - lo) > epsilon && iteration < maxIterations)
      {
        c = (lo + hi) / 2.0;

        delta = Math.Min(epsilon * 0.25, (hi - lo) / 8.0);
        if (delta <= 0)
          delta = Math.Max((hi - lo) * 1e-6, MachineEps);

        x1 = c - delta;
        x2 = c + delta;

        if (x1 <= lo) x1 = lo + (hi - lo) * 1e-9;
        if (x2 >= hi) x2 = hi - (hi - lo) * 1e-9;

        f1 = SafeEval(func, x1);
        f2 = SafeEval(func, x2);

        if (double.IsNaN(f1) || double.IsNaN(f2))
          break;

        string comment;

        if (isMax)
        {
          if (f1 > f2)
          {
            hi = x2;
            comment = "максимум левее";
          }
          else
          {
            lo = x1;
            comment = "максимум правее";
          }
        }
        else
        {
          if (f1 < f2)
          {
            hi = x2;
            comment = "минимум левее";
          }
          else
          {
            lo = x1;
            comment = "минимум правее";
          }
        }

        iteration++;

        steps.Add(new DichotomyIteration
        {
          Number = iteration,
          A = lo,
          B = hi,
          C = c,
          X1 = x1,
          X2 = x2,
          F1 = f1,
          F2 = f2,
          Comment = comment
        });
      }

      resultX = (lo + hi) / 2.0;
      resultF = SafeEval(func, resultX);
      finalInterval = hi - lo;

      return !double.IsNaN(resultF);
    }

    /// <summary>
    /// Уточняет положение точки перегиба по смене знака второй производной.
    /// </summary>
    private static double RefineInflectionDichotomy(
        Func<double, double> func,
        double left, double right,
        double a, double b,
        double epsilon, int maxIterations)
    {
      if (right - left <= epsilon)
        return (left + right) / 2.0;

      double h = Math.Max(1e-9,
          Math.Min((b - a) * 1e-6,
                   Math.Max((right - left) * 0.25, epsilon)));

      double fa = SecondDerivative(func, left, h, a, b);
      double fb = SecondDerivative(func, right, h, a, b);

      if (double.IsNaN(fa) || double.IsNaN(fb))
        return double.NaN;

      // Если на концах интервала знак не меняется — это не перегиб.
      if (fa * fb > 0)
        return double.NaN;

      double lo = left;
      double hi = right;

      for (int i = 0; i < maxIterations && (hi - lo) > epsilon; i++)
      {
        double mid = (lo + hi) / 2.0;
        double fm = SecondDerivative(func, mid, h, a, b);

        if (double.IsNaN(fm))
          return double.NaN;

        if (fa * fm <= 0)
        {
          hi = mid;
          fb = fm;
        }
        else
        {
          lo = mid;
          fa = fm;
        }
      }

      return (lo + hi) / 2.0;
    }

    /// <summary>
    /// Вторая производная через центральную разность.
    /// </summary>
    private static double SecondDerivative(
        Func<double, double> func, double x,
        double h, double a, double b)
    {
      double hh = Math.Min(h, Math.Min(x - a, b - x));
      if (hh <= 1e-12) return double.NaN;

      double fMinus = SafeEval(func, x - hh);
      double f0 = SafeEval(func, x);
      double fPlus = SafeEval(func, x + hh);

      if (double.IsNaN(fMinus) ||
          double.IsNaN(f0) ||
          double.IsNaN(fPlus))
        return double.NaN;

      return (fPlus - 2.0 * f0 + fMinus) / (hh * hh);
    }

    // ------------------------------------------------------------
    //  ПРОВЕРКИ
    // ------------------------------------------------------------
    /// <summary>
    /// Проверяет, что найденная точка действительно является локальным
    /// экстремумом, а не точкой вблизи разрыва или полюса.
    /// Условие проверяется на двух масштабах: у разрыва оно нарушается.
    /// </summary>
    private static bool IsLocalExtremum(
        Func<double, double> func, double x, bool isMax,
        double a, double b, double epsilon)
    {
      // Проверять нужно на масштабах не меньше точности, с которой
      // найдена точка. Иначе для излома (например, |x|) точка может
      // оказаться смещённой на ε/2, и проверка на слишком малом шаге
      // ошибочно забракует настоящий минимум.
      double h1 = Math.Max(epsilon * 4.0, (b - a) * 1e-6);
      double h2 = Math.Max(epsilon, (b - a) * 1e-9);

      return CheckExtremumAtScale(func, x, isMax, a, b, h1) &&
             CheckExtremumAtScale(func, x, isMax, a, b, h2);
    }

    private static bool CheckExtremumAtScale(
        Func<double, double> func, double x, bool isMax,
        double a, double b, double h)
    {
      double hh = Math.Min(h, Math.Min(x - a, b - x));
      if (hh <= 1e-12) return false;

      double f0 = SafeEval(func, x);
      double fl = SafeEval(func, x - hh);
      double fr = SafeEval(func, x + hh);

      if (double.IsNaN(f0) || double.IsNaN(fl) || double.IsNaN(fr))
        return false;

      double maxAbs = Math.Max(Math.Abs(f0),
          Math.Max(Math.Abs(fl), Math.Abs(fr)));
      double tol = 1e-9 * Math.Max(1e-12, maxAbs);

      return isMax
          ? (fl <= f0 + tol && fr <= f0 + tol)
          : (fl >= f0 - tol && fr >= f0 - tol);
    }

    /// <summary>
    /// Отсекает точки вблизи полюсов и разрывов: у них значение функции
    /// на порядки больше типичного, а соседние значения имеют разные знаки.
    /// </summary>
    private static bool LooksLikeDiscontinuity(
        Func<double, double> func, double x,
        double a, double b, double epsilon, double robustScale)
    {
      double h = Math.Max(epsilon, (b - a) * 1e-9);
      double hh = Math.Min(h, Math.Min(x - a, b - x));
      if (hh <= 1e-12) return false;

      double fl = SafeEval(func, x - hh);
      double fx = SafeEval(func, x);
      double fr = SafeEval(func, x + hh);

      if (double.IsNaN(fl) || double.IsNaN(fx) || double.IsNaN(fr))
        return true;

      double scale = Math.Max(robustScale, 1e-12);

      // Скачок через ноль с большими по модулю значениями — полюс.
      if (Math.Sign(fl) != Math.Sign(fr) &&
          Math.Min(Math.Abs(fl), Math.Abs(fr)) > 100.0 * scale)
        return true;

      // Значение не должно быть на порядки больше типичного для отрезка.
      return Math.Abs(fx) > 1e6 * scale;
    }

    /// <summary>
    /// Проверяет, что функция непрерывна в найденной точке
    /// (отсекает разрывы и вертикальные асимптоты).
    /// Сравниваются скачки на двух масштабах: у непрерывной функции
    /// скачок уменьшается вместе с шагом, у разрыва — нет.
    /// </summary>
    private static bool IsContinuousAt(
        Func<double, double> func, double x,
        double a, double b)
    {
      double baseH = Math.Max(1e-10, (b - a) * 1e-6);

      double h1 = Math.Min(baseH, Math.Min(x - a, b - x));
      if (h1 <= 1e-12) return true;

      double h2 = h1 / 10.0;

      double[] values =
      {
        SafeEval(func, x - h1),
        SafeEval(func, x),
        SafeEval(func, x + h1),
        SafeEval(func, x - h2),
        SafeEval(func, x + h2)
      };

      foreach (double v in values)
        if (double.IsNaN(v)) return false;

      double jump1 = Math.Abs(values[2] - values[0]);
      double jump2 = Math.Abs(values[4] - values[3]);

      double maxAbs = 0;
      foreach (double v in values)
        maxAbs = Math.Max(maxAbs, Math.Abs(v));
      double scale = Math.Max(1e-12, maxAbs);

      // Практически постоянная функция — считаем непрерывной.
      if (jump1 <= 1e-9 * scale) return true;

      // У непрерывной функции скачок при уменьшении шага в 10 раз
      // должен заметно уменьшиться. У разрыва он остаётся прежним.
      return jump2 <= 0.5 * jump1 + 1e-9 * scale;
    }

    /// <summary>
    /// Пробует обнаружить вертикальную асимптоту: при приближении к точке
    /// значения функции неограниченно растут.
    /// </summary>
    private static bool IsDivergentAt(
        Func<double, double> func, double x,
        double a, double b, double epsilon)
    {
      double width = b - a;
      double h = Math.Max(1e-6,
          Math.Min(width * 0.01, Math.Max(epsilon * 100.0, 1e-5)));

      double prev = MaxAbsAround(func, x, h, a, b);
      if (double.IsNaN(prev)) return true;

      int growth = 0;

      for (int k = 0; k < 6; k++)
      {
        h *= 0.1;

        double cur = MaxAbsAround(func, x, h, a, b);
        if (double.IsNaN(cur)) return true;

        if (cur > 20.0 * Math.Max(prev, 1e-12))
          growth++;
        else
          growth = 0;

        if (growth >= 2)
          return true;

        prev = cur;
      }

      return false;
    }

    private static double MaxAbsAround(
        Func<double, double> func, double x, double h,
        double a, double b)
    {
      double max = 0;
      bool any = false;

      foreach (double factor in new[] { 1.0, 0.5, 0.1 })
      {
        foreach (int sign in new[] { -1, 1 })
        {
          double xx = x + sign * h * factor;
          if (xx < a || xx > b) continue;

          double y = SafeEval(func, xx);
          if (double.IsNaN(y)) return double.NaN;

          max = Math.Max(max, Math.Abs(y));
          any = true;
        }
      }

      return any ? max : 0;
    }

    // ------------------------------------------------------------
    //  СЕТКА И МАСШТАБ
    // ------------------------------------------------------------
    private static bool[] BuildSamples(
        Func<double, double> func, double a, double b, int samples,
        out double[] xs, out double[] fs)
    {
      xs = new double[samples + 1];
      fs = new double[samples + 1];
      var ok = new bool[samples + 1];

      double step = (b - a) / samples;

      for (int i = 0; i <= samples; i++)
      {
        double x = (i == samples) ? b : a + step * i;
        xs[i] = x;
        fs[i] = SafeEval(func, x);
        ok[i] = !double.IsNaN(fs[i]);
      }

      return ok;
    }

    private static int ChooseSampleCount(double a, double b, double epsilon)
    {
      double width = b - a;
      double target = width / Math.Max(epsilon, width * 1e-12);

      if (double.IsNaN(target) || target < 400)
        target = 400;
      if (target > 20000)
        target = 20000;

      return (int)Math.Ceiling(target);
    }

    private static double RobustScale(double[] fs, bool[] ok)
    {
      var absValues = new List<double>();

      for (int i = 0; i < fs.Length; i++)
      {
        if (!ok[i]) continue;
        absValues.Add(Math.Abs(fs[i]));
      }

      if (absValues.Count == 0) return 0;

      absValues.Sort();
      int index = (int)((absValues.Count - 1) * 0.9);
      return absValues[index];
    }

    // ------------------------------------------------------------
    //  БАЗОВЫЕ ФУНКЦИИ
    // ------------------------------------------------------------
    private static void ValidateInterval(
        Func<double, double> func, double a, double b, double epsilon)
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
    }

    /// <summary>
    /// Безопасное вычисление функции: NaN/Infinity/исключение → NaN.
    /// </summary>
    private static double SafeEval(Func<double, double> func, double x)
    {
      try
      {
        double y = func(x);
        return (double.IsNaN(y) || double.IsInfinity(y))
            ? double.NaN
            : y;
      }
      catch
      {
        return double.NaN;
      }
    }
  }

  // ============================================================
  //  ПОИСК КОРНЕЙ ФУНКЦИИ (переход через ноль)
  // ============================================================
  public static class RootFinder
  {
    /// <summary>
    /// Находит все корни функции на отрезке [a, b],
    /// где f(x) меняет знак (переходит через ноль).
    /// </summary>
    public static List<RootPoint> FindRoots(
        Func<double, double> func,
        double a, double b,
        double epsilon = 1e-6,
        int samples = 2000)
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

      if (samples < 20) samples = 20;

      var roots = new List<RootPoint>();
      double step = (b - a) / samples;

      // Масштаб функции для относительной проверки «это ноль?».
      double scale = 1.0;
      for (int i = 0; i <= samples; i++)
      {
        double x = (i == samples) ? b : a + step * i;
        double y = SafeEval(func, x);
        if (double.IsNaN(y)) continue;
        scale = Math.Max(scale, Math.Abs(y));
      }

      double zeroTol = Math.Max(1e-12, scale * 1e-12);

      double prevX = a;
      double prevF = SafeEval(func, a);

      if (!double.IsNaN(prevF) && Math.Abs(prevF) <= zeroTol)
      {
        roots.Add(new RootPoint
        {
          X = a,
          F = 0,
          Direction = 0,
          Iterations = 0
        });
      }

      for (int i = 1; i <= samples; i++)
      {
        double currX = (i == samples) ? b : a + step * i;
        double currF = SafeEval(func, currX);

        if (double.IsNaN(prevF) || double.IsNaN(currF))
        {
          prevX = currX;
          prevF = currF;
          continue;
        }

        // Смена знака
        if (prevF * currF < 0)
        {
          var root = RefineRoot(func, prevX, currX,
              epsilon, prevF, currF);
          if (root != null)
            roots.Add(root);
        }
        // Точное попадание в ноль
        else if (Math.Abs(currF) <= zeroTol)
        {
          roots.Add(new RootPoint
          {
            X = currX,
            F = 0,
            Direction = 0,
            Iterations = 0
          });
        }

        prevX = currX;
        prevF = currF;
      }

      // Убираем близкие дубликаты
      var unique = new List<RootPoint>();
      double mergeTol = Math.Max(epsilon * 0.5, step * 0.25);

      foreach (var r in roots)
      {
        bool isDup = false;
        foreach (var u in unique)
        {
          if (Math.Abs(r.X - u.X) <= mergeTol)
          {
            isDup = true;
            break;
          }
        }
        if (!isDup) unique.Add(r);
      }

      return unique;
    }

    /// <summary>
    /// Уточняет корень методом дихотомии.
    /// </summary>
    private static RootPoint RefineRoot(
        Func<double, double> func,
        double a, double b, double epsilon,
        double fa, double fb)
    {
      int direction = Math.Sign(fb) - Math.Sign(fa);
      int iterations = 0;

      if (Math.Abs(fa) <= 1e-15)
      {
        return new RootPoint
        {
          X = a,
          F = 0,
          Direction = direction,
          Iterations = 0
        };
      }

      if (Math.Abs(fb) <= 1e-15)
      {
        return new RootPoint
        {
          X = b,
          F = 0,
          Direction = direction,
          Iterations = 0
        };
      }

      while ((b - a) > epsilon && iterations < 200)
      {
        double mid = (a + b) / 2.0;
        double fmid = SafeEval(func, mid);

        if (double.IsNaN(fmid)) break;

        if (Math.Abs(fmid) <= 1e-15)
        {
          a = mid;
          b = mid;
          break;
        }

        if (fa * fmid < 0)
        {
          b = mid;
          fb = fmid;
        }
        else
        {
          a = mid;
          fa = fmid;
        }

        iterations++;
      }

      double xRoot = (a + b) / 2.0;
      double fRoot = SafeEval(func, xRoot);

      if (double.IsNaN(fRoot))
        return null;

      return new RootPoint
      {
        X = xRoot,
        F = fRoot,
        Direction = direction,
        Iterations = iterations
      };
    }

    private static double SafeEval(Func<double, double> func, double x)
    {
      try
      {
        double y = func(x);
        if (double.IsNaN(y) || double.IsInfinity(y)) return double.NaN;
        return y;
      }
      catch { return double.NaN; }
    }
  }
}
