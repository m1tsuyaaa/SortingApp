using System;
using System.Diagnostics;
using System.Globalization;
using System.Threading;

namespace SortingApp.Numeric
{
  /// <summary>
  /// Методы решения систем линейных алгебраических уравнений.
  /// </summary>
  public enum SlaeMethod
  {
    Gauss,
    GaussJordan,
    Cramer
  }

  /// <summary>
  /// Результат решения СЛАУ одним методом.
  /// </summary>
  public class SlaeResult
  {
    public SlaeMethod Method { get; set; }
    public int Size { get; set; }
    public bool Success { get; set; }
    public string ErrorMessage { get; set; }
    public double[] Solution { get; set; }
    public double[] Residuals { get; set; }
    public double ResidualNorm { get; set; }
    public double Determinant { get; set; }
    public double ElapsedMs { get; set; }
    public int Iterations { get; set; }

    public string MethodName
    {
      get { return SlaeSolver.GetMethodName(Method); }
    }
  }

  /// <summary>
  /// Решение СЛАУ вида A·X + B = 0 (то есть A·X = -B).
  /// Поддерживаются методы Гаусса, Жордана — Гаусса и Крамера.
  /// </summary>
  public static class SlaeSolver
  {
    public const int MinSize = 2;
    public const int MaxSize = 50;

    /// <summary>
    /// Порог ведущего элемента для матрицы, строки которой
    /// отнормированы на максимум по модулю.
    /// </summary>
    private const double PivotTolerance = 1e-13;

    public static string GetMethodName(SlaeMethod method)
    {
      switch (method)
      {
        case SlaeMethod.Gauss:
          return "Метод Гаусса";
        case SlaeMethod.GaussJordan:
          return "Метод Жордана — Гаусса";
        case SlaeMethod.Cramer:
          return "Метод Крамера";
        default:
          return method.ToString();
      }
    }

    public static string GetMethodDescription(SlaeMethod method)
    {
      switch (method)
      {
        case SlaeMethod.Gauss:
          return "последовательное исключение неизвестных с выбором главного элемента по столбцу и обратной подстановкой";
        case SlaeMethod.GaussJordan:
          return "полное исключение неизвестных с выбором главного элемента: матрица приводится к единичной";
        case SlaeMethod.Cramer:
          return "формулы Крамера x_i = det(A_i) / det(A); определители вычисляются по определению перебором перестановок, поэтому время растёт как O(N!)";
        default:
          return string.Empty;
      }
    }

    /// <summary>
    /// Проверяет размеры и конечность элементов системы.
    /// </summary>
    public static void ValidateSystem(double[,] a, double[] b)
    {
      if (a == null)
        throw new ArgumentNullException("a");
      if (b == null)
        throw new ArgumentNullException("b");

      int n = a.GetLength(0);
      if (a.GetLength(1) != n)
        throw new ArgumentException(
            "Матрица A должна быть квадратной (N×N).");
      if (n < MinSize || n > MaxSize)
        throw new ArgumentException(
            string.Format(CultureInfo.InvariantCulture,
                "Размерность системы N должна быть от {0} до {1}.",
                MinSize, MaxSize));
      if (b.Length != n)
        throw new ArgumentException(
            "Длина вектора B должна совпадать с размерностью матрицы A.");

      for (int i = 0; i < n; i++)
      {
        if (!IsFinite(b[i]))
          throw new ArgumentException(
              string.Format(CultureInfo.InvariantCulture,
                  "Элемент B[{0}] не является конечным числом.", i + 1));

        for (int j = 0; j < n; j++)
        {
          if (!IsFinite(a[i, j]))
            throw new ArgumentException(
                string.Format(CultureInfo.InvariantCulture,
                    "Элемент A[{0},{1}] не является конечным числом.",
                    i + 1, j + 1));
        }
      }
    }

    /// <summary>
    /// Решает систему A·X + B = 0 выбранным методом.
    /// Ошибки входных данных и вырожденность возвращаются в результате,
    /// чтобы интерфейс мог показать их без аварийного завершения.
    /// </summary>
    public static SlaeResult Solve(double[,] a, double[] b, SlaeMethod method)
    {
      return Solve(a, b, method, CancellationToken.None);
    }

    /// <summary>
    /// Решает систему с возможностью отмены длительного расчёта.
    /// Отмена поддерживается в базовом методе Крамера (перебор
    /// перестановок), который при больших N может считаться очень долго.
    /// </summary>
    public static SlaeResult Solve(
        double[,] a, double[] b, SlaeMethod method,
        CancellationToken cancellationToken)
    {
      var watch = Stopwatch.StartNew();
      var result = new SlaeResult { Method = method };

      try
      {
        cancellationToken.ThrowIfCancellationRequested();
        ValidateSystem(a, b);
        int n = a.GetLength(0);
        result.Size = n;

        // Строковое масштабирование: каждая строка A нормируется на
        // максимум по модулю, та же величина применяется к B. После этого
        // все коэффициенты A по модулю не превосходят 1, а порог
        // вырожденности не зависит от масштаба отдельных уравнений.
        double[,] scaledA;
        double[] rhs;
        double[] rowScales;
        string normalizeError;
        if (!NormalizeSystem(a, b, out scaledA, out rhs, out rowScales,
                out normalizeError))
        {
          return Fail(result, normalizeError, 0);
        }

        double[] x;
        double detScaled;
        int iterations;
        string error;

        switch (method)
        {
          case SlaeMethod.Gauss:
            if (!SolveGauss(scaledA, rhs, out x, out detScaled,
                    out iterations, out error))
              return Fail(result, error, 0);
            break;

          case SlaeMethod.GaussJordan:
            if (!SolveGaussJordan(scaledA, rhs, out x, out detScaled,
                    out iterations, out error))
              return Fail(result, error, 0);
            break;

          case SlaeMethod.Cramer:
            if (!SolveCramer(scaledA, rhs, cancellationToken,
                    out x, out detScaled, out iterations, out error))
              return Fail(result, error, 0);
            break;

          default:
            return Fail(result, "Неизвестный метод решения СЛАУ.", 0);
        }

        // Проверка конечности решения.
        for (int i = 0; i < n; i++)
        {
          if (!IsFinite(x[i]))
          {
            return Fail(result,
                "В ходе вычислений получено переполнение (слишком большие " +
                "коэффициенты или близкая к вырожденной матрица).", 0);
          }
        }

        result.Determinant = ScaleDeterminant(detScaled, rowScales);
        result.Solution = x;
        result.Iterations = iterations;

        double[] residuals;
        double residualNorm;
        ComputeResiduals(a, b, x, out residuals, out residualNorm);
        result.Residuals = residuals;
        result.ResidualNorm = residualNorm;
        result.Success = true;
        result.ErrorMessage = null;
      }
      catch (OperationCanceledException)
      {
        // Отмена — не ошибка входных данных: пробрасываем наверх,
        // чтобы интерфейс показал «Расчёт отменён».
        throw;
      }
      catch (Exception ex)
      {
        result.Success = false;
        result.ErrorMessage = ex.Message;
        result.Solution = null;
        result.Residuals = null;
      }
      finally
      {
        watch.Stop();
        result.ElapsedMs = watch.Elapsed.TotalMilliseconds;
      }

      return result;
    }

    /// <summary>
    /// Проверяет, является ли матрица невырожденной (после строковой
    /// нормировки). Используется при генерации случайных систем.
    /// </summary>
    public static bool IsNonsingular(double[,] a)
    {
      if (a == null || a.GetLength(0) != a.GetLength(1))
        return false;

      int n = a.GetLength(0);
      if (n < MinSize || n > MaxSize)
        return false;

      var normalized = new double[n, n];
      for (int i = 0; i < n; i++)
      {
        double rowScale = 0;
        for (int j = 0; j < n; j++)
        {
          if (!IsFinite(a[i, j]))
            return false;
          double abs = Math.Abs(a[i, j]);
          if (abs > rowScale)
            rowScale = abs;
        }

        if (rowScale <= 0)
          return false;

        for (int j = 0; j < n; j++)
          normalized[i, j] = a[i, j] / rowScale;
      }

      double det;
      return TryDeterminant(normalized, out det) && det != 0;
    }

    /// <summary>
    /// Вычисляет определитель матрицы (с предварительной строковой
    /// нормировкой и выбором главного элемента).
    /// Для вырожденной матрицы возвращает false и det = 0.
    /// </summary>
    public static bool TryComputeDeterminant(double[,] matrix, out double determinant)
    {
      determinant = 0;
      if (matrix == null || matrix.GetLength(0) != matrix.GetLength(1))
        return false;

      int n = matrix.GetLength(0);
      if (n <= 0)
        return false;

      var normalized = new double[n, n];
      var rowScales = new double[n];

      for (int i = 0; i < n; i++)
      {
        double rowScale = 0;
        for (int j = 0; j < n; j++)
        {
          if (!IsFinite(matrix[i, j]))
            return false;
          double abs = Math.Abs(matrix[i, j]);
          if (abs > rowScale)
            rowScale = abs;
        }

        if (rowScale <= 0)
          return false;

        rowScales[i] = rowScale;
        for (int j = 0; j < n; j++)
          normalized[i, j] = matrix[i, j] / rowScale;
      }

      double detScaled;
      if (!TryDeterminant(normalized, out detScaled) || detScaled == 0)
        return false;

      determinant = ScaleDeterminant(detScaled, rowScales);
      return true;
    }

    // ================== Методы решения ==================

    /// <summary>
    /// Метод Гаусса: прямой ход с выбором главного элемента по столбцу,
    /// затем обратная подстановка.
    /// </summary>
    private static bool SolveGauss(
        double[,] a, double[] rhs, out double[] x,
        out double det, out int iterations, out string error)
    {
      int n = a.GetLength(0);
      var m = (double[,])a.Clone();
      var y = (double[])rhs.Clone();

      x = null;
      det = 1.0;
      iterations = 0;
      error = null;

      for (int k = 0; k < n; k++)
      {
        int pivotRow = k;
        double best = Math.Abs(m[k, k]);
        for (int i = k + 1; i < n; i++)
        {
          double abs = Math.Abs(m[i, k]);
          if (abs > best)
          {
            best = abs;
            pivotRow = i;
          }
        }

        if (best <= PivotTolerance)
        {
          det = 0;
          error = string.Format(CultureInfo.InvariantCulture,
              "Матрица A вырождена: на шаге {0} ведущий элемент " +
              "по модулю не превосходит {1:E1}.", k + 1, PivotTolerance);
          return false;
        }

        if (pivotRow != k)
        {
          SwapRows(m, k, pivotRow);
          double temp = y[k];
          y[k] = y[pivotRow];
          y[pivotRow] = temp;
          det = -det;
        }

        double pivot = m[k, k];
        det *= pivot;

        for (int i = k + 1; i < n; i++)
        {
          double factor = m[i, k] / pivot;
          if (factor == 0)
          {
            m[i, k] = 0;
            continue;
          }

          m[i, k] = 0;
          for (int j = k + 1; j < n; j++)
            m[i, j] -= factor * m[k, j];
          y[i] -= factor * y[k];

          if (!RowIsFinite(m, i, k + 1, n) || !IsFinite(y[i]))
          {
            det = 0;
            error = "В ходе исключения получено переполнение.";
            return false;
          }
        }

        iterations++;
      }

      x = new double[n];
      for (int i = n - 1; i >= 0; i--)
      {
        double sum = y[i];
        for (int j = i + 1; j < n; j++)
          sum -= m[i, j] * x[j];

        x[i] = sum / m[i, i];
        if (!IsFinite(x[i]))
        {
          x = null;
          det = 0;
          error = "При обратной подстановке получено переполнение.";
          return false;
        }
      }

      return true;
    }

    /// <summary>
    /// Метод Жордана — Гаусса: приведение расширенной матрицы к единичной.
    /// </summary>
    private static bool SolveGaussJordan(
        double[,] a, double[] rhs, out double[] x,
        out double det, out int iterations, out string error)
    {
      int n = a.GetLength(0);
      var m = (double[,])a.Clone();
      var y = (double[])rhs.Clone();

      x = null;
      det = 1.0;
      iterations = 0;
      error = null;

      for (int k = 0; k < n; k++)
      {
        int pivotRow = k;
        double best = Math.Abs(m[k, k]);
        for (int i = k + 1; i < n; i++)
        {
          double abs = Math.Abs(m[i, k]);
          if (abs > best)
          {
            best = abs;
            pivotRow = i;
          }
        }

        if (best <= PivotTolerance)
        {
          det = 0;
          error = string.Format(CultureInfo.InvariantCulture,
              "Матрица A вырождена: на шаге {0} ведущий элемент " +
              "по модулю не превосходит {1:E1}.", k + 1, PivotTolerance);
          return false;
        }

        if (pivotRow != k)
        {
          SwapRows(m, k, pivotRow);
          double temp = y[k];
          y[k] = y[pivotRow];
          y[pivotRow] = temp;
          det = -det;
        }

        double pivot = m[k, k];
        det *= pivot;

        for (int j = k; j < n; j++)
          m[k, j] /= pivot;
        y[k] /= pivot;

        for (int i = 0; i < n; i++)
        {
          if (i == k)
            continue;

          double factor = m[i, k];
          if (factor == 0)
            continue;

          m[i, k] = 0;
          for (int j = k + 1; j < n; j++)
            m[i, j] -= factor * m[k, j];
          y[i] -= factor * y[k];

          if (!RowIsFinite(m, i, k + 1, n) || !IsFinite(y[i]))
          {
            det = 0;
            error = "В ходе исключения получено переполнение.";
            return false;
          }
        }

        iterations++;
      }

      x = (double[])y.Clone();
      return true;
    }

    /// <summary>
    /// Метод Крамера в базовом (учебном) виде:
    /// x_i = det(A_i) / det(A), где каждый из N+1 определителей
    /// вычисляется по определению — суммой произведений по всем N!
    /// перестановкам столбцов. Сложность растёт факториально
    /// (O(N!·N) на один определитель), поэтому при больших N метод
    /// считается очень долго; расчёт можно отменить через токен.
    /// </summary>
    private static bool SolveCramer(
        double[,] a, double[] rhs, CancellationToken cancellationToken,
        out double[] x, out double det, out int iterations, out string error)
    {
      int n = a.GetLength(0);
      x = null;
      det = 0;
      iterations = 0;
      error = null;

      cancellationToken.ThrowIfCancellationRequested();

      double detA;
      double detAError;
      string determinantError;
      if (!TryBasicDeterminant(
          a, cancellationToken, out detA, out detAError, out determinantError))
      {
        error = determinantError;
        return false;
      }

      iterations = n + 1;

      // Оцениваем погрешность базового суммирования по сумме модулей
      // реально учтённых слагаемых (а не по худшей оценке N!): если
      // |det(A)| не превосходит этой погрешности, знак и величина
      // определителя недостоверны. Уточняем вырожденность методом Гаусса
      // только для классификации причины отказа.
      if (Math.Abs(detA) <= detAError)
      {
        double reliableDet;
        bool nonsingular = TryDeterminant(a, out reliableDet);
        if (!nonsingular)
        {
          error = "Матрица A вырождена: определитель равен нулю " +
              "(в пределах погрешности базового вычисления определителя).";
          return false;
        }

        error = "Матрица A близка к вырожденной: базовый метод Крамера " +
            "не может надёжно вычислить определитель (|det(A)| слишком мал).";
        return false;
      }

      det = detA;

      // Масштаб правой части не влияет на отношения определителей, но
      // после нормировки на максимум |rhs| заменённые матрицы имеют
      // элементы порядка 1 — это нужно для оценки погрешности и порога
      // вырожденности даже при очень малом или очень большом векторе B.
      double rhsScale = 0;
      for (int i = 0; i < n; i++)
      {
        double abs = Math.Abs(rhs[i]);
        if (abs > rhsScale)
          rhsScale = abs;
      }

      x = new double[n];
      if (rhsScale == 0)
        return true; // B = 0, решение X = 0

      var scaledRhs = new double[n];
      for (int i = 0; i < n; i++)
        scaledRhs[i] = rhs[i] / rhsScale;

      var replaced = new double[n, n];

      for (int col = 0; col < n; col++)
      {
        cancellationToken.ThrowIfCancellationRequested();

        Array.Copy(a, replaced, a.Length);
        for (int i = 0; i < n; i++)
          replaced[i, col] = scaledRhs[i];

        double detCol;
        double detColError;
        string colError;
        if (!TryBasicDeterminant(
            replaced, cancellationToken, out detCol, out detColError,
            out colError))
        {
          x = null;
          det = 0;
          error = "При вычислении определителя A_" + (col + 1) +
              ": " + colError;
          return false;
        }

        // Заменённая матрица может быть вырожденной и при невырожденной A:
        // тогда по формуле Крамера x_i = 0. Из-за округлений базовое
        // суммирование даёт вместо нуля малый остаток, поэтому при
        // недостоверном значении уточняем вырожденность заменённой
        // матрицы методом Гаусса.
        if (Math.Abs(detCol) <= detColError)
        {
          double reliableCol;
          bool replacedNonsingular =
              TryDeterminant(replaced, out reliableCol);
          if (!replacedNonsingular)
            detCol = 0;
        }

        if (detCol == 0)
        {
          x[col] = 0;
          continue;
        }

        double value = detCol / detA * rhsScale;
        if (!IsFinite(value))
        {
          x = null;
          det = 0;
          error = "При вычислении по формулам Крамера получено переполнение.";
          return false;
        }

        x[col] = value;
      }

      return true;
    }

    /// <summary>
    /// Базовый определитель по определению: сумма N! произведений
    /// элементов матрицы с учётом знака перестановки (формула Лейбница).
    /// Суммирование компенсационное (Кэхэна); errorBound — оценка
    /// абсолютной погрешности результата.
    /// </summary>
    private static bool TryBasicDeterminant(
        double[,] matrix, CancellationToken cancellationToken,
        out double determinant, out double errorBound, out string error)
    {
      int n = matrix.GetLength(0);
      determinant = 0;
      errorBound = 0;
      error = null;

      if (n <= 0)
      {
        error = "Определитель пустой матрицы не определён.";
        return false;
      }

      if (n == 1)
      {
        double single = matrix[0, 0];
        if (!IsFinite(single))
        {
          error = "Определитель содержит нечисловое значение.";
          return false;
        }

        determinant = single;
        errorBound = 0;
        return true;
      }

      var permutation = new int[n];
      var used = new bool[n];
      double sum = 0;
      double compensation = 0;
      double magnitudeSum = 0;
      double magnitudeCompensation = 0;
      long visited = 0;

      AccumulatePermutations(
          matrix, n, 0, permutation, used, 1, cancellationToken,
          ref visited, ref sum, ref compensation,
          ref magnitudeSum, ref magnitudeCompensation);

      if (!IsFinite(sum) || !IsFinite(magnitudeSum))
      {
        error = "При вычислении определителя по определению " +
            "получено переполнение.";
        return false;
      }

      determinant = sum;

      // 64·eps покрывает округление при перемножении до N ≤ 50
      // элементов (N·eps) и компенсационном суммировании (ещё несколько eps).
      errorBound = 64.0 * 2.220446049250313e-16 * magnitudeSum;
      if (!IsFinite(errorBound))
        errorBound = double.MaxValue;
      return true;
    }

    /// <summary>
    /// Рекурсивный перебор перестановок столбцов. sign — знак текущей
    /// перестановки (+1 или -1). Кроме суммы со знаком накапливается
    /// сумма модулей слагаемых — по ней оценивается погрешность.
    /// </summary>
    private static void AccumulatePermutations(
        double[,] matrix, int n, int row, int[] permutation, bool[] used,
        int sign, CancellationToken cancellationToken,
        ref long visited, ref double sum, ref double compensation,
        ref double magnitudeSum, ref double magnitudeCompensation)
    {
      if (row == n)
      {
        double product = 1.0;
        for (int i = 0; i < n; i++)
          product *= matrix[i, permutation[i]];

        double term = sign * product;
        if (term != 0)
        {
          double y = term - compensation;
          double t = sum + y;
          compensation = (t - sum) - y;
          sum = t;

          double abs = Math.Abs(term);
          double yAbs = abs - magnitudeCompensation;
          double tAbs = magnitudeSum + yAbs;
          magnitudeCompensation = (tAbs - magnitudeSum) - yAbs;
          magnitudeSum = tAbs;
        }

        visited++;
        if ((visited & 0x3FF) == 0)
          cancellationToken.ThrowIfCancellationRequested();
        return;
      }

      for (int col = 0; col < n; col++)
      {
        if (used[col])
          continue;

        used[col] = true;
        permutation[row] = col;

        // Число ещё не использованных столбцов левее col — это число
        // инверсий, которое добавляет выбор col в перестановку.
        int inversions = 0;
        for (int c = 0; c < col; c++)
        {
          if (!used[c])
            inversions++;
        }

        int nextSign = ((inversions & 1) == 0) ? sign : -sign;
        AccumulatePermutations(
            matrix, n, row + 1, permutation, used, nextSign,
            cancellationToken, ref visited, ref sum, ref compensation,
            ref magnitudeSum, ref magnitudeCompensation);

        used[col] = false;
      }
    }

    // ================== Определители и вспомогательные операции ==================

    /// <summary>
    /// Определитель матрицы, строки которой уже отнормированы,
    /// с частичным выбором главного элемента. Возвращает false, если
    /// матрица вырождена (в пределах допуска).
    /// </summary>
    private static bool TryDeterminant(double[,] matrix, out double determinant)
    {
      int n = matrix.GetLength(0);
      var m = (double[,])matrix.Clone();
      double result = 1.0;

      for (int k = 0; k < n; k++)
      {
        int pivotRow = k;
        double best = Math.Abs(m[k, k]);
        for (int i = k + 1; i < n; i++)
        {
          double abs = Math.Abs(m[i, k]);
          if (abs > best)
          {
            best = abs;
            pivotRow = i;
          }
        }

        if (best <= PivotTolerance)
        {
          determinant = 0;
          return false;
        }

        if (pivotRow != k)
        {
          SwapRows(m, k, pivotRow);
          result = -result;
        }

        double pivot = m[k, k];
        result *= pivot;

        for (int i = k + 1; i < n; i++)
        {
          double factor = m[i, k] / pivot;
          if (factor == 0)
            continue;

          m[i, k] = 0;
          for (int j = k + 1; j < n; j++)
            m[i, j] -= factor * m[k, j];
        }

        if (!IsFinite(result))
        {
          determinant = 0;
          return false;
        }
      }

      determinant = result;
      return true;
    }

    /// <summary>
    /// Нормирует каждую строку A на максимум по модулю и так же
    /// масштабирует правую часть. Нулевая строка означает вырожденность.
    /// </summary>
    private static bool NormalizeSystem(
        double[,] a, double[] b,
        out double[,] scaledA, out double[] rhs, out double[] rowScales,
        out string error)
    {
      int n = a.GetLength(0);
      scaledA = new double[n, n];
      rhs = new double[n];
      rowScales = new double[n];
      error = null;

      for (int i = 0; i < n; i++)
      {
        double rowScale = 0;
        for (int j = 0; j < n; j++)
        {
          double abs = Math.Abs(a[i, j]);
          if (abs > rowScale)
            rowScale = abs;
        }

        rowScales[i] = rowScale;
        if (rowScale <= 0)
        {
          error = string.Format(CultureInfo.InvariantCulture,
              "Матрица A вырождена: строка {0} состоит из нулей.", i + 1);
          return false;
        }

        for (int j = 0; j < n; j++)
          scaledA[i, j] = a[i, j] / rowScale;

        double value = -b[i] / rowScale;
        if (!IsFinite(value))
        {
          error = string.Format(CultureInfo.InvariantCulture,
              "Строка {0}: вектор B не согласован по масштабу с " +
              "коэффициентами A (переполнение).", i + 1);
          return false;
        }

        rhs[i] = value;
      }

      return true;
    }

    /// <summary>
    /// Переводит определитель нормированной матрицы в определитель
    /// исходной: det(A) = det(A_norm) · ∏ rowScales[i].
    /// Логарифмическое вычисление защищает от переполнения и потери
    /// порядка при промежуточном умножении.
    /// </summary>
    private static double ScaleDeterminant(double detNormalized, double[] rowScales)
    {
      if (detNormalized == 0 || double.IsNaN(detNormalized) ||
          double.IsInfinity(detNormalized))
        return 0;

      double sign = detNormalized < 0 ? -1.0 : 1.0;
      double logAbs = Math.Log10(Math.Abs(detNormalized));
      for (int i = 0; i < rowScales.Length; i++)
      {
        if (rowScales[i] <= 0 || !IsFinite(rowScales[i]))
          return 0;
        logAbs += Math.Log10(rowScales[i]);
      }

      // Границы представимых значений double.
      if (logAbs > 308.25471555991675)
        return sign > 0 ? double.PositiveInfinity : double.NegativeInfinity;
      if (logAbs < -323.3062153431158)
        return sign * 0.0;

      double magnitude = Math.Pow(10.0, logAbs);
      if (!IsFinite(magnitude) || magnitude == 0)
        return sign * 0.0;

      return sign * magnitude;
    }

    private static void SwapRows(double[,] matrix, int first, int second)
    {
      int cols = matrix.GetLength(1);
      for (int j = 0; j < cols; j++)
      {
        double temp = matrix[first, j];
        matrix[first, j] = matrix[second, j];
        matrix[second, j] = temp;
      }
    }

    private static void ComputeResiduals(
        double[,] a, double[] b, double[] x,
        out double[] residuals, out double norm)
    {
      int n = a.GetLength(0);
      residuals = new double[n];
      norm = 0;

      for (int i = 0; i < n; i++)
      {
        double value = b[i];
        for (int j = 0; j < n; j++)
          value += a[i, j] * x[j];

        if (!IsFinite(value))
        {
          // Для очень больших коэффициентов прямое вычисление может
          // переполниться; тогда оцениваем невязку в масштабе строки.
          double rowScale = Math.Max(1.0, Math.Abs(b[i]));
          for (int j = 0; j < n; j++)
            rowScale = Math.Max(rowScale, Math.Abs(a[i, j]));

          double scaled = b[i] / rowScale;
          for (int j = 0; j < n; j++)
            scaled += (a[i, j] / rowScale) * x[j];

          if (IsFinite(scaled))
            value = scaled * rowScale;
          else
            value = scaled;
          if (!IsFinite(value))
            value = scaled;
        }

        residuals[i] = value;
        double abs = Math.Abs(value);
        if (abs > norm)
          norm = abs;
      }
    }

    private static SlaeResult Fail(SlaeResult result, string message, double det)
    {
      result.Success = false;
      result.ErrorMessage = message;
      result.Determinant = det;
      result.Solution = null;
      result.Residuals = null;
      return result;
    }

    private static bool RowIsFinite(double[,] m, int row, int fromCol, int toCol)
    {
      for (int j = fromCol; j < toCol; j++)
      {
        if (!IsFinite(m[row, j]))
          return false;
      }

      return true;
    }

    private static bool IsFinite(double value)
    {
      return !double.IsNaN(value) && !double.IsInfinity(value);
    }
  }
}
