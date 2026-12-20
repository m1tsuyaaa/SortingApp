using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;
using SortingApp.Numeric;

namespace SortingApp.Forms
{
  public class NewtonForm : Form
  {
    private MenuStrip menuStrip;
    private TextBox txtA, txtB, txtX0, txtEpsilon, txtFunction;
    private RadioButton rbMin, rbMax, rbRoot;
    private Label lblResult, lblStep;
    private Panel graphPanel;
    private TrackBar trkStep;
    private Button btnStepBack, btnStepForward, btnPlay;
    private CheckBox chkShowLocal;
    private Timer _animationTimer;

    private Func<double, double> _lastFunc;
    private double _lastA = -1, _lastB = 4;
    private NewtonResult _lastResult;
    private int _currentStep = -1;
    private bool _isPlaying = false;

    private bool _isDragging = false;
    private bool _hasMoved = false;
    private Point _dragStart;
    private Point _mouseDownPoint;
    private float _offsetX = 0, _offsetY = 0;
    private float _zoom = 1.0f;

    private Func<double, float> _lastToPx;
    private Func<double, float> _lastToPy;

    public NewtonForm()
    {
      InitializeUI();
      InitializeAnimation();
    }

    private void InitializeUI()
    {
      Text = "Метод Ньютона";
      Width = 1400;
      Height = 800;
      StartPosition = FormStartPosition.CenterScreen;
      MinimumSize = new Size(1100, 700);
      Font = new Font("Segoe UI", 9);
      DoubleBuffered = true;

      // ---------- MenuStrip ----------
      menuStrip = new MenuStrip();

      var fileMenu = new ToolStripMenuItem("Файл");
      fileMenu.DropDownItems.Add("Выход", null, (s, e) => Close());

      var actionMenu = new ToolStripMenuItem("Действия");
      actionMenu.DropDownItems.Add("Рассчитать", null, Calculate);
      actionMenu.DropDownItems.Add("Очистить", null, ClearAll);
      actionMenu.DropDownItems.Add(new ToolStripSeparator());
      actionMenu.DropDownItems.Add("Пошаговый просмотр...", null, ShowSteps);
      actionMenu.DropDownItems.Add(new ToolStripSeparator());
      actionMenu.DropDownItems.Add("Пример 1: x³ - 3x² + 2 (глобальный min)", null, (s, e) => SetExample(1));
      actionMenu.DropDownItems.Add("Пример 2: x² - 4 (корень)", null, (s, e) => SetExample(2));
      actionMenu.DropDownItems.Add("Пример 3: sin(x) на [0; 2π] (глобальный max)", null, (s, e) => SetExample(3));

      var viewMenu = new ToolStripMenuItem("Вид");
      viewMenu.DropDownItems.Add("Приблизить к итерациям", null, (s, e) => ZoomToIterations());
      viewMenu.DropDownItems.Add("Показать весь отрезок [a; b]", null, (s, e) => ResetView());
      viewMenu.DropDownItems.Add("Сбросить вид (ПКМ)", null, (s, e) => ResetView());

      var helpMenu = new ToolStripMenuItem("Справка");
      helpMenu.DropDownItems.Add("О методе", null, (s, e) =>
          MessageBox.Show(
              "МЕТОД НЬЮТОНА (касательных)\n\n" +
              "Поиск экстремума на [a; b]:\n" +
              "x_{n+1} = x_n - f'(x_n) / f''(x_n)\n\n" +
              "Сначала отрезок сканируется:\n" +
              "ищутся все смены знака f'(x).\n" +
              "Из каждой такой точки запускается\n" +
              "метод Ньютона. Затем выбирается\n" +
              "ТОЛЬКО ГЛОБАЛЬНЫЙ минимум/максимум,\n" +
              "а не ближайший локальный.\n\n" +
              "Ограничение [a; b] учитывается:\n" +
              "если глобальный экстремум лежит\n" +
              "на границе, так и будет показано.\n\n" +
              "Поиск корня:\n" +
              "x_{n+1} = x_n - f(x_n) / f'(x_n)\n\n" +
              "Производные вычисляются численно.\n" +
              "Поддерживается: + - * / ^ ( ) | |\n" +
              "sin cos tan exp log sqrt abs pi e x",
              "О методе", MessageBoxButtons.OK, MessageBoxIcon.Information));

      menuStrip.Items.Add(fileMenu);
      menuStrip.Items.Add(actionMenu);
      menuStrip.Items.Add(viewMenu);
      menuStrip.Items.Add(helpMenu);
      MainMenuStrip = menuStrip;
      Controls.Add(menuStrip);

      // ---------- Левая панель ----------
      var inputPanel = new Panel
      {
        Left = 10,
        Top = 30,
        Width = 320,
        Height = 720,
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

      AddInputField(inputPanel, "Начальное x₀:", ref y, out txtX0, "1.5");
      AddInputField(inputPanel, "Точность ε:", ref y, out txtEpsilon, "0.0001");

      // Ограничение — отрезок поиска [a; b]
      var lblInterval = new Label
      {
        Text = "Отрезок [a; b]:",
        Left = 10,
        Top = y,
        Width = 140
      };
      inputPanel.Controls.Add(lblInterval);

      txtA = new TextBox
      {
        Left = 155,
        Top = y - 3,
        Width = 68,
        Text = "-1",
        Font = new Font("Consolas", 9)
      };
      inputPanel.Controls.Add(txtA);

      var lblSemicolon = new Label
      {
        Text = ";",
        Left = 226,
        Top = y,
        Width = 10
      };
      inputPanel.Controls.Add(lblSemicolon);

      txtB = new TextBox
      {
        Left = 240,
        Top = y - 3,
        Width = 65,
        Text = "4",
        Font = new Font("Consolas", 9)
      };
      inputPanel.Controls.Add(txtB);
      y += 35;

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
        Text = "x^3 - 3*x^2 + 2",
        Font = new Font("Consolas", 10)
      };
      inputPanel.Controls.Add(txtFunction);
      y += 35;

      // Радио-кнопки
      rbMin = new RadioButton { Text = "Минимум", Left = 10, Top = y, Width = 100, Checked = true };
      inputPanel.Controls.Add(rbMin);

      rbMax = new RadioButton { Text = "Максимум", Left = 115, Top = y, Width = 100 };
      inputPanel.Controls.Add(rbMax);

      rbRoot = new RadioButton { Text = "Корень", Left = 220, Top = y, Width = 80 };
      inputPanel.Controls.Add(rbRoot);
      y += 30;

      var lblHint = new Label
      {
        Text = "Минимум и максимум ищутся\n" +
                 "только ГЛОБАЛЬНЫЕ на [a; b].\n" +
                 "x₀ — старт для поиска корня.",
        Left = 10,
        Top = y,
        Width = 300,
        Height = 60,
        ForeColor = Color.Gray,
        Font = new Font("Segoe UI", 8, FontStyle.Italic)
      };
      inputPanel.Controls.Add(lblHint);
      y += 68;

      var resultPanel = new Panel
      {
        Left = 10,
        Top = y,
        Width = 295,
        Height = 190,
        BorderStyle = BorderStyle.FixedSingle,
        BackColor = Color.FromArgb(245, 250, 255)
      };

      var lblResTitle = new Label
      {
        Text = "РЕЗУЛЬТАТ",
        Left = 10,
        Top = 6,
        Width = 270,
        Font = new Font("Segoe UI", 9, FontStyle.Bold),
        ForeColor = Color.FromArgb(0, 51, 102)
      };
      resultPanel.Controls.Add(lblResTitle);

      lblResult = new Label
      {
        Text = "—",
        Left = 10,
        Top = 26,
        Width = 275,
        Height = 158,
        Font = new Font("Consolas", 8.5f),
        ForeColor = Color.FromArgb(0, 100, 0)
      };
      resultPanel.Controls.Add(lblResult);

      inputPanel.Controls.Add(resultPanel);
      y += 200;

      // ---------- Пошаговое переключение ----------
      lblStep = new Label
      {
        Text = "Шаг: —",
        Left = 10,
        Top = y,
        Width = 295,
        Height = 18,
        Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
        ForeColor = Color.FromArgb(0, 51, 102)
      };
      inputPanel.Controls.Add(lblStep);
      y += 20;

      trkStep = new TrackBar
      {
        Left = 8,
        Top = y,
        Width = 298,
        Height = 38,
        Minimum = 0,
        Maximum = 0,
        TickStyle = TickStyle.None,
        SmallChange = 1,
        LargeChange = 1
      };
      trkStep.ValueChanged += (s, e) =>
      {
        if (_lastResult == null) return;
        _currentStep = trkStep.Value;
        UpdateStepInfo();
        graphPanel.Invalidate();
      };
      inputPanel.Controls.Add(trkStep);
      y += 42;

      btnStepBack = new Button
      {
        Text = "◀",
        Left = 10,
        Top = y,
        Width = 55,
        Height = 30
      };
      btnStepBack.Click += (s, e) => StepBackward();
      inputPanel.Controls.Add(btnStepBack);

      btnPlay = new Button
      {
        Text = "▶ Анимация",
        Left = 70,
        Top = y,
        Width = 170,
        Height = 30,
        BackColor = Color.FromArgb(0, 120, 215),
        ForeColor = Color.White,
        FlatStyle = FlatStyle.Flat
      };
      btnPlay.FlatAppearance.BorderSize = 0;
      btnPlay.Click += (s, e) => TogglePlay();
      inputPanel.Controls.Add(btnPlay);

      btnStepForward = new Button
      {
        Text = "▶",
        Left = 245,
        Top = y,
        Width = 55,
        Height = 30
      };
      btnStepForward.Click += (s, e) => StepForward();
      inputPanel.Controls.Add(btnStepForward);
      y += 38;

      var btnZoomSteps = new Button
      {
        Text = "Приблизить к итерациям",
        Left = 10,
        Top = y,
        Width = 290,
        Height = 28
      };
      btnZoomSteps.Click += (s, e) => ZoomToIterations();
      inputPanel.Controls.Add(btnZoomSteps);
      y += 34;

      chkShowLocal = new CheckBox
      {
        Text = "Показывать локальные экстремумы",
        Left = 10,
        Top = y,
        Width = 290,
        Height = 22,
        Checked = false
      };
      chkShowLocal.CheckedChanged += (s, e) => graphPanel.Invalidate();
      inputPanel.Controls.Add(chkShowLocal);

      Controls.Add(inputPanel);

      // ---------- График ----------
      graphPanel = new Panel
      {
        Left = 340,
        Top = 30,
        Width = 1030,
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
    }

    private void AddInputField(Panel parent, string label, ref int y,
        out TextBox textBox, string defaultValue)
    {
      var lbl = new Label { Text = label, Left = 10, Top = y, Width = 140 };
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

    private void InitializeAnimation()
    {
      _animationTimer = new Timer();
      _animationTimer.Interval = 600;
      _animationTimer.Tick += (s, e) =>
      {
        if (_lastResult == null || _lastResult.Steps.Count == 0)
        {
          StopAnimation();
          return;
        }

        if (_currentStep < _lastResult.Steps.Count - 1)
          SetCurrentStep(_currentStep + 1);
        else
          StopAnimation();
      };
    }

    // ================== Расчёт ==================
    private void Calculate(object sender, EventArgs e)
    {
      StopAnimation();

      if (!TryParseDouble(txtA.Text, out double a)) { ShowError("a — не число!"); return; }
      if (!TryParseDouble(txtB.Text, out double b)) { ShowError("b — не число!"); return; }
      if (a >= b) { ShowError("Должно выполняться a < b!"); return; }

      if (!TryParseDouble(txtX0.Text, out double x0)) { ShowError("x₀ — не число!"); return; }
      if (x0 < a || x0 > b)
      {
        ShowError("Начальная точка x₀ должна лежать внутри отрезка [a; b]!");
        return;
      }

      if (!TryParseDouble(txtEpsilon.Text, out double eps)) { ShowError("ε — не число!"); return; }
      if (eps <= 0) { ShowError("Точность ε должна быть > 0!"); return; }

      FunctionParser parser;
      try
      {
        parser = new FunctionParser(txtFunction.Text);
        parser.Evaluate(x0);
      }
      catch (Exception ex) { ShowError($"Ошибка в формуле: {ex.Message}"); return; }

      Func<double, double> func = x => parser.Evaluate(x);

      try
      {
        _lastFunc = func;
        _lastA = a;
        _lastB = b;

        if (rbRoot.Checked)
          _lastResult = NewtonMethod.FindRoot(func, x0, eps);
        else
          _lastResult = NewtonMethod.FindExtremum(func, x0, eps, rbMax.Checked, 200, a, b);

        _currentStep = _lastResult.Steps.Count - 1;

        _offsetX = 0;
        _offsetY = 0;
        _zoom = 1.0f;

        string modeStr;
        if (_lastResult.IsRoot)
          modeStr = "КОРЕНЬ";
        else if (_lastResult.IsMaximum)
          modeStr = _lastResult.AtBoundary ? "ГЛОБАЛЬНЫЙ МАКСИМУМ (граница)" : "ГЛОБАЛЬНЫЙ МАКСИМУМ";
        else
          modeStr = _lastResult.AtBoundary ? "ГЛОБАЛЬНЫЙ МИНИМУМ (граница)" : "ГЛОБАЛЬНЫЙ МИНИМУМ";

        string text =
            $"{modeStr}:\n" +
            $"x* = {_lastResult.XResult:F8}\n" +
            $"f(x*) = {_lastResult.FResult:F8}\n" +
            $"Итераций: {_lastResult.Iterations}\n" +
            $"Отрезок: [{a:F3}; {b:F3}]";

        if (!_lastResult.IsRoot)
          text += $"\nСтационарных точек: {_lastResult.StationaryPoints.Count}";

        if (!string.IsNullOrEmpty(_lastResult.Note))
          text += "\n" + _lastResult.Note;

        lblResult.Text = text;

        trkStep.Maximum = Math.Max(0, _lastResult.Steps.Count - 1);
        trkStep.Value = Math.Max(0, Math.Min(_currentStep, trkStep.Maximum));
        UpdateStepInfo();

        // Если точки итераций «слиплись» на фоне всего отрезка,
        // сразу показываем их крупно — переключаться так удобнее.
        if (!_lastResult.IsRoot && !_lastResult.AtBoundary &&
            _lastResult.Steps.Count >= 3)
        {
          double stepMin = double.MaxValue, stepMax = double.MinValue;
          foreach (var s in _lastResult.Steps)
          {
            if (s.X < stepMin) stepMin = s.X;
            if (s.X > stepMax) stepMax = s.X;
          }

          if (stepMax - stepMin < (b - a) * 0.2)
            ZoomToIterations();
        }

        graphPanel.Invalidate();
        Text = "Метод Ньютона — Расчёт завершён";
      }
      catch (Exception ex)
      {
        _lastResult = null;
        _currentStep = -1;
        lblResult.Text = "—";
        lblStep.Text = "Шаг: —";
        trkStep.Maximum = 0;
        trkStep.Value = 0;
        graphPanel.Invalidate();
        ShowError($"Ошибка расчёта:\n{ex.Message}");
      }
    }

    private void ShowSteps(object sender, EventArgs e)
    {
      if (_lastResult == null || _lastResult.Steps.Count == 0)
      {
        MessageBox.Show("Сначала выполните расчёт.", "Внимание", MessageBoxButtons.OK, MessageBoxIcon.Information);
        return;
      }

      using (var stepsForm = new StepsFormNewton(_lastResult))
      {
        stepsForm.ShowDialog(this);
      }
    }

    private void ClearAll(object sender, EventArgs e)
    {
      if (MessageBox.Show("Очистить все данные?", "Подтверждение", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

      StopAnimation();
      txtA.Text = "-1"; txtB.Text = "4";
      txtX0.Text = "1.5"; txtEpsilon.Text = "0.0001"; txtFunction.Text = "x^3 - 3*x^2 + 2";
      lblResult.Text = "—";
      lblStep.Text = "Шаг: —";
      _lastFunc = null;
      _lastResult = null;
      _currentStep = -1;
      _offsetX = 0; _offsetY = 0; _zoom = 1.0f;
      trkStep.Maximum = 0;
      trkStep.Value = 0;

      graphPanel.Invalidate();
      Text = "Метод Ньютона";
    }

    private void SetExample(int num)
    {
      switch (num)
      {
        case 1:
          txtA.Text = "-1"; txtB.Text = "4";
          txtX0.Text = "2.5"; txtEpsilon.Text = "0.0001";
          txtFunction.Text = "x^3 - 3*x^2 + 2";
          rbMin.Checked = true;
          break;
        case 2:
          txtA.Text = "0"; txtB.Text = "4";
          txtX0.Text = "3"; txtEpsilon.Text = "0.0001";
          txtFunction.Text = "x^2 - 4";
          rbRoot.Checked = true;
          break;
        case 3:
          txtA.Text = "0"; txtB.Text = "6.283185307";
          txtX0.Text = "1.5"; txtEpsilon.Text = "0.0001";
          txtFunction.Text = "sin(x)";
          rbMax.Checked = true;
          break;
      }
      Calculate(null, EventArgs.Empty);
    }

    private void ResetView() { _offsetX = 0; _offsetY = 0; _zoom = 1.0f; graphPanel.Invalidate(); }

    /// <summary>Приближает график к промежуточным точкам итераций.</summary>
    private void ZoomToIterations()
    {
      if (_lastResult == null || _lastResult.Steps.Count == 0 || _lastFunc == null)
        return;

      double minX = double.MaxValue;
      double maxX = double.MinValue;

      foreach (var step in _lastResult.Steps)
      {
        if (step.X < minX) minX = step.X;
        if (step.X > maxX) maxX = step.X;
      }

      if (minX > maxX) return;

      double stepSpan = maxX - minX;
      double intervalSpan = Math.Max(_lastB - _lastA, 1e-9);
      double pad = Math.Max(stepSpan * 0.25, intervalSpan * 0.02);
      double viewLo = minX - pad;
      double viewHi = maxX + pad;

      if (viewHi - viewLo < 1e-9) return;

      double xRange = intervalSpan * 1.24;
      double baseCenter = (_lastA + _lastB) / 2.0;
      double desiredCenter = (viewLo + viewHi) / 2.0;

      _zoom = (float)(xRange / (viewHi - viewLo));
      if (_zoom > 50) _zoom = 50;
      if (_zoom < 0.05f) _zoom = 0.05f;

      int plotW = Math.Max(50, graphPanel.Width - 110);
      _offsetX = (float)((desiredCenter - baseCenter) * plotW * _zoom / xRange);
      _offsetY = 0;

      graphPanel.Invalidate();
    }

    // ================== Переключение шагов ==================
    private void SetCurrentStep(int step)
    {
      if (_lastResult == null || _lastResult.Steps.Count == 0) return;

      int clamped = Math.Max(0, Math.Min(step, _lastResult.Steps.Count - 1));
      _currentStep = clamped;
      trkStep.Value = clamped;
      UpdateStepInfo();
      graphPanel.Invalidate();
    }

    private void StepBackward() { SetCurrentStep(_currentStep - 1); }
    private void StepForward() { SetCurrentStep(_currentStep + 1); }

    private void UpdateStepInfo()
    {
      if (_lastResult == null || _lastResult.Steps.Count == 0 || _currentStep < 0)
      {
        lblStep.Text = "Шаг: —";
        return;
      }

      var step = _lastResult.Steps[_currentStep];

      int iterations = Math.Max(1, _lastResult.Steps.Count - 1);

      if (_currentStep == _lastResult.Steps.Count - 1)
      {
        lblStep.Text = $"Финал: x* = {_lastResult.XResult:F6}";
      }
      else
      {
        lblStep.Text = $"Шаг {_currentStep + 1} из {iterations}: x = {step.X:F6}";
      }
    }

    private void TogglePlay()
    {
      if (_isPlaying) StopAnimation();
      else StartAnimation();
    }

    private void StartAnimation()
    {
      if (_lastResult == null || _lastResult.Steps.Count < 2) return;

      if (_currentStep >= _lastResult.Steps.Count - 1)
        SetCurrentStep(0);

      _isPlaying = true;
      btnPlay.Text = "⏸ Пауза";
      btnPlay.BackColor = Color.FromArgb(200, 80, 80);
      _animationTimer.Start();
    }

    private void StopAnimation()
    {
      _isPlaying = false;
      if (btnPlay != null)
      {
        btnPlay.Text = "▶ Анимация";
        btnPlay.BackColor = Color.FromArgb(0, 120, 215);
      }
      if (_animationTimer != null)
        _animationTimer.Stop();
    }

    // ================== Мышь ==================
    private void GraphPanel_MouseDown(object sender, MouseEventArgs e)
    {
      if (e.Button == MouseButtons.Left)
      {
        _isDragging = true;
        _hasMoved = false;
        _dragStart = e.Location;
        _mouseDownPoint = e.Location;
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

      if (Math.Abs(e.X - _mouseDownPoint.X) + Math.Abs(e.Y - _mouseDownPoint.Y) > 4)
        _hasMoved = true;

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

      if (e.Button != MouseButtons.Left || _hasMoved ||
          _lastResult == null || _lastToPx == null)
        return;

      // Клик по промежуточной точке — переключение на этот шаг.
      int best = -1;
      double bestDist = 15 * 15;

      for (int i = 0; i < _lastResult.Steps.Count; i++)
      {
        var step = _lastResult.Steps[i];
        float sx = _lastToPx(step.X);
        float sy = _lastToPy(step.FX);

        if (float.IsNaN(sx) || float.IsInfinity(sx) ||
            float.IsNaN(sy) || float.IsInfinity(sy))
          continue;

        double dx = sx - e.X;
        double dy = sy - e.Y;
        double dist = dx * dx + dy * dy;

        if (dist < bestDist)
        {
          bestDist = dist;
          best = i;
        }
      }

      if (best >= 0)
        SetCurrentStep(best);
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
      g.Clear(Color.White);

      int W = graphPanel.Width, H = graphPanel.Height;
      int padLeft = 70, padRight = 40, padTop = 40, padBottom = 60;
      int plotW = W - padLeft - padRight;
      int plotH = H - padTop - padBottom;

      if (plotW < 50 || plotH < 50) return;

      if (_lastFunc == null || _lastResult == null || _lastResult.Steps.Count == 0)
      {
        using (var font = new Font("Segoe UI", 12))
        using (var brush = new SolidBrush(Color.Gray))
        {
          var text = "Введите параметры и нажмите «Рассчитать»";
          var size = g.MeasureString(text, font);
          g.DrawString(text, font, brush, (W - size.Width) / 2, (H - size.Height) / 2);
        }
        return;
      }

      double span = Math.Max(_lastB - _lastA, 1e-9);
      double baseXMin = _lastA - span * 0.12;
      double baseXMax = _lastB + span * 0.12;
      double xRange = baseXMax - baseXMin;

      double centerX = (baseXMin + baseXMax) / 2 + _offsetX / (plotW * _zoom) * xRange;
      double halfX = xRange / (2 * _zoom);
      double viewXMin = centerX - halfX;
      double viewXMax = centerX + halfX;

      // ---------- Y-диапазон по видимой части графика ----------
      int samples = 700;
      var ys = new List<double>();

      for (int i = 0; i <= samples; i++)
      {
        double x = viewXMin + (viewXMax - viewXMin) * i / samples;
        double y;
        try { y = _lastFunc(x); }
        catch { y = double.NaN; }

        if (!double.IsNaN(y) && !double.IsInfinity(y))
          ys.Add(y);
      }

      foreach (var step in _lastResult.Steps)
      {
        if (!double.IsNaN(step.FX) && !double.IsInfinity(step.FX))
          ys.Add(step.FX);
      }

      if (!double.IsNaN(_lastResult.FResult) && !double.IsInfinity(_lastResult.FResult))
        ys.Add(_lastResult.FResult);

      if (ys.Count == 0)
      {
        ys.Add(-1);
        ys.Add(1);
      }

      ys.Sort();
      double yLow = Percentile(ys, 0.02);
      double yHigh = Percentile(ys, 0.98);

      // Итерации и итоговая точка должны быть видны всегда.
      foreach (var step in _lastResult.Steps)
      {
        if (step.FX < yLow) yLow = step.FX;
        if (step.FX > yHigh) yHigh = step.FX;
      }

      if (_lastResult.FResult < yLow) yLow = _lastResult.FResult;
      if (_lastResult.FResult > yHigh) yHigh = _lastResult.FResult;

      if (Math.Abs(yHigh - yLow) < 1e-9)
      {
        yLow -= 1;
        yHigh += 1;
      }

      double yPad = (yHigh - yLow) * 0.12;
      yLow -= yPad;
      yHigh += yPad;

      // По вертикали график автоматически подстраивается под видимую часть,
      // поэтому зум по X не должен дополнительно обрезать Y.
      double centerY = (yLow + yHigh) / 2 - _offsetY / plotH * (yHigh - yLow);
      double halfY = (yHigh - yLow) / 2;
      double viewYMin = centerY - halfY;
      double viewYMax = centerY + halfY;

      Func<double, float> toPx = x => (float)(padLeft + (x - viewXMin) / (viewXMax - viewXMin) * plotW);
      Func<double, float> toPy = y => (float)(padTop + plotH - (y - viewYMin) / (viewYMax - viewYMin) * plotH);

      _lastToPx = toPx;
      _lastToPy = toPy;

      // ---------- Сетка ----------
      using (var gridPen = new Pen(Color.FromArgb(230, 230, 230), 1))
      {
        for (int i = 0; i <= 10; i++)
        {
          float x = padLeft + plotW * i / 10f;
          g.DrawLine(gridPen, x, padTop, x, padTop + plotH);
          float y = padTop + plotH * i / 10f;
          g.DrawLine(gridPen, padLeft, y, padLeft + plotW, y);
        }
      }

      // ---------- Оси ----------
      using (var axisPen = new Pen(Color.Black, 2))
      {
        if (viewYMin <= 0 && viewYMax >= 0)
          g.DrawLine(axisPen, padLeft, toPy(0), padLeft + plotW, toPy(0));
        if (viewXMin <= 0 && viewXMax >= 0)
          g.DrawLine(axisPen, toPx(0), padTop, toPx(0), padTop + plotH);
      }

      // ---------- Ограничения [a; b] ----------
      using (var constraintPen = new Pen(Color.FromArgb(200, 120, 60), 1.5f))
      {
        constraintPen.DashStyle = DashStyle.Dash;

        if (viewXMin <= _lastA && _lastA <= viewXMax)
          g.DrawLine(constraintPen, toPx(_lastA), padTop, toPx(_lastA), padTop + plotH);

        if (viewXMin <= _lastB && _lastB <= viewXMax)
          g.DrawLine(constraintPen, toPx(_lastB), padTop, toPx(_lastB), padTop + plotH);
      }

      using (var font = new Font("Segoe UI", 8, FontStyle.Bold))
      using (var brush = new SolidBrush(Color.FromArgb(180, 100, 40)))
      {
        if (viewXMin <= _lastA && _lastA <= viewXMax)
          g.DrawString($"a = {_lastA:F3}", font, brush, toPx(_lastA) + 3, padTop + plotH + 4);

        if (viewXMin <= _lastB && _lastB <= viewXMax)
        {
          string text = $"b = {_lastB:F3}";
          var size = g.MeasureString(text, font);
          g.DrawString(text, font, brush, toPx(_lastB) - size.Width - 3, padTop + plotH + 4);
        }
      }

      // ---------- График функции ----------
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

          float px = toPx(x), py = toPy(y);
          if (py < padTop - 400 || py > padTop + plotH + 400) { prev = null; continue; }

          var pt = new PointF(px, py);
          if (prev.HasValue) g.DrawLine(pen, prev.Value, pt);
          prev = pt;
        }
      }

      // ---------- Локальные стационарные точки (контекст, по желанию) ----------
      using (var localPen = new Pen(Color.FromArgb(190, 150, 90), 1.5f))
      using (var localFont = new Font("Segoe UI", 7.5f))
      using (var localBrush = new SolidBrush(Color.FromArgb(170, 120, 60)))
      {
        foreach (var sp in _lastResult.StationaryPoints)
        {
          if (sp.IsGlobal || !chkShowLocal.Checked) continue;

          float sx = toPx(sp.X);
          float sy = toPy(sp.FX);
          if (sx < padLeft || sx > padLeft + plotW || sy < padTop || sy > padTop + plotH)
            continue;

          g.DrawEllipse(localPen, sx - 4, sy - 4, 8, 8);
          g.DrawString(sp.IsMaximum ? "лок. max" : "лок. min",
                       localFont, localBrush, sx + 6, sy - 14);
        }
      }

      // ---------- Путь итераций ----------
      using (var pathPen = new Pen(Color.FromArgb(150, 120, 60, 180), 1.4f))
      using (var stepBrush = new SolidBrush(Color.FromArgb(120, 60, 180)))
      using (var stepFont = new Font("Consolas", 7.5f, FontStyle.Bold))
      using (var stepTextBrush = new SolidBrush(Color.FromArgb(90, 40, 140)))
      {
        pathPen.DashStyle = DashStyle.Dot;

        for (int i = 0; i < _lastResult.Steps.Count - 1; i++)
        {
          var s1 = _lastResult.Steps[i];
          var s2 = _lastResult.Steps[i + 1];

          float x1 = toPx(s1.X), y1 = toPy(s1.FX);
          float x2 = toPx(s2.X), y2 = toPy(s2.FX);

          if (InPlot(x1, y1, padLeft, padTop, plotW, plotH) &&
              InPlot(x2, y2, padLeft, padTop, plotW, plotH))
            g.DrawLine(pathPen, x1, y1, x2, y2);
        }

        bool showNumbers = _lastResult.Steps.Count <= 15;

        for (int i = 0; i < _lastResult.Steps.Count; i++)
        {
          var step = _lastResult.Steps[i];
          float sx = toPx(step.X);
          float sy = toPy(step.FX);

          if (!InPlot(sx, sy, padLeft, padTop, plotW, plotH)) continue;

          g.FillEllipse(stepBrush, sx - 3.5f, sy - 3.5f, 7, 7);

          if (showNumbers)
            g.DrawString(step.Number.ToString(), stepFont, stepTextBrush, sx + 5, sy + 2);
        }
      }

      // ---------- Текущий шаг ----------
      if (_currentStep >= 0 && _currentStep < _lastResult.Steps.Count)
      {
        var step = _lastResult.Steps[_currentStep];
        float sx = toPx(step.X);
        float sy = toPy(step.FX);

        if (InPlot(sx, sy, padLeft, padTop, plotW, plotH))
        {
          using (var ringPen = new Pen(Color.FromArgb(230, 120, 20), 2.5f))
            g.DrawEllipse(ringPen, sx - 9, sy - 9, 18, 18);

          using (var font = new Font("Consolas", 8.5f, FontStyle.Bold))
          using (var brush = new SolidBrush(Color.FromArgb(180, 90, 10)))
          {
            string text = $"x{step.Number} = ({step.X:F4}; {step.FX:F4})";
            var size = g.MeasureString(text, font);
            float tx = sx + 13;
            float ty = sy - 22;

            if (tx + size.Width > padLeft + plotW) tx = sx - size.Width - 13;
            if (ty < padTop) ty = sy + 10;

            using (var bg = new SolidBrush(Color.FromArgb(225, Color.White)))
              g.FillRectangle(bg, tx - 2, ty - 1, size.Width + 4, size.Height + 2);

            g.DrawString(text, font, brush, tx, ty);
          }
        }
      }

      // ---------- Итоговая точка ----------
      float pxE = toPx(_lastResult.XResult);
      float pyE = toPy(_lastResult.FResult);
      Color pointColor = _lastResult.IsRoot
          ? Color.Green
          : (_lastResult.IsMaximum ? Color.Blue : Color.Red);

      using (var glow = new SolidBrush(Color.FromArgb(60, pointColor)))
        g.FillEllipse(glow, pxE - 15, pyE - 15, 30, 30);

      using (var brush = new SolidBrush(pointColor))
        g.FillEllipse(brush, pxE - 8, pyE - 8, 16, 16);

      using (var pen = new Pen(Color.White, 2))
        g.DrawEllipse(pen, pxE - 8, pyE - 8, 16, 16);

      // ---------- Легенда результата (в углу, чтобы не перекрывать точки) ----------
      string modeText;
      Color modeColor;

      if (_lastResult.IsRoot)
      {
        modeText = "КОРЕНЬ";
        modeColor = Color.DarkGreen;
      }
      else if (_lastResult.IsMaximum)
      {
        modeText = _lastResult.AtBoundary ? "ГЛОБАЛЬНЫЙ МАКСИМУМ (граница)" : "ГЛОБАЛЬНЫЙ МАКСИМУМ";
        modeColor = Color.DarkBlue;
      }
      else
      {
        modeText = _lastResult.AtBoundary ? "ГЛОБАЛЬНЫЙ МИНИМУМ (граница)" : "ГЛОБАЛЬНЫЙ МИНИМУМ";
        modeColor = Color.DarkRed;
      }

      using (var titleFont = new Font("Segoe UI", 9, FontStyle.Bold))
      using (var textFont = new Font("Consolas", 8.5f))
      using (var titleBrush = new SolidBrush(modeColor))
      using (var textBrush = new SolidBrush(Color.FromArgb(60, 60, 60)))
      using (var bgBrush = new SolidBrush(Color.FromArgb(225, Color.White)))
      using (var borderPen = new Pen(Color.FromArgb(200, 200, 200)))
      {
        string line2 = $"x* = {_lastResult.XResult:F5}";
        string line3 = $"f(x*) = {_lastResult.FResult:F5}";
        string line4 = _lastResult.IsRoot
            ? $"Итераций: {_lastResult.Iterations}"
            : $"[a; b] = [{_lastA:F3}; {_lastB:F3}]";

        var s1 = g.MeasureString(modeText, titleFont);
        var s2 = g.MeasureString(line2, textFont);
        var s3 = g.MeasureString(line3, textFont);
        var s4 = g.MeasureString(line4, textFont);
        float w = Math.Max(Math.Max(s1.Width, s2.Width), Math.Max(s3.Width, s4.Width)) + 16;
        float boxX = padLeft + 10;
        float boxY = padTop + 8;
        float boxH = s1.Height + 4 + s2.Height + s3.Height + s4.Height + 12;

        g.FillRectangle(bgBrush, boxX, boxY, w, boxH);
        g.DrawRectangle(borderPen, boxX, boxY, w, boxH);

        float ty = boxY + 6;
        g.DrawString(modeText, titleFont, titleBrush, boxX + 8, ty);
        ty += s1.Height + 2;
        g.DrawString(line2, textFont, textBrush, boxX + 8, ty);
        ty += s2.Height;
        g.DrawString(line3, textFont, textBrush, boxX + 8, ty);
        ty += s3.Height;
        g.DrawString(line4, textFont, textBrush, boxX + 8, ty);
      }
    }

    private static bool InPlot(float x, float y, int left, int top, int width, int height)
    {
      return x >= left && x <= left + width && y >= top && y <= top + height;
    }

    private static double Percentile(List<double> sorted, double p)
    {
      if (sorted.Count == 0) return 0;

      int index = (int)Math.Round((sorted.Count - 1) * p);
      if (index < 0) index = 0;
      if (index >= sorted.Count) index = sorted.Count - 1;

      return sorted[index];
    }

    private bool TryParseDouble(string text, out double value)
    {
      value = 0;
      text = text?.Trim().Replace(',', '.') ?? "";
      if (string.IsNullOrEmpty(text)) return false;
      string check = text;
      if (check.StartsWith("-") || check.StartsWith("+")) check = check.Substring(1);
      if (check.Length > 1 && check[0] == '0' && check[1] != '.') return false;
      if (!double.TryParse(text, NumberStyles.Any, CultureInfo.InvariantCulture, out value)) return false;
      if (double.IsNaN(value) || double.IsInfinity(value)) return false;
      return true;
    }

    private void ShowError(string text)
    {
      MessageBox.Show(text, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
      if (keyData == (Keys.Control | Keys.R)) { Calculate(null, EventArgs.Empty); return true; }
      if (keyData == (Keys.Control | Keys.Left)) { StepBackward(); return true; }
      if (keyData == (Keys.Control | Keys.Right)) { StepForward(); return true; }
      return base.ProcessCmdKey(ref msg, keyData);
    }
  }
}
