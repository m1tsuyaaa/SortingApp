using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text;
using System.Windows.Forms;
using SortingApp.Models;
using SortingApp.Numeric;
using SortingApp.Services;
using SortingApp.Visualization;

namespace SortingApp.Forms
{
  /// <summary>
  /// Форма для аппроксимации табличных данных методом наименьших квадратов.
  /// </summary>
  public class LeastSquaresForm : Form
  {
    // ================== Компоненты ==================
    private MenuStrip _menuStrip;

    private TextBox _txtGoogleUrl;
    private TextBox _txtCount;
    private TextBox _txtA;
    private TextBox _txtB;
    private TextBox _txtNoise;
    private ComboBox _cmbFunction;

    private DataGridView _grid;
    private PictureBox _graph;
    private TextBox _txtResults;
    private Label _lblStatus;

    private ErrorProvider _errorProvider;
    private ToolStripMenuItem _miShowLinear;
    private ToolStripMenuItem _miShowQuadratic;

    // ================== Состояние ==================
    private readonly LeastSquaresVisualizer _visualizer =
        new LeastSquaresVisualizer();
    private LeastSquaresResult _linearResult;
    private LeastSquaresResult _quadraticResult;
    private bool _showLinear = true;
    private bool _showQuadratic = true;
    private bool _updatingGrid;

    // ================== Конструктор ==================
    public LeastSquaresForm()
    {
      InitializeUI();

      // Начальный пример: точки на прямой y = 2x + 1.
      SetGridPoints(CreateLineExample());
      _lblStatus.Text =
          "Загружен пример прямой y = 2x + 1. Нажмите «Рассчитать».";
    }

    // ================== Построение интерфейса ==================
    private void InitializeUI()
    {
      Text = "Метод наименьших квадратов";
      Width = 1440;
      Height = 880;
      MinimumSize = new Size(1150, 720);
      StartPosition = FormStartPosition.CenterScreen;
      Font = new Font("Segoe UI", 9);
      BackColor = Color.FromArgb(245, 247, 250);
      DoubleBuffered = true;

      BuildMenu();

      // ---------- Левая панель ----------
      var leftPanel = new Panel
      {
        Left = 10,
        Top = 30,
        Width = 470,
        Height = 790,
        BorderStyle = BorderStyle.FixedSingle,
        BackColor = Color.FromArgb(250, 251, 253),
        Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Bottom
      };

      var lblTitle = new Label
      {
        Text = "МЕТОД НАИМЕНЬШИХ КВАДРАТОВ",
        Left = 12,
        Top = 10,
        Width = 440,
        Height = 24,
        Font = new Font("Segoe UI", 11, FontStyle.Bold),
        ForeColor = Color.FromArgb(0, 51, 102)
      };
      leftPanel.Controls.Add(lblTitle);

      var lblGoogle = new Label
      {
        Text = "Google-таблица (ссылка или ID):",
        Left = 12,
        Top = 38,
        Width = 440,
        Height = 18,
        Font = new Font("Segoe UI", 9, FontStyle.Bold)
      };
      leftPanel.Controls.Add(lblGoogle);

      _txtGoogleUrl = new TextBox
      {
        Left = 12,
        Top = 57,
        Width = 440,
        Font = new Font("Consolas", 8.5f)
      };
      leftPanel.Controls.Add(_txtGoogleUrl);

      var lblGoogleHint = new Label
      {
        Text = "Нужна публичная таблица: «Доступ: все, у кого есть ссылка».\n" +
               "Первый лист, первые два столбца: x и y.",
        Left = 12,
        Top = 84,
        Width = 440,
        Height = 34,
        ForeColor = Color.Gray,
        Font = new Font("Segoe UI", 8, FontStyle.Italic)
      };
      leftPanel.Controls.Add(lblGoogleHint);

      var lblGeneration = new Label
      {
        Text = "ГЕНЕРАЦИЯ ДАННЫХ",
        Left = 12,
        Top = 126,
        Width = 440,
        Height = 20,
        Font = new Font("Segoe UI", 9, FontStyle.Bold),
        ForeColor = Color.FromArgb(0, 51, 102)
      };
      leftPanel.Controls.Add(lblGeneration);

      AddGenerationLabel(leftPanel, "N:", 12, 150);
      _txtCount = AddGenerationTextBox(leftPanel, 35, 148, 55, "15");

      AddGenerationLabel(leftPanel, "a:", 100, 150);
      _txtA = AddGenerationTextBox(leftPanel, 120, 148, 70, "-5");

      AddGenerationLabel(leftPanel, "b:", 200, 150);
      _txtB = AddGenerationTextBox(leftPanel, 220, 148, 70, "5");

      AddGenerationLabel(leftPanel, "Шум:", 300, 150);
      _txtNoise = AddGenerationTextBox(leftPanel, 342, 148, 110, "0.5");

      var lblFunction = new Label
      {
        Text = "Функция:",
        Left = 12,
        Top = 182,
        Width = 65,
        Height = 20
      };
      leftPanel.Controls.Add(lblFunction);

      _cmbFunction = new ComboBox
      {
        Left = 78,
        Top = 180,
        Width = 376,
        DropDownStyle = ComboBoxStyle.DropDownList
      };
      _cmbFunction.Items.Add(new FunctionChoice(
          "y = 2x + 1 (линейная)", GeneratedFunctionKind.Linear));
      _cmbFunction.Items.Add(new FunctionChoice(
          "y = x² - 3x + 2 (квадратичная)", GeneratedFunctionKind.Quadratic));
      _cmbFunction.Items.Add(new FunctionChoice(
          "y = sin(x)", GeneratedFunctionKind.Sine));
      _cmbFunction.Items.Add(new FunctionChoice(
          "y = exp(x/2)", GeneratedFunctionKind.Exponential));
      _cmbFunction.SelectedIndex = 0;
      leftPanel.Controls.Add(_cmbFunction);

      var lblNoiseHint = new Label
      {
        Text = "Шум задаётся как амплитуда случайного отклонения по y.",
        Left = 12,
        Top = 206,
        Width = 440,
        Height = 18,
        ForeColor = Color.Gray,
        Font = new Font("Segoe UI", 8, FontStyle.Italic)
      };
      leftPanel.Controls.Add(lblNoiseHint);

      var lblPoints = new Label
      {
        Text = "ТОЧКИ (x, y):",
        Left = 12,
        Top = 234,
        Width = 440,
        Height = 20,
        Font = new Font("Segoe UI", 9, FontStyle.Bold),
        ForeColor = Color.FromArgb(0, 51, 102)
      };
      leftPanel.Controls.Add(lblPoints);

      _grid = new DataGridView
      {
        Left = 12,
        Top = 255,
        Width = 440,
        Height = 255,
        BackgroundColor = Color.White,
        BorderStyle = BorderStyle.FixedSingle,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = true,
        RowHeadersVisible = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        SelectionMode = DataGridViewSelectionMode.CellSelect,
        MultiSelect = false,
        EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2,
        ColumnHeadersHeight = 26,
        Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
      };

      var columnX = new DataGridViewTextBoxColumn
      {
        HeaderText = "x",
        Name = "columnX",
        ValueType = typeof(double),
        FillWeight = 50,
        DefaultCellStyle = new DataGridViewCellStyle
        {
          Format = "G",
          Alignment = DataGridViewContentAlignment.MiddleRight
        }
      };

      var columnY = new DataGridViewTextBoxColumn
      {
        HeaderText = "y",
        Name = "columnY",
        ValueType = typeof(double),
        FillWeight = 50,
        DefaultCellStyle = new DataGridViewCellStyle
        {
          Format = "G",
          Alignment = DataGridViewContentAlignment.MiddleRight
        }
      };

      _grid.Columns.AddRange(new DataGridViewColumn[] { columnX, columnY });
      _grid.CellValidating += Grid_CellValidating;
      _grid.CellParsing += Grid_CellParsing;
      _grid.CellEndEdit += Grid_CellEndEdit;
      _grid.RowsRemoved += Grid_RowsRemoved;
      _grid.DataError += Grid_DataError;

      var gridMenu = new ContextMenuStrip();
      gridMenu.Items.Add("Добавить точку", null, AddPoint);
      gridMenu.Items.Add("Удалить точку", null, DeletePoint);
      _grid.ContextMenuStrip = gridMenu;
      leftPanel.Controls.Add(_grid);

      var lblResults = new Label
      {
        Text = "РЕЗУЛЬТАТЫ:",
        Left = 12,
        Top = 518,
        Width = 440,
        Height = 20,
        Font = new Font("Segoe UI", 9, FontStyle.Bold),
        ForeColor = Color.FromArgb(0, 51, 102)
      };
      leftPanel.Controls.Add(lblResults);

      _txtResults = new TextBox
      {
        Left = 12,
        Top = 539,
        Width = 440,
        Height = 188,
        Multiline = true,
        ReadOnly = true,
        ScrollBars = ScrollBars.Both,
        WordWrap = false,
        BackColor = Color.FromArgb(248, 250, 253),
        Font = new Font("Consolas", 8.5f),
        Anchor = AnchorStyles.Top | AnchorStyles.Left |
                 AnchorStyles.Right | AnchorStyles.Bottom
      };
      leftPanel.Controls.Add(_txtResults);

      _lblStatus = new Label
      {
        Text = "Готово.",
        Left = 12,
        Top = 735,
        Width = 440,
        Height = 45,
        ForeColor = Color.FromArgb(0, 100, 0),
        Font = new Font("Segoe UI", 8),
        Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom
      };
      leftPanel.Controls.Add(_lblStatus);

      Controls.Add(leftPanel);

      // ---------- График ----------
      _graph = new PictureBox
      {
        Left = 492,
        Top = 30,
        Width = 920,
        Height = 790,
        BackColor = Color.White,
        BorderStyle = BorderStyle.FixedSingle,
        Anchor = AnchorStyles.Top | AnchorStyles.Left |
                 AnchorStyles.Right | AnchorStyles.Bottom
      };
      _graph.Paint += Graph_Paint;
      _graph.DoubleBuffered(true);
      Controls.Add(_graph);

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
      fileMenu.DropDownItems.Add("Загрузить из Excel...", null, LoadFromExcel);
      fileMenu.DropDownItems.Add("Загрузить из Google...", null, LoadFromGoogle);
      fileMenu.DropDownItems.Add(new ToolStripSeparator());
      fileMenu.DropDownItems.Add("Выход", null, (s, e) => Close());
      _menuStrip.Items.Add(fileMenu);

      var dataMenu = new ToolStripMenuItem("Данные");
      dataMenu.DropDownItems.Add("Добавить точку", null, AddPoint);
      dataMenu.DropDownItems.Add("Удалить точку", null, DeletePoint);
      dataMenu.DropDownItems.Add(new ToolStripSeparator());
      dataMenu.DropDownItems.Add("Сгенерировать", null, GenerateData);
      dataMenu.DropDownItems.Add("Очистить", null, ClearAll);
      _menuStrip.Items.Add(dataMenu);

      var calcMenu = new ToolStripMenuItem("Расчёт");
      calcMenu.DropDownItems.Add(
          new ToolStripMenuItem("Рассчитать", null, Calculate,
              Keys.Control | Keys.R));
      calcMenu.DropDownItems.Add(new ToolStripSeparator());

      _miShowLinear = new ToolStripMenuItem("Показывать линейную (n=1)")
      {
        Checked = true,
        CheckOnClick = true
      };
      _miShowLinear.CheckedChanged += (s, e) =>
      {
        _showLinear = _miShowLinear.Checked;
        _graph.Invalidate();
      };
      calcMenu.DropDownItems.Add(_miShowLinear);

      _miShowQuadratic = new ToolStripMenuItem("Показывать квадратичную (n=2)")
      {
        Checked = true,
        CheckOnClick = true
      };
      _miShowQuadratic.CheckedChanged += (s, e) =>
      {
        _showQuadratic = _miShowQuadratic.Checked;
        _graph.Invalidate();
      };
      calcMenu.DropDownItems.Add(_miShowQuadratic);
      _menuStrip.Items.Add(calcMenu);

      var examplesMenu = new ToolStripMenuItem("Примеры");
      examplesMenu.DropDownItems.Add(
          "Прямая y = 2x + 1",
          null, (s, e) => ApplyExample(CreateLineExample()));
      examplesMenu.DropDownItems.Add(
          "Парабола y = x² - 3x + 2",
          null, (s, e) => ApplyExample(CreateParabolaExample()));
      examplesMenu.DropDownItems.Add(
          "Парабола с шумом",
          null, (s, e) => GenerateExample(
              GeneratedFunctionKind.Quadratic, 15, -3, 4, 0.6));
      examplesMenu.DropDownItems.Add(
          "Синус с шумом",
          null, (s, e) => GenerateExample(
              GeneratedFunctionKind.Sine, 18, -5, 5, 0.25));
      _menuStrip.Items.Add(examplesMenu);

      var helpMenu = new ToolStripMenuItem("Справка");
      helpMenu.DropDownItems.Add("О программе", null, (s, e) =>
          MessageBox.Show(
              "МЕТОД НАИМЕНЬШИХ КВАДРАТОВ\n\n" +
              "Строятся две модели:\n" +
              "• линейная f(x) = a0 + a1·x (n=1);\n" +
              "• квадратичная f(x) = a0 + a1·x + a2·x² (n=2).\n\n" +
              "Коэффициенты находятся из нормальной системы\n" +
              "уравнений методом Гаусса с выбором главного\n" +
              "элемента. Для каждой модели считается SSE.\n\n" +
              "Данные можно ввести вручную, загрузить из Excel\n" +
              "(.xlsx), CSV или публичной Google-таблицы.\n\n" +
              "Горячая клавиша Ctrl+R — рассчитать.",
              "О программе",
              MessageBoxButtons.OK,
              MessageBoxIcon.Information));
      _menuStrip.Items.Add(helpMenu);
    }

    private void AddGenerationLabel(
        Panel panel, string text, int left, int top)
    {
      panel.Controls.Add(new Label
      {
        Text = text,
        Left = left,
        Top = top,
        Width = 40,
        Height = 20
      });
    }

    private TextBox AddGenerationTextBox(
        Panel panel, int left, int top, int width, string value)
    {
      var textBox = new TextBox
      {
        Left = left,
        Top = top,
        Width = width,
        Text = value,
        TextAlign = HorizontalAlignment.Right,
        Font = new Font("Consolas", 9.5f)
      };
      panel.Controls.Add(textBox);
      return textBox;
    }

    // ================== Работа с таблицей ==================
    private void SetGridPoints(IList<Point2D> points)
    {
      _updatingGrid = true;
      _grid.Rows.Clear();

      if (points != null)
      {
        foreach (Point2D point in points)
          _grid.Rows.Add(point.X, point.Y);
      }

      _updatingGrid = false;
      ResetResults();
      RefreshPlotFromGrid();
    }

    private void AddPoint(object sender, EventArgs e)
    {
      int index = _grid.Rows.Add();
      _grid.CurrentCell = _grid.Rows[index].Cells[0];
      _grid.BeginEdit(true);
      _lblStatus.Text = "Добавьте значения x и y.";
    }

    private void DeletePoint(object sender, EventArgs e)
    {
      if (_grid.CurrentRow == null || _grid.CurrentRow.IsNewRow)
      {
        MessageBox.Show(
            "Выберите точку в таблице, которую нужно удалить.",
            "Удаление точки",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
        return;
      }

      _grid.Rows.Remove(_grid.CurrentRow);
      _lblStatus.Text = "Точка удалена. Нажмите «Рассчитать».";
    }

    private void ClearAll(object sender, EventArgs e)
    {
      if (MessageBox.Show(
          "Очистить таблицу и результаты?",
          "Подтверждение",
          MessageBoxButtons.YesNo,
          MessageBoxIcon.Question) != DialogResult.Yes)
        return;

      _updatingGrid = true;
      _grid.Rows.Clear();
      _updatingGrid = false;

      ResetResults();
      ClearValidation();
      RefreshPlotFromGrid();
      _lblStatus.Text = "Таблица очищена.";
    }

    /// <summary>
    /// Разбирает введённый текст независимо от региональных настроек:
    /// принимаются и точка, и запятая как десятичный разделитель,
    /// а пустая ячейка сохраняется как null.
    /// </summary>
    private void Grid_CellParsing(
        object sender, DataGridViewCellParsingEventArgs e)
    {
      if (e.RowIndex < 0 || e.ColumnIndex < 0)
        return;

      string text = e.Value == null
          ? string.Empty
          : e.Value.ToString().Trim();

      if (text.Length == 0)
      {
        e.Value = null;
        e.ParsingApplied = true;
        return;
      }

      double value;
      if (TryParseDouble(text, out value))
      {
        e.Value = value;
        e.ParsingApplied = true;
      }
    }

    private void Grid_CellValidating(
        object sender, DataGridViewCellValidatingEventArgs e)
    {
      if (e.RowIndex < 0 || e.ColumnIndex < 0)
        return;

      string text = e.FormattedValue == null
          ? string.Empty
          : e.FormattedValue.ToString().Trim();

      if (text.Length == 0)
      {
        _grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Style.BackColor =
            Color.White;
        _grid.Rows[e.RowIndex].ErrorText = string.Empty;
        return;
      }

      double value;
      if (!TryParseDouble(text, out value))
      {
        e.Cancel = true;
        _grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Style.BackColor =
            Color.MistyRose;
        string column = e.ColumnIndex == 0 ? "x" : "y";
        _grid.Rows[e.RowIndex].ErrorText =
            "Введите число в столбце " + column + ".";
        _lblStatus.Text =
            "Ошибка: в строке " + (e.RowIndex + 1) +
            " значение не является числом.";
        return;
      }

      _grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Style.BackColor =
          Color.White;
      _grid.Rows[e.RowIndex].ErrorText = string.Empty;
    }

    private void Grid_CellEndEdit(
        object sender, DataGridViewCellEventArgs e)
    {
      if (_updatingGrid)
        return;

      if (e.RowIndex >= 0 && e.RowIndex < _grid.Rows.Count)
        _grid.Rows[e.RowIndex].ErrorText = string.Empty;

      OnGridDataChanged();
    }

    private void Grid_RowsRemoved(
        object sender, DataGridViewRowsRemovedEventArgs e)
    {
      if (_updatingGrid)
        return;

      OnGridDataChanged();
    }

    private void Grid_DataError(
        object sender, DataGridViewDataErrorEventArgs e)
    {
      e.ThrowException = false;
      _lblStatus.Text = "Ошибка ввода в таблице: " +
          (e.Exception == null ? "некорректное значение" : e.Exception.Message);
    }

    private void OnGridDataChanged()
    {
      _linearResult = null;
      _quadraticResult = null;
      _txtResults.Text = string.Empty;
      _lblStatus.Text = "Данные изменены. Нажмите «Рассчитать».";
      _graph.Invalidate();
    }

    private List<Point2D> CollectValidPoints()
    {
      var points = new List<Point2D>();

      foreach (DataGridViewRow row in _grid.Rows)
      {
        if (row.IsNewRow)
          continue;

        double x, y;
        if (TryGetCellDouble(row, 0, out x) &&
            TryGetCellDouble(row, 1, out y))
        {
          points.Add(new Point2D(x, y));
        }
      }

      return points;
    }

    private bool TryReadPoints(
        out List<Point2D> points, out List<string> errors)
    {
      points = new List<Point2D>();
      errors = new List<string>();

      foreach (DataGridViewRow row in _grid.Rows)
      {
        if (row.IsNewRow)
          continue;

        string xText = GetCellText(row, 0);
        string yText = GetCellText(row, 1);

        if (xText.Length == 0 && yText.Length == 0)
          continue;

        int rowNumber = row.Index + 1;

        if (xText.Length == 0 || yText.Length == 0)
        {
          errors.Add("Строка " + rowNumber +
              ": должны быть заполнены оба поля x и y.");
          row.ErrorText = "Заполните оба поля.";
          continue;
        }

        double x, y;
        bool xOk = TryParseDouble(xText, out x);
        bool yOk = TryParseDouble(yText, out y);

        if (!xOk || !yOk)
        {
          errors.Add("Строка " + rowNumber +
              ": значения x и y должны быть числами.");
          row.ErrorText = "Некорректное число.";
          continue;
        }

        row.ErrorText = string.Empty;
        points.Add(new Point2D(x, y));
      }

      return errors.Count == 0;
    }

    private static string GetCellText(DataGridViewRow row, int column)
    {
      if (row.Cells[column].Value == null)
        return string.Empty;
      return row.Cells[column].Value.ToString().Trim();
    }

    private static bool TryGetCellDouble(
        DataGridViewRow row, int column, out double value)
    {
      value = 0;
      object cellValue = row.Cells[column].Value;

      if (cellValue == null)
        return false;

      if (cellValue is double)
      {
        value = (double)cellValue;
        return !double.IsNaN(value) && !double.IsInfinity(value);
      }

      if (cellValue is int || cellValue is long || cellValue is float ||
          cellValue is decimal || cellValue is short || cellValue is byte)
      {
        value = Convert.ToDouble(cellValue, CultureInfo.InvariantCulture);
        return true;
      }

      return TryParseDouble(cellValue.ToString(), out value);
    }

    // ================== Расчёт ==================
    private void Calculate(object sender, EventArgs e)
    {
      if (!_grid.EndEdit())
      {
        MessageBox.Show(
            "Исправьте некорректные значения в таблице.",
            "Ошибка ввода",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning);
        return;
      }

      List<Point2D> points;
      List<string> errors;

      if (!TryReadPoints(out points, out errors))
      {
        string message = "Проверьте таблицу:\n\n" +
            string.Join("\n", errors);
        MessageBox.Show(message, "Ошибка данных",
            MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return;
      }

      if (points.Count < 2)
      {
        _linearResult = null;
        _quadraticResult = null;
        _txtResults.Text = string.Empty;
        _graph.Invalidate();
        MessageBox.Show(
            "Для линейной аппроксимации нужно минимум 2 точки, " +
            "для квадратичной — 3.",
            "Недостаточно данных",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning);
        return;
      }

      _linearResult = LeastSquaresSolver.FitLinear(points);
      _quadraticResult = LeastSquaresSolver.FitQuadratic(points);

      int duplicates = CountDuplicatePoints(points);
      _txtResults.Text = BuildResultsText(points, duplicates);
      _graph.Invalidate();

      if (points.Count < 3)
      {
        MessageBox.Show(
            "Для квадратичной аппроксимации нужно минимум 3 точки. " +
            "Построена только линейная модель.",
            "Мало точек",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
      }

      if (!_linearResult.Success && !_quadraticResult.Success)
      {
        MessageBox.Show(
            "Не удалось построить ни одну модель.\n\n" +
            "Линейная: " + _linearResult.ErrorMessage + "\n" +
            "Квадратичная: " + _quadraticResult.ErrorMessage,
            "Ошибка расчёта",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);
        _lblStatus.Text = "Расчёт не выполнен.";
      }
      else
      {
        _lblStatus.Text = _linearResult.Success &&
                          _quadraticResult.Success
            ? "Расчёт завершён: построены обе модели."
            : "Расчёт завершён: построена одна модель (см. результаты).";
      }
    }

    private string BuildResultsText(
        IList<Point2D> points, int duplicates)
    {
      var builder = new StringBuilder();
      AppendModelInfo(builder, "ЛИНЕЙНАЯ АППРОКСИМАЦИЯ (n = 1)",
          "f(x) = a0 + a1·x", _linearResult);
      builder.AppendLine();
      AppendModelInfo(builder, "КВАДРАТИЧНАЯ АППРОКСИМАЦИЯ (n = 2)",
          "f(x) = a0 + a1·x + a2·x²", _quadraticResult);
      builder.AppendLine();
      builder.AppendLine("Точек: " + points.Count);
      if (duplicates > 0)
        builder.AppendLine("Дубликатов точек: " + duplicates +
            " (расчёт продолжен)");
      return builder.ToString();
    }

    private static void AppendModelInfo(
        StringBuilder builder, string title, string formula,
        LeastSquaresResult result)
    {
      builder.AppendLine(title);
      builder.AppendLine(new string('-', 38));
      builder.AppendLine(formula);

      if (result == null)
      {
        builder.AppendLine("Модель не рассчитана.");
        return;
      }

      if (!result.Success)
      {
        builder.AppendLine("Ошибка: " + result.ErrorMessage);
        return;
      }

      for (int i = 0; i < result.Coefficients.Length; i++)
      {
        builder.AppendLine("a" + i + " = " +
            FormatValue(result.Coefficients[i]));
      }

      builder.AppendLine(result.SseOverflow
          ? "SSE = — (переполнение, сумма квадратов слишком велика)"
          : "SSE = " + FormatValue(result.SSE));
      builder.AppendLine("Формула: " + result.GetFormula());
    }

    private static int CountDuplicatePoints(IList<Point2D> points)
    {
      var keys = new HashSet<string>();
      int duplicates = 0;

      foreach (Point2D point in points)
      {
        string key = point.X.ToString("R", CultureInfo.InvariantCulture) +
                     "|" +
                     point.Y.ToString("R", CultureInfo.InvariantCulture);
        if (!keys.Add(key))
          duplicates++;
      }

      return duplicates;
    }

    // ================== Генерация ==================
    private void GenerateData(object sender, EventArgs e)
    {
      int count;
      double a, b, noise;
      GeneratedFunctionKind kind;

      if (!ValidateGenerationInputs(
          out count, out a, out b, out noise, out kind))
        return;

      try
      {
        List<Point2D> points = DataGenerator.GeneratePoints(
            count, a, b, kind, noise);

        SetGridPoints(points);
        Calculate(null, EventArgs.Empty);
        if ((_linearResult != null && _linearResult.Success) ||
            (_quadraticResult != null && _quadraticResult.Success))
        {
          _lblStatus.Text = "Сгенерировано точек: " + points.Count + ". " +
              _lblStatus.Text;
        }
      }
      catch (Exception ex)
      {
        MessageBox.Show(
            "Ошибка генерации данных:\n" + ex.Message,
            "Генерация",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);
      }
    }

    private bool ValidateGenerationInputs(
        out int count, out double a, out double b,
        out double noise, out GeneratedFunctionKind kind)
    {
      count = 0;
      a = 0;
      b = 0;
      noise = 0;
      kind = GeneratedFunctionKind.Linear;
      ClearValidation();
      var errors = new List<string>();

      if (!int.TryParse(_txtCount.Text.Trim(), out count) ||
          count < 2 || count > 2000)
      {
        MarkError(_txtCount,
            "N должно быть целым числом от 2 до 2000.", errors);
      }

      if (!TryParseDouble(_txtA.Text, out a))
        MarkError(_txtA, "Левая граница a должна быть числом.", errors);

      if (!TryParseDouble(_txtB.Text, out b))
        MarkError(_txtB, "Правая граница b должна быть числом.", errors);

      if (errors.Count == 0 && Math.Abs(b - a) < 1e-12)
      {
        MarkError(_txtA, "Границы a и b должны различаться.", errors);
        MarkError(_txtB, "Границы a и b должны различаться.", errors);
      }

      if (!TryParseDouble(_txtNoise.Text, out noise) || noise < 0)
      {
        MarkError(_txtNoise,
            "Шум должен быть неотрицательным числом.", errors);
      }

      FunctionChoice choice = _cmbFunction.SelectedItem as FunctionChoice;
      if (choice == null)
      {
        errors.Add("• Выберите функцию для генерации.");
      }
      else
      {
        kind = choice.Kind;
      }

      if (errors.Count > 0)
      {
        MessageBox.Show(
            "Проверьте параметры генерации:\n\n" +
            string.Join("\n", errors),
            "Ошибка ввода",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning);
        return false;
      }

      return true;
    }

    private void GenerateExample(
        GeneratedFunctionKind kind, int count,
        double a, double b, double noise)
    {
      _txtCount.Text = count.ToString(CultureInfo.InvariantCulture);
      _txtA.Text = a.ToString("0.###", CultureInfo.InvariantCulture);
      _txtB.Text = b.ToString("0.###", CultureInfo.InvariantCulture);
      _txtNoise.Text = noise.ToString("0.###", CultureInfo.InvariantCulture);

      for (int i = 0; i < _cmbFunction.Items.Count; i++)
      {
        FunctionChoice choice = _cmbFunction.Items[i] as FunctionChoice;
        if (choice != null && choice.Kind == kind)
        {
          _cmbFunction.SelectedIndex = i;
          break;
        }
      }

      GenerateData(null, EventArgs.Empty);
    }

    private void ApplyExample(IList<Point2D> points)
    {
      SetGridPoints(points);
      Calculate(null, EventArgs.Empty);
    }

    private static List<Point2D> CreateLineExample()
    {
      var points = new List<Point2D>();

      for (int x = -3; x <= 3; x++)
        points.Add(new Point2D(x, 2.0 * x + 1.0));

      return points;
    }

    private static List<Point2D> CreateParabolaExample()
    {
      var points = new List<Point2D>();

      for (int x = -2; x <= 4; x++)
        points.Add(new Point2D(x, x * x - 3.0 * x + 2.0));

      return points;
    }

    // ================== Загрузка ==================
    private void LoadFromExcel(object sender, EventArgs e)
    {
      using (var dialog = new OpenFileDialog())
      {
        dialog.Title = "Загрузить точки из Excel или CSV";
        dialog.Filter =
            "Excel и CSV (*.xlsx;*.xlsm;*.csv)|*.xlsx;*.xlsm;*.csv|" +
            "Excel (*.xlsx;*.xlsm)|*.xlsx;*.xlsm|" +
            "CSV (*.csv)|*.csv|Все файлы (*.*)|*.*";

        if (dialog.ShowDialog(this) != DialogResult.OK)
          return;

        try
        {
          PointLoadResult result = ExcelLoader.LoadPoints(dialog.FileName);
          ApplyLoadedPoints(result);
        }
        catch (NotSupportedException ex)
        {
          MessageBox.Show(ex.Message, "Формат файла",
              MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
          MessageBox.Show(
              "Не удалось загрузить файл:\n" + ex.Message,
              "Ошибка загрузки",
              MessageBoxButtons.OK,
              MessageBoxIcon.Error);
        }
      }
    }

    private async void LoadFromGoogle(object sender, EventArgs e)
    {
      string url = _txtGoogleUrl.Text.Trim();
      _txtGoogleUrl.BackColor = Color.White;

      if (url.Length == 0)
      {
        _txtGoogleUrl.BackColor = Color.MistyRose;
        MessageBox.Show(
            "Вставьте ссылку на публичную Google-таблицу или её ID.",
            "Google Sheets",
            MessageBoxButtons.OK,
            MessageBoxIcon.Warning);
        return;
      }

      Cursor = Cursors.WaitCursor;
      _lblStatus.Text = "Загрузка данных из Google...";

      try
      {
        PointLoadResult result =
            await GoogleSheetsLoader.LoadPointsAsync(url);
        ApplyLoadedPoints(result);
        _txtGoogleUrl.BackColor = Color.White;
      }
      catch (Exception ex)
      {
        _txtGoogleUrl.BackColor = Color.MistyRose;
        _lblStatus.Text = "Ошибка загрузки из Google.";
        MessageBox.Show(
            "Не удалось загрузить Google-таблицу:\n" + ex.Message,
            "Google Sheets",
            MessageBoxButtons.OK,
            MessageBoxIcon.Error);
      }
      finally
      {
        Cursor = Cursors.Default;
      }
    }

    private void ApplyLoadedPoints(PointLoadResult result)
    {
      if (result == null || result.Points.Count == 0)
      {
        string message =
            "В источнике не найдено пар чисел (x, y).\n\n" +
            "Ожидаются два первых столбца: x и y. " +
            "Первая строка может быть заголовком.";
        if (result != null && result.SkippedRows > 0)
          message += "\nПропущено строк: " + result.SkippedRows + ".";

        MessageBox.Show(message, "Нет данных",
            MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return;
      }

      SetGridPoints(result.Points);

      if (result.Points.Count >= 2)
        Calculate(null, EventArgs.Empty);

      _lblStatus.Text = string.Format(
          CultureInfo.InvariantCulture,
          "Загружено точек: {0}. Пропущено строк: {1}. Источник: {2}",
          result.Points.Count, result.SkippedRows, result.Source);
    }

    // ================== График ==================
    private void Graph_Paint(object sender, PaintEventArgs e)
    {
      _visualizer.Draw(
          e.Graphics, _graph.ClientRectangle, BuildPlotData());
    }

    private LeastSquaresPlotData BuildPlotData()
    {
      return new LeastSquaresPlotData
      {
        Points = CollectValidPoints(),
        Linear = _linearResult,
        Quadratic = _quadraticResult,
        ShowLinear = _showLinear && _linearResult != null &&
                     _linearResult.Success,
        ShowQuadratic = _showQuadratic && _quadraticResult != null &&
                        _quadraticResult.Success
      };
    }

    private void RefreshPlotFromGrid()
    {
      _graph.Invalidate();
    }

    private void ResetResults()
    {
      _linearResult = null;
      _quadraticResult = null;
      _txtResults.Text = string.Empty;
      _graph.Invalidate();
    }

    // ================== Валидация и утилиты ==================
    private void ClearValidation()
    {
      TextBox[] fields =
      {
        _txtCount, _txtA, _txtB, _txtNoise, _txtGoogleUrl
      };

      foreach (TextBox field in fields)
      {
        field.BackColor = Color.White;
        _errorProvider.SetError(field, string.Empty);
      }
    }

    private void MarkError(
        TextBox field, string message, List<string> errors)
    {
      field.BackColor = Color.MistyRose;
      _errorProvider.SetError(field, message);
      errors.Add("• " + message);
    }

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

    private sealed class FunctionChoice
    {
      public string Text { get; private set; }
      public GeneratedFunctionKind Kind { get; private set; }

      public FunctionChoice(string text, GeneratedFunctionKind kind)
      {
        Text = text;
        Kind = kind;
      }

      public override string ToString()
      {
        return Text;
      }
    }
  }
}
