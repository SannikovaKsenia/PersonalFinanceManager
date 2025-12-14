using System;
using System.Windows;
using System.Windows.Controls;
using PersonalFinanceManager.Models;

namespace PersonalFinanceManager.Views
{
    public partial class AddEditTransactionWindow : Window
    {
        private readonly Transaction? _transaction;
        private readonly bool _isEditMode;

        public Transaction Transaction { get; private set; } = null!;

        public AddEditTransactionWindow()
        {
            InitializeComponent();
            _isEditMode = false;
            SetupWindow();
        }

        public AddEditTransactionWindow(Transaction transaction)
        {
            InitializeComponent();
            _transaction = transaction;
            _isEditMode = true;
            SetupWindow();
            LoadTransactionData();
        }

        private void SetupWindow()
        {
            cmbType.Items.Add("Расход");
            cmbType.Items.Add("Доход");
            cmbType.SelectedIndex = 0;

            datePicker.SelectedDate = DateTime.Now;

            txtCategory.Text = "Продукты";
        }

        private void LoadTransactionData()
        {
            if (_isEditMode && _transaction != null)
            {
                txtAmount.Text = _transaction.Amount.ToString("F2");
                txtCategory.Text = _transaction.Category;
                datePicker.SelectedDate = _transaction.Date;
                cmbType.SelectedIndex = _transaction.Type == TransactionType.Income ? 1 : 0;
                txtComment.Text = _transaction.Comment;
            }
        }

        private void BtnSave_Click(object sender, RoutedEventArgs e)
        {
            if (!ValidateInput())
                return;

            try
            {
                if (_isEditMode && _transaction != null)
                {
                    _transaction.Amount = double.Parse(txtAmount.Text);
                    _transaction.Category = txtCategory.Text;
                    _transaction.Date = datePicker.SelectedDate ?? DateTime.Now;
                    _transaction.Type = cmbType.SelectedIndex == 1 ? TransactionType.Income : TransactionType.Expense;
                    _transaction.Comment = txtComment.Text;

                    Transaction = _transaction;
                }
                else
                {
                    Transaction = new Transaction
                    {
                        Amount = double.Parse(txtAmount.Text),
                        Category = txtCategory.Text,
                        Date = datePicker.SelectedDate ?? DateTime.Now,
                        Type = cmbType.SelectedIndex == 1 ? TransactionType.Income : TransactionType.Expense,
                        Comment = txtComment.Text
                    };
                }

                DialogResult = true;
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка сохранения: {ex.Message}", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }

        private bool ValidateInput()
        {
            if (string.IsNullOrWhiteSpace(txtAmount.Text))
            {
                MessageBox.Show("Введите сумму", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                txtAmount.Focus();
                return false;
            }

            if (!double.TryParse(txtAmount.Text, out double amount) || amount <= 0)
            {
                MessageBox.Show("Введите корректную сумму", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                txtAmount.Focus();
                return false;
            }

            if (string.IsNullOrWhiteSpace(txtCategory.Text))
            {
                MessageBox.Show("Введите категорию", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                txtCategory.Focus();
                return false;
            }

            if (!datePicker.SelectedDate.HasValue)
            {
                MessageBox.Show("Выберите дату", "Ошибка",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                datePicker.Focus();
                return false;
            }

            return true;
        }

        private void TxtAmount_PreviewTextInput(object sender, System.Windows.Input.TextCompositionEventArgs e)
        {
            foreach (char c in e.Text)
            {
                if (!char.IsDigit(c) && c != '.')
                {
                    e.Handled = true;
                    return;
                }
            }

            if (e.Text == "." && ((TextBox)sender).Text.Contains("."))
            {
                e.Handled = true;
            }
        }
    }
}