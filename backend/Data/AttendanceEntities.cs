namespace Backend.Data;

public enum AttendanceStatus
{
    Present,
    Vacation,
    SickLeave,
    Absent,
    Excused,
}

public class Employee : ISoftDeletable
{
    public int Id { get; set; }
    public required string FirstName { get; set; }
    public required string LastName { get; set; }
    public bool IsActive { get; set; } = true;
    public int DisplayOrder { get; set; }
    public DateTime? RemovedAt { get; set; }
    public List<AttendanceEntry> Entries { get; set; } = [];
    public List<EmployeeRate> Rates { get; set; } = [];
}

public class EmployeeRate : ISoftDeletable
{
    public const decimal DefaultBonusRate = 2.00m;
    public static readonly DateOnly InitialEffectiveFrom = new(2000, 1, 1);

    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    public DateOnly EffectiveFrom { get; set; }
    public decimal HourlyRate { get; set; }
    public decimal HourlyBonusRate { get; set; }
    public DateTime? RemovedAt { get; set; }

    public static EmployeeRate Initial() => new() { EffectiveFrom = InitialEffectiveFrom, HourlyBonusRate = DefaultBonusRate };
}

public class AttendanceEntry : ISoftDeletable
{
    public int Id { get; set; }
    public int EmployeeId { get; set; }
    public Employee Employee { get; set; } = null!;
    public DateOnly Date { get; set; }
    public AttendanceStatus Status { get; set; }
    public decimal? Hours { get; set; }
    public TimeOnly? StartTime { get; set; }
    public TimeOnly? EndTime { get; set; }
    public string? Notes { get; set; }
    public DateTime? RemovedAt { get; set; }
}
