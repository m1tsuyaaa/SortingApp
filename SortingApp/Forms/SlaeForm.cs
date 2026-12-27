using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Threading;
using System.Windows.Forms;
using System.Threading.Tasks;
using SortingApp.Numeric;
using SortingApp.Services;

namespace SortingApp.Forms
{
  /// <summary>
  /// Форма для решения систем линейных алгебраических уравнений
  /// методами Гаусса, Жордана — Гаусса и Крамера.
  /// </summary>
  public class SlaeForm : Form
  {
    // ================== Компоненты ==================
    private MenuStrip _menuStrip;
    private ToolStripMenuItem _miCalculate;
    private ToolStripMenuItem _miCancel;

    private NumericUpDown _nudSize;
    private TextBox _txtMin;
    private TextBox _txtMax;
    private ComboBox _cmbValueKind;
    private ComboBox _cmbOutputMethod;
    private TextBox _txtGoogleUrl;

    private CheckBox _chkGauss;
    private CheckBox _chkGaussJordan;
    private CheckBox _chkCramer;

    private DataGridView _gridInput;
    private DataGridView _gridX;
    private TextBox _txtResults;
    private Label _lblStatus;

    private ErrorProvider _errorProvider;

    // ================== Состояние ==================
    private readonly Random _random = new Random();
    private readonly Dictionary<SlaeMethod, SlaeResult> _results =
        new Dictionary<SlaeMethod, SlaeResult>();
    private readonly SlaeMethod[] _methodOrder =
    {
      SlaeMethod.Gauss,
      SlaeMethod.GaussJordan,
      SlaeMethod.Cramer
    };

    private double[,] _solvedA;
    private double[] _solvedB;
    private SlaeMethod? _displayedMethod;
    private bool _updatingGrid;
    private bool _updatingOutput;
    private bool _isCalculating;
    private CancellationTokenSource _calculationCts;
    private string _dataNote = string.Empty;

    // ================== Конструктор ==================
    public SlaeForm()
    {
      InitializeUI();
      FormClosing += SlaeForm_FormClosing;

      // Начальный пример: система 3×3 с решением X = (1; -2; 3).
      double[,] a =
      {
        { 4, 1, 0 },
        { 1, 5, 1 },
        { 0, 1, 6 }
      };
      double[] b = { -2, 6, -16 };

      SetSystemData(a, b, "Пример 3×3: X = (1; −2; 3).", false);
      _lblStatus.Text =
          "Загружен пример 3×3. Нажмите «Расчёт → Рассчитать» (Ctrl+R).";
    }

    // ================== Построение интерфейса ==================
    private void InitializeUI()
    {
      Text = "Методы решения СЛАУ";
      Width = 1440;
      Height = 900;
      MinimumSize = new Size(1180, 720);
      StartPosition = FormStartPosition.CenterScreen;
      Font = new Font("Segoe UI", 9);
      BackColor = Color.FromArgb(245, 247, 250);
      DoubleBuffered = true;

      BuildMenu();

      int clientHeight = ClientSize.Height;
      int clientWidth = ClientSize.Width;

      // ---------- Левая панель управления ----------
      var leftPanel = new Panel
      {
        Left = 10,
        Top = 30,
        Width = 330,
        Height = clientHeight - 40,
        BorderStyle = BorderStyle.FixedSingle,
        BackColor = Color.FromArgb(250, 251, 253),
        Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Bottom
      };

      var lblTitle = new Label
      {
        Text = "МЕТОДЫ РЕШЕНИЯ СЛАУ",
        Left = 12,
        Top = 10,
        Width = 306,
        Height = 24,
        Font = new Font("Segoe UI", 11, FontStyle.Bold),
        ForeColor = Color.FromArgb(0, 51, 102)
      };
      leftPanel.Controls.Add(lblTitle);

      var lblSize = new Label
      {
        Text = "Размерность N (2..50):",
        Left = 12,
        Top = 44,
        Width = 200,
        Height = 20
      };
      leftPanel.Controls.Add(lblSize);

      _nudSize = new NumericUpDown
      {
        Left = 224,
        Top = 41,
        Width = 92,
        Minimum = SlaeSolver.MinSize,
        Maximum = SlaeSolver.MaxSize,
        Value = 3,
        TextAlign = HorizontalAlignment.Right,
        Font = new Font("Consolas", 10)
      };
      _nudSize.ValueChanged += Size_ValueChanged;
      leftPanel.Controls.Add(_nudSize);

      var lblSizeHint = new Label
      {
        Text = "Число уравнений и неизвестных (строк и столбцов A).",
        Left = 12,
        Top = 66,
        Width = 306,
        Height = 18,
        ForeColor = Color.Gray,
        Font = new Font("Segoe UI", 8, FontStyle.Italic)
      };
      leftPanel.Controls.Add(lblSizeHint);

      var lblGeneration = new Label
      {
        Text = "ГЕНЕРАЦИЯ КОЭФФИЦИЕНТОВ",
        Left = 12,
        Top = 94,
        Width = 306,
        Height = 18,
        Font = new Font("Segoe UI", 9, FontStyle.Bold),
        ForeColor = Color.FromArgb(0, 51, 102)
      };
      leftPanel.Controls.Add(lblGeneration);

      leftPanel.Controls.Add(new Label
      {
        Text = "min:",
        Left = 12,
        Top = 120,
        Width = 34,
        Height = 20
      });
      _txtMin = new TextBox
      {
        Left = 48,
        Top = 117,
        Width = 78,
        Text = "-9",
        TextAlign = HorizontalAlignment.Right,
        Font = new Font("Consolas", 9.5f)
      };
      leftPanel.Controls.Add(_txtMin);

      leftPanel.Controls.Add(new Label
      {
        Text = "max:",
        Left = 142,
        Top = 120,
        Width = 36,
        Height = 20
      });
      _txtMax = new TextBox
      {
        Left = 182,
        Top = 117,
        Width = 78,
        Text = "9",
        TextAlign = HorizontalAlignment.Right,
        Font = new Font("Consolas", 9.5f)
      };
      leftPanel.Controls.Add(_txtMax);

      leftPanel.Controls.Add(new Label
      {
        Text = "Тип:",
        Left = 12,
        Top = 152,
        Width = 36,
        Height = 20
      });
      _cmbValueKind = new ComboBox
      {
        Left = 48,
        Top = 149,
        Width = 150,
        DropDownStyle = ComboBoxStyle.DropDownList
      };
      _cmbValueKind.Items.Add(new ValueKindChoice("Целые числа", true));
      _cmbValueKind.Items.Add(new ValueKindChoice("Дробные (2 знака)", false));
      _cmbValueKind.SelectedIndex = 0;
      leftPanel.Controls.Add(_cmbValueKind);

      var lblGenHint = new Label
      {
        Text = "Случайные A и B; вырожденные наборы\n" +
               "отбрасываются. Границы — до ±1 000 000.",
        Left = 12,
        Top = 176,
        Width = 306,
        Height = 30,
        ForeColor = Color.Gray,
        Font = new Font("Segoe UI", 8, FontStyle.Italic)
      };
      leftPanel.Controls.Add(lblGenHint);

      var lblMethods = new Label
      {
        Text = "МЕТОДЫ РАСЧЁТА",
        Left = 12,
        Top = 216,
        Width = 306,
        Height = 18,
        Font = new Font("Segoe UI", 9, FontStyle.Bold),
        ForeColor = Color.FromArgb(0, 51, 102)
      };
      leftPanel.Controls.Add(lblMethods);

      _chkGauss = new CheckBox
      {
        Text = "Метод Гаусса",
        Left = 14,
        Top = 240,
        Width = 300,
        Height = 22,
        Checked = true
      };
      leftPanel.Controls.Add(_chkGauss);

      _chkGaussJordan = new CheckBox
      {
        Text = "Метод Жордана — Гаусса",
        Left = 14,
        Top = 264,
        Width = 300,
        Height = 22,
        Checked = true
      };
      leftPanel.Controls.Add(_chkGaussJordan);

      _chkCramer = new CheckBox
      {
        Text = "Метод Крамера",
        Left = 14,
        Top = 288,
        Width = 300,
        Height = 22,
        Checked = true
      };
      leftPanel.Controls.Add(_chkCramer);

      var lblOutput = new Label
      {
        Text = "Метод для вывода вектора X:",
        Left = 12,
        Top = 324,
        Width = 306,
        Height = 18
      };
      leftPanel.Controls.Add(lblOutput);

      _cmbOutputMethod = new ComboBox
      {
        Left = 14,
        Top = 345,
        Width = 302,
        DropDownStyle = ComboBoxStyle.DropDownList,
        Enabled = false
      };
      _cmbOutputMethod.SelectedIndexChanged += OutputMethod_SelectedIndexChanged;
      leftPanel.Controls.Add(_cmbOutputMethod);

      var lblGoogle = new Label
      {
        Text = "GOOGLE-ТАБЛИЦА (ЗАГРУЗКА)",
        Left = 12,
        Top = 386,
        Width = 306,
        Height = 18,
        Font = new Font("Segoe UI", 9, FontStyle.Bold),
        ForeColor = Color.FromArgb(0, 51, 102)
      };
      leftPanel.Controls.Add(lblGoogle);

      var lblGoogleUrl = new Label
      {
        Text = "Ссылка или ID публичной таблицы:",
        Left = 12,
        Top = 408,
        Width = 306,
        Height = 18
      };
      leftPanel.Controls.Add(lblGoogleUrl);

      _txtGoogleUrl = new TextBox
      {
        Left = 12,
        Top = 428,
        Width = 306,
        Font = new Font("Consolas", 8.5f)
      };
      leftPanel.Controls.Add(_txtGoogleUrl);

      var lblGoogleHint = new Label
      {
        Text = "Первый лист: N строк, N коэффициентов A\n" +
               "и столбец B; заголовки допускаются.",
        Left = 12,
        Top = 452,
        Width = 306,
        Height = 30,
        ForeColor = Color.Gray,
        Font = new Font("Segoe UI", 8, FontStyle.Italic)
      };
      leftPanel.Controls.Add(lblGoogleHint);

      _lblStatus = new Label
      {
        Text = "Готово.",
        Left = 12,
        Top = 492,
        Width = 306,
        Height = 86,
        ForeColor = Color.FromArgb(0, 100, 0),
        Font = new Font("Segoe UI", 8.5f)
      };
      leftPanel.Controls.Add(_lblStatus);

      Controls.Add(leftPanel);

      // ---------- Правая часть: ввод системы ----------
      int rightLeft = 352;
      int rightWidth = clientWidth - rightLeft - 10;

      var lblInputTitle = new Label
      {
        Text = "МАТРИЦА A И ВЕКТОР B  (система A·X + B = 0)",
        Left = rightLeft,
        Top = 34,
        Width = 520,
        Height = 20,
        Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
        ForeColor = Color.FromArgb(0, 51, 102)
      };
      Controls.Add(lblInputTitle);

      var lblInputHint = new Label
      {
        Text = "Последний столбец — B.  Дробная часть — через точку или запятую.",
        Left = rightLeft + 300,
        Top = 36,
        Width = rightWidth - 300,
        Height = 18,
        TextAlign = ContentAlignment.MiddleRight,
        ForeColor = Color.Gray,
        Font = new Font("Segoe UI", 8, FontStyle.Italic),
        Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
      };
      Controls.Add(lblInputHint);

      _gridInput = new DataGridView
      {
        Left = rightLeft,
        Top = 62,
        Width = rightWidth,
        Height = 290,
        BackgroundColor = Color.White,
        BorderStyle = BorderStyle.FixedSingle,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        AllowUserToResizeRows = false,
        RowHeadersVisible = true,
        RowHeadersWidth = 46,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        SelectionMode = DataGridViewSelectionMode.CellSelect,
        MultiSelect = false,
        EditMode = DataGridViewEditMode.EditOnKeystrokeOrF2,
        ColumnHeadersHeight = 28,
        EnableHeadersVisualStyles = false,
        Font = new Font("Consolas", 9.5f),
        Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
      };
      _gridInput.ColumnHeadersDefaultCellStyle.BackColor =
          Color.FromArgb(225, 235, 246);
      _gridInput.ColumnHeadersDefaultCellStyle.ForeColor =
          Color.FromArgb(0, 51, 102);
      _gridInput.ColumnHeadersDefaultCellStyle.Font =
          new Font("Segoe UI", 8.5f, FontStyle.Bold);
      _gridInput.ColumnHeadersDefaultCellStyle.Alignment =
          DataGridViewContentAlignment.MiddleCenter;
      _gridInput.RowHeadersDefaultCellStyle.BackColor =
          Color.FromArgb(238, 243, 249);
      _gridInput.RowHeadersDefaultCellStyle.ForeColor =
          Color.FromArgb(70, 80, 95);
      _gridInput.RowHeadersDefaultCellStyle.Font =
          new Font("Consolas", 8.5f);
      _gridInput.RowHeadersDefaultCellStyle.Alignment =
          DataGridViewContentAlignment.MiddleCenter;
      _gridInput.DefaultCellStyle.Alignment =
          DataGridViewContentAlignment.MiddleRight;
      _gridInput.DefaultCellStyle.SelectionBackColor =
          Color.FromArgb(200, 220, 245);
      _gridInput.DefaultCellStyle.SelectionForeColor = Color.Black;
      _gridInput.AlternatingRowsDefaultCellStyle.BackColor =
          Color.FromArgb(249, 251, 253);
      _gridInput.CellValueChanged += GridInput_CellValueChanged;
      Controls.Add(_gridInput);

      // ---------- Правая часть: вектор X и результаты ----------
      int bottomTop = 368;

      var lblXTitle = new Label
      {
        Text = "ВЕКТОР X (выбранный метод)",
        Left = rightLeft,
        Top = bottomTop,
        Width = 420,
        Height = 20,
        Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
        ForeColor = Color.FromArgb(0, 51, 102)
      };
      Controls.Add(lblXTitle);

      _gridX = new DataGridView
      {
        Left = rightLeft,
        Top = bottomTop + 24,
        Width = 420,
        Height = clientHeight - (bottomTop + 24) - 12,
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
        Font = new Font("Consolas", 9.5f),
        Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Bottom
      };
      _gridX.ColumnHeadersDefaultCellStyle.BackColor =
          Color.FromArgb(225, 235, 246);
      _gridX.ColumnHeadersDefaultCellStyle.ForeColor =
          Color.FromArgb(0, 51, 102);
      _gridX.ColumnHeadersDefaultCellStyle.Font =
          new Font("Segoe UI", 8.5f, FontStyle.Bold);
      _gridX.ColumnHeadersDefaultCellStyle.Alignment =
          DataGridViewContentAlignment.MiddleCenter;
      _gridX.DefaultCellStyle.Alignment =
          DataGridViewContentAlignment.MiddleRight;
      _gridX.DefaultCellStyle.SelectionBackColor =
          Color.FromArgb(200, 220, 245);
      _gridX.DefaultCellStyle.SelectionForeColor = Color.Black;
      _gridX.AlternatingRowsDefaultCellStyle.BackColor =
          Color.FromArgb(249, 251, 253);

      _gridX.Columns.Add(new DataGridViewTextBoxColumn
      {
        Name = "colIndex",
        HeaderText = "i",
        FillWeight = 18,
        MinimumWidth = 42,
        SortMode = DataGridViewColumnSortMode.NotSortable
      });
      _gridX.Columns.Add(new DataGridViewTextBoxColumn
      {
        Name = "colX",
        HeaderText = "x_i",
        FillWeight = 52,
        MinimumWidth = 100,
        SortMode = DataGridViewColumnSortMode.NotSortable
      });
      _gridX.Columns.Add(new DataGridViewTextBoxColumn
      {
        Name = "colResidual",
        HeaderText = "Невязка r_i = (A·X + B)_i",
        FillWeight = 54,
        MinimumWidth = 120,
        SortMode = DataGridViewColumnSortMode.NotSortable
      });
      _gridX.Columns[0].DefaultCellStyle.Alignment =
          DataGridViewContentAlignment.MiddleCenter;
      Controls.Add(_gridX);

      int resultsLeft = rightLeft + 436;

      var lblResultsTitle = new Label
      {
        Text = "РЕЗУЛЬТАТЫ РАСЧЁТА",
        Left = resultsLeft,
        Top = bottomTop,
        Width = rightWidth - 436,
        Height = 20,
        Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
        ForeColor = Color.FromArgb(0, 51, 102),
        Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
      };
      Controls.Add(lblResultsTitle);

      _txtResults = new TextBox
      {
        Left = resultsLeft,
        Top = bottomTop + 24,
        Width = clientWidth - resultsLeft - 10,
        Height = clientHeight - (bottomTop + 24) - 12,
        Multiline = true,
        ReadOnly = true,
        ScrollBars = ScrollBars.Both,
        WordWrap = false,
        BackColor = Color.FromArgb(248, 250, 253),
        Font = new Font("Consolas", 8.5f),
        Anchor = AnchorStyles.Top | AnchorStyles.Left |
                 AnchorStyles.Right | AnchorStyles.Bottom
      };
      Controls.Add(_txtResults);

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
      fileMenu.DropDownItems.Add("Загрузить из Excel/CSV...",
          null, LoadFromExcel);
      fileMenu.DropDownItems.Add("Загрузить из Google Таблицы",
          null, LoadFromGoogle);
      fileMenu.DropDownItems.Add(new ToolStripSeparator());
      fileMenu.DropDownItems.Add("Экспорт в Excel (новый лист)...",
          null, ExportToExcel);
      fileMenu.DropDownItems.Add("Экспорт в Google Таблицу...",
          null, ExportToGoogle);
      fileMenu.DropDownItems.Add(new ToolStripSeparator());
      fileMenu.DropDownItems.Add("Выход", null, (s, e) => Close());
      _menuStrip.Items.Add(fileMenu);

      var dataMenu = new ToolStripMenuItem("Данные");
      dataMenu.DropDownItems.Add("Сгенерировать случайные данные",
          null, GenerateData);
      dataMenu.DropDownItems.Add("Очистить", null, ClearAll);
      dataMenu.DropDownItems.Add(new ToolStripSeparator());

      var examplesMenu = new ToolStripMenuItem("Примеры");
      examplesMenu.DropDownItems.Add("Система 2×2: X = (1; 2)",
          null, (s, e) => ApplyExample2x2());
      examplesMenu.DropDownItems.Add("Система 3×3: X = (1; −2; 3)",
          null, (s, e) => ApplyExample3x3());
      examplesMenu.DropDownItems.Add("Вырожденная система 2×2",
          null, (s, e) => ApplySingularExample());
      dataMenu.DropDownItems.Add(examplesMenu);
      _menuStrip.Items.Add(dataMenu);

      var calcMenu = new ToolStripMenuItem("Расчёт");
      _miCalculate = new ToolStripMenuItem("Рассчитать", null, Calculate,
          Keys.Control | Keys.R);
      calcMenu.DropDownItems.Add(_miCalculate);
      calcMenu.DropDownItems.Add(new ToolStripSeparator());
      _miCancel = new ToolStripMenuItem("Остановить расчёт",
          null, CancelCalculation);
      _miCancel.Enabled = false;
      calcMenu.DropDownItems.Add(_miCancel);
      _menuStrip.Items.Add(calcMenu);

      var helpMenu = new ToolStripMenuItem("Справка");
      helpMenu.DropDownItems.Add("О программе", null, (s, e) =>
          MessageBox.Show(
              "МЕТОДЫ РЕШЕНИЯ СЛАУ\n\n" +
              "Решается система A·X + B = 0 (то есть A·X = −B),\n" +
              "размерность 2 ≤ N ≤ 50.\n\n" +
              "Методы:\n" +
              "• Гаусса — исключение с выбором главного элемента\n" +
              "  по столбцу и обратная подстановка;\n" +
              "• Жордана — Гаусса — приведение матрицы к единичной;\n" +
              "• Крамера — x_i = det(A_i) / det(A); определители\n" +
              "  считаются по определению перебором всех N! перестановок.\n" +
              "  Это базовая версия метода: при больших N объём работы\n" +
              "  растёт факториально, и расчёт может идти очень долго.\n" +
              "  Такой расчёт можно прервать: Расчёт → Остановить расчёт.\n\n" +
              "Для каждого выбранного метода расчёт выполняется\n" +
              "асинхронно; выводятся время, определитель, невязка\n" +
              "max|A·X + B| и вектор X.\n\n" +
              "Данные можно ввести в таблицу, сгенерировать\n" +
              "(целые или дробные), загрузить из Excel/CSV или\n" +
              "публичной Google-таблицы. Формат: N строк, в каждой\n" +
              "N коэффициентов A и коэффициент B; заголовки над\n" +
              "таблицей допускаются.\n\n" +
              "Экспорт:\n" +
              "• в Excel — добавляется новый лист «СЛАУ»;\n" +
              "• в Google Таблицы — таблица A, B, X копируется\n" +
              "  в буфер обмена и открывается https://sheets.new\n" +
              "  (вставьте данные в ячейку A1 через Ctrl+V).\n\n" +
              "Горячая клавиша Ctrl+R — рассчитать.",
              "О программе",
              MessageBoxButtons.OK,
              MessageBoxIcon.Information));
      _menuStrip.Items.Add(helpMenu);
    }

    // ================== Работа с таблицей ввода ==================

    /// <summary>
    /// Перестраивает таблицу ввода под размер N, заполняя её переданными
    /// строками (если они заданы).
    /// </summary>
    private void RebuildGrid(int n, string[,] valuesA, string[] valuesB)
    {
      _updatingGrid = true;
      try
      {
        _gridInput.Rows.Clear();
        _gridInput.Columns.Clear();

        for (int j = 0; j <= n; j++)
        {
          string header = j < n ? "A" + (j + 1) : "B";
          var column = new DataGridViewTextBoxColumn
          {
            Name = "col" + j,
            HeaderText = header,
            ValueType = typeof(string),
            MinimumWidth = 62,
            FillWeight = 100,
            SortMode = DataGridViewColumnSortMode.NotSortable
          };
          _gridInput.Columns.Add(column);
        }

        _gridInput.RowCount = n;
        for (int i = 0; i < n; i++)
          _gridInput.Rows[i].HeaderCell.Value = (i + 1).ToString();

        for (int i = 0; i < n; i++)
        {
          for (int j = 0; j < n; j++)
          {
            _gridInput.Rows[i].Cells[j].Value =
                valuesA != null ? valuesA[i, j] : null;
          }

          _gridInput.Rows[i].Cells[n].Value =
              valuesB != null ? valuesB[i] : null;
        }
      }
      finally
      {
        _updatingGrid = false;
      }
    }

    private void ResizeGridPreserving(int newN)
    {
      int oldN = _gridInput.Columns.Count > 0
          ? _gridInput.Columns.Count - 1
          : 0;

      var newA = new string[newN, newN];
      var newB = new string[newN];
      int copyN = Math.Min(oldN, newN);

      for (int i = 0; i < copyN; i++)
      {
        for (int j = 0; j < copyN; j++)
          newA[i, j] = GetCellText(_gridInput.Rows[i].Cells[j]);
        newB[i] = GetCellText(_gridInput.Rows[i].Cells[oldN]);
      }

      RebuildGrid(newN, newA, newB);
    }

    private void Size_ValueChanged(object sender, EventArgs e)
    {
      if (_updatingGrid || _isCalculating)
        return;

      int newN = (int)_nudSize.Value;
      if (_gridInput.Columns.Count == newN + 1 &&
          _gridInput.RowCount == newN)
        return;

      ResizeGridPreserving(newN);
      ResetResults();
      _dataNote = "Размерность изменена: N = " + newN + ".";
      _lblStatus.Text =
          "Размерность изменена на N = " + newN +
          ". Заполните таблицу или сгенерируйте данные.";
    }

    private void GridInput_CellValueChanged(
        object sender, DataGridViewCellEventArgs e)
    {
      if (_updatingGrid || e.RowIndex < 0 || e.ColumnIndex < 0)
        return;

      DataGridViewCell cell = _gridInput.Rows[e.RowIndex].Cells[e.ColumnIndex];
      cell.Style.BackColor = Color.Empty;
      _gridInput.Rows[e.RowIndex].ErrorText = string.Empty;

      if (_results.Count > 0 || _txtResults.Text.Length > 0)
      {
        ResetResults();
        _dataNote = "Данные изменены вручную.";
        _lblStatus.Text = "Данные изменены. Нажмите «Расчёт → Рассчитать».";
      }
    }

    private static string GetCellText(DataGridViewCell cell)
    {
      if (cell == null || cell.Value == null)
        return string.Empty;
      return Convert.ToString(cell.Value, CultureInfo.InvariantCulture).Trim();
    }

    private string GetCellText(int row, int column)
    {
      if (row < 0 || row >= _gridInput.RowCount ||
          column < 0 || column >= _gridInput.Columns.Count)
        return string.Empty;
      return GetCellText(_gridInput.Rows[row].Cells[column]);
    }

    private static void SetCellNumber(
        DataGridViewCell cell, double value)
    {
      if (value == 0)
        value = 0; // убираем -0
      cell.Value = value.ToString("G15", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Загружает готовую систему в таблицу и сбрасывает старые результаты.
    /// </summary>
    private void SetSystemData(
        double[,] a, double[] b, string dataNote, bool autoCalculate)
    {
      int n = a.GetLength(0);

      _updatingGrid = true;
      try
      {
        _nudSize.Value = n;
      }
      finally
      {
        _updatingGrid = false;
      }

      var textA = new string[n, n];
      var textB = new string[n];
      for (int i = 0; i < n; i++)
      {
        for (int j = 0; j < n; j++)
          textA[i, j] = a[i, j].ToString("G15", CultureInfo.InvariantCulture);
        textB[i] = b[i].ToString("G15", CultureInfo.InvariantCulture);
      }

      RebuildGrid(n, textA, textB);
      ClearValidation();
      ResetResults();
      _dataNote = dataNote;

      if (autoCalculate)
        Calculate(null, EventArgs.Empty);
    }

    // ================== Проверка и чтение ввода ==================
    private bool TryReadSystem(
        out double[,] a, out double[] b, out List<string> errors)
    {
      int n = (int)_nudSize.Value;
      a = new double[n, n];
      b = new double[n];
      errors = new List<string>();

      for (int i = 0; i < _gridInput.RowCount; i++)
      {
        _gridInput.Rows[i].ErrorText = string.Empty;
        for (int j = 0; j < _gridInput.Columns.Count; j++)
          _gridInput.Rows[i].Cells[j].Style.BackColor = Color.Empty;
      }

      if (_gridInput.RowCount != n || _gridInput.Columns.Count != n + 1)
      {
        errors.Add("Размер таблицы не соответствует выбранному N.");
        return false;
      }

      for (int i = 0; i < n; i++)
      {
        for (int j = 0; j <= n; j++)
        {
          DataGridViewCell cell = _gridInput.Rows[i].Cells[j];
          string text = GetCellText(cell);
          string columnName = j < n ? "A" + (j + 1) : "B";

          double value;
          if (text.Length == 0)
          {
            cell.Style.BackColor = Color.MistyRose;
            _gridInput.Rows[i].ErrorText = "Заполните все ячейки строки.";
            errors.Add(string.Format(CultureInfo.InvariantCulture,
                "Строка {0}, столбец {1}: пустое значение.",
                i + 1, columnName));
            continue;
          }

          if (!TryParseDouble(text, out value))
          {
            cell.Style.BackColor = Color.MistyRose;
            _gridInput.Rows[i].ErrorText = "Некорректное число.";
            errors.Add(string.Format(CultureInfo.InvariantCulture,
                "Строка {0}, столбец {1}: «{2}» не является числом.",
                i + 1, columnName, text));
            continue;
          }

          if (j < n)
            a[i, j] = value;
          else
            b[i] = value;
        }
      }

      return errors.Count == 0;
    }

    private List<SlaeMethod> GetSelectedMethods()
    {
      var methods = new List<SlaeMethod>();
      if (_chkGauss.Checked)
        methods.Add(SlaeMethod.Gauss);
      if (_chkGaussJordan.Checked)
        methods.Add(SlaeMethod.GaussJordan);
      if (_chkCramer.Checked)
        methods.Add(SlaeMethod.Cramer);
      return methods;
    }

    // ================== Расчёт ==================
    private async void Calculate(object sender, EventArgs e)
    {
      if (_isCalculating)
        return;

      _gridInput.EndEdit();

      double[,] a;
      double[] b;
      List<string> errors;
      if (!TryReadSystem(out a, out b, out errors))
      {
        ResetResults();
        string message = "Проверьте введённые данные:\n\n" +
            string.Join("\n", errors.GetRange(0, Math.Min(12, errors.Count)));
        if (errors.Count > 12)
          message += "\n… и ещё ошибок: " + (errors.Count - 12);
        _lblStatus.Text =
            "Ошибка ввода: исправьте выделенные ячейки таблицы.";
        MessageBox.Show(message, "Ошибка ввода",
            MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return;
      }

      List<SlaeMethod> methods = GetSelectedMethods();
      if (methods.Count == 0)
      {
        MessageBox.Show(
            "Выберите хотя бы один метод расчёта.",
            "Нет выбранных методов",
            MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return;
      }

      ResetResults();
      _isCalculating = true;
      _miCalculate.Enabled = false;
      _miCancel.Enabled = true;
      _nudSize.Enabled = false;
      _gridInput.ReadOnly = true;
      UseWaitCursor = true;
      _lblStatus.Text = methods.Contains(SlaeMethod.Cramer)
          ? "Выполняется расчёт... Метод Крамера перебирает N! перестановок " +
            "и при больших N может считаться долго (Расчёт → Остановить расчёт)."
          : "Выполняется расчёт...";

      _calculationCts = new CancellationTokenSource();
      CancellationToken cancellationToken = _calculationCts.Token;

      try
      {
        var tasks = new List<Task<SlaeResult>>();
        foreach (SlaeMethod method in methods)
          tasks.Add(SolveAsync(a, b, method, cancellationToken));

        SlaeResult[] results = await Task.WhenAll(tasks);
        if (IsDisposed || !IsHandleCreated)
          return;

        foreach (SlaeResult result in results)
          _results[result.Method] = result;

        _solvedA = (double[,])a.Clone();
        _solvedB = (double[])b.Clone();

        PopulateAfterCalculation();

        bool anySuccess = false;
        bool allSuccess = true;
        foreach (SlaeResult result in results)
        {
          if (result.Success)
            anySuccess = true;
          else
            allSuccess = false;
        }

        string summary;
        if (allSuccess)
          summary = "Расчёт завершён: решения найдены всеми методами.";
        else if (anySuccess)
          summary = "Расчёт завершён: часть методов не дала решения (система вырождена).";
        else
          summary = "Система вырождена: ни один метод не дал решения.";

        _lblStatus.Text = (_dataNote.Length > 0 ? _dataNote + "\n" : "") +
            summary;
      }
      catch (OperationCanceledException)
      {
        if (!IsDisposed)
        {
          ResetResults();
          _lblStatus.Text = "Расчёт отменён.";
        }
      }
      catch (Exception ex)
      {
        if (!IsDisposed)
        {
          ResetResults();
          _lblStatus.Text = "Ошибка расчёта.";
          MessageBox.Show(
              "Не удалось выполнить расчёт:\n" + ex.Message,
              "Ошибка расчёта",
              MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
      }
      finally
      {
        _isCalculating = false;
        if (_calculationCts != null)
        {
          _calculationCts.Dispose();
          _calculationCts = null;
        }
        if (!IsDisposed)
        {
          _miCalculate.Enabled = true;
          _miCancel.Enabled = false;
          _nudSize.Enabled = true;
          _gridInput.ReadOnly = false;
          UseWaitCursor = false;
        }
      }
    }

    private void CancelCalculation(object sender, EventArgs e)
    {
      if (!_isCalculating || _calculationCts == null)
        return;

      _miCancel.Enabled = false;
      _lblStatus.Text = "Отмена расчёта...";
      try
      {
        _calculationCts.Cancel();
      }
      catch (ObjectDisposedException)
      {
      }
    }

    private void SlaeForm_FormClosing(
        object sender, FormClosingEventArgs e)
    {
      if (_calculationCts == null)
        return;

      try
      {
        _calculationCts.Cancel();
      }
      catch (ObjectDisposedException)
      {
      }
    }

    private static async Task<SlaeResult> SolveAsync(
        double[,] a, double[] b, SlaeMethod method,
        CancellationToken cancellationToken)
    {
      try
      {
        return await Task.Run(
            () => SlaeSolver.Solve(a, b, method, cancellationToken),
            cancellationToken).ConfigureAwait(true);
      }
      catch (OperationCanceledException)
      {
        throw;
      }
      catch (Exception ex)
      {
        return new SlaeResult
        {
          Method = method,
          Size = a != null ? a.GetLength(0) : 0,
          Success = false,
          ErrorMessage = ex.Message
        };
      }
    }

    private void PopulateAfterCalculation()
    {
      _txtResults.Text = BuildResultsText();

      _updatingOutput = true;
      _cmbOutputMethod.Items.Clear();

      int firstSuccessIndex = -1;
      int index = 0;
      foreach (SlaeMethod method in _methodOrder)
      {
        SlaeResult result;
        if (!_results.TryGetValue(method, out result))
          continue;

        _cmbOutputMethod.Items.Add(new MethodChoice(method));
        if (result.Success && firstSuccessIndex < 0)
          firstSuccessIndex = index;
        index++;
      }

      if (_cmbOutputMethod.Items.Count > 0)
      {
        _cmbOutputMethod.Enabled = true;
        _cmbOutputMethod.SelectedIndex =
            firstSuccessIndex >= 0 ? firstSuccessIndex : 0;
        MethodChoice choice =
            _cmbOutputMethod.SelectedItem as MethodChoice;
        _displayedMethod = choice != null ? (SlaeMethod?)choice.Method : null;
      }
      else
      {
        _cmbOutputMethod.Enabled = false;
        _displayedMethod = null;
      }

      _updatingOutput = false;
      PopulateOutputGrid();
    }

    private void OutputMethod_SelectedIndexChanged(object sender, EventArgs e)
    {
      if (_updatingOutput)
        return;

      MethodChoice choice = _cmbOutputMethod.SelectedItem as MethodChoice;
      _displayedMethod = choice != null ? (SlaeMethod?)choice.Method : null;
      PopulateOutputGrid();
    }

    private void PopulateOutputGrid()
    {
      _gridX.Rows.Clear();

      if (!_displayedMethod.HasValue)
        return;

      SlaeResult result;
      if (!_results.TryGetValue(_displayedMethod.Value, out result))
        return;

      int n = result.Size > 0 ? result.Size : _gridInput.RowCount;

      for (int i = 0; i < n; i++)
      {
        if (result.Success && result.Solution != null &&
            i < result.Solution.Length)
        {
          string xText = FormatValue(result.Solution[i], "G12");
          string residual = "—";
          if (result.Residuals != null && i < result.Residuals.Length)
            residual = FormatValue(result.Residuals[i], "G6");
          _gridX.Rows.Add((i + 1).ToString(), xText, residual);
        }
        else
        {
          _gridX.Rows.Add((i + 1).ToString(), "—", "—");
        }
      }
    }

    private string BuildResultsText()
    {
      var builder = new System.Text.StringBuilder();

      foreach (SlaeMethod method in _methodOrder)
      {
        SlaeResult result;
        if (!_results.TryGetValue(method, out result))
          continue;

        builder.AppendLine(SlaeSolver.GetMethodName(method));
        builder.AppendLine(new string('-', 44));

        if (!result.Success)
        {
          builder.AppendLine("Статус: решения нет — система вырождена");
          builder.AppendLine("Причина: " + result.ErrorMessage);
          builder.AppendLine("Время: " + FormatElapsed(result.ElapsedMs));
          if (result.Size > 0)
            builder.AppendLine("Размерность: N = " + result.Size);
          builder.AppendLine();
          continue;
        }

        builder.AppendLine("Статус: решение найдено");
        builder.AppendLine("Время: " + FormatElapsed(result.ElapsedMs));
        builder.AppendLine("Итераций (шагов): " + result.Iterations);
        builder.AppendLine("det(A) = " + FormatDeterminant(result));
        builder.AppendLine("max|A·X + B| = " +
            FormatValue(result.ResidualNorm, "G6"));

        var xParts = new List<string>();
        if (result.Solution != null)
        {
          foreach (double value in result.Solution)
            xParts.Add(FormatValue(value, "G10"));
        }
        builder.AppendLine("X = (" + string.Join("; ", xParts) + ")");
        builder.AppendLine();
      }

      return builder.ToString();
    }

    // ================== Генерация данных ==================
    private void GenerateData(object sender, EventArgs e)
    {
      if (_isCalculating)
        return;

      double min, max;
      bool integerMode;
      if (!ValidateGenerationParams(out min, out max, out integerMode))
        return;

      int n = (int)_nudSize.Value;
      double[,] a = null;
      double[] b = null;
      bool found = false;

      for (int attempt = 0; attempt < 120 && !found; attempt++)
      {
        var candidateA = new double[n, n];
        var candidateB = new double[n];

        for (int i = 0; i < n; i++)
        {
          for (int j = 0; j < n; j++)
            candidateA[i, j] = NextCoefficient(min, max, integerMode);
          candidateB[i] = NextCoefficient(min, max, integerMode);
        }

        if (SlaeSolver.IsNonsingular(candidateA))
        {
          a = candidateA;
          b = candidateB;
          found = true;
        }
      }

      if (!found)
      {
        MessageBox.Show(
            "Не удалось сгенерировать невырожденную матрицу A за 120 попыток.\n" +
            "Измените диапазон или тип коэффициентов (например, не используйте " +
            "только нули или слишком узкий диапазон).",
            "Генерация данных",
            MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return;
      }

      string note = string.Format(CultureInfo.InvariantCulture,
          "Сгенерирована система N = {0} ({1}, диапазон [{2}; {3}]).",
          n, integerMode ? "целые" : "дробные",
          FormatValue(min, "G10"), FormatValue(max, "G10"));

      SetSystemData(a, b, note, true);
    }

    private double NextCoefficient(double min, double max, bool integerMode)
    {
      if (integerMode)
      {
        double low = Math.Ceiling(min);
        double high = Math.Floor(max);
        return low + Math.Floor(_random.NextDouble() * (high - low + 1.0));
      }

      double raw = min + _random.NextDouble() * (max - min);
      double range = max - min;
      int digits = range >= 0.1 ? 2 : (range >= 0.0001 ? 6 : 12);
      double rounded = Math.Round(raw, digits, MidpointRounding.AwayFromZero);
      if (rounded < min) rounded = min;
      if (rounded > max) rounded = max;
      return rounded;
    }

    private bool ValidateGenerationParams(
        out double min, out double max, out bool integerMode)
    {
      min = 0;
      max = 0;
      integerMode = true;

      _txtMin.BackColor = Color.White;
      _txtMax.BackColor = Color.White;
      _errorProvider.SetError(_txtMin, string.Empty);
      _errorProvider.SetError(_txtMax, string.Empty);

      var errors = new List<string>();
      bool minOk = TryParseDouble(_txtMin.Text, out min);
      bool maxOk = TryParseDouble(_txtMax.Text, out max);

      if (!minOk)
      {
        _txtMin.BackColor = Color.MistyRose;
        _errorProvider.SetError(_txtMin, "Введите число.");
        errors.Add("• min должно быть числом.");
      }

      if (!maxOk)
      {
        _txtMax.BackColor = Color.MistyRose;
        _errorProvider.SetError(_txtMax, "Введите число.");
        errors.Add("• max должно быть числом.");
      }

      if (minOk && Math.Abs(min) > 1000000)
      {
        _txtMin.BackColor = Color.MistyRose;
        _errorProvider.SetError(_txtMin, "Допустимый диапазон: ±1 000 000.");
        errors.Add("• min должно быть в диапазоне от −1 000 000 до 1 000 000.");
      }

      if (maxOk && Math.Abs(max) > 1000000)
      {
        _txtMax.BackColor = Color.MistyRose;
        _errorProvider.SetError(_txtMax, "Допустимый диапазон: ±1 000 000.");
        errors.Add("• max должно быть в диапазоне от −1 000 000 до 1 000 000.");
      }

      if (minOk && maxOk && min >= max)
      {
        _txtMax.BackColor = Color.MistyRose;
        _errorProvider.SetError(_txtMax, "max должно быть больше min.");
        errors.Add("• max должно быть больше min.");
      }

      ValueKindChoice kind = _cmbValueKind.SelectedItem as ValueKindChoice;
      if (kind == null)
      {
        errors.Add("• Выберите тип коэффициентов.");
      }
      else
      {
        integerMode = kind.Integer;
      }

      if (errors.Count == 0 && integerMode)
      {
        double low = Math.Ceiling(min);
        double high = Math.Floor(max);
        if (low > high)
        {
          _txtMin.BackColor = Color.MistyRose;
          _txtMax.BackColor = Color.MistyRose;
          errors.Add("• В заданном диапазоне нет целых чисел.");
        }
        else if (low == 0 && high == 0)
        {
          errors.Add("• Диапазон не должен состоять только из нуля.");
        }
      }
      else if (errors.Count == 0 && !integerMode && min == 0 && max == 0)
      {
        errors.Add("• Диапазон не должен состоять только из нуля.");
      }

      if (errors.Count > 0)
      {
        MessageBox.Show(
            "Проверьте параметры генерации:\n\n" + string.Join("\n", errors),
            "Ошибка ввода",
            MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return false;
      }

      return true;
    }

    // ================== Примеры и очистка ==================
    private void ApplyExample2x2()
    {
      if (_isCalculating)
        return;

      double[,] a =
      {
        { 2, 1 },
        { 1, 3 }
      };
      double[] b = { -4, -7 };
      SetSystemData(a, b, "Пример 2×2: X = (1; 2).", true);
    }

    private void ApplyExample3x3()
    {
      if (_isCalculating)
        return;

      double[,] a =
      {
        { 4, 1, 0 },
        { 1, 5, 1 },
        { 0, 1, 6 }
      };
      double[] b = { -2, 6, -16 };
      SetSystemData(a, b, "Пример 3×3: X = (1; −2; 3).", true);
    }

    private void ApplySingularExample()
    {
      if (_isCalculating)
        return;

      double[,] a =
      {
        { 1, 2 },
        { 2, 4 }
      };
      double[] b = { -3, -6 };
      SetSystemData(a, b, "Вырожденная система 2×2 (строки пропорциональны).",
          true);
    }

    private void ClearAll(object sender, EventArgs e)
    {
      if (_isCalculating)
        return;

      if (MessageBox.Show(
          "Очистить таблицу и результаты расчёта?",
          "Подтверждение",
          MessageBoxButtons.YesNo,
          MessageBoxIcon.Question) != DialogResult.Yes)
        return;

      _updatingGrid = true;
      try
      {
        for (int i = 0; i < _gridInput.RowCount; i++)
        {
          _gridInput.Rows[i].ErrorText = string.Empty;
          for (int j = 0; j < _gridInput.Columns.Count; j++)
          {
            DataGridViewCell cell = _gridInput.Rows[i].Cells[j];
            cell.Value = null;
            cell.Style.BackColor = Color.Empty;
          }
        }
      }
      finally
      {
        _updatingGrid = false;
      }

      ClearValidation();
      ResetResults();
      _dataNote = string.Empty;
      _lblStatus.Text = "Таблица очищена. Введите данные или сгенерируйте их.";
    }

    // ================== Загрузка ==================
    private void LoadFromExcel(object sender, EventArgs e)
    {
      if (_isCalculating)
        return;

      using (var dialog = new OpenFileDialog())
      {
        dialog.Title = "Загрузить систему из Excel или CSV";
        dialog.Filter =
            "Excel и CSV (*.xlsx;*.xlsm;*.csv)|*.xlsx;*.xlsm;*.csv|" +
            "Excel (*.xlsx;*.xlsm)|*.xlsx;*.xlsm|" +
            "CSV (*.csv)|*.csv|Все файлы (*.*)|*.*";

        if (dialog.ShowDialog(this) != DialogResult.OK)
          return;

        SlaeSystemData data;
        UseWaitCursor = true;
        try
        {
          data = SlaeDataIO.LoadFromFile(dialog.FileName);
        }
        catch (NotSupportedException ex)
        {
          UseWaitCursor = false;
          MessageBox.Show(ex.Message, "Формат файла",
              MessageBoxButtons.OK, MessageBoxIcon.Warning);
          return;
        }
        catch (Exception ex)
        {
          UseWaitCursor = false;
          MessageBox.Show(
              "Не удалось загрузить файл:\n" + ex.Message,
              "Ошибка загрузки",
              MessageBoxButtons.OK, MessageBoxIcon.Error);
          return;
        }
        finally
        {
          UseWaitCursor = false;
        }

        string note = "Загружено из файла «" + System.IO.Path.GetFileName(
            dialog.FileName) + "» (N = " + data.N + ").";
        SetSystemData(data.A, data.B, note, true);
      }
    }

    private async void LoadFromGoogle(object sender, EventArgs e)
    {
      if (_isCalculating)
        return;

      string url = _txtGoogleUrl.Text.Trim();
      _txtGoogleUrl.BackColor = Color.White;
      _errorProvider.SetError(_txtGoogleUrl, string.Empty);

      if (url.Length == 0)
      {
        _txtGoogleUrl.BackColor = Color.MistyRose;
        _errorProvider.SetError(_txtGoogleUrl, "Вставьте ссылку или ID таблицы.");
        MessageBox.Show(
            "Вставьте ссылку на публичную Google-таблицу или её ID.",
            "Google Таблица",
            MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return;
      }

      SlaeSystemData data = null;
      UseWaitCursor = true;
      _lblStatus.Text = "Загрузка данных из Google-таблицы...";

      try
      {
        data = await SlaeDataIO.LoadFromGoogleAsync(url);
        if (IsDisposed)
          return;
        _txtGoogleUrl.BackColor = Color.White;
      }
      catch (Exception ex)
      {
        if (!IsDisposed)
        {
          _txtGoogleUrl.BackColor = Color.MistyRose;
          _errorProvider.SetError(_txtGoogleUrl, "Не удалось загрузить.");
          _lblStatus.Text = "Ошибка загрузки из Google-таблицы.";
          MessageBox.Show(
              "Не удалось загрузить Google-таблицу:\n" + ex.Message,
              "Google Таблица",
              MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
      }
      finally
      {
        UseWaitCursor = false;
      }

      if (data != null && !IsDisposed)
      {
        SetSystemData(data.A, data.B,
            "Загружено из Google-таблицы (N = " + data.N + ").", true);
      }
    }

    // ================== Экспорт ==================
    private bool TryGetExportData(
        out double[,] a, out double[] b, out double[] x,
        out SlaeResult displayedResult)
    {
      a = null;
      b = null;
      x = null;
      displayedResult = null;

      if (_isCalculating)
      {
        MessageBox.Show(
            "Дождитесь окончания расчёта.",
            "Экспорт",
            MessageBoxButtons.OK, MessageBoxIcon.Information);
        return false;
      }

      SlaeResult result = null;
      if (_displayedMethod.HasValue)
        _results.TryGetValue(_displayedMethod.Value, out result);

      if (result == null || !result.Success || result.Solution == null ||
          _solvedA == null || _solvedB == null)
      {
        string message = _results.Count == 0
            ? "Сначала выполните расчёт: меню «Расчёт → Рассчитать» (Ctrl+R)."
            : "Для выбранного метода решение не найдено (система вырождена).\n" +
              "Выберите в списке метод, который нашёл решение, или проверьте систему.";
        MessageBox.Show(message, "Экспорт",
            MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return false;
      }

      a = _solvedA;
      b = _solvedB;
      x = result.Solution;
      displayedResult = result;
      return true;
    }

    private void ExportToExcel(object sender, EventArgs e)
    {
      double[,] a;
      double[] b, x;
      SlaeResult result;
      if (!TryGetExportData(out a, out b, out x, out result))
        return;

      using (var dialog = new SaveFileDialog())
      {
        dialog.Title = "Экспорт решения СЛАУ в Excel (новый лист)";
        dialog.Filter = "Книга Excel (*.xlsx)|*.xlsx";
        dialog.DefaultExt = "xlsx";
        dialog.AddExtension = true;
        dialog.FileName = "СЛАУ_решение.xlsx";
        dialog.OverwritePrompt = false;

        if (dialog.ShowDialog(this) != DialogResult.OK)
          return;

        try
        {
          UseWaitCursor = true;
          string sheetName = SlaeDataIO.ExportToExcel(
              dialog.FileName, a, b, x,
              SlaeSolver.GetMethodName(result.Method),
              result.ElapsedMs, result.ResidualNorm);

          _lblStatus.Text = "Экспорт выполнен: лист «" + sheetName +
              "» в файле " + System.IO.Path.GetFileName(dialog.FileName) + ".";
          MessageBox.Show(
              "Данные A, B и X (" + SlaeSolver.GetMethodName(result.Method) +
              ") записаны на новый лист «" + sheetName + "».\n\nФайл: " +
              dialog.FileName,
              "Экспорт в Excel",
              MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
          MessageBox.Show(
              "Не удалось сохранить файл Excel:\n" + ex.Message + "\n\n" +
              "Если файл открыт в Excel, закройте его и повторите экспорт.",
              "Ошибка экспорта",
              MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
          UseWaitCursor = false;
        }
      }
    }

    private void ExportToGoogle(object sender, EventArgs e)
    {
      double[,] a;
      double[] b, x;
      SlaeResult result;
      if (!TryGetExportData(out a, out b, out x, out result))
        return;

      string tsv = SlaeDataIO.BuildGoogleTsv(a, b, x);
      try
      {
        Clipboard.SetText(tsv);
      }
      catch (Exception ex)
      {
        MessageBox.Show(
            "Не удалось скопировать данные в буфер обмена:\n" + ex.Message,
            "Экспорт в Google Таблицу",
            MessageBoxButtons.OK, MessageBoxIcon.Error);
        return;
      }

      bool opened = true;
      try
      {
        Process.Start("https://sheets.new");
      }
      catch
      {
        opened = false;
      }

      string message =
          "Таблица A, B и X (" + SlaeSolver.GetMethodName(result.Method) +
          ") скопирована в буфер обмена (TSV, " + (result.Size + 1) + " строк).\n\n" +
          (opened
              ? "Открывается новая Google-таблица. Вставьте данные (Ctrl+V) " +
                "в ячейку A1 — они займут новый лист."
              : "Откройте https://sheets.new в браузере и вставьте данные " +
                "(Ctrl+V) в ячейку A1.");
      _lblStatus.Text = "Данные для Google Таблицы скопированы в буфер обмена.";
      MessageBox.Show(message, "Экспорт в Google Таблицу",
          MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    // ================== Сброс и утилиты ==================
    private void ResetResults()
    {
      _results.Clear();
      _solvedA = null;
      _solvedB = null;
      _displayedMethod = null;
      _txtResults.Text = string.Empty;
      _gridX.Rows.Clear();

      _updatingOutput = true;
      _cmbOutputMethod.Items.Clear();
      _cmbOutputMethod.Enabled = false;
      _updatingOutput = false;
    }

    private void ClearValidation()
    {
      TextBox[] fields = { _txtMin, _txtMax, _txtGoogleUrl };
      foreach (TextBox field in fields)
      {
        field.BackColor = Color.White;
        _errorProvider.SetError(field, string.Empty);
      }

      if (_gridInput != null)
      {
        for (int i = 0; i < _gridInput.RowCount; i++)
        {
          _gridInput.Rows[i].ErrorText = string.Empty;
          for (int j = 0; j < _gridInput.Columns.Count; j++)
            _gridInput.Rows[i].Cells[j].Style.BackColor = Color.Empty;
        }
      }
    }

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

    private static string FormatValue(double value, string format)
    {
      if (double.IsNaN(value) || double.IsInfinity(value))
        return "—";
      return value.ToString(format, CultureInfo.InvariantCulture);
    }

    private static string FormatDeterminant(SlaeResult result)
    {
      if (double.IsNaN(result.Determinant))
        return "—";
      if (double.IsPositiveInfinity(result.Determinant))
        return "+∞ (переполнение double)";
      if (double.IsNegativeInfinity(result.Determinant))
        return "−∞ (переполнение double)";
      if (result.Determinant == 0 && result.Success)
        return "≈ 0 (|det| < 5·10⁻³²⁴)";
      return result.Determinant.ToString("G10", CultureInfo.InvariantCulture);
    }

    private static string FormatElapsed(double milliseconds)
    {
      return milliseconds.ToString("0.####", CultureInfo.InvariantCulture) +
             " мс";
    }

    private sealed class MethodChoice
    {
      public SlaeMethod Method { get; private set; }

      public MethodChoice(SlaeMethod method)
      {
        Method = method;
      }

      public override string ToString()
      {
        return SlaeSolver.GetMethodName(Method);
      }
    }

    private sealed class ValueKindChoice
    {
      public string Text { get; private set; }
      public bool Integer { get; private set; }

      public ValueKindChoice(string text, bool integer)
      {
        Text = text;
        Integer = integer;
      }

      public override string ToString()
      {
        return Text;
      }
    }
  }
}
