namespace EsbAnalyser.Models;

record DailyUsage(DateOnly Date, decimal ImportKwh, decimal ExportKwh)
{
    public decimal NetKwh => ImportKwh - ExportKwh;
}
