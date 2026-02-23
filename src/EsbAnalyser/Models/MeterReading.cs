namespace EsbAnalyser.Models;

enum ReadType { Import, Export }

record MeterReading(DateOnly Date, decimal ReadValue, ReadType Type);
