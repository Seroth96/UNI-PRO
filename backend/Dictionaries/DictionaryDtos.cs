namespace Backend.Dictionaries;

public record FanTypeDto(int Id, string Code, string Name, int DisplayOrder);

public record CuttingPartDto(int Id, string Code, string Name, bool IsCnc, int DisplayOrder, string? ColumnGroup);

public record FanTypePartDto(int FanTypeId, string FanTypeCode, int CuttingPartId, string CuttingPartCode, bool IsDefault);

public record ProductionStageDto(int Id, string Code, string Name, int DisplayOrder);

public record MaterialDto(int Id, string Code, string Name, int DisplayOrder, bool IsDefault);

public record DictionariesDto(
    IReadOnlyList<FanTypeDto> FanTypes,
    IReadOnlyList<CuttingPartDto> CuttingParts,
    IReadOnlyList<FanTypePartDto> FanTypeParts,
    IReadOnlyList<ProductionStageDto> ProductionStages,
    IReadOnlyList<MaterialDto> Materials);
