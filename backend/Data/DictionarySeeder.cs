using Microsoft.EntityFrameworkCore;

namespace Backend.Data;

public static class DictionarySeeder
{
    private static readonly (string Code, string Name)[] FanTypeSeed =
    [
        ("WP", "Wentylator standardowy (jednostronny)"),
        ("WPM", "Wentylator dwustronny (wariant WPM)"),
        ("USLUGA", "Usługa"),
    ];

    private static readonly (string Code, string Name, bool IsCnc, string? ColumnGroup)[] CuttingPartSeed =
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

    private static readonly string[] CommonParts = ["Ł", "TW", "TN", "Pai", "Kszt", "Rw", "Pt", "KU", "Tul", "Re", "U", "WS"];
    private static readonly string[] WpOnlyParts = ["S", "BN", "BW", "Ti", "Pn", "Pb", "KW"];
    private static readonly string[] WpmOnlyParts = ["TW2", "PNK", "PBK", "Pan", "PNS", "PBS", "PW"];

    private static readonly (string Code, string Name)[] ProductionStageSeed =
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

    public static async Task SeedAsync(AppDbContext db, CancellationToken ct = default)
    {
        var fanTypeCodes = await db.FanTypes.Select(x => x.Code).ToListAsync(ct);
        for (var i = 0; i < FanTypeSeed.Length; i++)
        {
            var (code, name) = FanTypeSeed[i];
            if (!fanTypeCodes.Contains(code))
            {
                db.FanTypes.Add(new FanType { Code = code, Name = name, DisplayOrder = i + 1 });
            }
        }

        var partCodes = await db.CuttingParts.Select(x => x.Code).ToListAsync(ct);
        for (var i = 0; i < CuttingPartSeed.Length; i++)
        {
            var (code, name, isCnc, columnGroup) = CuttingPartSeed[i];
            if (!partCodes.Contains(code))
            {
                db.CuttingParts.Add(new CuttingPart { Code = code, Name = name, IsCnc = isCnc, DisplayOrder = i + 1, ColumnGroup = columnGroup });
            }
        }

        var stageCodes = await db.ProductionStages.Select(x => x.Code).ToListAsync(ct);
        for (var i = 0; i < ProductionStageSeed.Length; i++)
        {
            var (code, name) = ProductionStageSeed[i];
            if (!stageCodes.Contains(code))
            {
                db.ProductionStages.Add(new ProductionStage { Code = code, Name = name, DisplayOrder = i + 1 });
            }
        }

        await db.SaveChangesAsync(ct);

        var fanTypeIds = await db.FanTypes.ToDictionaryAsync(x => x.Code, x => x.Id, ct);
        var partIds = await db.CuttingParts.ToDictionaryAsync(x => x.Code, x => x.Id, ct);
        var existingLinks = (await db.FanTypeParts.Select(x => new { x.FanTypeId, x.CuttingPartId }).ToListAsync(ct))
            .Select(x => (x.FanTypeId, x.CuttingPartId))
            .ToHashSet();

        var assignments = new (string FanType, string[] Parts)[]
        {
            ("WP", [.. CommonParts, .. WpOnlyParts]),
            ("WPM", [.. CommonParts, .. WpmOnlyParts]),
        };

        foreach (var (fanType, parts) in assignments)
        {
            foreach (var part in parts)
            {
                var key = (fanTypeIds[fanType], partIds[part]);
                if (existingLinks.Add(key))
                {
                    db.FanTypeParts.Add(new FanTypePart { FanTypeId = key.Item1, CuttingPartId = key.Item2, IsDefault = true });
                }
            }
        }

        await db.SaveChangesAsync(ct);
    }
}
