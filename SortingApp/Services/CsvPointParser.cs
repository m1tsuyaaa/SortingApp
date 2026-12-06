using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using SortingApp.Models;

namespace SortingApp.Services
{
  /// <summary>
  /// Разбор CSV-текста в пары точек (x, y).
  /// Поддерживает запятую, точку с запятой и табуляцию,
  /// кавычки, заголовки и десятичную запятую.
  /// </summary>
  public static class CsvPointParser
  {
    public static PointLoadResult Parse(string text, string source)
    {
      var result = new PointLoadResult { Source = source };
      if (string.IsNullOrWhiteSpace(text))
        return result;

      char delimiter = DetectDelimiter(text);
      List<List<string>> rows = ParseRows(text, delimiter);

      bool firstMeaningfulRow = true;

      foreach (List<string> row in rows)
      {
        bool allEmpty = true;
        foreach (string cell in row)
        {
          if (!string.IsNullOrWhiteSpace(cell))
          {
            allEmpty = false;
            break;
          }
        }
        if (allEmpty)
          continue;

        if (row.Count < 2)
        {
          result.SkippedRows++;
          firstMeaningfulRow = false;
          continue;
        }

        string xText = row[0].Trim();
        string yText = row[1].Trim();

        double x, y;
        bool xOk = TryParseNumber(xText, out x);
        bool yOk = TryParseNumber(yText, out y);

        if (!xOk || !yOk)
        {
          // Первая строка с двумя нечисловыми значениями — скорее всего заголовок.
          if (firstMeaningfulRow && !xOk && !yOk)
          {
            firstMeaningfulRow = false;
            continue;
          }

          result.SkippedRows++;
          firstMeaningfulRow = false;
          continue;
        }

        result.Points.Add(new Point2D(x, y));
        firstMeaningfulRow = false;
      }

      return result;
    }

    public static bool TryParseNumber(string text, out double value)
    {
      value = 0;
      if (string.IsNullOrWhiteSpace(text))
        return false;

      string s = text.Trim()
          .Replace("\u00A0", string.Empty)
          .Replace(" ", string.Empty);

      if (s.StartsWith("\"") && s.EndsWith("\"") && s.Length >= 2)
        s = s.Substring(1, s.Length - 2);

      if (s.Length == 0)
        return false;

      int lastComma = s.LastIndexOf(',');
      int lastDot = s.LastIndexOf('.');

      if (lastComma >= 0 && lastDot >= 0)
      {
        // Десятичный разделитель — тот, который стоит правее.
        if (lastComma > lastDot)
          s = s.Replace(".", string.Empty).Replace(',', '.');
        else
          s = s.Replace(",", string.Empty);
      }
      else if (lastComma >= 0)
      {
        s = s.Replace(',', '.');
      }

      if (!double.TryParse(
          s, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
        return false;

      return !double.IsNaN(value) && !double.IsInfinity(value);
    }

    private static char DetectDelimiter(string text)
    {
      int commas = 0, semicolons = 0, tabs = 0;
      bool inQuotes = false;

      for (int i = 0; i < text.Length; i++)
      {
        char c = text[i];

        if (c == '"')
        {
          inQuotes = !inQuotes;
          continue;
        }

        if (inQuotes)
          continue;

        if (c == ',') commas++;
        else if (c == ';') semicolons++;
        else if (c == '\t') tabs++;

        if (c == '\r' || c == '\n')
          break;
      }

      if (tabs >= commas && tabs >= semicolons && tabs > 0)
        return '\t';
      if (semicolons > commas)
        return ';';
      return ',';
    }

    private static List<List<string>> ParseRows(string text, char delimiter)
    {
      var rows = new List<List<string>>();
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
          continue;
        }

        if (c == delimiter)
        {
          row.Add(field.ToString());
          field.Clear();
          continue;
        }

        if (c == '\r' || c == '\n')
        {
          if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
            i++;

          row.Add(field.ToString());
          field.Clear();
          rows.Add(row);
          row = new List<string>();
          continue;
        }

        field.Append(c);
      }

      if (field.Length > 0 || row.Count > 0)
      {
        row.Add(field.ToString());
        rows.Add(row);
      }

      return rows;
    }
  }
}
