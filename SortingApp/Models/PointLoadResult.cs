using System.Collections.Generic;

namespace SortingApp.Models
{
  /// <summary>
  /// Результат загрузки точек из внешнего источника.
  /// </summary>
  public class PointLoadResult
  {
    public List<Point2D> Points { get; set; }
        = new List<Point2D>();

    /// <summary>Строки, которые не удалось превратить в пару чисел.</summary>
    public int SkippedRows { get; set; }

    /// <summary>Краткое описание источника данных.</summary>
    public string Source { get; set; }
  }
}
