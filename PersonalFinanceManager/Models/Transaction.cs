using System;
using System.ComponentModel.DataAnnotations;

namespace PersonalFinanceManager.Models
{
    public class Transaction
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public double Amount { get; set; }

        [Required]
        [MaxLength(100)]
        public string Category { get; set; } = "";

        [Required]
        public DateTime Date { get; set; } = DateTime.Now;

        [Required]
        public TransactionType Type { get; set; } = TransactionType.Expense;

        public string Comment { get; set; } = "";
    }

    public enum TransactionType
    {
        Income,
        Expense
    }
}