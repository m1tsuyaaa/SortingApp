using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Windows.Forms;
using SortingApp.Numeric;

namespace SortingApp.Forms
{
  public class CriticalPointsForm : Form
  {
    // ================== Компоненты ==================
    private MenuStrip menuStrip;

    private TextBox txtA, txtB, txtEpsilon, txtFunction;
    private Label lblResult;

    private Panel graphPanel;
    private bool _isDarkTheme = false;

    // Данные
    private Func<double, double> _lastFunc;
    private double _lastA, _lastB;

    // Критические точки и корни
    private List<CriticalPoint> _criticalPoints = new List<CriticalPoint>();
    private List<RootPoint> _roots = new List<RootPoint>();
    private bool _showCriticalPoints = true;
    private bool _showRoots = true;

    // Глобальные экстремумы на всём отрезке [a; b]
    private DichotomyResult _globalMin;
    private DichotomyResult _globalMax;
    private string _globalMinError = "";
    private string _globalMaxError = "";

    // Пошаговый просмотр итераций: 0 — все точки, 1 — минимум, 2 — максимум
    private int _stepMode = 0;
    private int _currentStep = 0;

    // Управление графиком
    private bool _isDragging = false;
    private Point _dragStart;
    private float _offsetX = 0, _offsetY = 0;
    private float _zoom = 1.0f;

    // ================== Конструктор ==================
    public CriticalPointsForm()
    {
      InitializeUI();
    }

    // ================== Построение UI ==================
    private void InitializeUI()
    {
      Text = "Поиск критических точек методом дихотомии";
      Width = 1300;
      Height = 800;
      StartPosition = FormStartPosition.CenterScreen;
      MinimumSize = new Size(1000, 700);
      Font = new Font("Segoe UI", 9);
      DoubleBuffered = true;
      KeyPreview = true;

      // ---------- MenuStrip ----------
      menuStrip = new MenuStrip();

      var fileMenu = new ToolStripMenuItem("Файл");
      fileMenu.DropDownItems.Add("Сохранить график...", null, SaveGraph);
      fileMenu.DropDownItems.Add("Экспорт критических точек...", null, ExportCriticalPoints);
      fileMenu.DropDownItems.Add("Экспорт корней...", null, ExportRoots);
      fileMenu.DropDownItems.Add(new ToolStripSeparator());
      fileMenu.DropDownItems.Add("Выход", null, (s, e) => Close());

      var actionMenu = new ToolStripMenuItem("Действия");
      actionMenu.DropDownItems.Add("Найти критические точки (Ctrl+R)", null, Calculate);
      actionMenu.DropDownItems.Add("Очистить", null, ClearAll);
      actionMenu.DropDownItems.Add(new ToolStripSeparator());
      actionMenu.DropDownItems.Add("Пример 1: x² - 4x + 3", null, (s, e) => SetExample(1));
      actionMenu.DropDownItems.Add("Пример 2: sin(x) + x²/10", null, (s, e) => SetExample(2));
      actionMenu.DropDownItems.Add("Пример 3: x⁴ - 3x³ + 2", null, (s, e) => SetExample(3));
      actionMenu.DropDownItems.Add("Пример 4: (x-1)² + sin(2x)", null, (s, e) => SetExample(4));
      actionMenu.DropDownItems.Add("Пример 5: sin(x) [много точек]", null, (s, e) => SetExample(5));
      actionMenu.DropDownItems.Add(new ToolStripSeparator());
      actionMenu.DropDownItems.Add("Скрыть/показать критические точки", null, (s, e) =>
      {
        _showCriticalPoints = !_showCriticalPoints;
        graphPanel.Invalidate();
      });
      actionMenu.DropDownItems.Add(new ToolStripSeparator());
      actionMenu.DropDownItems.Add("Найти все корни (нули функции)", null, FindAllRoots);
      actionMenu.DropDownItems.Add("Скрыть/показать корни", null, (s, e) =>
      {
        _showRoots = !_showRoots;
        graphPanel.Invalidate();
      });

      var viewMenu = new ToolStripMenuItem("Вид");
      viewMenu.DropDownItems.Add("Тёмная тема", null, (s, e) => ToggleTheme());
      viewMenu.DropDownItems.Add(new ToolStripSeparator());
      viewMenu.DropDownItems.Add("Сбросить вид (ПКМ)", null, (s, e) => ResetView());
      viewMenu.DropDownItems.Add("Приблизить", null, (s, e) => ZoomIn());
      viewMenu.DropDownItems.Add("Отдалить", null, (s, e) => ZoomOut());

      var stepsMenu = new ToolStripMenuItem("Итерации дихотомии");
      stepsMenu.DropDownItems.Add("Показать итерации минимума",
          null, (s, e) => SetStepMode(1));
      stepsMenu.DropDownItems.Add("Показать итерации максимума",
          null, (s, e) => SetStepMode(2));
      stepsMenu.DropDownItems.Add(new ToolStripSeparator());
      stepsMenu.DropDownItems.Add("Предыдущий шаг (←)",
          null, (s, e) => StepPrevious());
      stepsMenu.DropDownItems.Add("Следующий шаг (→)",
          null, (s, e) => StepNext());
      stepsMenu.DropDownItems.Add(new ToolStripSeparator());
      stepsMenu.DropDownItems.Add("Показать все критические точки",
          null, (s, e) => SetStepMode(0));
      viewMenu.DropDownItems.Add(new ToolStripSeparator());
      viewMenu.DropDownItems.Add(stepsMenu);

      var helpMenu = new ToolStripMenuItem("Справка");
      helpMenu.DropDownItems.Add("О методе", null, (s, e) =>
          MessageBox.Show(
              "МЕТОД ПОЛОВИННОГО ДЕЛЕНИЯ (ДИХОТОМИИ)\n\n" +
              "Задача:\n" +
              "Найти все критические точки f(x) на (a; b)\n" +
              "с точностью ε.\n\n" +
              "Критическая точка — точка, где:\n" +
              "• f'(x) = 0 (минимум, максимум или перегиб);\n" +
              "• f'(x) не существует (излом).\n\n" +
              "Алгоритм:\n" +
              "1. Отрезок [a; b] разбивается на N участков.\n" +
              "2. По смене знака первой разности Δf\n" +
              "   находится интервал с экстремумом.\n" +
              "3. Интервал уточняется методом половинного\n" +
              "   деления (дихотомии).\n" +
              "4. Тип точки:\n" +
              "   f' меняет − на + → минимум\n" +
              "   f' меняет + на − → максимум\n" +
              "   f'' меняет знак → перегиб\n\n" +
              "ГЛОБАЛЬНЫЕ ЭКСТРЕМУМЫ:\n" +
              "Дополнительно сравниваются значения во всех\n" +
              "локальных экстремумах и на границах a и b.\n" +
              "Показывается только глобальный минимум\n" +
              "и глобальный максимум на [a; b].\n\n" +
              "ПОШАГОВЫЙ ПРОСМОТР:\n" +
              "Вид → Итерации дихотомии\n" +
              "← / → — переключение шагов, Esc — выход\n\n" +
              "КРИТИЧЕСКИЕ ТОЧКИ:\n" +
              "min — локальные минимумы (красные)\n" +
              "max — локальные максимумы (синие)\n" +
              "inf — точки перегиба (оранжевые)\n" +
              "◆ — глобальный минимум (зелёный)\n" +
              "◆ — глобальный максимум (фиолетовый)\n\n" +
              "КОРНИ ФУНКЦИИ (переход через ноль):\n" +
              "зелёные ↗ — с минуса на плюс\n" +
              "малиновые ↘ — с плюса на минус\n\n" +
              "УПРАВЛЕНИЕ:\n" +
              "• ЛКМ + движение — сдвиг графика\n" +
              "• Колёсико — масштаб\n" +
              "• ПКМ — сброс вида\n" +
              "• Ctrl+R — найти критические точки",
              "О методе",
              MessageBoxButtons.OK,
              MessageBoxIcon.Information));

      menuStrip.Items.Add(fileMenu);
      menuStrip.Items.Add(actionMenu);
      menuStrip.Items.Add(viewMenu);
      menuStrip.Items.Add(helpMenu);
      MainMenuStrip = menuStrip;
      Controls.Add(menuStrip);

      // ---------- Панель ввода ----------
      var inputPanel = new Panel
      {
        Left = 10,
        Top = 30,
        Width = 320,
        Height = 680,
        BorderStyle = BorderStyle.FixedSingle,
        Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Bottom
      };

      int y = 15;

      var lblTitle = new Label
      {
        Text = "ПАРАМЕТРЫ ЗАДАЧИ",
        Left = 10,
        Top = y,
        Width = 300,
        Height = 22,
        Font = new Font("Segoe UI", 11, FontStyle.Bold),
        ForeColor = Color.FromArgb(0, 51, 102)
      };
      inputPanel.Controls.Add(lblTitle);
      y += 35;

      AddInputField(inputPanel, "Левая граница a:", ref y, out txtA, "0");
      AddInputField(inputPanel, "Правая граница b:", ref y, out txtB, "5");
      AddInputField(inputPanel, "Точность ε:", ref y, out txtEpsilon, "0.001");

      y += 5;
      var lblFunc = new Label
      {
        Text = "Функция f(x):",
        Left = 10,
        Top = y,
        Width = 300,
        Font = new Font("Segoe UI", 9, FontStyle.Bold)
      };
      inputPanel.Controls.Add(lblFunc);
      y += 22;

      txtFunction = new TextBox
      {
        Left = 10,
        Top = y,
        Width = 295,
        Text = "x*x - 4*x + 3",
        Font = new Font("Consolas", 10)
      };
      inputPanel.Controls.Add(txtFunction);
      y += 35;

      var lblHint = new Label
      {
        Text = "Поддерживается: + - * / ^ ( )\n" +
                 "sin cos tan exp log sqrt abs\n" +
                 "pi, e, x\n\n" +
                 "Ищутся все критические точки\n" +
                 "на отрезке [a, b]",
        Left = 10,
        Top = y,
        Width = 300,
        Height = 90,
        ForeColor = Color.Gray,
        Font = new Font("Segoe UI", 8, FontStyle.Italic)
      };
      inputPanel.Controls.Add(lblHint);
      y += 100;

      // Панель результата
      var resultPanel = new Panel
      {
        Left = 10,
        Top = y,
        Width = 295,
        Height = 230,
        BorderStyle = BorderStyle.FixedSingle,
        BackColor = Color.FromArgb(245, 250, 255)
      };

      var lblResultTitle = new Label
      {
        Text = "КРИТИЧЕСКИЕ ТОЧКИ",
        Left = 10,
        Top = 8,
        Width = 270,
        Font = new Font("Segoe UI", 9, FontStyle.Bold),
        ForeColor = Color.FromArgb(0, 51, 102)
      };
      resultPanel.Controls.Add(lblResultTitle);

      lblResult = new Label
      {
        Text = "—",
        Left = 10,
        Top = 30,
        Width = 275,
        Height = 192,
        Font = new Font("Consolas", 9),
        ForeColor = Color.FromArgb(0, 100, 0)
      };
      resultPanel.Controls.Add(lblResult);

      inputPanel.Controls.Add(resultPanel);
      y += 240;

      // Легенда
      var lblLegend = new Label
      {
        Text = "ЛЕГЕНДА:\n" +
                 "min — локальный минимум (красный)\n" +
                 "max — локальный максимум (синий)\n" +
                 "inf — перегиб (оранжевый)\n" +
                 "↗ / ↘ — корни функции\n" +
                 "◆ — глобальный min / max",
        Left = 10,
        Top = y,
        Width = 300,
        Height = 95,
        ForeColor = Color.FromArgb(80, 80, 90),
        Font = new Font("Segoe UI", 8)
      };
      inputPanel.Controls.Add(lblLegend);

      Controls.Add(inputPanel);

      // ---------- График ----------
      graphPanel = new Panel
      {
        Left = 340,
        Top = 30,
        Width = 940,
        Height = 720,
        BorderStyle = BorderStyle.FixedSingle,
        BackColor = Color.White,
        Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom,
        Cursor = Cursors.SizeAll
      };
      graphPanel.Paint += GraphPanel_Paint;
      graphPanel.MouseDown += GraphPanel_MouseDown;
      graphPanel.MouseMove += GraphPanel_MouseMove;
      graphPanel.MouseUp += GraphPanel_MouseUp;
      graphPanel.MouseWheel += GraphPanel_MouseWheel;
      graphPanel.DoubleBuffered(true);
      Controls.Add(graphPanel);

      KeyDown += CriticalPointsForm_KeyDown;
    }

    private void AddInputField(Panel parent, string label, ref int y,
        out TextBox textBox, string defaultValue)
    {
      var lbl = new Label
      {
        Text = label,
        Left = 10,
        Top = y,
        Width = 140
      };
      parent.Controls.Add(lbl);

      textBox = new TextBox
      {
        Left = 155,
        Top = y - 3,
        Width = 150,
        Text = defaultValue,
        Font = new Font("Consolas", 9)
      };
      parent.Controls.Add(textBox);

      y += 35;
    }

    // ================== Расчёт ==================
    private void Calculate(object sender, EventArgs e)
    {
      _criticalPoints.Clear();
      _roots.Clear();

      if (!TryParseDouble(txtA.Text, out double a))
      {
        ShowError("Параметр 'a' — не число!");
        return;
      }
      if (!TryParseDouble(txtB.Text, out double b))
      {
        ShowError("Параметр 'b' — не число!");
        return;
      }
      if (a >= b)
      {
        ShowError("Должно быть a < b!");
        return;
      }
      if (!TryParseDouble(txtEpsilon.Text, out double eps))
      {
        ShowError("Параметр 'ε' — не число!");
        return;
      }
      if (eps <= 0)
      {
        ShowError("Точность ε должна быть > 0!");
        return;
      }
      if (eps > (b - a))
      {
        ShowError("Точность ε должна быть меньше (b - a)!");
        return;
      }

      FunctionParser parser;
      try
      {
        parser = new FunctionParser(txtFunction.Text);

        // Проверяем не только середину: функция может быть не определена
        // в одной точке (например, 1/x при x = 0), но существовать на
        // остальном отрезке.
        bool anyDefined = false;
        for (int k = 0; k <= 8 && !anyDefined; k++)
        {
          double probe = a + (b - a) * k / 8.0;
          double y;
          try
          {
            y = parser.Evaluate(probe);
          }
          catch
          {
            continue;
          }
          if (!double.IsNaN(y) && !double.IsInfinity(y))
            anyDefined = true;
        }

        if (!anyDefined)
          throw new Exception("Функция не определена на отрезке");
      }
      catch (Exception ex)
      {
        ShowError($"Ошибка в формуле: {ex.Message}");
        return;
      }

      Func<double, double> func = x => parser.Evaluate(x);

      try
      {
        _lastFunc = func;
        _lastA = a;
        _lastB = b;

        _criticalPoints = DichotomyMethod.FindCriticalPoints(func, a, b, 2000, eps);

        // Глобальные экстремумы на всём отрезке [a; b].
        // Их ищем отдельно: метод дихотомии сам по себе работает
        // только на унимодальном участке, поэтому внутри сначала
        // выделяются все такие участки.
        _globalMin = null;
        _globalMax = null;
        _globalMinError = "";
        _globalMaxError = "";
        _stepMode = 0;
        _currentStep = 0;

        try
        {
          _globalMin = DichotomyMethod.FindExtremum(func, a, b, eps, false);
        }
        catch (Exception ex)
        {
          _globalMinError = FirstLine(ex.Message);
        }

        try
        {
          _globalMax = DichotomyMethod.FindExtremum(func, a, b, eps, true);
        }
        catch (Exception ex)
        {
          _globalMaxError = FirstLine(ex.Message);
        }

        _offsetX = 0;
        _offsetY = 0;
        _zoom = 1.0f;

        int minimaCount = 0, maximaCount = 0, inflectionCount = 0;
        foreach (var cp in _criticalPoints)
        {
          switch (cp.Type)
          {
            case CriticalPointType.Minimum: minimaCount++; break;
            case CriticalPointType.Maximum: maximaCount++; break;
            case CriticalPointType.Inflection: inflectionCount++; break;
          }
        }

        string text;

        if (_criticalPoints.Count == 0)
        {
          text =
              "Критических точек на (a; b)\n" +
              "не найдено: функция монотонна,\n" +
              "постоянна или не имеет нулей\n" +
              "производной на этом отрезке.\n\n";
        }
        else
        {
          text =
              $"Итого {_criticalPoints.Count}: " +
              $"min {minimaCount}, max {maximaCount}, " +
              $"inf {inflectionCount}\n\n";

          int showMax = Math.Min(_criticalPoints.Count, 3);
          for (int i = 0; i < showMax; i++)
          {
            var cp = _criticalPoints[i];
            string mark = cp.Type == CriticalPointType.Minimum ? "min"
                        : cp.Type == CriticalPointType.Maximum ? "max"
                        : "inf";
            text += $"{mark}: x={cp.X:F5}, f={cp.F:F5}\n";
          }
          if (_criticalPoints.Count > showMax)
            text += $"... и ещё {_criticalPoints.Count - showMax}\n";

          text += "\n";
        }

        text += "ГЛОБАЛЬНЫЕ ЭКСТРЕМУМЫ:\n";
        text += FormatGlobalLine("min", _globalMin);
        text += FormatGlobalLine("max", _globalMax);

        lblResult.Text = text;

        string status = $"Найдено {_criticalPoints.Count} критических точек";

        if (_globalMin != null)
          status += $"; глоб. min f={_globalMin.FExtremum:F4}";
        if (_globalMax != null)
          status += $"; глоб. max f={_globalMax.FExtremum:F4}";

        if ((_globalMin == null && !string.IsNullOrEmpty(_globalMinError)) ||
            (_globalMax == null && !string.IsNullOrEmpty(_globalMaxError)))
          status += "; глобальный экстремум может не существовать";

        statusUpdate(status);

        graphPanel.Invalidate();
      }
      catch (Exception ex)
      {
        ShowError($"Ошибка расчёта:\n{ex.Message}");
      }
    }

    // ================== Поиск корней ==================
    private void FindAllRoots(object sender, EventArgs e)
    {
      _roots.Clear();
      _criticalPoints.Clear();
      ResetGlobalExtrema();

      if (!TryParseDouble(txtA.Text, out double a))
      {
        ShowError("Параметр 'a' — не число!");
        return;
      }
      if (!TryParseDouble(txtB.Text, out double b))
      {
        ShowError("Параметр 'b' — не число!");
        return;
      }
      if (a >= b)
      {
        ShowError("Должно быть a < b!");
        return;
      }

      FunctionParser parser;
      try
      {
        parser = new FunctionParser(txtFunction.Text);
      }
      catch (Exception ex)
      {
        ShowError($"Ошибка в формуле: {ex.Message}");
        return;
      }

      Func<double, double> func = x => parser.Evaluate(x);

      try
      {
        _lastFunc = func;
        _lastA = a;
        _lastB = b;

        _roots = RootFinder.FindRoots(func, a, b, 1e-8, 2000);

        _offsetX = 0;
        _offsetY = 0;
        _zoom = 1.0f;

        int negToPos = 0, posToNeg = 0;
        foreach (var r in _roots)
        {
          if (r.Direction > 0) negToPos++;
          else if (r.Direction < 0) posToNeg++;
        }

        lblResult.Text =
            $"КОРНИ ФУНКЦИИ\n" +
            $"Найдено: {_roots.Count}\n" +
            $"↗ (- → +): {negToPos}\n" +
            $"↘ (+ → -): {posToNeg}";

        int showMax = Math.Min(_roots.Count, 5);
        for (int i = 0; i < showMax; i++)
        {
          string arrow = _roots[i].Direction > 0 ? "↗" : "↘";
          lblResult.Text += $"\n{arrow} x{i + 1} = {_roots[i].X:F4}";
        }
        if (_roots.Count > showMax)
          lblResult.Text += $"\n... и ещё {_roots.Count - showMax}";
        if (_roots.Count == 0)
          lblResult.Text += "\nКорней нет.";

        graphPanel.Invalidate();
        statusUpdate($"Найдено {_roots.Count} корней функции");
      }
      catch (Exception ex)
      {
        ShowError($"Ошибка поиска корней:\n{ex.Message}");
      }
    }

    private void statusUpdate(string text)
    {
      Text = $"Поиск критических точек методом дихотомии — {text}";
    }

    /// <summary>
    /// Две строки про глобальный экстремум для панели результата.
    /// </summary>
    private string FormatGlobalLine(string prefix, DichotomyResult result)
    {
      if (result == null)
        return $"{prefix}: не существует\n";

      string tail = result.AtBoundary
          ? "(граница)"
          : $"итер. {result.Iterations}";

      return $"{prefix}: x={result.XExtremum:F5}\n" +
             $"     f={result.FExtremum:F5} {tail}\n";
    }

    /// <summary>Первая строка многострочного сообщения об ошибке.</summary>
    private static string FirstLine(string text)
    {
      if (string.IsNullOrEmpty(text)) return "";

      int index = text.IndexOf('\n');
      string line = index >= 0 ? text.Substring(0, index) : text;
      return line.Trim();
    }

    // ================== Пошаговый просмотр итераций ==================
    private void ResetGlobalExtrema()
    {
      _globalMin = null;
      _globalMax = null;
      _globalMinError = "";
      _globalMaxError = "";
      _stepMode = 0;
      _currentStep = 0;
    }

    private void SetStepMode(int mode)
    {
      if (mode == 1 && _globalMin == null)
      {
        ShowError("Глобальный минимум не найден.\n" +
                  (_globalMinError != ""
                      ? _globalMinError
                      : "Сначала выполните расчёт."));
        return;
      }

      if (mode == 2 && _globalMax == null)
      {
        ShowError("Глобальный максимум не найден.\n" +
                  (_globalMaxError != ""
                      ? _globalMaxError
                      : "Сначала выполните расчёт."));
        return;
      }

      _stepMode = mode;
      _currentStep = 0;

      graphPanel.Invalidate();
    }

    private DichotomyResult CurrentStepResult()
    {
      return _stepMode == 1 ? _globalMin
           : _stepMode == 2 ? _globalMax
           : null;
    }

    private void StepPrevious()
    {
      var result = CurrentStepResult();
      if (result == null || result.Steps.Count == 0) return;

      if (_currentStep > 0) _currentStep--;
      graphPanel.Invalidate();
    }

    private void StepNext()
    {
      var result = CurrentStepResult();
      if (result == null || result.Steps.Count == 0) return;

      if (_currentStep < result.Steps.Count - 1) _currentStep++;
      graphPanel.Invalidate();
    }

    private void CriticalPointsForm_KeyDown(object sender, KeyEventArgs e)
    {
      // Не перехватываем стрелки, когда пользователь редактирует поле.
      if (ActiveControl is TextBox) return;
      if (_stepMode == 0) return;

      if (e.KeyCode == Keys.Left)
      {
        StepPrevious();
        e.Handled = true;
      }
      else if (e.KeyCode == Keys.Right)
      {
        StepNext();
        e.Handled = true;
      }
      else if (e.KeyCode == Keys.Escape)
      {
        SetStepMode(0);
        e.Handled = true;
      }
    }

    private void ShowError(string text)
    {
      MessageBox.Show(text, "Ошибка",
          MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    // ================== Меню: Очистить ==================
    private void ClearAll(object sender, EventArgs e)
    {
      if (MessageBox.Show("Очистить все данные?", "Подтверждение",
          MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
        return;

      txtA.Text = "0";
      txtB.Text = "5";
      txtEpsilon.Text = "0.001";
      txtFunction.Text = "x*x - 4*x + 3";
      lblResult.Text = "—";
      _lastFunc = null;
      _criticalPoints.Clear();
      _roots.Clear();
      ResetGlobalExtrema();
      _offsetX = 0;
      _offsetY = 0;
      _zoom = 1.0f;

      graphPanel.Invalidate();
    }

    // ================== Примеры ==================
    private void SetExample(int num)
    {
      switch (num)
      {
        case 1:
          txtA.Text = "0"; txtB.Text = "5";
          txtEpsilon.Text = "0.001";
          txtFunction.Text = "x*x - 4*x + 3";
          break;
        case 2:
          txtA.Text = "-5"; txtB.Text = "5";
          txtEpsilon.Text = "0.0001";
          txtFunction.Text = "sin(x) + x*x/10";
          break;
        case 3:
          txtA.Text = "-2"; txtB.Text = "3";
          txtEpsilon.Text = "0.001";
          txtFunction.Text = "x^4 - 3*x^3 + 2";
          break;
        case 4:
          txtA.Text = "-2"; txtB.Text = "3";
          txtEpsilon.Text = "0.0001";
          txtFunction.Text = "(x-1)^2 + sin(2*x)";
          break;
        case 5:
          txtA.Text = "0"; txtB.Text = "1000";
          txtEpsilon.Text = "0.001";
          txtFunction.Text = "sin(x)";
          break;
      }
      Calculate(null, EventArgs.Empty);
    }

    // ================== Сохранение ==================
    private void SaveGraph(object sender, EventArgs e)
    {
      using (var sfd = new SaveFileDialog())
      {
        sfd.Filter = "PNG|*.png";
        sfd.FileName = "dichotomy_graph";
        if (sfd.ShowDialog(this) != DialogResult.OK) return;

        try
        {
          var bmp = new Bitmap(graphPanel.Width, graphPanel.Height);
          graphPanel.DrawToBitmap(bmp, new Rectangle(0, 0,
              graphPanel.Width, graphPanel.Height));
          bmp.Save(sfd.FileName, ImageFormat.Png);
          MessageBox.Show("График сохранён!", "Готово",
              MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
          MessageBox.Show($"Ошибка сохранения:\n{ex.Message}",
              "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
      }
    }

    private void ExportCriticalPoints(object sender, EventArgs e)
    {
      if (_criticalPoints == null || _criticalPoints.Count == 0)
      {
        MessageBox.Show("Нет критических точек для экспорта.",
            "Внимание", MessageBoxButtons.OK, MessageBoxIcon.Information);
        return;
      }

      using (var sfd = new SaveFileDialog())
      {
        sfd.Filter = "CSV|*.csv";
        sfd.FileName = "critical_points";

        if (sfd.ShowDialog(this) != DialogResult.OK) return;

        try
        {
          using (var writer = new System.IO.StreamWriter(
              sfd.FileName, false, System.Text.Encoding.UTF8))
          {
            writer.WriteLine("№;Тип;X;F(X)");
            for (int i = 0; i < _criticalPoints.Count; i++)
            {
              var cp = _criticalPoints[i];
              string type = cp.Type == CriticalPointType.Minimum ? "Минимум"
                          : cp.Type == CriticalPointType.Maximum ? "Максимум"
                          : "Перегиб";
              writer.WriteLine($"{i + 1};{type};{cp.X:F6};{cp.F:F6}");
            }
          }

          MessageBox.Show("Критические точки сохранены!",
              "Готово", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
          MessageBox.Show($"Ошибка:\n{ex.Message}",
              "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
      }
    }

    private void ExportRoots(object sender, EventArgs e)
    {
      if (_roots == null || _roots.Count == 0)
      {
        MessageBox.Show("Нет корней для экспорта.",
            "Внимание", MessageBoxButtons.OK, MessageBoxIcon.Information);
        return;
      }

      using (var sfd = new SaveFileDialog())
      {
        sfd.Filter = "CSV|*.csv";
        sfd.FileName = "roots";

        if (sfd.ShowDialog(this) != DialogResult.OK) return;

        try
        {
          using (var writer = new System.IO.StreamWriter(
              sfd.FileName, false, System.Text.Encoding.UTF8))
          {
            writer.WriteLine("№;X;F(X);Направление");
            for (int i = 0; i < _roots.Count; i++)
            {
              var r = _roots[i];
              string dir = r.Direction > 0 ? "(- → +)"
                         : r.Direction < 0 ? "(+ → -)"
                         : "= 0";
              writer.WriteLine($"{i + 1};{r.X:F6};{r.F:F6};{dir}");
            }
          }

          MessageBox.Show("Корни сохранены!",
              "Готово", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
          MessageBox.Show($"Ошибка:\n{ex.Message}",
              "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
      }
    }

    // ================== Тема ==================
    private void ToggleTheme()
    {
      _isDarkTheme = !_isDarkTheme;
      graphPanel.BackColor = _isDarkTheme
          ? Color.FromArgb(30, 30, 40)
          : Color.White;
      graphPanel.Invalidate();
    }

    // ================== Управление видом ==================
    private void ResetView()
    {
      _offsetX = 0;
      _offsetY = 0;
      _zoom = 1.0f;
      graphPanel.Invalidate();
    }

    private void ZoomIn()
    {
      _zoom *= 1.25f;
      if (_zoom > 50) _zoom = 50;
      graphPanel.Invalidate();
    }

    private void ZoomOut()
    {
      _zoom /= 1.25f;
      if (_zoom < 0.05f) _zoom = 0.05f;
      graphPanel.Invalidate();
    }

    // ================== События мыши ==================
    private void GraphPanel_MouseDown(object sender, MouseEventArgs e)
    {
      if (e.Button == MouseButtons.Left)
      {
        _isDragging = true;
        _dragStart = e.Location;
        graphPanel.Cursor = Cursors.Hand;
      }
      else if (e.Button == MouseButtons.Right)
      {
        ResetView();
      }
    }

    private void GraphPanel_MouseMove(object sender, MouseEventArgs e)
    {
      if (!_isDragging) return;
      _offsetX += e.X - _dragStart.X;
      _offsetY += e.Y - _dragStart.Y;
      _dragStart = e.Location;
      graphPanel.Invalidate();
    }

    private void GraphPanel_MouseUp(object sender, MouseEventArgs e)
    {
      if (e.Button == MouseButtons.Left)
      {
        _isDragging = false;
        graphPanel.Cursor = Cursors.SizeAll;
      }
    }

    private void GraphPanel_MouseWheel(object sender, MouseEventArgs e)
    {
      float oldZoom = _zoom;
      if (e.Delta > 0) _zoom *= 1.15f;
      else _zoom /= 1.15f;

      if (_zoom > 50) _zoom = 50;
      if (_zoom < 0.05f) _zoom = 0.05f;

      float factor = _zoom / oldZoom;
      _offsetX = (_offsetX - e.X) * factor + e.X;
      _offsetY = (_offsetY - e.Y) * factor + e.Y;

      graphPanel.Invalidate();
    }

    // ================== Отрисовка ==================
    private void GraphPanel_Paint(object sender, PaintEventArgs e)
    {
      var g = e.Graphics;
      g.SmoothingMode = SmoothingMode.AntiAlias;
      g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

      Color bgColor = _isDarkTheme ? Color.FromArgb(30, 30, 40) : Color.White;
      Color fgColor = _isDarkTheme ? Color.White : Color.Black;
      Color gridColor = _isDarkTheme ? Color.FromArgb(60, 60, 80) : Color.FromArgb(230, 230, 230);
      Color axisColor = _isDarkTheme ? Color.White : Color.Black;

      g.Clear(bgColor);

      int W = graphPanel.Width;
      int H = graphPanel.Height;

      int padLeft = 70, padRight = 40, padTop = 40, padBottom = 60;
      int plotW = W - padLeft - padRight;
      int plotH = H - padTop - padBottom;

      if (plotW < 50 || plotH < 50) return;

      if (_lastFunc == null)
      {
        using (var font = new Font("Segoe UI", 12))
        using (var brush = new SolidBrush(Color.Gray))
        {
          var text = "Введите параметры и нажмите «Найти критические точки»";
          var size = g.MeasureString(text, font);
          g.DrawString(text, font, brush,
              (W - size.Width) / 2, (H - size.Height) / 2);
        }
        return;
      }

      double xMin = _lastA;
      double xMax = _lastB;

      int samples = 600;
      double yMin = double.MaxValue, yMax = double.MinValue;

      for (int i = 0; i <= samples; i++)
      {
        double x = xMin + (xMax - xMin) * i / samples;
        double y;
        try { y = _lastFunc(x); }
        catch { y = double.NaN; }

        if (!double.IsNaN(y) && !double.IsInfinity(y))
        {
          if (y < yMin) yMin = y;
          if (y > yMax) yMax = y;
        }
      }

      if (Math.Abs(yMax - yMin) < 1e-9)
      {
        yMin -= 1;
        yMax += 1;
      }

      double yRange = yMax - yMin;
      yMin -= yRange * 0.1;
      yMax += yRange * 0.1;

      double xRange = xMax - xMin;
      double centerX = (xMin + xMax) / 2 + _offsetX / (plotW * _zoom) * xRange;
      double centerY = (yMin + yMax) / 2 - _offsetY / (plotH * _zoom) * (yMax - yMin);

      double halfX = xRange / (2 * _zoom);
      double halfY = (yMax - yMin) / (2 * _zoom);

      double viewXMin = centerX - halfX;
      double viewXMax = centerX + halfX;
      double viewYMin = centerY - halfY;
      double viewYMax = centerY + halfY;

      Func<double, float> toPx = x =>
          (float)(padLeft + (x - viewXMin) / (viewXMax - viewXMin) * plotW);
      Func<double, float> toPy = y =>
          (float)(padTop + plotH - (y - viewYMin) / (viewYMax - viewYMin) * plotH);

      // Сетка
      using (var gridPen = new Pen(gridColor, 1))
      {
        for (int i = 0; i <= 10; i++)
        {
          float x = padLeft + plotW * i / 10f;
          g.DrawLine(gridPen, x, padTop, x, padTop + plotH);

          float y = padTop + plotH * i / 10f;
          g.DrawLine(gridPen, padLeft, y, padLeft + plotW, y);
        }
      }

      // Оси
      using (var axisPen = new Pen(axisColor, 2))
      using (var arrowPen = new Pen(axisColor, 2))
      {
        if (viewYMin <= 0 && viewYMax >= 0)
        {
          float y0 = toPy(0);
          g.DrawLine(axisPen, padLeft, y0, padLeft + plotW, y0);
          g.DrawLine(arrowPen, padLeft + plotW - 12, y0 - 6, padLeft + plotW, y0);
          g.DrawLine(arrowPen, padLeft + plotW - 12, y0 + 6, padLeft + plotW, y0);
        }

        if (viewXMin <= 0 && viewXMax >= 0)
        {
          float x0 = toPx(0);
          g.DrawLine(axisPen, x0, padTop, x0, padTop + plotH);
          g.DrawLine(arrowPen, x0 - 6, padTop + 12, x0, padTop);
          g.DrawLine(arrowPen, x0 + 6, padTop + 12, x0, padTop);
        }
      }

      // Подписи осей
      using (var font = new Font("Segoe UI", 10, FontStyle.Bold))
      using (var brush = new SolidBrush(fgColor))
      {
        if (viewYMin <= 0 && viewYMax >= 0)
        {
          float y0 = toPy(0);
          g.DrawString("x", font, brush, padLeft + plotW + 5, y0 - 18);
        }

        if (viewXMin <= 0 && viewXMax >= 0)
        {
          float x0 = toPx(0);
          g.DrawString("y", font, brush, x0 + 8, padTop - 20);
        }

        if (viewXMin <= 0 && viewXMax >= 0 && viewYMin <= 0 && viewYMax >= 0)
        {
          float x0 = toPx(0);
          float y0 = toPy(0);
          g.DrawString("0", font, brush, x0 - 15, y0 + 3);
        }
      }

      // Деления
      using (var font = new Font("Segoe UI", 8))
      using (var brush = new SolidBrush(fgColor))
      {
        for (int i = 0; i <= 10; i++)
        {
          float x = padLeft + plotW * i / 10f;
          double xVal = viewXMin + (viewXMax - viewXMin) * i / 10.0;
          string label = FormatNumber(xVal);
          var size = g.MeasureString(label, font);
          g.DrawString(label, font, brush,
              x - size.Width / 2, padTop + plotH + 5);

          float y = padTop + plotH * i / 10f;
          double yVal = viewYMax - (viewYMax - viewYMin) * i / 10.0;
          string yLabel = FormatNumber(yVal);
          var ySize = g.MeasureString(yLabel, font);
          g.DrawString(yLabel, font, brush,
              padLeft - ySize.Width - 5, y - ySize.Height / 2);
        }
      }

      // Функция
      using (var pen = new Pen(Color.FromArgb(70, 130, 200), 2.5f))
      {
        PointF? prev = null;

        for (int i = 0; i <= samples; i++)
        {
          double x = viewXMin + (viewXMax - viewXMin) * i / samples;
          double y;
          try { y = _lastFunc(x); }
          catch { y = double.NaN; }

          if (double.IsNaN(y) || double.IsInfinity(y)) { prev = null; continue; }

          float px = toPx(x);
          float py = toPy(y);

          if (py < padTop - 200 || py > padTop + plotH + 200)
          {
            prev = null;
            continue;
          }

          var pt = new PointF(px, py);
          if (prev.HasValue) g.DrawLine(pen, prev.Value, pt);
          prev = pt;
        }
      }

      // Критические точки
      if (_showCriticalPoints && _criticalPoints != null && _criticalPoints.Count > 0)
      {
        for (int i = 0; i < _criticalPoints.Count; i++)
        {
          var cp = _criticalPoints[i];

          float px = toPx(cp.X);
          float py = toPy(cp.F);

          if (py < padTop - 50 || py > padTop + plotH + 50) continue;

          Color pointColor;
          string label;

          switch (cp.Type)
          {
            case CriticalPointType.Minimum:
              pointColor = Color.Red;
              label = $"min{i + 1}";
              break;
            case CriticalPointType.Maximum:
              pointColor = Color.Blue;
              label = $"max{i + 1}";
              break;
            default:
              pointColor = Color.Orange;
              label = $"inf{i + 1}";
              break;
          }

          using (var brush = new SolidBrush(pointColor))
            g.FillEllipse(brush, px - 5, py - 5, 10, 10);

          using (var pen = new Pen(Color.White, 2))
            g.DrawEllipse(pen, px - 5, py - 5, 10, 10);

          using (var pen = new Pen(pointColor, 2))
            g.DrawEllipse(pen, px - 6, py - 6, 12, 12);

          using (var font = new Font("Segoe UI", 7, FontStyle.Bold))
          using (var brush = new SolidBrush(pointColor))
          {
            g.DrawString(label, font, brush, px - 10, py - 20);
          }
        }

        int minimaCount = 0, maximaCount = 0, inflectionCount = 0;
        foreach (var cp in _criticalPoints)
        {
          switch (cp.Type)
          {
            case CriticalPointType.Minimum: minimaCount++; break;
            case CriticalPointType.Maximum: maximaCount++; break;
            case CriticalPointType.Inflection: inflectionCount++; break;
          }
        }

        using (var font = new Font("Segoe UI", 10, FontStyle.Bold))
        using (var brush = new SolidBrush(Color.FromArgb(30, 30, 40)))
        using (var bgBrush = new SolidBrush(Color.FromArgb(240, Color.White)))
        {
          string text = $"min: {minimaCount}   max: {maximaCount}   inf: {inflectionCount}";
          var size = g.MeasureString(text, font);
          g.FillRectangle(bgBrush, padLeft + 10, padTop + 10,
              size.Width + 12, size.Height + 8);
          using (var pen = new Pen(Color.Gray, 1))
            g.DrawRectangle(pen, padLeft + 10, padTop + 10,
                size.Width + 12, size.Height + 8);
          g.DrawString(text, font, brush, padLeft + 16, padTop + 14);
        }
      }

      // КОРНИ
      if (_showRoots && _roots != null && _roots.Count > 0)
      {
        for (int i = 0; i < _roots.Count; i++)
        {
          var root = _roots[i];

          float px = toPx(root.X);
          float py = toPy(0);

          if (py < padTop - 50 || py > padTop + plotH + 50) continue;

          Color rootColor = root.Direction > 0
              ? Color.FromArgb(0, 180, 80)
              : Color.FromArgb(220, 0, 120);

          using (var brush = new SolidBrush(rootColor))
            g.FillEllipse(brush, px - 6, py - 6, 12, 12);

          using (var pen = new Pen(Color.White, 2))
            g.DrawEllipse(pen, px - 6, py - 6, 12, 12);

          using (var pen = new Pen(rootColor, 2.5f))
            g.DrawEllipse(pen, px - 8, py - 8, 16, 16);

          using (var font = new Font("Segoe UI", 8, FontStyle.Bold))
          using (var brush = new SolidBrush(rootColor))
          {
            string arrow = root.Direction > 0 ? "↗" : "↘";
            g.DrawString($"{arrow}x{i + 1}", font, brush, px - 12, py + 10);
          }
        }

        int negToPos = 0, posToNeg = 0;
        foreach (var r in _roots)
        {
          if (r.Direction > 0) negToPos++;
          else if (r.Direction < 0) posToNeg++;
        }

        int topOffset = (_showCriticalPoints && _criticalPoints != null && _criticalPoints.Count > 0)
            ? 30 : 10;

        using (var font = new Font("Segoe UI", 10, FontStyle.Bold))
        using (var brush = new SolidBrush(Color.FromArgb(30, 30, 40)))
        using (var bgBrush = new SolidBrush(Color.FromArgb(240, Color.White)))
        {
          string text = $"Корни: {_roots.Count}   ↗ {negToPos}   ↘ {posToNeg}";
          var size = g.MeasureString(text, font);
          g.FillRectangle(bgBrush, padLeft + 10, padTop + topOffset,
              size.Width + 12, size.Height + 8);
          using (var pen = new Pen(Color.Gray, 1))
            g.DrawRectangle(pen, padLeft + 10, padTop + topOffset,
                size.Width + 12, size.Height + 8);
          g.DrawString(text, font, brush, padLeft + 16, padTop + topOffset + 4);
        }
      }

      // Глобальные экстремумы и пошаговый просмотр итераций
      DrawGlobalExtrema(g, toPx, toPy, padLeft, padTop, plotW, plotH);

      if (_stepMode != 0)
        DrawStepOverlay(g, toPx, toPy, padLeft, padTop, plotW, plotH);

      // Информация внизу
      using (var font = new Font("Segoe UI", 9))
      using (var brush = new SolidBrush(fgColor))
      {
        string info = _stepMode != 0
            ? "← / → — шаги, Esc — все критические точки  |  ЛКМ — сдвиг  |  Колёсико — масштаб  |  ПКМ — сброс"
            : $"Zoom: {_zoom:F2}x  |  ЛКМ — сдвиг  |  Колёсико — масштаб  |  ПКМ — сброс";
        g.DrawString(info, font, brush, padLeft, H - 25);
      }
    }

    // ================== Глобальные экстремумы на графике ==================
    private void DrawGlobalExtrema(
        Graphics g,
        Func<double, float> toPx,
        Func<double, float> toPy,
        int padLeft, int padTop, int plotW, int plotH)
    {
      DrawGlobalMarker(g, _globalMin, "◆ ГЛОБ. MIN",
          Color.FromArgb(0, 140, 60),
          toPx, toPy, padLeft, padTop, plotW, plotH);

      DrawGlobalMarker(g, _globalMax, "◆ ГЛОБ. MAX",
          Color.FromArgb(130, 40, 170),
          toPx, toPy, padLeft, padTop, plotW, plotH);
    }

    private void DrawGlobalMarker(
        Graphics g,
        DichotomyResult result,
        string label,
        Color color,
        Func<double, float> toPx,
        Func<double, float> toPy,
        int padLeft, int padTop, int plotW, int plotH)
    {
      if (result == null) return;

      float px = toPx(result.XExtremum);
      float py = toPy(result.FExtremum);

      if (float.IsNaN(px) || float.IsNaN(py)) return;
      if (py < padTop - 80 || py > padTop + plotH + 80) return;

      PointF[] diamond =
      {
        new PointF(px, py - 9),
        new PointF(px + 9, py),
        new PointF(px, py + 9),
        new PointF(px - 9, py)
      };

      using (var fill = new SolidBrush(color))
        g.FillPolygon(fill, diamond);

      using (var pen = new Pen(Color.White, 2f))
        g.DrawPolygon(pen, diamond);

      using (var pen = new Pen(color, 2f))
        g.DrawPolygon(pen, diamond);

      // При пошаговом просмотре подписи глобальных точек убираем:
      // они перекрываются с панелью итераций в углу графика.
      if (_stepMode != 0) return;

      string text =
          $"{label}: ({result.XExtremum:F4}; {result.FExtremum:F4})";

      using (var font = new Font("Segoe UI", 8.5f, FontStyle.Bold))
      using (var brush = new SolidBrush(color))
      using (var bg = new SolidBrush(Color.FromArgb(238, Color.White)))
      using (var border = new Pen(color, 1f))
      {
        var size = g.MeasureString(text, font);

        float tx = px + 14;
        if (tx + size.Width + 8 > padLeft + plotW)
          tx = px - size.Width - 14;

        float ty = py - size.Height - 12;
        if (ty < padTop + 4)
          ty = py + 12;
        if (ty + size.Height + 4 > padTop + plotH)
          ty = py - size.Height - 4;

        g.FillRectangle(bg, tx - 4, ty - 2,
            size.Width + 8, size.Height + 4);
        g.DrawRectangle(border, tx - 4, ty - 2,
            size.Width + 8, size.Height + 4);
        g.DrawString(text, font, brush, tx, ty);
      }
    }

    // ================== Пошаговый просмотр на графике ==================
    private void DrawStepOverlay(
        Graphics g,
        Func<double, float> toPx,
        Func<double, float> toPy,
        int padLeft, int padTop, int plotW, int plotH)
    {
      var result = CurrentStepResult();
      if (result == null || result.Steps.Count == 0) return;

      int index = Math.Max(0,
          Math.Min(_currentStep, result.Steps.Count - 1));
      var step = result.Steps[index];

      Color color = _stepMode == 1
          ? Color.FromArgb(0, 140, 60)
          : Color.FromArgb(130, 40, 170);

      float ax = toPx(step.A);
      float bx = toPx(step.B);
      if (ax > bx)
      {
        float temp = ax;
        ax = bx;
        bx = temp;
      }

      using (var band = new SolidBrush(Color.FromArgb(30, color)))
        g.FillRectangle(band, ax, padTop,
            Math.Max(1f, bx - ax), plotH);

      using (var pen = new Pen(Color.FromArgb(140, color), 1.5f))
      {
        pen.DashStyle = DashStyle.Dash;
        g.DrawLine(pen, ax, padTop, ax, padTop + plotH);
        g.DrawLine(pen, bx, padTop, bx, padTop + plotH);
      }

      DrawStepDot(g, toPx(step.X1), toPy(step.F1),
          "x₁", Color.OrangeRed);
      DrawStepDot(g, toPx(step.X2), toPy(step.F2),
          "x₂", Color.OrangeRed);

      double fc = SafeEvalForm(step.C);
      if (!double.IsNaN(fc))
        DrawStepDot(g, toPx(step.C), toPy(fc), "C", Color.DimGray);

      string title = _stepMode == 1
          ? "ИТЕРАЦИИ: ГЛОБАЛЬНЫЙ МИНИМУМ"
          : "ИТЕРАЦИИ: ГЛОБАЛЬНЫЙ МАКСИМУМ";

      string line1 = result.AtBoundary
          ? "Экстремум на границе отрезка"
          : step.Number == 0
              ? result.Iterations == 0
                  ? (string.IsNullOrEmpty(step.Comment)
                      ? "Единственный шаг"
                      : step.Comment)
                  : $"Исходный отрезок (шагов: {result.Iterations})"
              : $"Шаг {step.Number} из {result.Iterations}";
      string line2 = $"A = {step.A:F6}    B = {step.B:F6}";
      string line3 = $"C = {step.C:F6}    |B − A| = {step.Interval:E3}";

      string line4 = string.IsNullOrEmpty(step.Comment)
          ? ""
          : $"«{step.Comment}»";

      using (var titleFont = new Font("Segoe UI", 9, FontStyle.Bold))
      using (var font = new Font("Consolas", 8.5f))
      using (var hintFont = new Font("Segoe UI", 7.5f, FontStyle.Italic))
      using (var titleBrush = new SolidBrush(color))
      using (var textBrush = new SolidBrush(Color.FromArgb(60, 60, 60)))
      using (var hintBrush = new SolidBrush(Color.Gray))
      using (var bg = new SolidBrush(Color.FromArgb(242, Color.White)))
      using (var border = new Pen(color, 1.5f))
      {
        float width = 0;
        width = Math.Max(width, g.MeasureString(title, titleFont).Width);
        width = Math.Max(width, g.MeasureString(line1, font).Width);
        width = Math.Max(width, g.MeasureString(line2, font).Width);
        width = Math.Max(width, g.MeasureString(line3, font).Width);
        if (line4 != "")
          width = Math.Max(width, g.MeasureString(line4, font).Width);

        string hint = "← / → — шаги, Esc — выход";
        width = Math.Max(width, g.MeasureString(hint, hintFont).Width);

        float boxW = width + 22;
        float boxX = padLeft + plotW - boxW - 10;

        float titleH = g.MeasureString(title, titleFont).Height;
        float textH = g.MeasureString(line1, font).Height;
        float hintH = g.MeasureString(hint, hintFont).Height;

        int textLines = line4 == "" ? 3 : 4;
        float boxH = titleH + textH * textLines + hintH + 20;
        float boxY = padTop + plotH - boxH - 10;

        g.FillRectangle(bg, boxX, boxY, boxW, boxH);
        g.DrawRectangle(border, boxX, boxY, boxW, boxH);

        float ty = boxY + 7;

        g.DrawString(title, titleFont, titleBrush, boxX + 10, ty);
        ty += titleH + 2;

        g.DrawString(line1, font, textBrush, boxX + 10, ty);
        ty += textH;

        g.DrawString(line2, font, textBrush, boxX + 10, ty);
        ty += textH;

        g.DrawString(line3, font, textBrush, boxX + 10, ty);
        ty += textH;

        if (line4 != "")
        {
          g.DrawString(line4, font, textBrush, boxX + 10, ty);
          ty += textH;
        }

        g.DrawString(hint, hintFont, hintBrush, boxX + 10, ty);
      }
    }

    private void DrawStepDot(
        Graphics g, float px, float py, string label, Color color)
    {
      if (float.IsNaN(px) || float.IsNaN(py)) return;

      using (var brush = new SolidBrush(color))
        g.FillEllipse(brush, px - 4, py - 4, 8, 8);

      using (var pen = new Pen(Color.White, 1.5f))
        g.DrawEllipse(pen, px - 4, py - 4, 8, 8);

      using (var font = new Font("Segoe UI", 7, FontStyle.Bold))
      using (var brush = new SolidBrush(color))
      {
        g.DrawString(label, font, brush, px + 5, py - 14);
      }
    }

    private double SafeEvalForm(double x)
    {
      if (_lastFunc == null) return double.NaN;

      try
      {
        double y = _lastFunc(x);
        if (double.IsNaN(y) || double.IsInfinity(y))
          return double.NaN;
        return y;
      }
      catch
      {
        return double.NaN;
      }
    }

    private string FormatNumber(double value)
    {
      if (Math.Abs(value) < 1e-10) return "0";
      if (Math.Abs(value) >= 1000 || Math.Abs(value) < 0.01)
        return value.ToString("E1");
      return value.ToString("F2");
    }

    // ================== Утилиты ==================
    private bool TryParseDouble(string text, out double value)
    {
      value = 0;
      text = text?.Trim().Replace(',', '.') ?? "";
      if (string.IsNullOrEmpty(text)) return false;

      string check = text;
      if (check.StartsWith("-") || check.StartsWith("+"))
        check = check.Substring(1);

      if (check.Length > 1 && check[0] == '0' && check[1] != '.')
        return false;

      if (!double.TryParse(text,
          NumberStyles.Any, CultureInfo.InvariantCulture, out value))
        return false;

      if (double.IsNaN(value) || double.IsInfinity(value))
        return false;

      return true;
    }

    // ================== Горячие клавиши ==================
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
      if (keyData == (Keys.Control | Keys.R))
      {
        Calculate(null, EventArgs.Empty);
        return true;
      }
      return base.ProcessCmdKey(ref msg, keyData);
    }
  }

  // Расширение для DoubleBuffered
  public static class ControlExtensions
  {
    public static void DoubleBuffered(this Control control, bool enabled)
    {
      var prop = typeof(Control).GetProperty("DoubleBuffered",
          System.Reflection.BindingFlags.Instance |
          System.Reflection.BindingFlags.NonPublic);
      prop?.SetValue(control, enabled, null);
    }
  }
}