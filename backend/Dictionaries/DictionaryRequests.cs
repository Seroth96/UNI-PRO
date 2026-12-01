namespace Backend.Dictionaries;

public record FanTypeRequest(string? Code, string? Name, int DisplayOrder);

public record CuttingPartRequest(string? Code, string? Name, int DisplayOrder, string? ColumnGroup, bool IsCnc = true);

public record MaterialRequest(string? Code, string? Name, int DisplayOrder, bool IsDefault);

public record FanTypePartsRequest(IReadOnlyList<int>? CuttingPartIds);
