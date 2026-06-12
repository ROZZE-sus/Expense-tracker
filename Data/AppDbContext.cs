using Microsoft.EntityFrameworkCore;
using ExpenseTracker.Models;
using System.IO;

namespace ExpenseTracker.Data;

public class AppDbContext : DbContext
{
    public DbSet<Expense> Expenses => Set<Expense>();

    protected override void OnConfiguring(DbContextOptionsBuilder options)
    {
        var dbPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ExpenseTracker",
            "expenses.db");

        Directory.CreateDirectory(Path.GetDirectoryName(dbPath)!);
        options.UseSqlite($"Data Source={dbPath}");
    }
}
