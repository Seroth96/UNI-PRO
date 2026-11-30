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
    string? ProductionMonth,
    bool IsArchived);

public record StatusRequest(ProductionTaskStatus? Status);

public record OrderStageDto(int StageId, string Code, string Name, int DisplayOrder, ProductionTaskStatus Status, DateTime? CompletedAt);

public record OrderCuttingPartDto(
    int CuttingPartId,
    string Code,
    string Name,
    bool IsCnc,
    int DisplayOrder,
    string? ColumnGroup,
    ProductionTaskStatus Status);

public record OrderDto(
    int Id,
    int OrderNumber,
    string ModelOrService,
    int FanTypeId,
    string FanTypeCode,
    int MaterialId,
    string MaterialCode,
    string MaterialName,
    string Company,
    int Quantity,
    DateOnly Deadline,
    bool IsUrgent,
    string? MotorNote,
    string? Notes,
    string ProductionMonth,
    bool IsArchived,
    DateTimeOffset CreatedAt,
    IReadOnlyList<OrderStageDto> Stages,
    IReadOnlyList<OrderCuttingPartDto> CuttingParts);
