using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;
using ExpenseTracker.Data;
using ExpenseTracker.Helpers;
using ExpenseTracker.Models;
using LiveCharts;
using LiveCharts.Wpf;
using Microsoft.EntityFrameworkCore;

namespace ExpenseTracker.ViewModels;

public class MainViewModel : BaseViewModel
{
    private readonly AppDbContext _db;

    // ── Categories ────────────────────────────────────────────────────
    public static List<string> Categories { get; } = new()
    {
        "🍕 Еда", "🚗 Транспорт", "🏠 Жильё", "💊 Здоровье",
        "🎮 Развлечения", "👕 Одежда", "📚 Образование", "💡 Коммунальные", "📦 Другое"
    };

    // ── Form fields ───────────────────────────────────────────────────
    private string _title = string.Empty;
    public string Title { get => _title; set => SetField(ref _title, value); }

    private string _amountText = string.Empty;
    public string AmountText { get => _amountText; set => SetField(ref _amountText, value); }

    private string _selectedCategory = "🍕 Еда";
    public string SelectedCategory { get => _selectedCategory; set => SetField(ref _selectedCategory, value); }

    private DateTime _selectedDate = DateTime.Today;
    public DateTime SelectedDate { get => _selectedDate; set => SetField(ref _selectedDate, value); }

    private string _note = string.Empty;
    public string Note { get => _note; set => SetField(ref _note, value); }

    private Expense? _selectedExpense;
    public Expense? SelectedExpense
    {
        get => _selectedExpense;
        set { SetField(ref _selectedExpense, value); OnPropertyChanged(nameof(HasSelection)); }
    }

    public bool HasSelection => SelectedExpense != null;

    // ── Filter ────────────────────────────────────────────────────────
    private int _filterMonth = DateTime.Today.Month;
    public int FilterMonth
    {
        get => _filterMonth;
        set { SetField(ref _filterMonth, value); _ = LoadDataAsync(); }
    }

    private int _filterYear = DateTime.Today.Year;
    public int FilterYear
    {
        get => _filterYear;
        set { SetField(ref _filterYear, value); _ = LoadDataAsync(); }
    }

    public List<int> Months { get; } = Enumerable.Range(1, 12).ToList();
    public List<int> Years { get; } = Enumerable.Range(DateTime.Today.Year - 3, 5).ToList();

    public string MonthLabel => new DateTime(FilterYear, FilterMonth, 1).ToString("MMMM yyyy");

    // ── Stats ─────────────────────────────────────────────────────────
    private decimal _totalMonth;
    public decimal TotalMonth { get => _totalMonth; set => SetField(ref _totalMonth, value); }

    private decimal _avgPerDay;
    public decimal AvgPerDay { get => _avgPerDay; set => SetField(ref _avgPerDay, value); }

    private string _topCategory = "—";
    public string TopCategory { get => _topCategory; set => SetField(ref _topCategory, value); }

    // ── Collections ───────────────────────────────────────────────────
    public ObservableCollection<Expense> Expenses { get; } = new();

    // ── Charts ───────────────────────────────────────────────────────
    private SeriesCollection _pieSeries = new();
    public SeriesCollection PieSeries { get => _pieSeries; set => SetField(ref _pieSeries, value); }

    private SeriesCollection _barSeries = new();
    public SeriesCollection BarSeries { get => _barSeries; set => SetField(ref _barSeries, value); }

    private List<string> _barLabels = new();
    public List<string> BarLabels { get => _barLabels; set => SetField(ref _barLabels, value); }

    public Func<double, string> CurrencyFormatter { get; } = v => $"{v:N0} ₽";

    // ── Commands ──────────────────────────────────────────────────────
    public ICommand AddCommand { get; }
    public ICommand DeleteCommand { get; }
    public ICommand PrevMonthCommand { get; }
    public ICommand NextMonthCommand { get; }

    public MainViewModel()
    {
        _db = new AppDbContext();
        _db.Database.EnsureCreated();

        AddCommand = new RelayCommand(_ => _ = AddExpenseAsync());
        DeleteCommand = new RelayCommand(_ => _ = DeleteExpenseAsync(), _ => HasSelection);
        PrevMonthCommand = new RelayCommand(_ => GoMonth(-1));
        NextMonthCommand = new RelayCommand(_ => GoMonth(1));

        _ = LoadDataAsync();
    }

    private void GoMonth(int delta)
    {
        var dt = new DateTime(FilterYear, FilterMonth, 1).AddMonths(delta);
        _filterMonth = dt.Month;
        _filterYear = dt.Year;
        OnPropertyChanged(nameof(FilterMonth));
        OnPropertyChanged(nameof(FilterYear));
        OnPropertyChanged(nameof(MonthLabel));
        _ = LoadDataAsync();
    }

    private async Task AddExpenseAsync()
    {
        if (string.IsNullOrWhiteSpace(Title)) { ShowError("Введите название расхода."); return; }
        if (!decimal.TryParse(AmountText.Replace(',', '.'), System.Globalization.NumberStyles.Any,
            System.Globalization.CultureInfo.InvariantCulture, out var amount) || amount <= 0)
        {
            ShowError("Введите корректную сумму больше 0."); return;
        }

        var expense = new Expense
        {
            Title = Title.Trim(),
            Amount = amount,
            Category = SelectedCategory,
            Date = SelectedDate,
            Note = string.IsNullOrWhiteSpace(Note) ? null : Note.Trim()
        };

        _db.Expenses.Add(expense);
        await _db.SaveChangesAsync();

        // Clear form
        Title = string.Empty;
        AmountText = string.Empty;
        Note = string.Empty;
        SelectedDate = DateTime.Today;

        await LoadDataAsync();
    }

    private async Task DeleteExpenseAsync()
    {
        if (SelectedExpense == null) return;
        _db.Expenses.Remove(SelectedExpense);
        await _db.SaveChangesAsync();
        SelectedExpense = null;
        await LoadDataAsync();
    }

    private async Task LoadDataAsync()
    {
        var expenses = await _db.Expenses
            .Where(e => e.Date.Month == FilterMonth && e.Date.Year == FilterYear)
            .OrderByDescending(e => e.Date)
            .ToListAsync();

        Expenses.Clear();
        foreach (var e in expenses) Expenses.Add(e);

        UpdateStats(expenses);
        UpdateCharts(expenses);
        OnPropertyChanged(nameof(MonthLabel));
    }

    private void UpdateStats(List<Expense> expenses)
    {
        TotalMonth = expenses.Sum(e => e.Amount);

        var daysInMonth = DateTime.DaysInMonth(FilterYear, FilterMonth);
        var daysPassed = FilterMonth == DateTime.Today.Month && FilterYear == DateTime.Today.Year
            ? DateTime.Today.Day
            : daysInMonth;
        AvgPerDay = daysPassed > 0 ? Math.Round(TotalMonth / daysPassed, 0) : 0;

        TopCategory = expenses
            .GroupBy(e => e.Category)
            .OrderByDescending(g => g.Sum(e => e.Amount))
            .FirstOrDefault()?.Key ?? "—";
    }

    private void UpdateCharts(List<Expense> expenses)
    {
        // ── Pie chart (by category) ──────────────────────────────────
        var byCategory = expenses
            .GroupBy(e => e.Category)
            .Select(g => new { Category = g.Key, Total = (double)g.Sum(e => e.Amount) })
            .OrderByDescending(x => x.Total)
            .ToList();

        var palette = new[]
        {
            "#6C63FF", "#FF6584", "#43BCCD", "#F9C74F",
            "#90BE6D", "#F8961E", "#577590", "#F3722C", "#8ECAE6"
        };

        var newPie = new SeriesCollection();
        for (int i = 0; i < byCategory.Count; i++)
        {
            var item = byCategory[i];
            newPie.Add(new PieSeries
            {
                Title = item.Category,
                Values = new ChartValues<double> { item.Total },
                DataLabels = false,
                Fill = new System.Windows.Media.SolidColorBrush(
                    (System.Windows.Media.Color)System.Windows.Media.ColorConverter
                        .ConvertFromString(palette[i % palette.Length]))
            });
        }
        PieSeries = newPie;

        // ── Bar chart (by day, last 10 days with expenses) ───────────
        var byDay = expenses
            .GroupBy(e => e.Date.Day)
            .Select(g => new { Day = g.Key, Total = (double)g.Sum(e => e.Amount) })
            .OrderBy(x => x.Day)
            .ToList();

        BarLabels = byDay.Select(x => x.Day.ToString()).ToList();

        BarSeries = new SeriesCollection
        {
            new ColumnSeries
            {
                Title = "Расходы",
                Values = new ChartValues<double>(byDay.Select(x => x.Total)),
                Fill = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(108, 99, 255)),
                MaxColumnWidth = 35
            }
        };
    }

    private static void ShowError(string msg)
        => MessageBox.Show(msg, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
}
