using System.Net;
using System.Net.Http.Json;
using Backend.Data;
using Backend.Orders;

namespace Backend.Tests;

public class OrderCompletionDateTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient client = factory.CreateClient();

    private async Task<(OrderDto Order, int GotId, int StageId)> CreateOrder(string month)
    {
        var order = await client.CreateOrder(OrdersTestSupport.OrderBody(await client.GetFanTypeId("WP"), month: month));
        return (order, order.Stages.Single(x => x.Code == "GOT").StageId, order.Stages.Single(x => x.Code == "W").StageId);
    }

    private async Task<OrderStageDto> Set(int orderId, int stageId, string status)
    {
        var response = await client.SetStageStatus(orderId, stageId, status);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<OrderStageDto>(OrdersTestSupport.Json))!;
    }

    [Fact]
    public async Task NewOrder_HasNoCompletionDates()
    {
        var (order, _, _) = await CreateOrder("2034-01");

        Assert.All(order.Stages, stage => Assert.Null(stage.CompletedAt));
    }

    [Fact]
    public async Task MarkingStageDone_RemembersTheClickMomentInUtc()
    {
        var (order, gotId, _) = await CreateOrder("2034-02");
        var before = DateTime.UtcNow.AddMinutes(-1);

        var stage = await Set(order.Id, gotId, "Done");

        Assert.NotNull(stage.CompletedAt);
        Assert.Equal(DateTimeKind.Utc, stage.CompletedAt.Value.Kind);
        Assert.InRange(stage.CompletedAt.Value, before, DateTime.UtcNow.AddMinutes(1));
        var fetched = await client.GetOrder(order.Id);
        Assert.Equal(stage.CompletedAt, fetched.Stages.Single(x => x.Code == "GOT").CompletedAt);
    }

    [Fact]
    public async Task LeavingDone_ClearsTheDateAndMarkingDoneAgainSetsANewOne()
    {
        var (order, gotId, _) = await CreateOrder("2034-03");
        var first = await Set(order.Id, gotId, "Done");

        var cleared = await Set(order.Id, gotId, "NotApplicable");
        await Task.Delay(20);
        var second = await Set(order.Id, gotId, "Done");

        Assert.Null(cleared.CompletedAt);
        Assert.NotNull(second.CompletedAt);
        Assert.True(second.CompletedAt > first.CompletedAt);
    }

    [Fact]
    public async Task MarkingDoneTwice_KeepsTheOriginalDate()
    {
        var (order, gotId, _) = await CreateOrder("2034-04");
        var first = await Set(order.Id, gotId, "Done");
        await Task.Delay(20);

        var again = await Set(order.Id, gotId, "Done");

        Assert.Equal(first.CompletedAt, again.CompletedAt);
    }

    [Fact]
    public async Task EachStageRemembersItsOwnDate_AndOtherStatusesDoNotSetOne()
    {
        var (order, gotId, wId) = await CreateOrder("2034-05");

        var inProgress = await Set(order.Id, wId, "InProgress");
        await Set(order.Id, wId, "Done");
        var fetched = await client.GetOrder(order.Id);

        Assert.Null(inProgress.CompletedAt);
        Assert.NotNull(fetched.Stages.Single(x => x.Code == "W").CompletedAt);
        Assert.Null(fetched.Stages.Single(x => x.StageId == gotId).CompletedAt);
    }
}
