using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.EntityFrameworkCore;
using Microsoft.Win32;
using OxyPlot;
using OxyPlot.Axes;
using OxyPlot.Legends;
using OxyPlot.Series;
using PersonalFinanceManager.Data;
using PersonalFinanceManager.Models;
using PersonalFinanceManager.Views;

namespace PersonalFinanceManager
{
    public partial class MainWindow : Window
    {
        private AppDbContext dbContext = null!;
        private bool isInitialized = false;

        public MainWindow()
        {
            InitializeComponent();
            Loaded += MainWindow_Loaded;
        }

        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                dbContext = new AppDbContext();

                dbContext.Transactions.Load();
                dataGridTransactions.ItemsSource = dbContext.Transactions.Local.ToObservableCollection();

                cmbFilterType.Items.Add("Все транзакции");
                cmbFilterType.Items.Add("Только доходы");
                cmbFilterType.Items.Add("Только расходы");
                cmbFilterType.SelectedIndex = 0;

                InitializeCharts();
                UpdateCharts();

                CalculateTotals();

                isInitialized = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка загрузки: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void InitializeCharts()
        {
            var pieModel = new PlotModel
            {
                Title = "Расходы по категориям",
                PlotMargins = new OxyThickness(80, 20, 20, 40)
            };

            pieChart.Model = pieModel;

            var lineModel = new PlotModel
            {
                Title = "Доходы и расходы по месяцам",
                PlotMargins = new OxyThickness(70, 30, 30, 50)
            };

            var categoryAxis = new CategoryAxis
            {
                Position = AxisPosition.Bottom,
                Title = "Месяц",
                TitleFontSize = 12,
                FontSize = 11,
                TickStyle = TickStyle.Outside,
                MajorStep = 1,
                GapWidth = 0.1
            };
            lineModel.Axes.Add(categoryAxis);

            var valueAxis = new LinearAxis
            {
                Position = AxisPosition.Left,
                Title = "Сумма (₽)",
                TitleFontSize = 12,
                FontSize = 11,
                Minimum = 0,
                MajorStep = 10000,
                MinorStep = 5000,
                MajorGridlineStyle = LineStyle.Solid,
                MajorGridlineColor = OxyColor.FromArgb(30, 0, 0, 0),
                LabelFormatter = (value) => value.ToString("N0") + "₽"
            };
            lineModel.Axes.Add(valueAxis);

            var incomeSeries = new LineSeries
            {
                Title = "Доходы",
                StrokeThickness = 3,
                Color = OxyColors.Green,
                MarkerType = MarkerType.Circle,
                MarkerSize = 6,
                MarkerFill = OxyColors.Green,
                MarkerStroke = OxyColors.White,
                MarkerStrokeThickness = 1
            };
            lineModel.Series.Add(incomeSeries);

            var expenseSeries = new LineSeries
            {
                Title = "Расходы",
                StrokeThickness = 3,
                Color = OxyColors.Red,
                MarkerType = MarkerType.Triangle,
                MarkerSize = 6,
                MarkerFill = OxyColors.Red,
                MarkerStroke = OxyColors.White,
                MarkerStrokeThickness = 1
            };
            lineModel.Series.Add(expenseSeries);

            columnChart.Model = lineModel;
        }

        private void UpdateCharts()
        {
            UpdatePieChart();
            UpdateLineChart();
        }

        private void UpdatePieChart()
        {
            if (!isInitialized || pieChart?.Model == null) return;

            try
            {
                var filteredTransactions = GetFilteredTransactions();
                var expenseTransactions = filteredTransactions
                    .Where(t => t.Type == TransactionType.Expense)
                    .ToList();

                var pieModel = pieChart.Model;
                pieModel.Series.Clear();

                if (expenseTransactions.Any())
                {
                    var groupedByCategory = expenseTransactions
                        .GroupBy(t => t.Category)
                        .Select(g => new
                        {
                            Category = g.Key,
                            Total = g.Sum(t => t.Amount)
                        })
                        .OrderByDescending(g => g.Total)
                        .ToList();

                    var pieSeries = new PieSeries
                    {
                        StrokeThickness = 2,
                        Stroke = OxyColors.White,
                        InsideLabelPosition = 0.8,
                        AngleSpan = 360,
                        StartAngle = 0,
                        InsideLabelFormat = "{1}",
                        OutsideLabelFormat = "{1}: {0:N0}₽",
                        TickHorizontalLength = 10,
                        TickRadialLength = 5,
                        FontSize = 11
                    };

                    foreach (var item in groupedByCategory)
                    {
                        pieSeries.Slices.Add(new PieSlice(item.Category, item.Total));
                    }

                    pieModel.Series.Add(pieSeries);
                    pieModel.InvalidatePlot(true);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка круговой диаграммы: {ex.Message}");
            }
        }

        private void UpdateLineChart()
        {
            if (!isInitialized || columnChart?.Model == null) return;

            try
            {
                var filteredTransactions = GetFilteredTransactions();

                if (!filteredTransactions.Any())
                {
                    ClearLineChart();
                    return;
                }

                var monthlyData = filteredTransactions
                    .GroupBy(t => new { t.Date.Year, t.Date.Month })
                    .Select(g => new
                    {
                        Year = g.Key.Year,
                        Month = g.Key.Month,
                        Income = g.Where(t => t.Type == TransactionType.Income).Sum(t => t.Amount),
                        Expense = g.Where(t => t.Type == TransactionType.Expense).Sum(t => t.Amount)
                    })
                    .OrderBy(g => g.Year)
                    .ThenBy(g => g.Month)
                    .ToList();

                var lineModel = columnChart.Model;

                var incomeSeries = lineModel.Series.OfType<LineSeries>()
                    .FirstOrDefault(s => s.Title == "Доходы");
                var expenseSeries = lineModel.Series.OfType<LineSeries>()
                    .FirstOrDefault(s => s.Title == "Расходы");

                var monthAxis = lineModel.Axes.OfType<CategoryAxis>().FirstOrDefault();
                var valueAxis = lineModel.Axes.OfType<LinearAxis>().FirstOrDefault();

                if (incomeSeries == null || expenseSeries == null || monthAxis == null || valueAxis == null)
                {
                    return;
                }

                incomeSeries.Points.Clear();
                expenseSeries.Points.Clear();
                monthAxis.Labels.Clear();

                if (!monthlyData.Any())
                {
                    lineModel.InvalidatePlot(true);
                    return;
                }

                for (int i = 0; i < monthlyData.Count; i++)
                {
                    var data = monthlyData[i];
                    string monthName = CultureInfo.CurrentCulture.DateTimeFormat.GetMonthName(data.Month);
                    string shortMonthName = monthName.Length > 3 ? monthName.Substring(0, 3) : monthName;

                    monthAxis.Labels.Add($"{shortMonthName}\n{data.Year}");

                    incomeSeries.Points.Add(new DataPoint(i, data.Income));
                    expenseSeries.Points.Add(new DataPoint(i, data.Expense));
                }

                if (monthAxis != null && monthlyData.Any())
                {
                    monthAxis.AbsoluteMinimum = -0.5;
                    monthAxis.AbsoluteMaximum = monthlyData.Count - 0.5;
                }

                var allValues = monthlyData.SelectMany(d => new[] { d.Income, d.Expense }).Where(v => v > 0).ToList();
                if (allValues.Any())
                {
                    var maxValue = allValues.Max();
                    valueAxis.Maximum = maxValue * 1.2;
                    valueAxis.Minimum = 0;
                }
                else
                {
                    valueAxis.Maximum = 100000;
                    valueAxis.Minimum = 0;
                }

                int firstYear = monthlyData.First().Year;
                int lastYear = monthlyData.Last().Year;
                lineModel.Title = firstYear == lastYear
                    ? $"Доходы и расходы за {firstYear} год"
                    : $"Доходы и расходы ({firstYear}-{lastYear})";

                lineModel.InvalidatePlot(true);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка линейного графика: {ex.Message}");
            }
        }

        private void ClearLineChart()
        {
            var lineModel = columnChart.Model;
            if (lineModel == null) return;

            var incomeSeries = lineModel.Series.OfType<LineSeries>().FirstOrDefault(s => s.Title == "Доходы");
            var expenseSeries = lineModel.Series.OfType<LineSeries>().FirstOrDefault(s => s.Title == "Расходы");
            var monthAxis = lineModel.Axes.OfType<CategoryAxis>().FirstOrDefault();

            if (incomeSeries != null) incomeSeries.Points.Clear();
            if (expenseSeries != null) expenseSeries.Points.Clear();
            if (monthAxis != null) monthAxis.Labels.Clear();

            lineModel.InvalidatePlot(true);
        }

        private void CalculateTotals()
        {
            if (!isInitialized) return;

            try
            {
                var filteredTransactions = GetFilteredTransactions();

                double totalIncome = filteredTransactions
                    .Where(t => t.Type == TransactionType.Income)
                    .Sum(t => t.Amount);

                double totalExpense = filteredTransactions
                    .Where(t => t.Type == TransactionType.Expense)
                    .Sum(t => t.Amount);

                double balance = totalIncome - totalExpense;

                txtBalance.Text = $"Баланс: {balance:N2} руб.";
                txtIncome.Text = $"Доходы: {totalIncome:N2} руб.";
                txtExpense.Text = $"Расходы: {totalExpense:N2} руб.";

                txtBalance.Foreground = balance >= 0
                    ? System.Windows.Media.Brushes.Green
                    : System.Windows.Media.Brushes.Red;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Ошибка расчета сумм: {ex.Message}");
            }
        }

        private List<Transaction> GetFilteredTransactions()
        {
            var query = dbContext.Transactions.Local.AsQueryable();

            if (cmbFilterType.SelectedIndex == 1)
                query = query.Where(t => t.Type == TransactionType.Income);
            else if (cmbFilterType.SelectedIndex == 2)
                query = query.Where(t => t.Type == TransactionType.Expense);

            if (dateFromFilter.SelectedDate.HasValue)
            {
                var fromDate = dateFromFilter.SelectedDate.Value.Date;
                query = query.Where(t => t.Date.Date >= fromDate);
            }

            if (dateToFilter.SelectedDate.HasValue)
            {
                var toDate = dateToFilter.SelectedDate.Value.Date.AddDays(1).AddSeconds(-1);
                query = query.Where(t => t.Date <= toDate);
            }

            return query.ToList();
        }

        private void BtnFilter_Click(object sender, RoutedEventArgs e)
        {
            if (!isInitialized) return;

            try
            {
                var filtered = GetFilteredTransactions();

                var collection = new ObservableCollection<Transaction>(filtered);
                dataGridTransactions.ItemsSource = collection;

                MessageBox.Show($"Найдено транзакций: {filtered.Count}\n" +
                               $"Дата от: {dateFromFilter.SelectedDate?.ToString("dd.MM.yyyy") ?? "не задана"}\n" +
                               $"Дата до: {dateToFilter.SelectedDate?.ToString("dd.MM.yyyy") ?? "не задана"}",
                               "Информация фильтра",
                               MessageBoxButton.OK,
                               MessageBoxImage.Information);

                CalculateTotals();
                UpdateCharts();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка фильтрации: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnRefreshCharts_Click(object sender, RoutedEventArgs e)
        {
            if (!isInitialized) return;

            try
            {
                UpdateCharts();
                MessageBox.Show("Графики обновлены!", "Информация",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка обновления графиков: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnClearFilter_Click(object sender, RoutedEventArgs e)
        {
            if (!isInitialized) return;

            try
            {
                cmbFilterType.SelectedIndex = 0;
                dateFromFilter.SelectedDate = null;
                dateToFilter.SelectedDate = null;

                var allTransactions = dbContext.Transactions.Local.ToObservableCollection();
                dataGridTransactions.ItemsSource = allTransactions;

                CalculateTotals();
                UpdateCharts();

                MessageBox.Show("Фильтры сброшены", "Информация",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка сброса фильтров: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnAdd_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var window = new AddEditTransactionWindow();
                if (window.ShowDialog() == true)
                {
                    if (window.Transaction != null)
                    {
                        dbContext.Transactions.Add(window.Transaction);
                        dbContext.SaveChanges();

                        dataGridTransactions.ItemsSource = dbContext.Transactions.Local.ToObservableCollection();

                        CalculateTotals();
                        UpdateCharts();

                        MessageBox.Show("Транзакция добавлена!", "Успех",
                            MessageBoxButton.OK, MessageBoxImage.Information);
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка добавления: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnDelete_Click(object sender, RoutedEventArgs e)
        {
            if (dataGridTransactions.SelectedItem is not Transaction selectedTransaction)
            {
                MessageBox.Show("Выберите транзакцию для удаления", "Информация",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var result = MessageBox.Show(
                $"Удалить транзакцию '{selectedTransaction.Category}' на сумму {selectedTransaction.Amount:N2} руб.?",
                "Подтверждение удаления",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                try
                {
                    dbContext.Transactions.Remove(selectedTransaction);
                    dbContext.SaveChanges();

                    dataGridTransactions.ItemsSource = dbContext.Transactions.Local.ToObservableCollection();

                    CalculateTotals();
                    UpdateCharts();

                    MessageBox.Show("Транзакция удалена!", "Успех",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Ошибка удаления: {ex.Message}", "Ошибка",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        private void BtnEdit_Click(object sender, RoutedEventArgs e)
        {
            if (dataGridTransactions.SelectedItem is not Transaction selectedTransaction)
            {
                MessageBox.Show("Выберите транзакцию для редактирования", "Информация",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            try
            {
                var window = new AddEditTransactionWindow(selectedTransaction);
                if (window.ShowDialog() == true)
                {
                    dbContext.SaveChanges();

                    dataGridTransactions.ItemsSource = dbContext.Transactions.Local.ToObservableCollection();

                    CalculateTotals();
                    UpdateCharts();

                    MessageBox.Show("Транзакция обновлена!", "Успех",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка редактирования: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnTestData_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                AddTestData();
                dbContext.SaveChanges();

                var count = dbContext.Transactions.Count();
                MessageBox.Show($"Добавлено {count} транзакций", "Информация",
                    MessageBoxButton.OK, MessageBoxImage.Information);

                CalculateTotals();
                UpdateCharts();

                MessageBox.Show("Тестовые данные успешно добавлены!", "Успех",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка добавления тестовых данных: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void AddTestData()
        {
            dbContext.Transactions.RemoveRange(dbContext.Transactions);

            dbContext.Transactions.Add(new Transaction { Amount = 50000, Category = "Зарплата", Date = new DateTime(2024, 1, 10), Type = TransactionType.Income, Comment = "Зарплата" });
            dbContext.Transactions.Add(new Transaction { Amount = 15000, Category = "Продукты", Date = new DateTime(2024, 1, 5), Type = TransactionType.Expense, Comment = "Продукты" });
            dbContext.Transactions.Add(new Transaction { Amount = 5000, Category = "Транспорт", Date = new DateTime(2024, 1, 12), Type = TransactionType.Expense, Comment = "Транспорт" });

            dbContext.Transactions.Add(new Transaction { Amount = 52000, Category = "Зарплата", Date = new DateTime(2024, 2, 10), Type = TransactionType.Income, Comment = "Зарплата" });
            dbContext.Transactions.Add(new Transaction { Amount = 17000, Category = "Продукты", Date = new DateTime(2024, 2, 6), Type = TransactionType.Expense, Comment = "Продукты" });
            dbContext.Transactions.Add(new Transaction { Amount = 8000, Category = "Развлечения", Date = new DateTime(2024, 2, 15), Type = TransactionType.Expense, Comment = "Развлечения" });

            dbContext.Transactions.Add(new Transaction { Amount = 55000, Category = "Зарплата", Date = new DateTime(2024, 3, 10), Type = TransactionType.Income, Comment = "Зарплата" });
            dbContext.Transactions.Add(new Transaction { Amount = 12000, Category = "Продукты", Date = new DateTime(2024, 3, 3), Type = TransactionType.Expense, Comment = "Продукты" });
            dbContext.Transactions.Add(new Transaction { Amount = 6000, Category = "Здоровье", Date = new DateTime(2024, 3, 20), Type = TransactionType.Expense, Comment = "Здоровье" });

            dbContext.Transactions.Add(new Transaction { Amount = 60000, Category = "Зарплата", Date = new DateTime(2024, 4, 10), Type = TransactionType.Income, Comment = "Зарплата" });
            dbContext.Transactions.Add(new Transaction { Amount = 20000, Category = "Комунальные", Date = new DateTime(2024, 4, 5), Type = TransactionType.Expense, Comment = "Комунальные" });
            dbContext.Transactions.Add(new Transaction { Amount = 10000, Category = "Образование", Date = new DateTime(2024, 4, 18), Type = TransactionType.Expense, Comment = "Образование" });

            dbContext.SaveChanges();
        }

        private void BtnExport_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var saveDialog = new SaveFileDialog
                {
                    Filter = "CSV файлы (*.csv)|*.csv|Все файлы (*.*)|*.*",
                    FileName = $"transactions_{DateTime.Now:yyyy-MM-dd_HH-mm}.csv"
                };

                if (saveDialog.ShowDialog() == true)
                {
                    var transactions = GetFilteredTransactions();

                    using (var writer = new StreamWriter(saveDialog.FileName))
                    {
                        writer.WriteLine("Дата;Категория;Тип;Сумма;Комментарий");

                        foreach (var transaction in transactions.OrderBy(t => t.Date))
                        {
                            writer.WriteLine(
                                $"{transaction.Date:dd.MM.yyyy};" +
                                $"{transaction.Category};" +
                                $"{(transaction.Type == TransactionType.Income ? "Доход" : "Расход")};" +
                                $"{transaction.Amount:N2};" +
                                $"{transaction.Comment}"
                            );
                        }
                    }

                    MessageBox.Show($"Данные экспортированы в файл:\n{saveDialog.FileName}", "Успех",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка экспорта: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnBackup_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var saveDialog = new SaveFileDialog
                {
                    Filter = "База данных SQLite (*.db)|*.db|Все файлы (*.*)|*.*",
                    FileName = $"finance_backup_{DateTime.Now:yyyy-MM-dd_HH-mm}.db"
                };

                if (saveDialog.ShowDialog() == true)
                {
                    string sourcePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "finance.db");
                    File.Copy(sourcePath, saveDialog.FileName, true);

                    MessageBox.Show($"Резервная копия создана:\n{saveDialog.FileName}", "Успех",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка создания резервной копии: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}