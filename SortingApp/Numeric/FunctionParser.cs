using System;
using System.Globalization;

namespace SortingApp.Numeric
{
  /// <summary>
  /// Парсер математических выражений.
  /// Поддерживает: + - * / ^ ( ) |...| sin cos tan exp log sqrt abs pi e x y
  /// </summary>
  public class FunctionParser
  {
    private readonly string _expression;
    private int _pos;
    private double _xValue;
    private double _yValue;

    public FunctionParser(string expression)
    {
      if (string.IsNullOrWhiteSpace(expression))
        throw new ArgumentException("Пустое выражение");

      _expression = expression
          .Replace(" ", "")
          .Replace(",", ".")
          .ToLower();
    }

    /// <summary>Вычисляет выражение одной переменной x.</summary>
    public double Evaluate(double x)
    {
      return Evaluate(x, 0.0);
    }

    /// <summary>Вычисляет выражение двух переменных x и y.</summary>
    public double Evaluate(double x, double y)
    {
      _pos = 0;
      _xValue = x;
      _yValue = y;
      double result = ParseExpression();

      if (_pos < _expression.Length)
        throw new Exception($"Не удалось разобрать выражение около позиции {_pos}");

      return result;
    }

    // expression = term (('+' | '-') term)*
    private double ParseExpression()
    {
      double result = ParseTerm();

      while (_pos < _expression.Length)
      {
        char c = _expression[_pos];
        if (c == '+') { _pos++; result += ParseTerm(); }
        else if (c == '-') { _pos++; result -= ParseTerm(); }
        else break;
      }

      return result;
    }

    // term = unary (('*' | '/') unary)*
    private double ParseTerm()
    {
      double result = ParseUnary();

      while (_pos < _expression.Length)
      {
        char c = _expression[_pos];
        if (c == '*') { _pos++; result *= ParseUnary(); }
        else if (c == '/')
        {
          _pos++;
          double divisor = ParseUnary();
          if (System.Math.Abs(divisor) < 1e-15)
            throw new DivideByZeroException("Деление на ноль");
          result /= divisor;
        }
        else break;
      }

      return result;
    }

    // unary = ('-' | '+') unary | power
    // Унарный минус слабее возведения в степень: -x^2 = -(x^2).
    private double ParseUnary()
    {
      if (_pos < _expression.Length)
      {
        char c = _expression[_pos];
        if (c == '-') { _pos++; return -ParseUnary(); }
        if (c == '+') { _pos++; return ParseUnary(); }
      }
      return ParsePower();
    }

    // power = primary ('^' unary)?  — правоассоциативно, показатель может иметь знак.
    private double ParsePower()
    {
      double baseValue = ParsePrimary();

      if (_pos < _expression.Length && _expression[_pos] == '^')
      {
        _pos++;
        double exponent = ParseUnary();
        return System.Math.Pow(baseValue, exponent);
      }

      return baseValue;
    }

    // primary = number | 'x' | 'y' | '(' expression ')' | '|' expression '|' | func '(' expression ')'
    private double ParsePrimary()
    {
      if (_pos >= _expression.Length)
        throw new Exception("Неожиданный конец выражения");

      char c = _expression[_pos];

      // Модуль |...|
      if (c == '|')
      {
        _pos++;
        double result = ParseExpression();
        if (_pos >= _expression.Length || _expression[_pos] != '|')
          throw new Exception("Не закрыт модуль |");
        _pos++;
        return System.Math.Abs(result);
      }

      // Скобки
      if (c == '(')
      {
        _pos++;
        double result = ParseExpression();
        if (_pos >= _expression.Length || _expression[_pos] != ')')
          throw new Exception("Не закрыта скобка");
        _pos++;
        return result;
      }

      // Переменные x и y
      if (c == 'x')
      {
        _pos++;
        return _xValue;
      }

      if (c == 'y')
      {
        _pos++;
        return _yValue;
      }

      // Константы и функции.
      // Важно: функции проверяются раньше константы e, иначе exp(x)
      // ошибочно разбирается как e * xp(x).
      if (MatchWord("sin")) return ParseFuncArg(System.Math.Sin);
      if (MatchWord("cos")) return ParseFuncArg(System.Math.Cos);
      if (MatchWord("tan")) return ParseFuncArg(System.Math.Tan);
      if (MatchWord("exp")) return ParseFuncArg(System.Math.Exp);
      if (MatchWord("log")) return ParseFuncArg(System.Math.Log);
      if (MatchWord("sqrt")) return ParseFuncArg(System.Math.Sqrt);
      if (MatchWord("abs")) return ParseFuncArg(System.Math.Abs);

      if (MatchWord("pi")) return System.Math.PI;
      if (c == 'e') { _pos++; return System.Math.E; }

      // Число
      if (char.IsDigit(c) || c == '.')
        return ParseNumber();

      throw new Exception($"Неизвестный символ: '{c}'");
    }

    private bool MatchWord(string word)
    {
      if (_pos + word.Length > _expression.Length) return false;
      if (_expression.Substring(_pos, word.Length) != word) return false;
      _pos += word.Length;
      return true;
    }

    private double ParseFuncArg(Func<double, double> func)
    {
      if (_pos >= _expression.Length || _expression[_pos] != '(')
        throw new Exception("Ожидалась '(' после функции");

      _pos++;
      double arg = ParseExpression();

      if (_pos >= _expression.Length || _expression[_pos] != ')')
        throw new Exception("Не закрыта скобка функции");

      _pos++;
      return func(arg);
    }

    private double ParseNumber()
    {
      int start = _pos;
      while (_pos < _expression.Length &&
             (char.IsDigit(_expression[_pos]) || _expression[_pos] == '.'))
        _pos++;

      string numStr = _expression.Substring(start, _pos - start);

      if (!double.TryParse(numStr, NumberStyles.Any,
          CultureInfo.InvariantCulture, out double result))
        throw new Exception($"Некорректное число: '{numStr}'");

      return result;
    }
  }
}
