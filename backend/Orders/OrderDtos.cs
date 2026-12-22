using Backend.Data;

namespace Backend.Orders;

public record OrderRequest(
    int? OrderNumber,
    string? ModelOrService,
    int FanTypeId,
    int? MaterialId,
    string? Company,
    int Quantity,
    DateOnly? Deadline,
    bool IsUrgent,
    string? MotorNote,
    string? Notes,
    string? ProductionMonth);

public record StatusRequest(ProductionTaskStatus? Status);

public record RemovedOrderDto(
    int Id,
    int OrderNumber,
    string ModelOrService,
    string FanTypeCode,
    string Company,
    int Quantity,
    DateOnly Deadline,
    string ProductionMonth,
    DateTime RemovedAt);

public record ShippingRequest(ShippingStatus? Status, string? Month = null);

public record OrderStageDto(int StageId, string Code, string Name, int DisplayOrder, ProductionTaskStatus Status, DateTime? CompletedAt, int? DoneCount);

public record OrderUnitStageDto(int StageId, ProductionTaskStatus Status);

public record OrderUnitCuttingPartDto(int CuttingPartId, ProductionTaskStatus Status);

public record OrderUnitDto(int UnitNumber, IReadOnlyList<OrderUnitStageDto> Stages, IReadOnlyList<OrderUnitCuttingPartDto> CuttingParts, ShippingStatus ShippingStatus);

public record UnitStageStatusDto(int UnitNumber, int StageId, ProductionTaskStatus Status, OrderStageDto Main);

public record UnitCuttingPartStatusDto(int UnitNumber, int CuttingPartId, ProductionTaskStatus Status, OrderCuttingPartDto Main);

public record OrderCuttingPartDto(
    int CuttingPartId,
    string Code,
    string Name,
    bool IsCnc,
    int DisplayOrder,
    string? ColumnGroup,
    ProductionTaskStatus Status,
    bool IsRemoved,
    int? DoneCount);

public record OrderDto(
    int Id,
    int OrderNumber,
    string ModelOrService,
    int FanTypeId,
    string FanTypeCode,
    bool FanTypeRemoved,
    int MaterialId,
    string MaterialCode,
    string MaterialName,
    bool MaterialRemoved,
    string Company,
    int Quantity,
    DateOnly Deadline,
    bool IsUrgent,
    string? MotorNote,
    string? Notes,
    string ProductionMonth,
    DateTimeOffset CreatedAt,
    IReadOnlyList<OrderStageDto> Stages,
    IReadOnlyList<OrderCuttingPartDto> CuttingParts,
    IReadOnlyList<OrderUnitDto> Units,
    ShippingStatus ShippingStatus,
    DateTime? ReadyToShipAt,
    DateTime? PaidAt,
    DateTime? ShippedAt,
    bool CanDelete);
