using System.Net;
using System.Net.Http.Json;
using Backend.Dictionaries;

namespace Backend.Tests;

public class DictionaryEndpointsTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient client = factory.CreateClient();

    [Fact]
    public async Task GetDictionaries_ReturnsAllDictionariesSortedByDisplayOrder()
    {
        var dictionaries = await client.GetFromJsonAsync<DictionariesDto>("/api/dictionaries");

        Assert.NotNull(dictionaries);
        Assert.Equal(["WP", "WPM", "WT", "USLUGA"], dictionaries.FanTypes.Select(x => x.Code));
        Assert.Equal(["CZ", "304", "316"], dictionaries.Materials.Select(x => x.Code));
        Assert.Equal(26, dictionaries.CuttingParts.Count);
        Assert.Equal("Ł", dictionaries.CuttingParts[0].Code);
        Assert.Equal("WS", dictionaries.CuttingParts[^1].Code);
        Assert.Equal(38, dictionaries.FanTypeParts.Count);
        Assert.Equal(["W", "Pst", "Sp", "Mal/Śr", "Wy", "Sil", "M", "GOT"], dictionaries.ProductionStages.Select(x => x.Code));
        Assert.Equal(dictionaries.CuttingParts.Select(x => x.DisplayOrder).Order(), dictionaries.CuttingParts.Select(x => x.DisplayOrder));
        Assert.All(dictionaries.FanTypeParts, link => Assert.True(link.IsDefault));
        Assert.DoesNotContain(dictionaries.FanTypeParts, link => link.FanTypeCode == "USLUGA");
    }

    [Fact]
    public async Task GetFanTypes_ReturnsFourTypesWithPolishNames()
    {
        var fanTypes = await client.GetFromJsonAsync<List<FanTypeDto>>("/api/dictionaries/fan-types");

        Assert.NotNull(fanTypes);
        Assert.Equal(["WP", "WPM", "WT", "USLUGA"], fanTypes.Select(x => x.Code));
        Assert.Equal(
            ["Wentylator promieniowy", "Wentylator promieniowy modułowy do zabudowy", "Wentylator transportowy", "Usługa"],
            fanTypes.Select(x => x.Name));
    }

    [Fact]
    public async Task GetMaterials_ReturnsBlackSteelAsDefaultAndTwoStainlessGrades()
    {
        var materials = await client.GetFromJsonAsync<List<MaterialDto>>("/api/dictionaries/materials");

        Assert.NotNull(materials);
        Assert.Equal(["CZ", "304", "316"], materials.Select(x => x.Code));
        Assert.Equal(["Stal czarna", "Stal nierdzewna 304", "Stal kwasoodporna 316"], materials.Select(x => x.Name));
        Assert.Equal("CZ", Assert.Single(materials, x => x.IsDefault).Code);
    }

    [Fact]
    public async Task GetProductionStages_ReturnsEightStagesInOrder()
    {
        var stages = await client.GetFromJsonAsync<List<ProductionStageDto>>("/api/dictionaries/production-stages");

        Assert.NotNull(stages);
        Assert.Equal(8, stages.Count);
        Assert.Equal("W", stages[0].Code);
        Assert.Equal("GOT", stages[^1].Code);
    }

    [Fact]
    public async Task GetCuttingParts_WithoutFilter_ReturnsAllParts()
    {
        var parts = await client.GetFromJsonAsync<List<CuttingPartDto>>("/api/dictionaries/cutting-parts");

        Assert.NotNull(parts);
        Assert.Equal(26, parts.Count);
    }

    [Fact]
    public async Task GetCuttingParts_ForWp_ReturnsCommonAndWpOnlyParts()
    {
        var parts = await GetPartCodes("WP");

        Assert.Equal(19, parts.Count);
        Assert.Contains("S", parts);
        Assert.Contains("KW", parts);
        Assert.DoesNotContain("TW2", parts);
        Assert.DoesNotContain("PW", parts);
    }

    [Fact]
    public async Task GetCuttingParts_ForWpm_ReturnsCommonAndWpmOnlyParts()
    {
        var parts = await GetPartCodes("WPM");

        Assert.Equal(19, parts.Count);
        Assert.Contains("TW2", parts);
        Assert.Contains("PW", parts);
        Assert.DoesNotContain("S", parts);
        Assert.DoesNotContain("KW", parts);
    }

    [Fact]
    public async Task GetCuttingParts_ForServiceAndTransportFan_ReturnsNoParts()
    {
        Assert.Empty(await GetPartCodes("USLUGA"));
        Assert.Empty(await GetPartCodes("WT"));
    }

    [Fact]
    public async Task GetCuttingParts_IgnoresCaseOfFanTypeCode()
    {
        Assert.Equal(await GetPartCodes("WP"), await GetPartCodes("wp"));
    }

    [Fact]
    public async Task GetCuttingParts_ForUnknownFanType_ReturnsEmptyList()
    {
        var response = await client.GetAsync("/api/dictionaries/cutting-parts?fanTypeCode=XYZ");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Empty(await GetPartCodes("XYZ"));
    }

    private async Task<List<string>> GetPartCodes(string fanTypeCode)
    {
        var parts = await client.GetFromJsonAsync<List<CuttingPartDto>>($"/api/dictionaries/cutting-parts?fanTypeCode={fanTypeCode}");
        Assert.NotNull(parts);
        return parts.Select(x => x.Code).ToList();
    }
}
