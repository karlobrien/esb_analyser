namespace EsbAnalyser.Models;

record AnomalyDay(DailyUsage Usage, double ZScore, double RollingMean);
