namespace Backend.Data;

public static class DictionarySeedData
{
    private static readonly (int Id, string Code, string Name, int DisplayOrder)[] FanTypeSource =
    [
        (1, "WP", "Wentylator promieniowy", 1),
        (2, "WPM", "Wentylator promieniowy modułowy do zabudowy", 2),
        (4, "WT", "Wentylator transportowy", 3),
        (3, "USLUGA", "Usługa", 4),
    ];

    private static readonly (string Code, string Name, bool IsDefault)[] MaterialSource =
    [
        ("CZ", "Stal czarna", true),
        ("304", "Stal nierdzewna 304", false),
        ("316", "Stal kwasoodporna 316", false),
    ];

    private static readonly (string Code, string Name, bool IsCnc, string? ColumnGroup)[] CuttingPartSource =
    [
        ("Ł", "Łopatki", true, null),
        ("TW", "Tarcza wlotowa", true, null),
        ("S", "Spirala", true, "S-TW2"),
        ("TW2", "Tarcza wlotowa druga WPM", true, "S-TW2"),
        ("TN", "Tarcza nośna", true, null),
        ("BN", "Bok nośny", true, "BN-PNK"),
        ("PNK", "Płyta nośna korpusu WPM", true, "BN-PNK"),
        ("BW", "Bok wlotu", true, "BW-PBK"),
        ("PBK", "Płyta boczna korpusu WPM", true, "BW-PBK"),
        ("Ti", "Tarcza izolacyjna", true, "Ti-Pan"),
        ("Pan", "Panel izolacyjny WPM", true, "Ti-Pan"),
        ("Pai", "Pasek do izolacji", true, null),
        ("Kszt", "Kształtka", false, null),
        ("Rw", "Ramka wylotowa", true, null),
        ("Pt", "Podest tarcza", false, null),
        ("Pn", "Podest płyta pod silnik lub całość z bokami do gięcia", false, "Pn-PNS"),
        ("PNS", "Płyta nośna silnika WPM", true, "Pn-PNS"),
        ("Pb", "Podest boki 1 i 2", false, "Pb-PBS"),
        ("PBS", "Płyta boczna silnika 1 i 2 WPM", true, "Pb-PBS"),
        ("KW", "Kołnierz wlotu", true, "KW-PW"),
        ("PW", "Płyta wlotu WPM", true, "KW-PW"),
        ("KU", "Kołnierz ustalający", true, null),
        ("Tul", "Tuleja wlotu", false, null),
        ("Re", "Pokrywa rewizji", false, null),
        ("U", "Uszczelniacz", false, null),
        ("WS", "Wspornik", false, null),
    ];

    private static readonly (string Code, string Name)[] ProductionStageSource =
    [
        ("W", "Wycinanie / kompletacja detali CNC"),
        ("Pst", "Piasta, taper"),
        ("Sp", "Spawanie zakończone"),
        ("Mal/Śr", "Malowanie / śrutowanie zakończone"),
        ("Wy", "Proces wyważania wirnika"),
        ("Sil", "Silnik gotowy"),
        ("M", "Montaż końcowy z silnikiem i sprawdzenie"),
        ("GOT", "Gotowe (zakończone / gotowe do wysyłki)"),
    ];

    private static readonly string[] CommonParts = ["Ł", "TW", "TN", "Pai", "Kszt", "Rw", "Pt", "KU", "Tul", "Re", "U", "WS"];
    private static readonly string[] WpOnlyParts = ["S", "BN", "BW", "Ti", "Pn", "Pb", "KW"];
    private static readonly string[] WpmOnlyParts = ["TW2", "PNK", "PBK", "Pan", "PNS", "PBS", "PW"];

    private static readonly Dictionary<string, int> PartIds =
        CuttingPartSource.Select((x, i) => (x.Code, Id: i + 1)).ToDictionary(x => x.Code, x => x.Id);

    public static FanType[] FanTypes { get; } =
        [.. FanTypeSource.Select(x => new FanType { Id = x.Id, Code = x.Code, Name = x.Name, DisplayOrder = x.DisplayOrder })];

    public static Material[] Materials { get; } =
        [.. MaterialSource.Select((x, i) => new Material { Id = i + 1, Code = x.Code, Name = x.Name, DisplayOrder = i + 1, IsDefault = x.IsDefault })];

    public static CuttingPart[] CuttingParts { get; } =
        [.. CuttingPartSource.Select((x, i) => new CuttingPart { Id = i + 1, Code = x.Code, Name = x.Name, IsCnc = x.IsCnc, DisplayOrder = i + 1, ColumnGroup = x.ColumnGroup })];

    public static FanTypePart[] FanTypeParts { get; } =
        [.. Assign(1, [.. CommonParts, .. WpOnlyParts]), .. Assign(2, [.. CommonParts, .. WpmOnlyParts])];

    public static ProductionStage[] ProductionStages { get; } =
        [.. ProductionStageSource.Select((x, i) => new ProductionStage { Id = i + 1, Code = x.Code, Name = x.Name, DisplayOrder = i + 1 })];

    private static IEnumerable<FanTypePart> Assign(int fanTypeId, string[] partCodes) =>
        partCodes.Select(code => new FanTypePart { FanTypeId = fanTypeId, CuttingPartId = PartIds[code], IsDefault = true });
}
