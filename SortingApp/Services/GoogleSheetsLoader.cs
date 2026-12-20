using System;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using SortingApp.Models;

namespace SortingApp.Services
{
  /// <summary>
  /// Загрузка точек из публичной Google-таблицы через CSV-экспорт.
  /// OAuth не используется: таблица должна быть доступна по ссылке.
  /// </summary>
  public static class GoogleSheetsLoader
  {
    public static async Task<PointLoadResult> LoadPointsAsync(string urlOrId)
    {
      string url = NormalizeUrl(urlOrId);

      using (var client = new HttpClient())
      {
        client.Timeout = TimeSpan.FromSeconds(20);
        client.DefaultRequestHeaders.UserAgent.ParseAdd(
            "SortingApp/1.0 (WinForms LeastSquares)");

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
                string.Format(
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

          return CsvPointParser.Parse(text, "Google Sheets: " + url);
        }
      }
    }

    /// <summary>
    /// Приводит ссылку или ID таблицы к адресу CSV-экспорта.
    /// </summary>
    public static string NormalizeUrl(string urlOrId)
    {
      if (string.IsNullOrWhiteSpace(urlOrId))
        throw new ArgumentException("Ссылка на Google-таблицу пуста.");

      string value = urlOrId.Trim();

      if (!value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
          !value.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
      {
        if (Regex.IsMatch(value, @"^[a-zA-Z0-9\-_]{20,}$"))
        {
          return "https://docs.google.com/spreadsheets/d/" + value +
                 "/export?format=csv";
        }

        throw new ArgumentException(
            "Введите полную ссылку на Google-таблицу или её ID.");
      }

      if (value.IndexOf("export", StringComparison.OrdinalIgnoreCase) >= 0 ||
          value.IndexOf("format=csv", StringComparison.OrdinalIgnoreCase) >= 0)
      {
        return value;
      }

      Match match = Regex.Match(
          value, @"spreadsheets/d/([a-zA-Z0-9\-_]+)");
      if (match.Success)
      {
        string id = match.Groups[1].Value;
        string gid = string.Empty;

        Match gidMatch = Regex.Match(value, @"[?&#]gid=([0-9]+)");
        if (gidMatch.Success)
          gid = "&gid=" + gidMatch.Groups[1].Value;

        return "https://docs.google.com/spreadsheets/d/" + id +
               "/export?format=csv" + gid;
      }

      // Если это обычная CSV-ссылка, оставляем её как есть.
      return value;
    }
  }
}
