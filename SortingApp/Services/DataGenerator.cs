using System;
using System.Collections.Generic;
using SortingApp.Models;

namespace SortingApp.Services
{
  /// <summary>
  /// Вид функции для генерации точек МНК.
  /// </summary>
  public enum GeneratedFunctionKind
  {
    Linear,
    Quadratic,
    Sine,
    Exponential
  }

  public static class DataGenerator
  {
    private static readonly Random RandomSource = new Random();

    public static List<double> Generate(
        int count,
        double min,
        double max,
        bool allowFractional)
    {
      // Защита от некорректного ввода
      if (count <= 0) return new List<double>();
      if (min > max)
      {
        double tmp = min;
        min = max;
        max = tmp;
      }

      var random = new Random();
      var data = new List<double>(count);

      for (int i = 0; i < count; i++)
      {
        // random.NextDouble() возвращает [0.0, 1.0)
        // Умножаем на диапазон и прибавляем минимум
        double value = min + random.NextDouble() * (max - min);

        // Если запрещены дробные — округляем
        if (!allowFractional)
          value = Math.Round(value);

        // Финальная страховка: гарантируем, что значение в диапазоне
        if (value < min) value = min;
        if (value > max) value = max;

        data.Add(value);
      }

      return data;
    }

    /// <summary>
    /// Генерирует случайные точки (x, y) по выбранной функции с шумом.
    /// </summary>
    public static List<Point2D> GeneratePoints(
        int count,
        double a,
        double b,
        GeneratedFunctionKind kind,
        double noise)
    {
      if (count <= 0)
        throw new ArgumentException("Количество точек должно быть больше нуля.");

      if (double.IsNaN(a) || double.IsNaN(b) ||
          double.IsInfinity(a) || double.IsInfinity(b))
        throw new ArgumentException("Границы интервала должны быть числами.");

      if (a > b)
      {
        double tmp = a;
        a = b;
        b = tmp;
      }

      if (Math.Abs(b - a) < 1e-12)
        throw new ArgumentException("Левая и правая границы должны различаться.");

      noise = Math.Abs(noise);
      var points = new List<Point2D>(count);

      for (int i = 0; i < count; i++)
      {
        double x = a + NextRandom() * (b - a);
        double y = EvaluateFunction(kind, x);

        if (noise > 0)
          y += (NextRandom() * 2.0 - 1.0) * noise;

        if (double.IsNaN(x) || double.IsInfinity(x) ||
            double.IsNaN(y) || double.IsInfinity(y))
        {
          throw new ArgumentException(
              "При генерации получены слишком большие значения. " +
              "Уменьшите границы интервала или амплитуду шума.");
        }

        points.Add(new Point2D(x, y));
      }

      points.Sort((p1, p2) => p1.X.CompareTo(p2.X));
      return points;
    }

    /// <summary>
    /// Значение базовой функции без шума.
    /// </summary>
    public static double EvaluateFunction(GeneratedFunctionKind kind, double x)
    {
      switch (kind)
      {
        case GeneratedFunctionKind.Linear:
          return 2.0 * x + 1.0;
        case GeneratedFunctionKind.Quadratic:
          return x * x - 3.0 * x + 2.0;
        case GeneratedFunctionKind.Sine:
          return Math.Sin(x);
        case GeneratedFunctionKind.Exponential:
          return Math.Exp(0.5 * x);
        default:
          return 0;
      }
    }

    private static double NextRandom()
    {
      lock (RandomSource)
        return RandomSource.NextDouble();
    }
  }
}