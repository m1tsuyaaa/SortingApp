using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using OfficeOpenXml;
using SortingApp.Models;

namespace SortingApp.Services
{
  public static class ExcelLoader
  {
    public static List<double> Load(string filePath)
    {
      var result = new List<double>();

      var fileInfo = new FileInfo(filePath);
      using (var package = new ExcelPackage(fileInfo))
      {
        if (package.Workbook.Worksheets.Count == 0)
          return result;

        var worksheet = package.Workbook.Worksheets[1];
        if (worksheet?.Dimension == null)
          return result;

        int rows = worksheet.Dimension.End.Row;
        int cols = worksheet.Dimension.End.Column;

        for (int r = 1; r <= rows; r++)
        {
          for (int c = 1; c <= cols; c++)
          {
            var cell = worksheet.Cells[r, c].Value;

            // Пустая ячейка → просто пропускаем
            if (cell == null) continue;

            string text = cell.ToString().Trim();
            if (string.IsNullOrWhiteSpace(text)) continue;

            // Парсим число (поддерживаем и . и ,)
            if (double.TryParse(
                text.Replace(',', '.'),
                NumberStyles.Any,
                CultureInfo.InvariantCulture,
                out double val))
            {
              result.Add(val);
            }
            // Если не число — просто игнорируем
          }
        }
      }

      return result;
    }

    /// <summary>
    /// Загружает точки из Excel (.xlsx) или CSV.
    /// Ожидается два первых столбца: x и y. Заголовок допускается.
    /// </summary>
    public static PointLoadResult LoadPoints(string filePath)
    {
      if (string.IsNullOrWhiteSpace(filePath))
        throw new ArgumentException("Путь к файлу не задан.");

      if (!File.Exists(filePath))
        throw new FileNotFoundException("Файл не найден.", filePath);

      string extension = Path.GetExtension(filePath).ToLowerInvariant();

      if (extension == ".csv" || extension == ".txt")
      {
        string text = File.ReadAllText(filePath);
        PointLoadResult csvResult = CsvPointParser.Parse(
            text, "CSV: " + Path.GetFileName(filePath));
        return csvResult;
      }

      if (extension != ".xlsx" && extension != ".xlsm")
      {
        throw new NotSupportedException(
            "Поддерживаются файлы .xlsx, .xlsm и .csv. " +
            "Старый формат .xls сохраните в Excel как .xlsx или .csv.");
      }

      var result = new PointLoadResult
      {
        Source = "Excel: " + Path.GetFileName(filePath)
      };

      var fileInfo = new FileInfo(filePath);
      using (var package = new ExcelPackage(fileInfo))
      {
        if (package.Workbook.Worksheets.Count == 0)
          return result;

        ExcelWorksheet worksheet = package.Workbook.Worksheets[1];
        if (worksheet?.Dimension == null)
          return result;

        int rows = worksheet.Dimension.End.Row;
        int cols = worksheet.Dimension.End.Column;

        if (cols < 2)
        {
          throw new InvalidDataException(
              "В таблице должен быть минимум два столбца: x и y.");
        }

        bool firstMeaningfulRow = true;

        for (int row = 1; row <= rows; row++)
        {
          object xObject = worksheet.Cells[row, 1].Value;
          object yObject = worksheet.Cells[row, 2].Value;

          string xText = xObject == null ? string.Empty : xObject.ToString().Trim();
          string yText = yObject == null ? string.Empty : yObject.ToString().Trim();

          if (xText.Length == 0 && yText.Length == 0)
            continue;

          double x, y;
          bool xOk = TryConvertCellToDouble(xObject, out x);
          bool yOk = TryConvertCellToDouble(yObject, out y);

          if (!xOk || !yOk)
          {
            // Первая содержательная строка с двумя текстовыми значениями — заголовок.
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
      }

      return result;
    }

    private static bool TryConvertCellToDouble(object value, out double result)
    {
      result = 0;

      if (value == null)
        return false;

      if (value is double)
      {
        result = (double)value;
        return !double.IsNaN(result) && !double.IsInfinity(result);
      }

      if (value is int || value is long || value is float ||
          value is decimal || value is short || value is byte)
      {
        result = Convert.ToDouble(value, CultureInfo.InvariantCulture);
        return true;
      }

      string text = value.ToString().Trim();
      if (text.Length == 0)
        return false;

      return CsvPointParser.TryParseNumber(text, out result);
    }
  }
}