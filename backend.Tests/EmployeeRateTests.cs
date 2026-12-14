using System.Net;
using System.Net.Http.Json;
using Backend.Attendance;
using Backend.Data;
using Backend.Orders;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Tests;

public class EmployeeRateTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient client = factory.CreateClient();

    private async Task<int> CreateEmployee()
    {
        var response = await client.PostAsJsonAsync("/api/employees", new { firstName = "Test", lastName = "Stawka", displayOrder = 0 });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await DictionaryEditSupport.Read<EmployeeDto>(response)).Id;
    }

    private Task<HttpResponseMessage> Add(int employeeId, object body) => client.PostAsJsonAsync($"/api/employees/{employeeId}/rates", body);

    private async Task<List<EmployeeRateDto>> Rates(int employeeId) =>
        (await client.GetFromJsonAsync<List<EmployeeRateDto>>($"/api/employees/{employeeId}/rates"))!;

    private async Task<EmployeePayDto> Pay(int employeeId, string month) =>
        (await client.GetFromJsonAsync<MonthAttendanceDto>($"/api/attendance?month={month}", OrdersTestSupport.Json))!
            .Employees.Single(x => x.Id == employeeId).Pay;

    [Fact]
    public async Task New_employee_starts_with_zero_rate_and_default_bonus()
    {
        var id = await CreateEmployee();

        var rate = Assert.Single(await Rates(id));

        Assert.Equal(new EmployeeRateDto(rate.Id, new DateOnly(2000, 1, 1), 0m, 2m), rate);
    }

    [Fact]
    public async Task History_is_listed_newest_first_and_drives_the_monthly_pay()
    {
        var id = await CreateEmployee();
        var first = await Add(id, new { effectiveFrom = "2026-03-01", hourlyRate = 30 });
        Assert.Equal(HttpStatusCode.Created, first.StatusCode);
        Assert.Equal(2m, (await DictionaryEditSupport.Read<EmployeeRateDto>(first)).HourlyBonusRate);
        Assert.Equal(HttpStatusCode.Created, (await Add(id, new { effectiveFrom = "2026-03-16", hourlyRate = 40, hourlyBonusRate = 5 })).StatusCode);
        foreach (var (date, status) in new[] { ("2026-03-13", "Present"), ("2026-03-16", "Present"), ("2026-03-17", "SickLeave") })
        {
            (await client.PutAsJsonAsync($"/api/attendance/{id}/{date}", new { status })).EnsureSuccessStatusCode();
        }

        var rates = await Rates(id);
        var pay = await Pay(id, "2026-03");

        Assert.Equal(["2026-03-16", "2026-03-01", "2000-01-01"], rates.Select(x => x.EffectiveFrom.ToString("yyyy-MM-dd")));
        Assert.Equal(new EmployeePayDto(40m, 5m, 16m, 1, 560m, 56m, 256m, 872m), pay);
        var february = await Pay(id, "2026-02");
        Assert.Equal((0m, 2m), (february.HourlyRate, february.HourlyBonusRate));
    }

    [Fact]
    public async Task Half_a_grosz_is_rounded_up_in_the_monthly_pay()
    {
        var id = await CreateEmployee();
        (await Add(id, new { effectiveFrom = "2026-05-01", hourlyRate = 10.01m, hourlyBonusRate = 0.01m })).EnsureSuccessStatusCode();
        (await client.PutAsJsonAsync($"/api/attendance/{id}/2026-05-04", new { status = "Present", startTime = "07:00", endTime = "07:30" }))
            .EnsureSuccessStatusCode();

        var pay = await Pay(id, "2026-05");

        Assert.Equal((0.5m, 5.01m, 0.01m, 5.02m), (pay.WorkHours, pay.BasePay, pay.BonusPay, pay.Total));
    }

    [Fact]
    public async Task Employee_list_does_not_expose_rates()
    {
        await CreateEmployee();

        var body = await client.GetStringAsync("/api/employees");

        Assert.DoesNotContain("hourly", body, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Invalid_values_are_refused()
    {
        var id = await CreateEmployee();

        await OrdersTestSupport.AssertValidationError(await Add(id, new { hourlyRate = 1 }), "effectiveFrom");
        await OrdersTestSupport.AssertValidationError(await Add(id, new { effectiveFrom = "2026-03-01" }), "hourlyRate");
        await OrdersTestSupport.AssertValidationError(await Add(id, new { effectiveFrom = "2026-03-01", hourlyRate = -1 }), "hourlyRate");
        await OrdersTestSupport.AssertValidationError(await Add(id, new { effectiveFrom = "2026-03-01", hourlyRate = 1.001 }), "hourlyRate");
        await OrdersTestSupport.AssertValidationError(await Add(id, new { effectiveFrom = "2026-03-01", hourlyRate = 100000000 }), "hourlyRate");
        await OrdersTestSupport.AssertValidationError(await Add(id, new { effectiveFrom = "2026-03-01", hourlyRate = 1, hourlyBonusRate = -1 }), "hourlyBonusRate");
        Assert.Equal(HttpStatusCode.BadRequest, (await Add(id, new { effectiveFrom = "01.03.2026", hourlyRate = 1 })).StatusCode);
        Assert.Single(await Rates(id));
    }

    [Fact]
    public async Task Same_day_conflicts_until_the_entry_is_removed()
    {
        var id = await CreateEmployee();
        var body = new { effectiveFrom = "2026-03-01", hourlyRate = 30 };
        var created = await DictionaryEditSupport.Read<EmployeeRateDto>(await Add(id, body));

        Assert.Equal(HttpStatusCode.Conflict, (await Add(id, body)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/employees/{id}/rates/{created.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"/api/employees/{id}/rates/{created.Id}")).StatusCode);
        Assert.DoesNotContain(await Rates(id), x => x.Id == created.Id);
        Assert.Equal(HttpStatusCode.Created, (await Add(id, body)).StatusCode);

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.NotNull((await db.EmployeeRates.SingleAsync(x => x.Id == created.Id)).RemovedAt);
    }

    [Fact]
    public async Task Removed_and_unknown_employees_have_no_rate_endpoints()
    {
        var id = await CreateEmployee();
        var rate = Assert.Single(await Rates(id));
        (await client.DeleteAsync($"/api/employees/{id}")).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/employees/{id}/rates")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Add(id, new { effectiveFrom = "2026-03-01", hourlyRate = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"/api/employees/{id}/rates/{rate.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/employees/999999/rates")).StatusCode);
    }
}

public class EmployeeRateMonthLockTests(LockedMonthsApiFactory factory) : IClassFixture<LockedMonthsApiFactory>
{
    [Fact]
    public async Task Rates_in_locked_months_cannot_be_added_or_removed()
    {
        factory.Clock.Set(2026, 3, 10);
        var client = factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/employees", new { firstName = "Test", lastName = "Blokada", displayOrder = 0 });
        var id = (await DictionaryEditSupport.Read<EmployeeDto>(response)).Id;
        var created = await client.PostAsJsonAsync($"/api/employees/{id}/rates", new { effectiveFrom = "2026-01-01", hourlyRate = 10 });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var rate = await DictionaryEditSupport.Read<EmployeeRateDto>(created);
        factory.Clock.Set(2026, 4, 10);

        var add = await client.PostAsJsonAsync($"/api/employees/{id}/rates", new { effectiveFrom = "2026-01-15", hourlyRate = 10 });
        var remove = await client.DeleteAsync($"/api/employees/{id}/rates/{rate.Id}");

        Assert.Equal(HttpStatusCode.Conflict, add.StatusCode);
        Assert.Contains(MonthLock.Message, await add.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.Conflict, remove.StatusCode);
        Assert.Equal(2, (await client.GetFromJsonAsync<List<EmployeeRateDto>>($"/api/employees/{id}/rates"))!.Count);
    }
}
