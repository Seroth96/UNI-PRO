namespace Backend.Data;

public class FanType : ISoftDeletable
{
    public int Id { get; set; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    public int DisplayOrder { get; set; }
    public DateTime? RemovedAt { get; set; }
    public List<FanTypePart> Parts { get; set; } = [];
}

public class CuttingPart : ISoftDeletable
{
    public int Id { get; set; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    public bool IsCnc { get; set; }
    public int DisplayOrder { get; set; }
    public string? ColumnGroup { get; set; }
    public DateTime? RemovedAt { get; set; }
    public List<FanTypePart> FanTypes { get; set; } = [];
}

public class FanTypePart
{
    public int FanTypeId { get; set; }
    public FanType FanType { get; set; } = null!;
    public int CuttingPartId { get; set; }
    public CuttingPart CuttingPart { get; set; } = null!;
    public bool IsDefault { get; set; }
}

public class Material : ISoftDeletable
{
    public int Id { get; set; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    public int DisplayOrder { get; set; }
    public bool IsDefault { get; set; }
    public DateTime? RemovedAt { get; set; }
}

public class ProductionStage
{
    public int Id { get; set; }
    public required string Code { get; set; }
    public required string Name { get; set; }
    public int DisplayOrder { get; set; }
}
