using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;
using SortingApp.Numeric;
using SortingApp.Visualization;

namespace SortingApp.Forms
{
  /// <summary>
  /// Форма для поиска минимума функции двух переменных
  /// методом покоординатного спуска.
  /// </summary>
  public class CoordinateDescentForm : Form
  {
    // ================== Компоненты ==================
    private MenuStrip _menuStrip;
    private ToolStripMenuItem _miShowContours;
    private ToolStripMenuItem _miShowTrajectory;

    private TextBox _txtFunction;
    private TextBox _txtX0;
    private TextBox _txtY0;
    private TextBox _txtEpsilon;
    private TextBox _txtStep;
    private TextBox _txtMaxIterations;

    private Label _lblStatus;
    private TextBox _txtResults;
    private DataGridView _gridSteps;
    private Panel _graphPanel;
    private ErrorProvider _errorProvider;

    // ================== Состояние ==================
    private readonly CoordinateDescentVisualizer _visualizer =
        new CoordinateDescentVisualizer();
    private CoordinateDescentResult _result;
    private Func<double, double, double> _lastFunction;
    private string _lastExpression = string.Empty;
    private bool _updatingFields;

    private sealed class ExampleData
    {
      public string Expression { get; set; }
      public double X0 { get; set; }
      public double Y0 { get; set; }
      public double Epsilon { get; set; }
      public double Step { get; set; }
      public int MaxIterations { get; set; }
      public string Caption { get; set; }
    }

    private static readonly ExampleData[] Examples =
    {
      new ExampleData
      {
        Expression = "(x - 1)^2 + 2*(y + 2)^2",
        X0 = 0, Y0 = 0, Epsilon = 0.001, Step = 1, MaxIterations = 200,
        Caption = "квадратичная функция с минимумом в точке (1; −2)"
      },
      new ExampleData
      {
        Expression = "(x + y - 3)^2 + 2*(x - y)^2",
        X0 = -2, Y0 = 3, Epsilon = 0.001, Step = 1, MaxIterations = 200,
        Caption = "квадратичная функция с минимумом в точке (1,5; 1,5)"
      },
      new ExampleData
      {
        Expression = "(x^2 + y^2 - 1)^2 + (x - 1)^2",
        X0 = -1, Y0 = 2, Epsilon = 0.0001, Step = 0.5, MaxIterations = 500,
        Caption = "функция с криволинейной долиной — минимум (1; 0)"
      }
    };

    private sealed class BufferedPanel : Panel
    {
      public BufferedPanel()
      {
        DoubleBuffered = true;
        ResizeRedraw = true;
      }
    }

    // ================== Конструктор ==================
    public CoordinateDescentForm()
    {
      InitializeUI();
      LoadExample(0, false);
    }

    // ================== Построение интерфейса ==================
    private void InitializeUI()
    {
      Text = "Метод покоординатного спуска";
      Width = 1440;
      Height = 900;
      MinimumSize = new Size(1160, 760);
      StartPosition = FormStartPosition.CenterScreen;
      Font = new Font("Segoe UI", 9);
      BackColor = Color.FromArgb(245, 247, 250);
      DoubleBuffered = true;

      BuildMenu();

      int clientWidth = ClientSize.Width;
      int clientHeight = ClientSize.Height;

      // ---------- Левая панель ввода ----------
      var leftPanel = new Panel
      {
        Left = 10,
        Top = 30,
        Width = 340,
        Height = clientHeight - 40,
        BorderStyle = BorderStyle.FixedSingle,
        BackColor = Color.FromArgb(250, 251, 253),
        Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Bottom
      };

      var lblTitle = new Label
      {
        Text = "МЕТОД ПОКООРДИНАТНОГО СПУСКА",
        Left = 12,
        Top = 10,
        Width = 316,
        Height = 24,
        Font = new Font("Segoe UI", 10.5f, FontStyle.Bold),
        ForeColor = Color.FromArgb(0, 51, 102)
      };
      leftPanel.Controls.Add(lblTitle);

      leftPanel.Controls.Add(new Label
      {
        Text = "ФУНКЦИЯ f(x, y)",
        Left = 12,
        Top = 42,
        Width = 316,
        Height = 18,
        Font = new Font("Segoe UI", 9, FontStyle.Bold),
        ForeColor = Color.FromArgb(0, 51, 102)
      });

      leftPanel.Controls.Add(new Label
      {
        Text = "Выражение:",
        Left = 12,
        Top = 64,
        Width = 316,
        Height = 18
      });

      _txtFunction = new TextBox
      {
        Left = 12,
        Top = 84,
        Width = 316,
        Font = new Font("Consolas", 10)
      };
      leftPanel.Controls.Add(_txtFunction);

      leftPanel.Controls.Add(new Label
      {
        Text = "Поддерживается: + - * / ^ ( ), | |,\n" +
               "sin cos tan exp log sqrt abs, x, y, pi, e.",
        Left = 12,
        Top = 112,
        Width = 316,
        Height = 32,
        ForeColor = Color.Gray,
        Font = new Font("Segoe UI", 8, FontStyle.Italic)
      });

      leftPanel.Controls.Add(new Label
      {
        Text = "НАЧАЛЬНАЯ ТОЧКА И ПАРАМЕТРЫ",
        Left = 12,
        Top = 152,
        Width = 316,
        Height = 18,
        Font = new Font("Segoe UI", 9, FontStyle.Bold),
        ForeColor = Color.FromArgb(0, 51, 102)
      });

      leftPanel.Controls.Add(new Label
      {
        Text = "x₀:",
        Left = 12,
        Top = 183,
        Width = 26,
        Height = 20
      });
      _txtX0 = new TextBox
      {
        Left = 40,
        Top = 180,
        Width = 82,
        TextAlign = HorizontalAlignment.Right,
        Font = new Font("Consolas", 9.5f)
      };
      leftPanel.Controls.Add(_txtX0);

      leftPanel.Controls.Add(new Label
      {
        Text = "y₀:",
        Left = 146,
        Top = 183,
        Width = 26,
        Height = 20
      });
      _txtY0 = new TextBox
      {
        Left = 174,
        Top = 180,
        Width = 82,
        TextAlign = HorizontalAlignment.Right,
        Font = new Font("Consolas", 9.5f)
      };
      leftPanel.Controls.Add(_txtY0);

      leftPanel.Controls.Add(new Label
      {
        Text = "Точность ε:",
        Left = 12,
        Top = 217,
        Width = 82,
        Height = 20
      });
      _txtEpsilon = new TextBox
      {
        Left = 96,
        Top = 214,
        Width = 70,
        TextAlign = HorizontalAlignment.Right,
        Font = new Font("Consolas", 9.5f)
      };
      leftPanel.Controls.Add(_txtEpsilon);

      leftPanel.Controls.Add(new Label
      {
        Text = "Шаг h:",
        Left = 184,
        Top = 217,
        Width = 48,
        Height = 20
      });
      _txtStep = new TextBox
      {
        Left = 236,
        Top = 214,
        Width = 70,
        TextAlign = HorizontalAlignment.Right,
        Font = new Font("Consolas", 9.5f)
      };
      leftPanel.Controls.Add(_txtStep);

      leftPanel.Controls.Add(new Label
      {
        Text = "Макс. итераций:",
        Left = 12,
        Top = 251,
        Width = 118,
        Height = 20
      });
      _txtMaxIterations = new TextBox
      {
        Left = 134,
        Top = 248,
        Width = 64,
        TextAlign = HorizontalAlignment.Right,
        Font = new Font("Consolas", 9.5f)
      };
      leftPanel.Controls.Add(_txtMaxIterations);

      leftPanel.Controls.Add(new Label
      {
        Text = "1...5000",
        Left = 204,
        Top = 251,
        Width = 90,
        Height = 18,
        ForeColor = Color.Gray,
        Font = new Font("Segoe UI", 8, FontStyle.Italic)
      });

      leftPanel.Controls.Add(new Label
      {
        Text = "Поочерёдно минимизируется f по X (при фиксированном Y),\n" +
               "затем по Y (при фиксированном X). Остановка:\n" +
               "|Δx| ≤ ε и |Δy| ≤ ε.",
        Left = 12,
        Top = 282,
        Width = 316,
        Height = 44,
        ForeColor = Color.Gray,
        Font = new Font("Segoe UI", 8, FontStyle.Italic)
      });

      _lblStatus = new Label
      {
        Text = "Готово.",
        Left = 12,
        Top = 334,
        Width = 316,
        Height = 54,
        ForeColor = Color.FromArgb(0, 100, 0),
        Font = new Font("Segoe UI", 8.5f)
      };
      leftPanel.Controls.Add(_lblStatus);

      leftPanel.Controls.Add(new Label
      {
        Text = "РЕЗУЛЬТАТ",
        Left = 12,
        Top = 398,
        Width = 316,
        Height = 18,
        Font = new Font("Segoe UI", 9, FontStyle.Bold),
        ForeColor = Color.FromArgb(0, 51, 102)
      });

      _txtResults = new TextBox
      {
        Left = 12,
        Top = 420,
        Width = 316,
        Height = Math.Max(100, leftPanel.Height - 434),
        Multiline = true,
        ReadOnly = true,
        ScrollBars = ScrollBars.Both,
        WordWrap = false,
        BackColor = Color.FromArgb(245, 250, 255),
        Font = new Font("Consolas", 8.5f),
        Anchor = AnchorStyles.Top | AnchorStyles.Left |
                 AnchorStyles.Right | AnchorStyles.Bottom
      };
      leftPanel.Controls.Add(_txtResults);

      Controls.Add(leftPanel);

      // ---------- Правая часть: график и таблица шагов ----------
      int rightLeft = 360;
      int rightWidth = clientWidth - rightLeft - 10;

      var lblGraphTitle = new Label
      {
        Text = "ЛИНИИ УРОВНЯ f(x, y) И ТРАЕКТОРИЯ ПОКООРДИНАТНОГО СПУСКА",
        Left = rightLeft,
        Top = 34,
        Width = 650,
        Height = 20,
        Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
        ForeColor = Color.FromArgb(0, 51, 102)
      };
      Controls.Add(lblGraphTitle);

      var lblGraphHint = new Label
      {
        Text = "Синий — шаг по X, оранжевый — шаг по Y",
        Left = rightLeft + 430,
        Top = 36,
        Width = Math.Max(120, rightWidth - 430),
        Height = 18,
        TextAlign = ContentAlignment.MiddleRight,
        ForeColor = Color.Gray,
        Font = new Font("Segoe UI", 8, FontStyle.Italic),
        Anchor = AnchorStyles.Top | AnchorStyles.Right
      };
      Controls.Add(lblGraphHint);

      int graphTop = 62;
      int graphHeight = Math.Max(240, clientHeight - graphTop - 260);
      _graphPanel = new BufferedPanel
      {
        Left = rightLeft,
        Top = graphTop,
        Width = rightWidth,
        Height = graphHeight,
        BackColor = Color.White,
        BorderStyle = BorderStyle.FixedSingle,
        Anchor = AnchorStyles.Top | AnchorStyles.Left |
                 AnchorStyles.Right | AnchorStyles.Bottom
      };
      _graphPanel.Paint += GraphPanel_Paint;
      Controls.Add(_graphPanel);

      var bottomPanel = new Panel
      {
        Left = rightLeft,
        Top = _graphPanel.Bottom + 8,
        Width = rightWidth,
        Height = Math.Max(170, clientHeight - (_graphPanel.Bottom + 8) - 10),
        BackColor = Color.FromArgb(245, 247, 250),
        Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom
      };

      bottomPanel.Controls.Add(new Label
      {
        Text = "ШАГИ СПУСКА (итерации)",
        Left = 0,
        Top = 0,
        Width = 400,
        Height = 18,
        Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
        ForeColor = Color.FromArgb(0, 51, 102)
      });

      _gridSteps = new DataGridView
      {
        Left = 0,
        Top = 22,
        Width = bottomPanel.Width,
        Height = Math.Max(120, bottomPanel.Height - 22),
        BackgroundColor = Color.White,
        BorderStyle = BorderStyle.FixedSingle,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        AllowUserToResizeRows = false,
        ReadOnly = true,
        RowHeadersVisible = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        SelectionMode = DataGridViewSelectionMode.FullRowSelect,
        MultiSelect = false,
        ColumnHeadersHeight = 28,
        EnableHeadersVisualStyles = false,
        Font = new Font("Consolas", 9),
        Anchor = AnchorStyles.Top | AnchorStyles.Left |
                 AnchorStyles.Right | AnchorStyles.Bottom
      };
      _gridSteps.ColumnHeadersDefaultCellStyle.BackColor =
          Color.FromArgb(225, 235, 246);
      _gridSteps.ColumnHeadersDefaultCellStyle.ForeColor =
          Color.FromArgb(0, 51, 102);
      _gridSteps.ColumnHeadersDefaultCellStyle.Font =
          new Font("Segoe UI", 8.5f, FontStyle.Bold);
      _gridSteps.ColumnHeadersDefaultCellStyle.Alignment =
          DataGridViewContentAlignment.MiddleCenter;
      _gridSteps.DefaultCellStyle.Alignment =
          DataGridViewContentAlignment.MiddleRight;
      _gridSteps.DefaultCellStyle.SelectionBackColor =
          Color.FromArgb(200, 220, 245);
      _gridSteps.DefaultCellStyle.SelectionForeColor = Color.Black;
      _gridSteps.AlternatingRowsDefaultCellStyle.BackColor =
          Color.FromArgb(249, 251, 253);

      AddStepColumn("Итерация", 12, DataGridViewContentAlignment.MiddleCenter);
      AddStepColumn("x", 17, DataGridViewContentAlignment.MiddleRight);
      AddStepColumn("y", 17, DataGridViewContentAlignment.MiddleRight);
      AddStepColumn("f(x, y)", 23, DataGridViewContentAlignment.MiddleRight);
      AddStepColumn("Δx", 15, DataGridViewContentAlignment.MiddleRight);
      AddStepColumn("Δy", 15, DataGridViewContentAlignment.MiddleRight);

      bottomPanel.Controls.Add(_gridSteps);
      Controls.Add(bottomPanel);

      _errorProvider = new ErrorProvider
      {
        BlinkStyle = ErrorBlinkStyle.NeverBlink,
        ContainerControl = this
      };

      _txtFunction.TextChanged += Input_TextChanged;
      _txtX0.TextChanged += Input_TextChanged;
      _txtY0.TextChanged += Input_TextChanged;
      _txtEpsilon.TextChanged += Input_TextChanged;
      _txtStep.TextChanged += Input_TextChanged;
      _txtMaxIterations.TextChanged += Input_TextChanged;
    }

    private void AddStepColumn(
        string header, int fillWeight, DataGridViewContentAlignment alignment)
    {
      _gridSteps.Columns.Add(new DataGridViewTextBoxColumn
      {
        HeaderText = header,
        FillWeight = fillWeight,
        SortMode = DataGridViewColumnSortMode.NotSortable,
        DefaultCellStyle = new DataGridViewCellStyle
        {
          Alignment = alignment
        }
      });
    }

    private void BuildMenu()
    {
      _menuStrip = new MenuStrip();

      var fileMenu = new ToolStripMenuItem("Файл");
      fileMenu.DropDownItems.Add("Сохранить график...", null, SaveGraph);
      fileMenu.DropDownItems.Add("Экспорт результатов (CSV)...", null, ExportCsv);
      fileMenu.DropDownItems.Add(new ToolStripSeparator());
      fileMenu.DropDownItems.Add("Выход", null, (s, e) => Close());

      var calcMenu = new ToolStripMenuItem("Расчёт");
      calcMenu.DropDownItems.Add(new ToolStripMenuItem(
          "Рассчитать", null, Calculate, Keys.F5));
      calcMenu.DropDownItems.Add("Сбросить результаты", null, (s, e) =>
          ClearResults("Результаты сброшены."));
      calcMenu.DropDownItems.Add(new ToolStripSeparator());

      var examplesMenu = new ToolStripMenuItem("Примеры");
      examplesMenu.DropDownItems.Add(
          "1. Квадратичная функция — минимум (1; −2)",
          null, (s, e) => LoadExample(0, true));
      examplesMenu.DropDownItems.Add(
          "2. Квадратичная с перекрёстным членом — минимум (1,5; 1,5)",
          null, (s, e) => LoadExample(1, true));
      examplesMenu.DropDownItems.Add(
          "3. Криволинейная долина — минимум (1; 0)",
          null, (s, e) => LoadExample(2, true));
      calcMenu.DropDownItems.Add(examplesMenu);

      var viewMenu = new ToolStripMenuItem("Вид");
      _miShowContours = new ToolStripMenuItem("Линии уровня")
      {
        Checked = true,
        CheckOnClick = true
      };
      _miShowContours.CheckedChanged += (s, e) => _graphPanel.Invalidate();
      viewMenu.DropDownItems.Add(_miShowContours);

      _miShowTrajectory = new ToolStripMenuItem("Траектория спуска")
      {
        Checked = true,
        CheckOnClick = true
      };
      _miShowTrajectory.CheckedChanged += (s, e) => _graphPanel.Invalidate();
      viewMenu.DropDownItems.Add(_miShowTrajectory);

      var helpMenu = new ToolStripMenuItem("Справка");
      helpMenu.DropDownItems.Add("О методе", null, (s, e) =>
          MessageBox.Show(
              "МЕТОД ПОКООРДИНАТНОГО СПУСКА\n\n" +
              "Ищет локальный минимум функции f(x, y).\n\n" +
              "Алгоритм:\n" +
              "1. Выбирается начальная точка (x₀; y₀).\n" +
              "2. При фиксированном y минимизируется f(x, y) по x\n" +
              "   методом золотого сечения на локализованном интервале.\n" +
              "3. При фиксированном x минимизируется f(x, y) по y.\n" +
              "4. Шаги 2–3 повторяются, пока |Δx| > ε или |Δy| > ε.\n\n" +
              "Начальный шаг h задаёт ширину первого интервала\n" +
              "локализации; при спуске интервал расширяется.\n" +
              "Метод находит локальный минимум: для функций с несколькими\n" +
              "минимумами результат зависит от начальной точки.\n\n" +
              "Формат функции: + - * / ^ ( ), | |, sin cos tan exp log\n" +
              "sqrt abs, переменные x и y, константы pi и e.\n" +
              "Пример: (x - 1)^2 + 2*(y + 2)^2\n\n" +
              "На графике: линии уровня f(x, y) и траектория спуска\n" +
              "(синие отрезки — шаги по X, оранжевые — по Y).\n\n" +
              "F5 — рассчитать.",
              "О методе", MessageBoxButtons.OK, MessageBoxIcon.Information));

      _menuStrip.Items.Add(fileMenu);
      _menuStrip.Items.Add(calcMenu);
      _menuStrip.Items.Add(viewMenu);
      _menuStrip.Items.Add(helpMenu);
      MainMenuStrip = _menuStrip;
      Controls.Add(_menuStrip);
    }

    // ================== Примеры и ввод ==================
    private void LoadExample(int index, bool autoCalculate)
    {
      if (index < 0 || index >= Examples.Length)
        return;

      ExampleData example = Examples[index];
      _updatingFields = true;
      try
      {
        _txtFunction.Text = example.Expression;
        _txtX0.Text = FormatNumber(example.X0, "G12");
        _txtY0.Text = FormatNumber(example.Y0, "G12");
        _txtEpsilon.Text = FormatNumber(example.Epsilon, "G12");
        _txtStep.Text = FormatNumber(example.Step, "G12");
        _txtMaxIterations.Text = example.MaxIterations.ToString(
            CultureInfo.InvariantCulture);
      }
      finally
      {
        _updatingFields = false;
      }

      ClearFieldErrors();
      ClearResults("Загружен пример: " + example.Caption +
          ". Нажмите «Расчёт → Рассчитать» (F5).");

      if (autoCalculate)
        Calculate(null, EventArgs.Empty);
    }

    private void Input_TextChanged(object sender, EventArgs e)
    {
      if (_updatingFields)
        return;

      var field = sender as TextBox;
      if (field != null)
      {
        field.BackColor = Color.White;
        _errorProvider.SetError(field, string.Empty);
      }

      ClearResults(
          "Параметры изменены. Нажмите «Расчёт → Рассчитать» (F5).");
    }

    private void ClearFieldErrors()
    {
      foreach (TextBox field in new[]
          { _txtFunction, _txtX0, _txtY0, _txtEpsilon, _txtStep, _txtMaxIterations })
      {
        field.BackColor = Color.White;
        _errorProvider.SetError(field, string.Empty);
      }
    }

    private void SetFieldError(TextBox field, string message)
    {
      field.BackColor = Color.MistyRose;
      _errorProvider.SetError(field, message);
    }

    private void ClearResults(string statusText)
    {
      _result = null;
      _lastFunction = null;
      _lastExpression = string.Empty;
      _txtResults.Clear();
      _gridSteps.Rows.Clear();

      if (statusText != null)
      {
        _lblStatus.ForeColor = Color.FromArgb(0, 100, 0);
        _lblStatus.Text = statusText;
      }

      if (_graphPanel != null)
        _graphPanel.Invalidate();
    }

    // ================== Расчёт ==================
    private void Calculate(object sender, EventArgs e)
    {
      string expression;
      Func<double, double, double> function;
      double x0, y0, epsilon, step;
      int maxIterations;
      List<string> errors;

      if (!TryReadInputs(out expression, out function,
              out x0, out y0, out epsilon, out step, out maxIterations, out errors))
      {
        ClearResults("Ошибка ввода: исправьте выделенные поля.");
        _lblStatus.ForeColor = Color.FromArgb(150, 40, 40);
        MessageBox.Show(
            "Проверьте введённые данные:\n\n" +
            string.Join("\n", errors.GetRange(0, Math.Min(12, errors.Count))),
            "Ошибка ввода", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return;
      }

      CoordinateDescentResult result;
      try
      {
        result = CoordinateDescentSolver.Minimize(
            function, x0, y0, epsilon, step, maxIterations);
      }
      catch (Exception ex)
      {
        ClearResults("Ошибка расчёта.");
        _lblStatus.ForeColor = Color.FromArgb(150, 40, 40);
        MessageBox.Show(
            "Не удалось выполнить расчёт:\n" + ex.Message,
            "Ошибка расчёта", MessageBoxButtons.OK, MessageBoxIcon.Error);
        return;
      }

      _result = result;
      _lastFunction = function;
      _lastExpression = expression;

      PopulateResults(result, expression, epsilon);
      _graphPanel.Invalidate();
    }

    private bool TryReadInputs(
        out string expression,
        out Func<double, double, double> function,
        out double x0, out double y0, out double epsilon, out double step,
        out int maxIterations, out List<string> errors)
    {
      expression = string.Empty;
      function = null;
      x0 = y0 = epsilon = step = 0;
      maxIterations = 0;
      errors = new List<string>();

      ClearFieldErrors();

      expression = _txtFunction.Text.Trim();
      if (expression.Length == 0)
      {
        SetFieldError(_txtFunction, "Введите выражение f(x, y).");
        errors.Add("Функция: введите выражение f(x, y).");
      }
      else
      {
        try
        {
          var parser = new FunctionParser(expression);
          function = (x, y) => parser.Evaluate(x, y);
        }
        catch (Exception ex)
        {
          SetFieldError(_txtFunction, ex.Message);
          errors.Add("Функция: " + ex.Message);
        }
      }

      bool xOk = TryParseDouble(_txtX0.Text, out x0);
      if (!xOk)
      {
        SetFieldError(_txtX0, "Введите число.");
        errors.Add("Начальная точка x₀: введите число.");
      }

      bool yOk = TryParseDouble(_txtY0.Text, out y0);
      if (!yOk)
      {
        SetFieldError(_txtY0, "Введите число.");
        errors.Add("Начальная точка y₀: введите число.");
      }

      bool epsOk = TryParseDouble(_txtEpsilon.Text, out epsilon);
      if (!epsOk)
      {
        SetFieldError(_txtEpsilon, "Введите число.");
        errors.Add("Точность ε: введите положительное число.");
      }
      else if (epsilon <= 0)
      {
        SetFieldError(_txtEpsilon, "Точность должна быть больше 0.");
        errors.Add("Точность ε должна быть больше 0.");
      }

      bool stepOk = TryParseDouble(_txtStep.Text, out step);
      if (!stepOk)
      {
        SetFieldError(_txtStep, "Введите число.");
        errors.Add("Начальный шаг h: введите положительное число.");
      }
      else if (step <= 0)
      {
        SetFieldError(_txtStep, "Шаг должен быть больше 0.");
        errors.Add("Начальный шаг h должен быть больше 0.");
      }

      bool maxOk = int.TryParse(_txtMaxIterations.Text.Trim(),
          NumberStyles.Integer, CultureInfo.InvariantCulture, out maxIterations);
      if (!maxOk || maxIterations < 1 || maxIterations > 5000)
      {
        SetFieldError(_txtMaxIterations, "Целое число от 1 до 5000.");
        errors.Add("Макс. итераций: целое число от 1 до 5000.");
      }

      if (function != null && xOk && yOk)
      {
        try
        {
          double startValue = function(x0, y0);
          if (double.IsNaN(startValue) || double.IsInfinity(startValue))
          {
            SetFieldError(_txtFunction,
                "Функция не определена в начальной точке.");
            errors.Add(string.Format(CultureInfo.InvariantCulture,
                "Функция не определена в начальной точке ({0:G8}; {1:G8}).",
                x0, y0));
          }
        }
        catch (Exception ex)
        {
          SetFieldError(_txtFunction,
              "Ошибка функции в начальной точке.");
          errors.Add(string.Format(CultureInfo.InvariantCulture,
              "Не удалось вычислить f({0:G8}; {1:G8}): {2}",
              x0, y0, ex.Message));
        }
      }

      return errors.Count == 0;
    }

    private void PopulateResults(
        CoordinateDescentResult result, string expression, double epsilon)
    {
      _txtResults.Text = BuildResultsText(result, expression, epsilon);

      _gridSteps.Rows.Clear();
      if (result.Steps != null)
      {
        foreach (CoordinateDescentStep step in result.Steps)
        {
          _gridSteps.Rows.Add(
              step.Iteration.ToString(CultureInfo.InvariantCulture),
              FormatNumber(step.XEnd, "G10"),
              FormatNumber(step.YEnd, "G10"),
              FormatNumber(step.FEnd, "G10"),
              FormatNumber(step.DeltaX, "G7"),
              FormatNumber(step.DeltaY, "G7"));
        }
      }

      if (result.Converged)
      {
        _lblStatus.ForeColor = Color.FromArgb(0, 100, 0);
        _lblStatus.Text = string.Format(CultureInfo.InvariantCulture,
            "Расчёт завершён: минимум найден.\n" +
            "Итераций: {0}, f* = {1:G10}.\n" +
            "Достигнута точность ε = {2:G6}.",
            result.Iterations, result.FunctionValue, epsilon);
      }
      else
      {
        _lblStatus.ForeColor = Color.FromArgb(165, 85, 0);
        _lblStatus.Text = string.Format(CultureInfo.InvariantCulture,
            "Достигнут лимит итераций ({0}):\n" +
            "заданная точность не достигнута.\n" +
            "Текущее f = {1:G10}.",
            result.Iterations, result.FunctionValue);
      }
    }

    private string BuildResultsText(
        CoordinateDescentResult result, string expression, double epsilon)
    {
      var sb = new StringBuilder();
      sb.AppendLine("Метод покоординатного спуска");
      sb.AppendLine(new string('-', 44));
      sb.AppendLine("Функция: f(x, y) = " + expression);
      sb.AppendLine("Начальная точка: (" +
          FormatNumber(result.InitialX, "G10") + "; " +
          FormatNumber(result.InitialY, "G10") + ")");
      sb.AppendLine("f(x₀, y₀) = " +
          FormatNumber(result.InitialFunctionValue, "G10"));
      sb.AppendLine();
      sb.AppendLine("Найденный минимум:");
      sb.AppendLine("  x* = " + FormatNumber(result.X, "G12"));
      sb.AppendLine("  y* = " + FormatNumber(result.Y, "G12"));
      sb.AppendLine("  f(x*, y*) = " + FormatNumber(result.FunctionValue, "G12"));
      sb.AppendLine();
      sb.AppendLine("Итераций: " + result.Iterations.ToString(
          CultureInfo.InvariantCulture));
      sb.AppendLine("Вычислений функции: " + result.FunctionEvaluations.ToString(
          CultureInfo.InvariantCulture));
      sb.AppendLine("Время: " + result.ElapsedMs.ToString(
          "0.###", CultureInfo.InvariantCulture) + " мс");
      sb.AppendLine("Точность ε: " + FormatNumber(epsilon, "G8"));
      sb.AppendLine("Статус: " + (result.Converged
          ? "достигнута заданная точность"
          : result.StopReason));
      return sb.ToString();
    }

    private void GraphPanel_Paint(object sender, PaintEventArgs e)
    {
      var data = new CoordinateDescentPlotData
      {
        Function = _lastFunction,
        Result = _result,
        ShowContours = _miShowContours == null || _miShowContours.Checked,
        ShowTrajectory = _miShowTrajectory == null || _miShowTrajectory.Checked
      };
      _visualizer.Draw(e.Graphics, _graphPanel.ClientRectangle, data);
    }

    // ================== Сохранение и экспорт ==================
    private void SaveGraph(object sender, EventArgs e)
    {
      if (_result == null)
      {
        MessageBox.Show("Сначала выполните расчёт.", "Нет данных",
            MessageBoxButtons.OK, MessageBoxIcon.Information);
        return;
      }

      using (var dialog = new SaveFileDialog())
      {
        dialog.Filter = "PNG (*.png)|*.png|JPEG (*.jpg;*.jpeg)|*.jpg;*.jpeg";
        dialog.FileName = "coordinate_descent_graph";
        if (dialog.ShowDialog(this) != DialogResult.OK)
          return;

        try
        {
          using (var bitmap = new Bitmap(_graphPanel.Width, _graphPanel.Height))
          {
            _graphPanel.DrawToBitmap(bitmap,
                new Rectangle(0, 0, _graphPanel.Width, _graphPanel.Height));
            string extension = Path.GetExtension(dialog.FileName).ToLowerInvariant();
            ImageFormat format = extension == ".jpg" || extension == ".jpeg"
                ? ImageFormat.Jpeg
                : ImageFormat.Png;
            bitmap.Save(dialog.FileName, format);
          }

          MessageBox.Show("График сохранён!", "Готово",
              MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
          MessageBox.Show("Не удалось сохранить график:\n" + ex.Message,
              "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
      }
    }

    private void ExportCsv(object sender, EventArgs e)
    {
      if (_result == null)
      {
        MessageBox.Show("Сначала выполните расчёт.", "Нет данных",
            MessageBoxButtons.OK, MessageBoxIcon.Information);
        return;
      }

      using (var dialog = new SaveFileDialog())
      {
        dialog.Filter = "CSV (*.csv)|*.csv";
        dialog.FileName = "coordinate_descent_results";
        if (dialog.ShowDialog(this) != DialogResult.OK)
          return;

        try
        {
          using (var writer = new StreamWriter(dialog.FileName, false,
              new UTF8Encoding(true)))
          {
            writer.Write(BuildCsv());
          }

          MessageBox.Show("Результаты сохранены!", "Готово",
              MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
          MessageBox.Show("Не удалось сохранить результаты:\n" + ex.Message,
              "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
      }
    }

    private string BuildCsv()
    {
      if (_result == null)
        return string.Empty;

      var sb = new StringBuilder();
      sb.AppendLine("Метод;Покоординатный спуск");
      sb.AppendLine("Функция;" + CsvQuote(_lastExpression));
      sb.AppendLine("Начальная точка x0;" +
          FormatNumber(_result.InitialX, "G12"));
      sb.AppendLine("Начальная точка y0;" +
          FormatNumber(_result.InitialY, "G12"));
      sb.AppendLine("f(x0, y0);" +
          FormatNumber(_result.InitialFunctionValue, "G12"));
      sb.AppendLine("x*;" + FormatNumber(_result.X, "G12"));
      sb.AppendLine("y*;" + FormatNumber(_result.Y, "G12"));
      sb.AppendLine("f(x*, y*);" +
          FormatNumber(_result.FunctionValue, "G12"));
      sb.AppendLine("Итераций;" + _result.Iterations.ToString(
          CultureInfo.InvariantCulture));
      sb.AppendLine("Вычислений функции;" +
          _result.FunctionEvaluations.ToString(CultureInfo.InvariantCulture));
      sb.AppendLine("Статус;" + CsvQuote(_result.StopReason));
      sb.AppendLine();
      sb.AppendLine("Итерация;x;y;f(x,y);dx;dy");

      foreach (CoordinateDescentStep step in _result.Steps)
      {
        sb.AppendLine(string.Join(";",
            step.Iteration.ToString(CultureInfo.InvariantCulture),
            FormatNumber(step.XEnd, "G12"),
            FormatNumber(step.YEnd, "G12"),
            FormatNumber(step.FEnd, "G12"),
            FormatNumber(step.DeltaX, "G10"),
            FormatNumber(step.DeltaY, "G10")));
      }

      return sb.ToString();
    }

    private static string CsvQuote(string value)
    {
      if (value == null)
        return string.Empty;

      if (value.IndexOfAny(new[] { ';', '"', '\n', '\r' }) < 0)
        return value;

      return "\"" + value.Replace("\"", "\"\"") + "\"";
    }

    // ================== Утилиты ==================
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

    private static string FormatNumber(double value, string format)
    {
      if (double.IsNaN(value) || double.IsInfinity(value))
        return "—";
      if (value == 0)
        value = 0;
      return value.ToString(format, CultureInfo.InvariantCulture);
    }
  }
}
