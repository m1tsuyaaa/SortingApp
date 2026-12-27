using System;
using System.Drawing;
using System.Windows.Forms;

namespace SortingApp.Forms
{
  public class TaskSelectionForm : Form
  {
    public TaskSelectionForm()
    {
      InitializeUI();
    }

    private void InitializeUI()
    {
      Text = "Выбор задачи";
      Width = 700;
      Height = 1000;
      AutoScroll = true;
      StartPosition = FormStartPosition.CenterScreen;
      FormBorderStyle = FormBorderStyle.FixedDialog;
      MaximizeBox = false;
      MinimizeBox = false;
      Font = new Font("Segoe UI", 10);
      BackColor = Color.FromArgb(245, 247, 250);

      // Заголовок
      var lblTitle = new Label
      {
        Text = "ВЫБЕРИТЕ ЗАДАЧУ",
        Left = 0,
        Top = 30,
        Width = ClientSize.Width - 30,
        Height = 40,
        TextAlign = ContentAlignment.MiddleCenter,
        Font = new Font("Segoe UI", 16, FontStyle.Bold),
        ForeColor = Color.FromArgb(0, 51, 102)
      };
      Controls.Add(lblTitle);

      var lblSubtitle = new Label
      {
        Text = "Практическая работа — численные методы и алгоритмы",
        Left = 0,
        Top = 70,
        Width = ClientSize.Width - 30,
        Height = 25,
        TextAlign = ContentAlignment.MiddleCenter,
        Font = new Font("Segoe UI", 10, FontStyle.Italic),
        ForeColor = Color.Gray
      };
      Controls.Add(lblSubtitle);

      // Карточка 1 — Сортировка
      var card1 = CreateTaskCard(
          "📊  Задача 1: Сортировка массивов",
          "Пять алгоритмов сортировки:\n" +
          "Пузырьковая, Шейкерная, Вставками,\n" +
          "Быстрая, BOGO\n\n" +
          "• Ввод вручную / Excel / Google Table\n" +
          "• Генерация данных\n" +
          "• Визуализация и анимация\n" +
          "• Замер времени",
          Color.FromArgb(70, 130, 200),
          105,
          (s, e) => OpenTask(new MainForm()));

      Controls.Add(card1);

      // Карточка 2 — Дихотомия
      var card2 = CreateTaskCard(
          "📐  Задача 2: Критические точки",
          "Метод половинного деления (дихотомии)\n" +
          "для поиска критических точек f(x)\n" +
          "на отрезке [a, b] с точностью ε\n\n" +
          "• Минимумы, максимумы, перегибы\n" +
          "• Парсер формул и график\n" +
          "• Поиск корней функции\n" +
          "• Экспорт результатов в CSV",
          Color.FromArgb(70, 180, 120),
          275,
          (s, e) => OpenTask(new CriticalPointsForm()));

      Controls.Add(card2);

      // Карточка 3 — Золотое сечение
      var card3 = CreateTaskCard(
          "🏆 Задача 3: Золотое сечение",
          "Метод золотого сечения для поиска\n" +
          "экстремума (min/max) функции f(x)\n\n" +
          "• Поиск минимума и максимума\n" +
          "• Поддержка модуля |x|\n" +
          "• Поиск корней функции\n" +
          "• Красивый график с осями",
          Color.FromArgb(200, 140, 50),
          445,
          (s, e) => OpenTask(new GoldenSectionForm()));

      Controls.Add(card3);

      // Карточка 4 — Метод Ньютона
      var card4 = CreateTaskCard(
          "⚡ Задача 4: Метод Ньютона",
          "Быстрый метод касательных для поиска\n" +
          "экстремума или корня функции f(x)\n\n" +
          "• Поиск min и max\n" +
          "• Поиск корней f(x) = 0\n" +
          "• Численное дифференцирование\n" +
          "• Пошаговый просмотр",
          Color.FromArgb(150, 60, 180),
          615,
          (s, e) => OpenTask(new NewtonForm()));

      Controls.Add(card4);

      // Карточка 5 — Определённый интеграл
      var card5 = CreateTaskCard(
          "🧮 Задача 5: Определённый интеграл",
          "Численное интегрирование функции f(x)\n" +
          "на отрезке [a, b] с заданной точностью ε\n\n" +
          "• Прямоугольники, трапеции, Симпсон\n" +
          "• Автоподбор числа разбиений n\n" +
          "• График и визуализация разбиений\n" +
          "• История неоптимальных разбиений",
          Color.FromArgb(190, 70, 90),
          785,
          (s, e) => OpenTask(new IntegralForm()));

      Controls.Add(card5);

      // Карточка 6 — Метод наименьших квадратов
      var card6 = CreateTaskCard(
          "📈 Задача 6: Метод наименьших квадратов",
          "Аппроксимация табличных данных\n" +
          "линейной и квадратичной моделями\n\n" +
          "• Линейная (n=1) и квадратичная (n=2)\n" +
          "• Загрузка из Excel и Google Sheets\n" +
          "• Генерация точек с шумом\n" +
          "• График, коэффициенты и SSE",
          Color.FromArgb(60, 140, 160),
          955,
          (s, e) => OpenTask(new LeastSquaresForm()));

      Controls.Add(card6);

      // Карточка 7 — Методы решения СЛАУ
      var card7 = CreateTaskCard(
          "🔢 Задача 7: Методы решения СЛАУ",
          "Решение систем A·X + B = 0 методами\n" +
          "Гаусса, Жордана — Гаусса и Крамера\n\n" +
          "• Асинхронный расчёт и замер времени\n" +
          "• Проверка вырожденности и невязка\n" +
          "• Импорт/экспорт Excel и Google Таблиц\n" +
          "• Генерация случайных систем (2 ≤ N ≤ 50)",
          Color.FromArgb(80, 100, 170),
          1125,
          (s, e) => OpenTask(new SlaeForm()));

      Controls.Add(card7);

      // Карточка 8 — Метод покоординатного спуска
      var card8 = CreateTaskCard(
          "🔍 Задача 8: Метод покоординатного спуска",
          "Минимизация функции двух переменных\n" +
          "f(x, y) покоординатным спуском\n\n" +
          "• Минимизация по X и Y золотым сечением\n" +
          "• Линии уровня и траектория спуска\n" +
          "• Примеры с квадратичными и нелинейными функциями\n" +
          "• Таблица итераций и экспорт в CSV",
          Color.FromArgb(190, 105, 65),
          1305,
          (s, e) => OpenTask(new CoordinateDescentForm()));

      Controls.Add(card8);

      // Нижняя подпись
      var lblFooter = new Label
      {
        Text = "© 2026 · WinForms · C# · Численные методы",
        Left = 0,
        Top = 1485,
        Width = ClientSize.Width - 30,
        Height = 25,
        TextAlign = ContentAlignment.MiddleCenter,
        Font = new Font("Segoe UI", 8),
        ForeColor = Color.Gray
      };
      Controls.Add(lblFooter);
    }

    private Panel CreateTaskCard(string title, string description,
        Color accentColor, int top, EventHandler onClickAction)
    {
      var card = new Panel
      {
        Left = 40,
        Top = top,
        Width = ClientSize.Width - 100,
        Height = 160,
        BackColor = Color.White,
        Cursor = Cursors.Hand,
        BorderStyle = BorderStyle.FixedSingle
      };

      // Цветная полоска слева
      var accent = new Panel
      {
        Left = 0,
        Top = 0,
        Width = 6,
        Height = card.Height,
        BackColor = accentColor
      };
      card.Controls.Add(accent);

      // Заголовок
      var lblTitle = new Label
      {
        Text = title,
        Left = 20,
        Top = 15,
        Width = card.Width - 40,
        Height = 30,
        Font = new Font("Segoe UI", 13, FontStyle.Bold),
        ForeColor = Color.FromArgb(30, 30, 40)
      };
      card.Controls.Add(lblTitle);

      // Описание
      var lblDesc = new Label
      {
        Text = description,
        Left = 20,
        Top = 43,
        Width = card.Width - 60,
        Height = 114,
        Font = new Font("Segoe UI", 8.0f),
        ForeColor = Color.FromArgb(80, 80, 90)
      };
      card.Controls.Add(lblDesc);

      // Стрелка справа
      var lblArrow = new Label
      {
        Text = "→",
        Left = card.Width - 45,
        Top = 55,
        Width = 40,
        Height = 40,
        Font = new Font("Segoe UI", 22, FontStyle.Bold),
        ForeColor = accentColor,
        TextAlign = ContentAlignment.MiddleCenter
      };
      card.Controls.Add(lblArrow);

      // ✅ Обработчик на саму карточку
      card.Click += onClickAction;

      // ✅ Обработчик на все дочерние элементы
      foreach (Control c in card.Controls)
      {
        c.Click += onClickAction;
        c.Cursor = Cursors.Hand;

        c.MouseEnter += (s, e) =>
            card.BackColor = Color.FromArgb(245, 250, 255);
        c.MouseLeave += (s, e) =>
            card.BackColor = Color.White;
      }

      // Hover для самой карточки
      card.MouseEnter += (s, e) =>
          card.BackColor = Color.FromArgb(245, 250, 255);
      card.MouseLeave += (s, e) =>
          card.BackColor = Color.White;

      return card;
    }

    private void OpenTask(Form taskForm)
    {
      Hide();
      taskForm.FormClosed += (s, e) => Show();
      taskForm.Show();
    }
  }
}