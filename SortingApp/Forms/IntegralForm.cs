using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Windows.Forms;
using SortingApp.Numeric;
using SortingApp.Visualization;

namespace SortingApp.Forms
{
  /// <summary>
  /// Форма для вычисления определённого интеграла численными методами.
  /// </summary>
  public class IntegralForm : Form
  {
    // ================== Компоненты ==================
    private MenuStrip _menuStrip;

    private TextBox _txtFunction;
    private TextBox _txtA;
    private TextBox _txtB;
    private TextBox _txtEpsilon;

    private CheckBox _chkRectangle;
    private CheckBox _chkTrapezoid;
    private CheckBox _chkSimpson;

    private ComboBox _cmbMethod;
    private PictureBox _graph;
    private TextBox _txtResults;
    private ListBox _lstHistory;
    private Label _lblHistoryInfo;

    private ErrorProvider _errorProvider;
    private ToolStripMenuItem _miShowHistory;
    private ToolStripMenuItem _miPrevHistory;
    private ToolStripMenuItem _miNextHistory;
    private ToolStripMenuItem _miOptimalHistory;

    // ================== Состояние ==================
    private readonly IntegralVisualizer _visualizer = new IntegralVisualizer();
    private readonly Random _random = new Random();
    private readonly Dictionary<IntegralMethod, IntegralResult> _results =
        new Dictionary<IntegralMethod, IntegralResult>();
    private readonly List<IntegralMethod> _methodOrder = new List<IntegralMethod>
    {
      IntegralMethod.Rectangle,
      IntegralMethod.Trapezoid,
      IntegralMethod.Simpson
    };

    private Func<double, double> _currentFunction;
    private double _currentA;
    private double _currentB;
    private string _currentExpression;
    private IntegralMethod? _displayedMethod;
    private int _previewIndex = -1;
    private bool _showHistory;
    private bool _updatingHistory;

    private static readonly RandomCase[] RandomCases =
    {
      new RandomCase("x*x + 2*x - 1", -3, 3),
      new RandomCase("sin(x)", -6, 6),
      new RandomCase("cos(x)", -6, 6),
      new RandomCase("exp(x)", -1, 2),
      new RandomCase("x^3 - 2*x + 1", -3, 3),
      new RandomCase("sqrt(x)", 0, 4),
      new RandomCase("1/(1+x*x)", -4, 4),
      new RandomCase("log(x) + 2", 0.5, 5),
      new RandomCase("abs(x) - 1", -4, 4)
    };

    // ================== Конструктор ==================
    public IntegralForm()
    {
      InitializeUI();
    }

    // ================== Построение интерфейса ==================
    private void InitializeUI()
    {
      Text = "Вычисление определённого интеграла";
      Width = 1380;
      Height = 870;
      MinimumSize = new Size(1120, 720);
      StartPosition = FormStartPosition.CenterScreen;
      Font = new Font("Segoe UI", 9);
      BackColor = Color.FromArgb(245, 247, 250);
      DoubleBuffered = true;

      BuildMenu();

      // ---------- Левая панель ввода ----------
      var inputPanel = new Panel
      {
        Left = 10,
        Top = 30,
        Width = 330,
        Height = 770,
        BorderStyle = BorderStyle.FixedSingle,
        BackColor = Color.FromArgb(250, 251, 253),
        Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Bottom
      };

      int y = 12;

      var lblTitle = new Label
      {
        Text = "ПАРАМЕТРЫ ИНТЕГРАЛА",
        Left = 12,
        Top = y,
        Width = 300,
        Height = 22,
        Font = new Font("Segoe UI", 11, FontStyle.Bold),
        ForeColor = Color.FromArgb(0, 51, 102)
      };
      inputPanel.Controls.Add(lblTitle);
      y += 30;

      var lblFunction = new Label
      {
        Text = "Функция f(x):",
        Left = 12,
        Top = y,
        Width = 300,
        Height = 20,
        Font = new Font("Segoe UI", 9, FontStyle.Bold)
      };
      inputPanel.Controls.Add(lblFunction);
      y += 20;

      _txtFunction = new TextBox
      {
        Left = 12,
        Top = y,
        Width = 303,
        Text = "x*x",
        Font = new Font("Consolas", 10)
      };
      inputPanel.Controls.Add(_txtFunction);
      y += 26;

      var lblHint = new Label
      {
        Text = "Поддерживается: + - * / ^ ( ) | |\n" +
               "sin cos tan exp log sqrt abs, pi, e, x",
        Left = 12,
        Top = y,
        Width = 303,
        Height = 38,
        ForeColor = Color.Gray,
        Font = new Font("Segoe UI", 8, FontStyle.Italic)
      };
      inputPanel.Controls.Add(lblHint);
      y += 45;

      AddNumericField(inputPanel, "Левая граница a:", ref y, out _txtA, "0");
      AddNumericField(inputPanel, "Правая граница b:", ref y, out _txtB, "1");
      AddNumericField(inputPanel, "Точность ε:", ref y, out _txtEpsilon, "0.0001");

      y += 4;
      var lblMethods = new Label
      {
        Text = "МЕТОДЫ ВЫЧИСЛЕНИЯ:",
        Left = 12,
        Top = y,
        Width = 300,
        Height = 20,
        Font = new Font("Segoe UI", 9, FontStyle.Bold),
        ForeColor = Color.FromArgb(0, 51, 102)
      };
      inputPanel.Controls.Add(lblMethods);
      y += 24;

      _chkRectangle = new CheckBox
      {
        Text = "Метод прямоугольников",
        Left = 16,
        Top = y,
        Width = 295,
        Height = 22,
        Checked = true
      };
      inputPanel.Controls.Add(_chkRectangle);
      y += 24;

      _chkTrapezoid = new CheckBox
      {
        Text = "Метод трапеций",
        Left = 16,
        Top = y,
        Width = 295,
        Height = 22,
        Checked = true
      };
      inputPanel.Controls.Add(_chkTrapezoid);
      y += 24;

      _chkSimpson = new CheckBox
      {
        Text = "Метод парабол (Симпсона)",
        Left = 16,
        Top = y,
        Width = 295,
        Height = 22,
        Checked = true
      };
      inputPanel.Controls.Add(_chkSimpson);
      y += 32;

      var lblVisual = new Label
      {
        Text = "Метод графика:",
        Left = 12,
        Top = y,
        Width = 130,
        Height = 20
      };
      inputPanel.Controls.Add(lblVisual);

      _cmbMethod = new ComboBox
      {
        Left = 150,
        Top = y - 2,
        Width = 165,
        DropDownStyle = ComboBoxStyle.DropDownList,
        Enabled = false
      };
      _cmbMethod.SelectedIndexChanged += MethodCombo_SelectedIndexChanged;
      inputPanel.Controls.Add(_cmbMethod);
      y += 34;

      var lblResults = new Label
      {
        Text = "РЕЗУЛЬТАТЫ:",
        Left = 12,
        Top = y,
        Width = 300,
        Height = 20,
        Font = new Font("Segoe UI", 9, FontStyle.Bold),
        ForeColor = Color.FromArgb(0, 51, 102)
      };
      inputPanel.Controls.Add(lblResults);
      y += 22;

      _txtResults = new TextBox
      {
        Left = 12,
        Top = y,
        Width = 303,
        Height = 330,
        Multiline = true,
        ReadOnly = true,
        ScrollBars = ScrollBars.Vertical,
        WordWrap = false,
        BackColor = Color.FromArgb(248, 250, 253),
        Font = new Font("Consolas", 8.5f),
        Anchor = AnchorStyles.Top | AnchorStyles.Left |
                 AnchorStyles.Right | AnchorStyles.Bottom
      };
      inputPanel.Controls.Add(_txtResults);

      Controls.Add(inputPanel);

      // ---------- График ----------
      _graph = new PictureBox
      {
        Left = 352,
        Top = 30,
        Width = 650,
        Height = 770,
        BackColor = Color.White,
        BorderStyle = BorderStyle.FixedSingle,
        Anchor = AnchorStyles.Top | AnchorStyles.Left |
                 AnchorStyles.Right | AnchorStyles.Bottom
      };
      _graph.Paint += Graph_Paint;
      _graph.DoubleBuffered(true);
      Controls.Add(_graph);

      // ---------- Правая панель истории ----------
      var historyPanel = new Panel
      {
        Left = 1014,
        Top = 30,
        Width = 340,
        Height = 770,
        BorderStyle = BorderStyle.FixedSingle,
        BackColor = Color.FromArgb(250, 251, 253),
        Anchor = AnchorStyles.Top | AnchorStyles.Right | AnchorStyles.Bottom
      };

      var lblHistoryTitle = new Label
      {
        Text = "ИСТОРИЯ ПОДБОРА n",
        Left = 12,
        Top = 12,
        Width = 315,
        Height = 22,
        Font = new Font("Segoe UI", 11, FontStyle.Bold),
        ForeColor = Color.FromArgb(0, 51, 102)
      };
      historyPanel.Controls.Add(lblHistoryTitle);

      _lblHistoryInfo = new Label
      {
        Text = "Выберите строку, чтобы увидеть соответствующее разбиение.",
        Left = 12,
        Top = 36,
        Width = 315,
        Height = 36,
        ForeColor = Color.Gray,
        Font = new Font("Segoe UI", 8)
      };
      historyPanel.Controls.Add(_lblHistoryInfo);

      _lstHistory = new ListBox
      {
        Left = 10,
        Top = 76,
        Width = 318,
        Height = 545,
        Font = new Font("Consolas", 8.5f),
        IntegralHeight = false,
        HorizontalScrollbar = true,
        Anchor = AnchorStyles.Top | AnchorStyles.Left |
                 AnchorStyles.Right | AnchorStyles.Bottom
      };
      _lstHistory.SelectedIndexChanged += HistoryList_SelectedIndexChanged;
      historyPanel.Controls.Add(_lstHistory);

      var lblLegend = new Label
      {
        Text = "★ — оптимальное число разбиений\n" +
               "Δ — |I(n/2) − I(n)| к пред. n\n\n" +
               "Цветные пунктирные линии — все\n" +
               "варианты n из истории.\n" +
               "Меню «Действия» → «Показать\n" +
               "историю разбиений».\n\n" +
               "Стрелки меню листают историю.",
        Left = 12,
        Top = 630,
        Width = 315,
        Height = 125,
        ForeColor = Color.FromArgb(80, 80, 90),
        Font = new Font("Segoe UI", 8),
        Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom
      };
      historyPanel.Controls.Add(lblLegend);

      Controls.Add(historyPanel);

      MainMenuStrip = _menuStrip;
      Controls.Add(_menuStrip);

      _errorProvider = new ErrorProvider
      {
        BlinkStyle = ErrorBlinkStyle.NeverBlink,
        ContainerControl = this
      };
    }

    private void BuildMenu()
    {
      _menuStrip = new MenuStrip();

      var fileMenu = new ToolStripMenuItem("Файл");
      fileMenu.DropDownItems.Add("Выход", null, (s, e) => Close());
      _menuStrip.Items.Add(fileMenu);

      var actionMenu = new ToolStripMenuItem("Действия");
      actionMenu.DropDownItems.Add(
          new ToolStripMenuItem("Рассчитать", null, Calculate,
              Keys.Control | Keys.R));
      actionMenu.DropDownItems.Add(
          new ToolStripMenuItem("Сгенерировать данные", null, GenerateData,
              Keys.Control | Keys.G));
      actionMenu.DropDownItems.Add("Очистить", null, ClearAll);
      actionMenu.DropDownItems.Add(new ToolStripSeparator());

      _miShowHistory = new ToolStripMenuItem("Показать историю разбиений")
      {
        CheckOnClick = true
      };
      _miShowHistory.CheckedChanged += (s, e) =>
      {
        _showHistory = _miShowHistory.Checked;
        _graph.Invalidate();
      };
      actionMenu.DropDownItems.Add(_miShowHistory);

      _miPrevHistory = new ToolStripMenuItem(
          "Предыдущее разбиение", null, (s, e) => MoveHistory(-1))
      {
        Enabled = false
      };
      actionMenu.DropDownItems.Add(_miPrevHistory);

      _miNextHistory = new ToolStripMenuItem(
          "Следующее разбиение", null, (s, e) => MoveHistory(1))
      {
        Enabled = false
      };
      actionMenu.DropDownItems.Add(_miNextHistory);

      _miOptimalHistory = new ToolStripMenuItem(
          "Оптимальное разбиение", null, (s, e) => GoToOptimalHistory())
      {
        Enabled = false
      };
      actionMenu.DropDownItems.Add(_miOptimalHistory);

      _menuStrip.Items.Add(actionMenu);

      var examplesMenu = new ToolStripMenuItem("Примеры");
      examplesMenu.DropDownItems.Add("∫ x² dx на [0; 1]",
          null, (s, e) => ApplyExample("x*x", 0, 1, 0.00001));
      examplesMenu.DropDownItems.Add("∫ sin(x) dx на [0; π]",
          null, (s, e) => ApplyExample("sin(x)", 0, Math.PI, 0.00001));
      examplesMenu.DropDownItems.Add("∫ exp(x) dx на [0; 1]",
          null, (s, e) => ApplyExample("exp(x)", 0, 1, 0.00001));
      examplesMenu.DropDownItems.Add("∫ 1/(1+x²) dx на [0; 1]",
          null, (s, e) => ApplyExample("1/(1+x*x)", 0, 1, 0.00001));
      examplesMenu.DropDownItems.Add("∫ √x dx на [0; 1]",
          null, (s, e) => ApplyExample("sqrt(x)", 0, 1, 0.00001));
      _menuStrip.Items.Add(examplesMenu);

      var helpMenu = new ToolStripMenuItem("Справка");
      helpMenu.DropDownItems.Add("О программе", null, (s, e) =>
          MessageBox.Show(
              "ВЫЧИСЛЕНИЕ ОПРЕДЕЛЁННОГО ИНТЕГРАЛА\n\n" +
              "Методы:\n" +
              "• прямоугольников (средних точек);\n" +
              "• трапеций;\n" +
              "• парабол (Симпсона).\n\n" +
              "Для каждого метода число разбиений n\n" +
              "удваивается, пока |I_n - I_2n| < ε.\n" +
              "Перед остановкой значение проверяется\n" +
              "на независимых сетках n+2, n+4, n+6\n" +
              "(защита от алиасинга на осциллирующих\n" +
              "функциях).\n\n" +
              "Все варианты n сохраняются в истории\n" +
              "и могут быть показаны на графике.\n\n" +
              "Горячие клавиши:\n" +
              "Ctrl+R — рассчитать\n" +
              "Ctrl+G — сгенерировать данные",
              "О программе",
              MessageBoxButtons.OK,
              MessageBoxIcon.Information));
      _menuStrip.Items.Add(helpMenu);
    }

    private void AddNumericField(
        Panel parent, string label, ref int y,
        out TextBox textBox, string defaultValue)
    {
      var lbl = new Label
      {
        Text = label,
        Left = 12,
        Top = y,
        Width = 135,
        Height = 20
      };
      parent.Controls.Add(lbl);

      textBox = new TextBox
      {
        Left = 150,
        Top = y - 2,
        Width = 165,
        Text = defaultValue,
        TextAlign = HorizontalAlignment.Right,
        Font = new Font("Consolas", 9.5f)
      };
      parent.Controls.Add(textBox);

      y += 32;
    }

    // ================== Расчёт ==================
    private void Calculate(object sender, EventArgs e)
    {
      double a, b, epsilon;
      FunctionParser parser;
      Func<double, double> function;

      if (!ValidateInputs(out a, out b, out epsilon, out parser, out function))
        return;

      List<IntegralMethod> methods = GetSelectedMethods();
      if (methods.Count == 0)
      {
        MessageBox.Show(
            "Выберите хотя бы один метод вычисления интеграла.",
            "Нет выбранных методов",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning);
        return;
      }

      _results.Clear();
      _currentFunction = function;
      _currentA = a;
      _currentB = b;
      _currentExpression = _txtFunction.Text.Trim();

      var errors = new List<string>();
      Cursor = Cursors.WaitCursor;

      try
      {
        foreach (IntegralMethod method in methods)
        {
          try
          {
            IntegralResult result = IntegralSolver.Solve(
                function, a, b, epsilon, method);
            _results[method] = result;
          }
          catch (Exception ex)
          {
            errors.Add(IntegralSolver.GetMethodName(method) + ":\n" + ex.Message);
          }
        }
      }
      finally
      {
        Cursor = Cursors.Default;
      }

      if (_results.Count == 0)
      {
        ResetResults();
        MessageBox.Show(
            "Не удалось вычислить интеграл:\n\n" + string.Join("\n\n", errors),
            "Ошибка расчёта",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);
        return;
      }

      // Заполняем список методов, для которых есть результат.
      _updatingHistory = true;
      _cmbMethod.Items.Clear();
      foreach (IntegralMethod method in _methodOrder)
      {
        if (_results.ContainsKey(method))
          _cmbMethod.Items.Add(new MethodChoice(method));
      }
      _cmbMethod.Enabled = _cmbMethod.Items.Count > 0;
      if (_cmbMethod.Items.Count > 0)
      {
        _cmbMethod.SelectedIndex = 0;
        _displayedMethod = ((MethodChoice)_cmbMethod.SelectedItem).Method;
      }
      else
      {
        _displayedMethod = null;
      }
      _updatingHistory = false;

      _txtResults.Text = BuildResultsText();
      PopulateHistory();
      _graph.Invalidate();

      bool allConverged = true;
      foreach (IntegralResult result in _results.Values)
      {
        if (!result.Converged)
        {
          allConverged = false;
          break;
        }
      }

      string status = allConverged
          ? "Расчёт завершён. Точность достигнута."
          : "Расчёт завершён, но для части методов точность не достигнута.";
      statusUpdate(status);

      if (errors.Count > 0)
      {
        MessageBox.Show(
            "Некоторые методы завершились ошибкой:\n\n" +
            string.Join("\n\n", errors),
            "Предупреждение",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning);
      }
    }

    /// <summary>
    /// Проверка всех входных данных с подсветкой проблемных полей.
    /// </summary>
    private bool ValidateInputs(
        out double a, out double b, out double epsilon,
        out FunctionParser parser, out Func<double, double> function)
    {
      a = 0;
      b = 0;
      epsilon = 0;
      parser = null;
      function = null;

      ResetValidation();
      var errors = new List<string>();

      bool aOk = TryParseDouble(_txtA.Text, out a);
      if (!aOk)
        MarkError(_txtA, "Левая граница a должна быть числом.", errors);

      bool bOk = TryParseDouble(_txtB.Text, out b);
      if (!bOk)
        MarkError(_txtB, "Правая граница b должна быть числом.", errors);

      if (aOk && bOk && a >= b)
      {
        MarkError(_txtA, "Должно быть a < b.", errors);
        MarkError(_txtB, "Должно быть a < b.", errors);
      }

      bool epsilonOk = TryParseDouble(_txtEpsilon.Text, out epsilon);
      if (!epsilonOk)
      {
        MarkError(_txtEpsilon, "Точность ε должна быть числом.", errors);
      }
      else if (epsilon <= 0)
      {
        MarkError(_txtEpsilon, "Точность ε должна быть больше нуля.", errors);
      }

      if (aOk && bOk && epsilonOk && a < b)
      {
        try
        {
          parser = new FunctionParser(_txtFunction.Text);
          FunctionParser localParser = parser;
          function = x => localParser.Evaluate(x);

          // Проверяем, что функция определена на всём отрезке.
          IntegralSolver.ValidateFunction(function, a, b, 257);
        }
        catch (Exception ex)
        {
          parser = null;
          function = null;
          MarkError(_txtFunction,
              "Ошибка в функции: " + ex.Message, errors);
        }
      }

      if (errors.Count > 0)
      {
        MessageBox.Show(
            "Проверьте введённые данные:\n\n" + string.Join("\n", errors),
            "Ошибка ввода",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning);
        return false;
      }

      return true;
    }

    private void ResetValidation()
    {
      TextBox[] fields = { _txtFunction, _txtA, _txtB, _txtEpsilon };
      foreach (TextBox field in fields)
      {
        field.BackColor = Color.White;
        _errorProvider.SetError(field, string.Empty);
      }
    }

    private void MarkError(TextBox field, string message, List<string> errors)
    {
      field.BackColor = Color.MistyRose;
      _errorProvider.SetError(field, message);
      errors.Add("• " + message);
    }

    private List<IntegralMethod> GetSelectedMethods()
    {
      var methods = new List<IntegralMethod>();
      if (_chkRectangle.Checked)
        methods.Add(IntegralMethod.Rectangle);
      if (_chkTrapezoid.Checked)
        methods.Add(IntegralMethod.Trapezoid);
      if (_chkSimpson.Checked)
        methods.Add(IntegralMethod.Simpson);
      return methods;
    }

    private string BuildResultsText()
    {
      var builder = new StringBuilder();

      foreach (IntegralMethod method in _methodOrder)
      {
        IntegralResult result;
        if (!_results.TryGetValue(method, out result))
          continue;

        builder.AppendLine(IntegralSolver.GetMethodName(method));
        builder.AppendLine(new string('-', 38));
        builder.AppendLine("I ≈ " + FormatValue(result.Value));
        builder.AppendLine("n = " + result.N);
        builder.AppendLine("|I(n/2) - I(n)| ≈ " +
            FormatValue(result.ErrorEstimate));
        builder.AppendLine("Итераций: " + result.Iterations);
        builder.AppendLine(result.Converged
            ? "Точность достигнута"
            : "Точность НЕ достигнута");
        if (!result.Converged)
          builder.AppendLine($"(предел: n = {IntegralSolver.MaxPartitions})");
        builder.AppendLine();
      }

      return builder.ToString();
    }

    // ================== История ==================
    private void PopulateHistory()
    {
      _updatingHistory = true;
      _lstHistory.BeginUpdate();
      _lstHistory.Items.Clear();

      int selectedIndex = -1;
      IntegralResult result;

      if (_displayedMethod.HasValue &&
          _results.TryGetValue(_displayedMethod.Value, out result))
      {
        for (int i = 0; i < result.History.Count; i++)
        {
          PartitionHistoryEntry entry = result.History[i];
          string star = entry.IsOptimal ? "★" : " ";
          string difference = double.IsNaN(entry.Difference)
              ? "—"
              : FormatValue(entry.Difference);

          _lstHistory.Items.Add(string.Format(
              CultureInfo.InvariantCulture,
              "{0} n={1,6}  I={2,-16}  Δ={3}",
              star, entry.N, FormatValue(entry.Value), difference));
        }

        if (_lstHistory.Items.Count > 0)
        {
          selectedIndex = _lstHistory.Items.Count - 1;
          _previewIndex = selectedIndex;
        }
        else
        {
          _previewIndex = -1;
        }

        _lblHistoryInfo.Text =
            "Метод: " + IntegralSolver.GetMethodName(_displayedMethod.Value) +
            "\nВыберите строку для просмотра разбиения.";
      }
      else
      {
        _previewIndex = -1;
        _lblHistoryInfo.Text =
            "Выберите строку, чтобы увидеть соответствующее разбиение.";
      }

      _lstHistory.EndUpdate();
      if (selectedIndex >= 0)
        _lstHistory.SelectedIndex = selectedIndex;

      _updatingHistory = false;
      UpdateHistoryButtons();
    }

    private void UpdateHistoryButtons()
    {
      bool hasHistory = _lstHistory.Items.Count > 0;
      _miPrevHistory.Enabled = hasHistory;
      _miNextHistory.Enabled = hasHistory;

      // «Оптимальное разбиение» доступно только если сходимость
      // действительно была достигнута и звёздочка есть в истории.
      bool hasOptimal = false;
      IntegralResult result;
      if (_displayedMethod.HasValue &&
          _results.TryGetValue(_displayedMethod.Value, out result))
      {
        foreach (PartitionHistoryEntry entry in result.History)
        {
          if (entry.IsOptimal)
          {
            hasOptimal = true;
            break;
          }
        }
      }

      _miOptimalHistory.Enabled = hasHistory && hasOptimal;
    }

    private void HistoryList_SelectedIndexChanged(object sender, EventArgs e)
    {
      if (_updatingHistory)
        return;

      _previewIndex = _lstHistory.SelectedIndex;
      _graph.Invalidate();
    }

    private void MoveHistory(int delta)
    {
      if (!_displayedMethod.HasValue)
        return;

      IntegralResult result;
      if (!_results.TryGetValue(_displayedMethod.Value, out result))
        return;

      int count = result.History.Count;
      if (count == 0)
        return;

      int index = _previewIndex;
      if (index < 0 || index >= count)
        index = count - 1;

      index += delta;
      if (index < 0)
        index = 0;
      if (index >= count)
        index = count - 1;

      _previewIndex = index;
      _updatingHistory = true;
      _lstHistory.SelectedIndex = index;
      _updatingHistory = false;
      _graph.Invalidate();
    }

    private void GoToOptimalHistory()
    {
      if (_lstHistory.Items.Count == 0 || !_displayedMethod.HasValue)
        return;

      IntegralResult result;
      if (!_results.TryGetValue(_displayedMethod.Value, out result))
        return;

      // Ищем именно помеченное звёздочкой оптимальное разбиение,
      // а не просто последнюю строку списка.
      int index = -1;
      for (int i = 0; i < result.History.Count; i++)
      {
        if (result.History[i].IsOptimal)
        {
          index = i;
          break;
        }
      }

      if (index < 0)
        return;
      if (index >= _lstHistory.Items.Count)
        index = _lstHistory.Items.Count - 1;

      _previewIndex = index;
      _updatingHistory = true;
      _lstHistory.SelectedIndex = index;
      _updatingHistory = false;
      _graph.Invalidate();
    }

    private void MethodCombo_SelectedIndexChanged(object sender, EventArgs e)
    {
      if (_updatingHistory)
        return;

      MethodChoice choice = _cmbMethod.SelectedItem as MethodChoice;
      if (choice == null)
      {
        _displayedMethod = null;
        _previewIndex = -1;
        _graph.Invalidate();
        return;
      }

      _displayedMethod = choice.Method;
      PopulateHistory();
      _graph.Invalidate();
    }

    // ================== Отрисовка ==================
    private void Graph_Paint(object sender, PaintEventArgs e)
    {
      _visualizer.Draw(e.Graphics, _graph.ClientRectangle, BuildPlotData());
    }

    private IntegralPlotData BuildPlotData()
    {
      if (_currentFunction == null || !_displayedMethod.HasValue)
        return null;

      IntegralResult result;
      if (!_results.TryGetValue(_displayedMethod.Value, out result))
        return null;

      int n = result.N;
      double value = result.Value;
      bool isOptimal = result.Converged;

      if (_previewIndex >= 0 && _previewIndex < result.History.Count)
      {
        PartitionHistoryEntry entry = result.History[_previewIndex];
        n = entry.N;
        value = entry.Value;
        isOptimal = entry.IsOptimal;
      }

      return new IntegralPlotData
      {
        Function = _currentFunction,
        A = _currentA,
        B = _currentB,
        Epsilon = result.Epsilon,
        Expression = _currentExpression,
        Method = result.Method,
        N = n,
        Value = value,
        IsOptimal = isOptimal,
        History = result.History,
        PreviewIndex = _previewIndex,
        ShowHistory = _showHistory
      };
    }

    // ================== Генерация данных ==================
    private void GenerateData(object sender, EventArgs e)
    {
      RandomCase item = RandomCases[_random.Next(RandomCases.Length)];

      double a, b;
      GenerateRandomInterval(item.Min, item.Max, out a, out b);

      double[] epsilons = { 0.1, 0.05, 0.01, 0.005, 0.001, 0.0001 };
      double epsilon = epsilons[_random.Next(epsilons.Length)];

      _txtFunction.Text = item.Expression;
      _txtA.Text = a.ToString("0.##", CultureInfo.InvariantCulture);
      _txtB.Text = b.ToString("0.##", CultureInfo.InvariantCulture);
      _txtEpsilon.Text = epsilon.ToString("0.########", CultureInfo.InvariantCulture);

      if (!_chkRectangle.Checked &&
          !_chkTrapezoid.Checked &&
          !_chkSimpson.Checked)
      {
        _chkRectangle.Checked = true;
        _chkTrapezoid.Checked = true;
        _chkSimpson.Checked = true;
      }

      ResetResults();
      ResetValidation();
      statusUpdate("Сгенерированы случайные данные. Нажмите «Рассчитать».");
    }

    private void GenerateRandomInterval(
        double min, double max, out double a, out double b)
    {
      double length = max - min;
      if (length < 0.5)
        length = 0.5;

      a = min + _random.NextDouble() * length * 0.65;
      b = a + length * (0.15 + 0.60 * _random.NextDouble());

      if (b > max)
        b = max;
      if (b - a < length * 0.1)
        b = Math.Min(max, a + length * 0.2);

      a = Math.Round(a, 2);
      b = Math.Round(b, 2);

      if (a >= b)
      {
        a = min;
        b = max;
      }
    }

    // ================== Примеры и очистка ==================
    private void ApplyExample(
        string expression, double a, double b, double epsilon)
    {
      _txtFunction.Text = expression;
      _txtA.Text = a.ToString("0.############", CultureInfo.InvariantCulture);
      _txtB.Text = b.ToString("0.############", CultureInfo.InvariantCulture);
      _txtEpsilon.Text = epsilon.ToString("0.########", CultureInfo.InvariantCulture);

      ResetValidation();
      Calculate(null, EventArgs.Empty);
    }

    private void ClearAll(object sender, EventArgs e)
    {
      if (MessageBox.Show(
          "Очистить введённые данные и результаты?",
          "Подтверждение",
          MessageBoxButtons.YesNo,
          MessageBoxIcon.Question) != DialogResult.Yes)
        return;

      _txtFunction.Text = "x*x";
      _txtA.Text = "0";
      _txtB.Text = "1";
      _txtEpsilon.Text = "0.0001";

      _chkRectangle.Checked = true;
      _chkTrapezoid.Checked = true;
      _chkSimpson.Checked = true;

      _miShowHistory.Checked = false;
      _showHistory = false;

      ResetResults();
      ResetValidation();
      statusUpdate("Данные очищены.");
    }

    private void ResetResults()
    {
      _results.Clear();
      _currentFunction = null;
      _currentExpression = null;
      _displayedMethod = null;
      _previewIndex = -1;

      _updatingHistory = true;
      _cmbMethod.Items.Clear();
      _cmbMethod.Enabled = false;
      _lstHistory.Items.Clear();
      _updatingHistory = false;

      _txtResults.Text = string.Empty;
      _lblHistoryInfo.Text =
          "Выберите строку, чтобы увидеть соответствующее разбиение.";
      UpdateHistoryButtons();
      _graph.Invalidate();
    }

    // ================== Утилиты ==================
    private static bool TryParseDouble(string text, out double value)
    {
      value = 0;
      if (string.IsNullOrWhiteSpace(text))
        return false;

      text = text.Trim().Replace(',', '.');
      if (!double.TryParse(
          text, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
        return false;

      return !double.IsNaN(value) && !double.IsInfinity(value);
    }

    private static string FormatValue(double value)
    {
      if (double.IsNaN(value) || double.IsInfinity(value))
        return "—";
      return value.ToString("G10", CultureInfo.InvariantCulture);
    }

    private void statusUpdate(string text)
    {
      Text = "Вычисление определённого интеграла — " + text;
    }

    private sealed class MethodChoice
    {
      public IntegralMethod Method { get; private set; }

      public MethodChoice(IntegralMethod method)
      {
        Method = method;
      }

      public override string ToString()
      {
        return IntegralSolver.GetMethodName(Method);
      }
    }

    private sealed class RandomCase
    {
      public string Expression { get; private set; }
      public double Min { get; private set; }
      public double Max { get; private set; }

      public RandomCase(string expression, double min, double max)
      {
        Expression = expression;
        Min = min;
        Max = max;
      }
    }
  }
}
