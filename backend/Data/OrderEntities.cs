namespace Backend.Data;

public enum ProductionTaskStatus
{
    Todo,
    InProgress,
    Done,
    NotApplicable,
}

public enum ShippingStatus
{
    None,
    ReadyToShip,
    Paid,
    Shipped,
}

public interface IShippingState
{
    DateTime? ReadyToShipAt { get; set; }
    DateTime? PaidAt { get; set; }
    DateTime? ShippedAt { get; set; }
}

public class Order : ISoftDeletable, IShippingState
{
    public int Id { get; set; }
    public int OrderNumber { get; set; }
    public required string ModelOrService { get; set; }
    public int FanTypeId { get; set; }
    public FanType FanType { get; set; } = null!;
    public int MaterialId { get; set; }
    public Material Material { get; set; } = null!;
    public required string Company { get; set; }
    public int Quantity { get; set; }
    public DateOnly Deadline { get; set; }
    public bool IsUrgent { get; set; }
    public string? MotorNote { get; set; }
    public string? Notes { get; set; }
    public required string ProductionMonth { get; set; }
    public string NumberedMonth { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTime? ReadyToShipAt { get; set; }
    public DateTime? PaidAt { get; set; }
    public DateTime? ShippedAt { get; set; }
    public DateTime? RemovedAt { get; set; }
    public List<OrderStage> Stages { get; set; } = [];
    public List<OrderCuttingPart> CuttingParts { get; set; } = [];
    public List<OrderNumberHistory> NumberHistory { get; set; } = [];
    public List<OrderUnitStage> UnitStages { get; set; } = [];
    public List<OrderUnitCuttingPart> UnitCuttingParts { get; set; } = [];
    public List<OrderUnitShipping> UnitShippings { get; set; } = [];
}

public class OrderNumberHistory
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public required string Month { get; set; }
    public int Number { get; set; }
}

public class OrderStage
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public int ProductionStageId { get; set; }
    public ProductionStage ProductionStage { get; set; } = null!;
    public ProductionTaskStatus Status { get; set; }
    public DateTime? CompletedAt { get; set; }
}

public class OrderUnitStage : ISoftDeletable
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public int UnitNumber { get; set; }
    public int ProductionStageId { get; set; }
    public ProductionStage ProductionStage { get; set; } = null!;
    public ProductionTaskStatus Status { get; set; }
    public DateTime? RemovedAt { get; set; }
}

public class OrderUnitCuttingPart : ISoftDeletable
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public int UnitNumber { get; set; }
    public int CuttingPartId { get; set; }
    public CuttingPart CuttingPart { get; set; } = null!;
    public ProductionTaskStatus Status { get; set; }
    public DateTime? RemovedAt { get; set; }
}

public class OrderCuttingPart
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public int CuttingPartId { get; set; }
    public CuttingPart CuttingPart { get; set; } = null!;
    public ProductionTaskStatus Status { get; set; }
}

public class OrderUnitShipping : ISoftDeletable, IShippingState
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public Order Order { get; set; } = null!;
    public int UnitNumber { get; set; }
    public DateTime? ReadyToShipAt { get; set; }
    public DateTime? PaidAt { get; set; }
    public DateTime? ShippedAt { get; set; }
    public DateTime? RemovedAt { get; set; }
}
