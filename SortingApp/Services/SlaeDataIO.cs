using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using OfficeOpenXml;
using OfficeOpenXml.Style;

namespace SortingApp.Services
{
  /// <summary>
  /// Загруженная система A·X + B = 0.
  /// </summary>
  public class SlaeSystemData
  {
    public double[,] A { get; set; }
    public double[] B { get; set; }
    public string Source { get; set; }

    public int N
    {
      get { return A == null ? 0 : A.GetLength(0); }
    }
  }

  /// <summary>
  /// Загрузка и экспорт данных для задачи решения СЛАУ.
  /// Формат таблицы: N строк, в каждой N коэффициентов матрицы A
  /// и коэффициент вектора B; допускается дополнительный столбец X.
  /// Заголовки и поясняющие строки над таблицей пропускаются.
  /// </summary>
  public static class SlaeDataIO
  {
    // ================== Загрузка ==================

    /// <summary>
    /// Загружает систему из файла Excel (.xlsx/.xlsm) или CSV.
    /// </summary>
    public static SlaeSystemData LoadFromFile(string filePath)
    {
      if (string.IsNullOrWhiteSpace(filePath))
        throw new ArgumentException("Путь к файлу не задан.");
      if (!File.Exists(filePath))
        throw new FileNotFoundException("Файл не найден.", filePath);

      string extension = Path.GetExtension(filePath).ToLowerInvariant();
      string source = "Файл: " + Path.GetFileName(filePath);

      if (extension == ".csv" || extension == ".txt")
      {
        string text = File.ReadAllText(filePath);
        List<string[]> rows = ParseDelimited(text);
        return BuildSystem(rows, source);
      }

      if (extension != ".xlsx" && extension != ".xlsm")
      {
        throw new NotSupportedException(
            "Поддерживаются файлы .xlsx, .xlsm и .csv. " +
            "Старый формат .xls сохраните в Excel как .xlsx или .csv.");
      }

      using (var package = new ExcelPackage(new FileInfo(filePath)))
      {
        if (package.Workbook.Worksheets.Count == 0)
          throw new InvalidDataException("В книге Excel нет листов.");

        ExcelWorksheet worksheet = package.Workbook.Worksheets[1];
        if (worksheet == null || worksheet.Dimension == null)
          throw new InvalidDataException("Первый лист Excel пуст.");

        int lastRow = worksheet.Dimension.End.Row;
        int lastCol = worksheet.Dimension.End.Column;
        var rows = new List<string[]>();

        for (int r = 1; r <= lastRow; r++)
        {
          var cells = new string[lastCol];
          bool any = false;

          for (int c = 1; c <= lastCol; c++)
          {
            string text = CellToString(worksheet.Cells[r, c].Value);
            cells[c - 1] = text;
            if (text.Length > 0)
              any = true;
          }

          if (any)
            rows.Add(cells);
        }

        return BuildSystem(rows, source);
      }
    }

    /// <summary>
    /// Загружает систему из публичной Google-таблицы (CSV-экспорт первого листа).
    /// </summary>
    public static async Task<SlaeSystemData> LoadFromGoogleAsync(string urlOrId)
    {
      string url = GoogleSheetsLoader.NormalizeUrl(urlOrId);

      using (var client = new HttpClient())
      {
        client.Timeout = TimeSpan.FromSeconds(20);
        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "SortingApp/1.0 (WinForms Slae)");

        HttpResponseMessage response;
        try
        {
          response = await client.GetAsync(url);
        }
        catch (TaskCanceledException ex)
        {
          throw new TimeoutException(
              "Превышено время ожидания ответа от Google. Проверьте интернет.",
              ex);
        }
        catch (HttpRequestException ex)
        {
          throw new InvalidOperationException(
              "Не удалось подключиться к Google: " + ex.Message, ex);
        }

        using (response)
        {
          if (!response.IsSuccessStatusCode)
          {
            throw new InvalidOperationException(
                string.Format(CultureInfo.InvariantCulture,
                    "Сервер Google вернул HTTP {0} ({1}).",
                    (int)response.StatusCode, response.ReasonPhrase));
          }

          string text = await response.Content.ReadAsStringAsync();
          if (string.IsNullOrWhiteSpace(text))
            throw new InvalidOperationException("Google вернул пустой ответ.");

          string start = text.TrimStart();
          if (start.StartsWith("<!DOCTYPE", StringComparison.OrdinalIgnoreCase) ||
              start.StartsWith("<html", StringComparison.OrdinalIgnoreCase))
          {
            throw new InvalidOperationException(
                "Вместо CSV получена HTML-страница. " +
                "Убедитесь, что таблица опубликована и доступна по ссылке.");
          }

          List<string[]> rows = ParseDelimited(text);
          return BuildSystem(rows, "Google Таблица");
        }
      }
    }

    /// <summary>
    /// Преобразует строки таблицы в систему. Первая часть таблицы может
    /// содержать заголовки (строки без чисел); данные — N строк по N+1
    /// или N+2 столбца (A, B и необязательный X).
    /// </summary>
    public static SlaeSystemData BuildSystem(
        IList<string[]> rawRows, string source)
    {
      if (rawRows == null)
        throw new ArgumentNullException(nameof(rawRows));

      var dataRows = new List<double[]>();
      bool dataStarted = false;

      for (int r = 0; r < rawRows.Count; r++)
      {
        string[] raw = rawRows[r];
        if (raw == null)
          continue;

        var cells = new List<string>();
        foreach (string cell in raw)
          cells.Add(cell == null ? string.Empty : cell.Trim());

        while (cells.Count > 0 && cells[cells.Count - 1].Length == 0)
          cells.RemoveAt(cells.Count - 1);

        if (cells.Count == 0)
        {
          if (dataStarted)
            break; // пустая строка завершает таблицу
          continue;
        }

        var values = new double[cells.Count];
        int numericCount = 0;
        for (int c = 0; c < cells.Count; c++)
        {
          double value;
          if (TryParseDouble(cells[c], out value))
          {
            values[c] = value;
            numericCount++;
          }
        }

        if (!dataStarted)
        {
          if (numericCount == 0)
            continue; // заголовок или поясняющая строка над таблицей

          if (numericCount != cells.Count)
          {
            int badColumn = 0;
            for (int c = 0; c < cells.Count; c++)
            {
              double tmp;
              if (!TryParseDouble(cells[c], out tmp))
              {
                badColumn = c;
                break;
              }
            }

            throw new FormatException(string.Format(CultureInfo.InvariantCulture,
                "Строка {0}, столбец {1}: значение «{2}» не является числом.",
                r + 1, badColumn + 1, cells[badColumn]));
          }

          dataStarted = true;
        }
        else
        {
          if (numericCount == 0)
            break; // поясняющий текст после таблицы

          if (numericCount != cells.Count)
          {
            int badColumn = 0;
            for (int c = 0; c < cells.Count; c++)
            {
              double tmp;
              if (!TryParseDouble(cells[c], out tmp))
              {
                badColumn = c;
                break;
              }
            }

            throw new FormatException(string.Format(CultureInfo.InvariantCulture,
                "Строка {0}, столбец {1}: значение «{2}» не является числом.",
                r + 1, badColumn + 1, cells[badColumn]));
          }
        }

        dataRows.Add(values);
      }

      if (dataRows.Count == 0)
      {
        throw new FormatException(
            "В таблице не найдено числовых данных.\n" +
            "Ожидается N строк: N коэффициентов A и коэффициент B.");
      }

      // Последовательная запись (один столбец или одна строка из N·(N+1)
      // чисел: сначала матрица A по строкам, затем вектор B).
      SlaeSystemData flattened;
      if (TryBuildFlattened(dataRows, source, out flattened))
        return flattened;

      // Если строки имеют разную длину, таблица могла быть обрезана
      // или содержать лишние пояснения — сообщаем об этом явно.
      int firstColumns = dataRows[0].Length;
      for (int i = 1; i < dataRows.Count; i++)
      {
        if (dataRows[i].Length != firstColumns)
        {
          throw new FormatException(string.Format(CultureInfo.InvariantCulture,
              "Строка {0}: ожидается {1} столбцов, получено {2}.",
              i + 1, firstColumns, dataRows[i].Length));
        }
      }

      int n = dataRows.Count;
      if (n < 2 || n > 50)
      {
        throw new FormatException(string.Format(CultureInfo.InvariantCulture,
            "Число строк с коэффициентами равно {0}. " +
            "Размерность N должна быть от 2 до 50.", n));
      }

      int columns = firstColumns;
      if (columns != n + 1 && columns != n + 2)
      {
        throw new FormatException(string.Format(CultureInfo.InvariantCulture,
            "Получено строк: {0}, столбцов: {1}. Ожидается N строк и " +
            "N+1 столбец (N коэффициентов A и столбец B); допускается " +
            "ещё один столбец X.",
            n, columns));
      }

      var a = new double[n, n];
      var b = new double[n];
      for (int i = 0; i < n; i++)
      {
        for (int j = 0; j < n; j++)
          a[i, j] = dataRows[i][j];
        b[i] = dataRows[i][n];
      }

      return new SlaeSystemData
      {
        A = a,
        B = b,
        Source = source
      };
    }

    /// <summary>
    /// Разбирает последовательную запись системы: один столбец или одна
    /// строка из N·(N+1) чисел (сначала A по строкам, затем B).
    /// </summary>
    private static bool TryBuildFlattened(
        IList<double[]> dataRows, string source, out SlaeSystemData data)
    {
      data = null;

      bool singleColumn = dataRows.Count > 1;
      if (singleColumn)
      {
        for (int i = 0; i < dataRows.Count; i++)
        {
          if (dataRows[i].Length != 1)
          {
            singleColumn = false;
            break;
          }
        }
      }

      bool singleRow = dataRows.Count == 1 && dataRows[0].Length > 1;
      if (!singleColumn && !singleRow)
        return false;

      int total = 0;
      for (int i = 0; i < dataRows.Count; i++)
        total += dataRows[i].Length;

      int n = -1;
      for (int candidate = 2; candidate <= 50; candidate++)
      {
        if (candidate * (candidate + 1) == total)
        {
          n = candidate;
          break;
        }
      }

      if (n < 0)
        return false;

      var flat = new List<double>(total);
      for (int i = 0; i < dataRows.Count; i++)
        flat.AddRange(dataRows[i]);

      var a = new double[n, n];
      var b = new double[n];
      for (int i = 0; i < n; i++)
      {
        for (int j = 0; j < n; j++)
          a[i, j] = flat[i * n + j];
        b[i] = flat[n * n + i];
      }

      data = new SlaeSystemData
      {
        A = a,
        B = b,
        Source = source + " (последовательная запись)"
      };
      return true;
    }

    /// <summary>
    /// Разбор CSV/TSV с поддержкой кавычек и автоопределением разделителя.
    /// </summary>
    public static List<string[]> ParseDelimited(string text)
    {
      var rows = new List<string[]>();
      if (string.IsNullOrWhiteSpace(text))
        return rows;

      char delimiter = DetectDelimiter(text);
      var row = new List<string>();
      var field = new StringBuilder();
      bool inQuotes = false;

      for (int i = 0; i < text.Length; i++)
      {
        char c = text[i];

        if (inQuotes)
        {
          if (c == '"')
          {
            if (i + 1 < text.Length && text[i + 1] == '"')
            {
              field.Append('"');
              i++;
            }
            else
            {
              inQuotes = false;
            }
          }
          else
          {
            field.Append(c);
          }

          continue;
        }

        if (c == '"')
        {
          inQuotes = true;
        }
        else if (c == delimiter)
        {
          row.Add(field.ToString());
          field.Clear();
        }
        else if (c == '\r')
        {
          // игнорируем, перевод строки обрабатывается по \n
        }
        else if (c == '\n')
        {
          row.Add(field.ToString());
          field.Clear();
          rows.Add(row.ToArray());
          row.Clear();
        }
        else
        {
          field.Append(c);
        }
      }

      if (field.Length > 0 || row.Count > 0)
      {
        row.Add(field.ToString());
        rows.Add(row.ToArray());
      }

      return rows;
    }

    /// <summary>
    /// Определяет разделитель по согласованности числа столбцов в строках:
    /// выбирается символ, который чаще всего даёт одинаковое (больше одного)
    /// число полей. Это позволяет корректно разбирать CSV с десятичной
    /// запятой и разделителем «;».
    /// </summary>
    private static char DetectDelimiter(string text)
    {
      string[] lines = text.Split('\n');
      char[] candidates = { '\t', ';', ',' };
      char best = ',';
      int bestModeCount = 0;
      int bestModeFields = 1;

      foreach (char candidate in candidates)
      {
        var counts = new Dictionary<int, int>();
        int considered = 0;

        foreach (string raw in lines)
        {
          if (considered >= 300)
            break;

          string line = raw.TrimEnd('\r');
          if (line.Trim().Length == 0)
            continue;

          considered++;
          int fields = CountDelimitersOutsideQuotes(line, candidate) + 1;
          int count;
          counts.TryGetValue(fields, out count);
          counts[fields] = count + 1;
        }

        foreach (KeyValuePair<int, int> pair in counts)
        {
          if (pair.Key <= 1)
            continue;

          if (pair.Value > bestModeCount ||
              (pair.Value == bestModeCount && pair.Key > bestModeFields))
          {
            bestModeCount = pair.Value;
            bestModeFields = pair.Key;
            best = candidate;
          }
        }
      }

      return best;
    }

    private static int CountDelimitersOutsideQuotes(string line, char delimiter)
    {
      int count = 0;
      bool inQuotes = false;

      for (int i = 0; i < line.Length; i++)
      {
        char c = line[i];
        if (c == '"')
        {
          if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
            i++;
          else
            inQuotes = !inQuotes;
          continue;
        }

        if (!inQuotes && c == delimiter)
          count++;
      }

      return count;
    }

    private static string CellToString(object value)
    {
      if (value == null)
        return string.Empty;

      if (value is double)
      {
        double number = (double)value;
        if (double.IsNaN(number) || double.IsInfinity(number))
          return value.ToString();
        return number.ToString("G15", CultureInfo.InvariantCulture);
      }

      if (value is float || value is decimal ||
          value is int || value is long || value is short || value is byte)
      {
        return Convert.ToDouble(value, CultureInfo.InvariantCulture)
            .ToString("G15", CultureInfo.InvariantCulture);
      }

      return value.ToString().Trim();
    }

    private static bool TryParseDouble(string text, out double value)
    {
      value = 0;
      if (string.IsNullOrWhiteSpace(text))
        return false;

      string valueText = text.Trim().Replace(',', '.');
      if (!double.TryParse(valueText, NumberStyles.Float,
          CultureInfo.InvariantCulture, out value))
        return false;

      return !double.IsNaN(value) && !double.IsInfinity(value);
    }

    // ================== Экспорт ==================

    /// <summary>
    /// Экспортирует матрицу A, вектор B и найденный вектор X на новый лист
    /// Excel. Если файл существует, новый лист добавляется в его книгу;
    /// иначе создаётся новый файл. Возвращает имя добавленного листа.
    /// </summary>
    public static string ExportToExcel(
        string filePath, double[,] a, double[] b, double[] x,
        string methodName, double elapsedMs, double residualNorm)
    {
      if (string.IsNullOrWhiteSpace(filePath))
        throw new ArgumentException("Путь для сохранения не задан.");
      if (a == null || b == null || x == null)
        throw new ArgumentNullException("a");
      int n = a.GetLength(0);
      if (a.GetLength(1) != n || b.Length != n || x.Length != n)
        throw new ArgumentException("Размеры A, B и X несогласованы.");

      ExcelPackage package;
      bool existing = File.Exists(filePath);
      if (existing)
      {
        package = new ExcelPackage(new FileInfo(filePath));
      }
      else
      {
        package = new ExcelPackage();
      }

      using (package)
      {
        string sheetName = GetUniqueSheetName(package, "СЛАУ");
        ExcelWorksheet ws = package.Workbook.Worksheets.Add(sheetName);

        ws.Cells[1, 1].Value = "Решение СЛАУ A·X + B = 0";
        ws.Cells[1, 1].Style.Font.Bold = true;
        ws.Cells[1, 1].Style.Font.Size = 13;
        ws.Cells[1, 1].Style.Font.Color.SetColor(Color.FromArgb(0, 51, 102));

        ws.Cells[2, 1].Value = "Метод: " + methodName;
        ws.Cells[3, 1].Value = "Размерность N = " + n;
        ws.Cells[4, 1].Value = string.Format(CultureInfo.InvariantCulture,
            "Время счёта: {0:0.####} мс", elapsedMs);

        int headerRow = 6;
        int firstRow = headerRow + 1;

        for (int j = 0; j < n; j++)
          ws.Cells[headerRow, 1 + j].Value = "A" + (j + 1);
        ws.Cells[headerRow, n + 1].Value = "B";
        ws.Cells[headerRow, n + 2].Value = "X";

        using (ExcelRange header = ws.Cells[headerRow, 1, headerRow, n + 2])
        {
          header.Style.Font.Bold = true;
          header.Style.Fill.PatternType = ExcelFillStyle.Solid;
          header.Style.Fill.BackgroundColor.SetColor(
              Color.FromArgb(220, 232, 245));
          header.Style.Border.BorderAround(ExcelBorderStyle.Thin);
          header.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
        }

        for (int i = 0; i < n; i++)
        {
          int row = firstRow + i;
          for (int j = 0; j < n; j++)
            ws.Cells[row, 1 + j].Value = a[i, j];
          ws.Cells[row, n + 1].Value = b[i];
          ws.Cells[row, n + 2].Value = x[i];
        }

        using (ExcelRange table = ws.Cells[headerRow, 1, firstRow + n - 1, n + 2])
        {
          table.Style.Border.Top.Style = ExcelBorderStyle.Thin;
          table.Style.Border.Bottom.Style = ExcelBorderStyle.Thin;
          table.Style.Border.Left.Style = ExcelBorderStyle.Thin;
          table.Style.Border.Right.Style = ExcelBorderStyle.Thin;
          table.Style.Numberformat.Format = "0.##########";
          table.Style.HorizontalAlignment = ExcelHorizontalAlignment.Right;
        }

        int noteRow = firstRow + n + 1;
        ws.Cells[noteRow, 1].Value = "Контроль: max |A·X + B| = " +
            FormatValue(residualNorm);
        ws.Cells[noteRow, 1].Style.Font.Italic = true;
        ws.Cells[noteRow, 1].Style.Font.Color.SetColor(
            Color.FromArgb(100, 100, 110));

        ws.Cells[1, 1, noteRow, Math.Max(1, n + 2)].AutoFitColumns(8, 24);

        package.SaveAs(new FileInfo(filePath));
        return sheetName;
      }
    }

    /// <summary>
    /// Готовит таблицу A, B, X для вставки на новый лист Google Таблиц
    /// (разделитель — табуляция). Формат совместим с загрузкой из Google.
    /// </summary>
    public static string BuildGoogleTsv(
        double[,] a, double[] b, double[] x)
    {
      if (a == null || b == null || x == null)
        throw new ArgumentNullException("a");
      int n = a.GetLength(0);
      if (a.GetLength(1) != n || b.Length != n || x.Length != n)
        throw new ArgumentException("Размеры A, B и X несогласованы.");

      var builder = new StringBuilder();

      for (int j = 0; j < n; j++)
      {
        if (j > 0) builder.Append('\t');
        builder.Append("A").Append(j + 1);
      }
      builder.Append("\tB");
      builder.Append("\tX");
      builder.Append("\r\n");

      for (int i = 0; i < n; i++)
      {
        for (int j = 0; j < n; j++)
        {
          if (j > 0) builder.Append('\t');
          builder.Append(a[i, j].ToString("G15", CultureInfo.InvariantCulture));
        }
        builder.Append('\t');
        builder.Append(b[i].ToString("G15", CultureInfo.InvariantCulture));
        builder.Append('\t');
        builder.Append(x[i].ToString("G15", CultureInfo.InvariantCulture));
        builder.Append("\r\n");
      }

      return builder.ToString();
    }

    private static string GetUniqueSheetName(ExcelPackage package, string baseName)
    {
      string candidate = baseName;
      int suffix = 1;

      while (SheetExists(package, candidate))
      {
        suffix++;
        candidate = baseName + " " + suffix;
      }

      return candidate;
    }

    private static bool SheetExists(ExcelPackage package, string name)
    {
      foreach (ExcelWorksheet sheet in package.Workbook.Worksheets)
      {
        if (string.Equals(sheet.Name, name, StringComparison.OrdinalIgnoreCase))
          return true;
      }

      return false;
    }

    private static string FormatValue(double value)
    {
      if (double.IsNaN(value) || double.IsInfinity(value))
        return "—";
      return value.ToString("G10", CultureInfo.InvariantCulture);
    }
  }
}
