using System.Net;
using System.Net.Http.Json;
using Backend.Attendance;
using Backend.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Backend.Tests;

public class AttendanceTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient client = factory.CreateClient();

    private async Task<int> CreateEmployee(string first, string last, bool isActive = true, int order = 0)
    {
        var response = await client.PostAsJsonAsync("/api/employees", new { firstName = first, lastName = last, displayOrder = order, isActive });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await DictionaryEditSupport.Read<EmployeeDto>(response)).Id;
    }

    private Task<HttpResponseMessage> Save(int employeeId, string date, object body) =>
        client.PutAsJsonAsync($"/api/attendance/{employeeId}/{date}", body);

    private async Task<MonthAttendanceDto> Month(string month) =>
        (await client.GetFromJsonAsync<MonthAttendanceDto>($"/api/attendance?month={month}", OrdersTestSupport.Json))!;

    [Fact]
    public async Task Employees_CreateTrimsAndDefaultsToActive()
    {
        var response = await client.PostAsJsonAsync("/api/employees", new { firstName = " Jan ", lastName = " Kowalski ", displayOrder = 2 });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = await DictionaryEditSupport.Read<EmployeeDto>(response);
        Assert.Equal(new EmployeeDto(created.Id, "Jan", "Kowalski", true, 2), created);
    }

    [Fact]
    public async Task Employees_ValidateFields()
    {
        await OrdersTestSupport.AssertValidationError(await client.PostAsJsonAsync("/api/employees", new { firstName = "", lastName = "K", displayOrder = 0 }), "firstName");
        await OrdersTestSupport.AssertValidationError(await client.PostAsJsonAsync("/api/employees", new { firstName = "J", lastName = " ", displayOrder = 0 }), "lastName");
        await OrdersTestSupport.AssertValidationError(await client.PostAsJsonAsync("/api/employees", new { firstName = "J", lastName = "K", displayOrder = -1 }), "displayOrder");
        await OrdersTestSupport.AssertValidationError(await client.PostAsJsonAsync("/api/employees", new { firstName = new string('a', 65), lastName = "K", displayOrder = 0 }), "firstName");
    }

    [Fact]
    public async Task Employees_UpdateAndListFilterInactive()
    {
        var id = await CreateEmployee("Ewa", "Zet");

        var response = await client.PutAsJsonAsync($"/api/employees/{id}", new { firstName = "Ewa", lastName = "Nowak", displayOrder = 5, isActive = false });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(new EmployeeDto(id, "Ewa", "Nowak", false, 5), await DictionaryEditSupport.Read<EmployeeDto>(response));
        var all = (await client.GetFromJsonAsync<List<EmployeeDto>>("/api/employees", OrdersTestSupport.Json))!;
        var activeOnly = (await client.GetFromJsonAsync<List<EmployeeDto>>("/api/employees?includeInactive=false", OrdersTestSupport.Json))!;
        Assert.Contains(all, x => x.Id == id);
        Assert.DoesNotContain(activeOnly, x => x.Id == id);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync("/api/employees/99999", new { firstName = "A", lastName = "B", displayOrder = 0 })).StatusCode);
    }

    [Fact]
    public async Task Employees_DeleteIsSoftAndKeepsEntries()
    {
        var id = await CreateEmployee("Adam", "Usuwany");
        await Save(id, "2026-03-02", new { status = "Present", hours = 8 });

        var response = await client.DeleteAsync($"/api/employees/{id}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var all = (await client.GetFromJsonAsync<List<EmployeeDto>>("/api/employees", OrdersTestSupport.Json))!;
        Assert.DoesNotContain(all, x => x.Id == id);
        Assert.DoesNotContain((await Month("2026-03")).Employees, x => x.Id == id);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"/api/employees/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await Save(id, "2026-03-03", new { status = "Present" })).StatusCode);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.NotNull((await db.Employees.SingleAsync(x => x.Id == id)).RemovedAt);
        Assert.Single(await db.AttendanceEntries.Where(x => x.EmployeeId == id).ToListAsync());
    }

    [Fact]
    public async Task SaveEntry_CreatesThenUpdatesTheSameDay()
    {
        var id = await CreateEmployee("Ola", "Wpis");

        var created = await Save(id, "2026-04-10", new { status = "Present", hours = 8 });
        var updated = await Save(id, "2026-04-10", new { status = "Present", hours = 10, notes = " nadgodziny " });

        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var entry = await DictionaryEditSupport.Read<AttendanceEntryDto>(updated);
        Assert.Equal(new AttendanceEntryDto(new DateOnly(2026, 4, 10), AttendanceStatus.Present, 10, "nadgodziny", null, null), entry);
        var row = Assert.Single((await Month("2026-04")).Employees, x => x.Id == id);
        Assert.Single(row.Entries);
    }

    [Fact]
    public async Task SaveEntry_StoresTimesAndComputesHoursWhenNotGiven()
    {
        var id = await CreateEmployee("Czas", "Pracy");

        var response = await Save(id, "2026-11-02", new { status = "Present", startTime = "7:00", endTime = "15:30" });

        var entry = await DictionaryEditSupport.Read<AttendanceEntryDto>(response);
        Assert.Equal(new AttendanceEntryDto(new DateOnly(2026, 11, 2), AttendanceStatus.Present, 8.5m, null, "07:00", "15:30"), entry);
        var row = Assert.Single((await Month("2026-11")).Employees, x => x.Id == id);
        Assert.Equal(("07:00", "15:30"), (row.Entries[0].StartTime, row.Entries[0].EndTime));
        Assert.Equal(8.5m, row.Summary.TotalHours);
    }

    [Fact]
    public async Task SaveEntry_KeepsManualHoursNextToTimes()
    {
        var id = await CreateEmployee("Nadgodziny", "Reczne");

        var entry = await DictionaryEditSupport.Read<AttendanceEntryDto>(await Save(id, "2026-11-03", new { status = "Present", hours = 10, startTime = "06:00", endTime = "15:00" }));

        Assert.Equal(10, entry.Hours);
        Assert.Equal("06:00", entry.StartTime);
    }

    [Fact]
    public async Task SaveEntry_WithOneTimeDoesNotComputeHours()
    {
        var id = await CreateEmployee("Jeden", "Czas");

        var entry = await DictionaryEditSupport.Read<AttendanceEntryDto>(await Save(id, "2026-11-04", new { status = "Present", startTime = "08:00" }));

        Assert.Null(entry.Hours);
        Assert.Equal("08:00", entry.StartTime);
        Assert.Null(entry.EndTime);
    }

    [Fact]
    public async Task SaveEntry_DropsTimesForOtherStatuses()
    {
        var id = await CreateEmployee("Urlop", "Bezczasu");

        var entry = await DictionaryEditSupport.Read<AttendanceEntryDto>(await Save(id, "2026-11-05", new { status = "Vacation", startTime = "08:00", endTime = "16:00" }));

        Assert.Null(entry.StartTime);
        Assert.Null(entry.EndTime);
        Assert.Null(entry.Hours);
    }

    [Fact]
    public async Task SaveEntry_ValidatesTimes()
    {
        var id = await CreateEmployee("Walidacja", "Czasu");

        await OrdersTestSupport.AssertValidationError(await Save(id, "2026-11-06", new { status = "Present", startTime = "8" }), "startTime");
        await OrdersTestSupport.AssertValidationError(await Save(id, "2026-11-06", new { status = "Present", endTime = "25:00" }), "endTime");
        var order = await Save(id, "2026-11-06", new { status = "Present", startTime = "16:00", endTime = "08:00" });
        await OrdersTestSupport.AssertValidationError(order, "endTime");
        Assert.Contains("późniejsza", await order.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task SaveEntry_ClearingTimesRemovesThem()
    {
        var id = await CreateEmployee("Czyszczenie", "Czasu");
        await Save(id, "2026-11-09", new { status = "Present", startTime = "08:00", endTime = "16:00" });

        var entry = await DictionaryEditSupport.Read<AttendanceEntryDto>(await Save(id, "2026-11-09", new { status = "Present", hours = 8, startTime = "", endTime = (string?)null }));

        Assert.Null(entry.StartTime);
        Assert.Null(entry.EndTime);
        Assert.Equal(8, entry.Hours);
    }

    [Fact]
    public async Task ClearEntry_RemovesTheDayAndIsIdempotent()
    {
        var id = await CreateEmployee("Iga", "Czysta");
        await Save(id, "2026-05-04", new { status = "Vacation" });

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/attendance/{id}/2026-05-04")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/attendance/{id}/2026-05-04")).StatusCode);

        Assert.Empty(Assert.Single((await Month("2026-05")).Employees, x => x.Id == id).Entries);
    }

    [Fact]
    public async Task SaveEntry_Validates()
    {
        var id = await CreateEmployee("Tomek", "Walidacja");

        await OrdersTestSupport.AssertValidationError(await Save(id, "2026-02-30", new { status = "Present" }), "date");
        await OrdersTestSupport.AssertValidationError(await Save(id, "jutro", new { status = "Present" }), "date");
        await OrdersTestSupport.AssertValidationError(await Save(id, "2026-02-03", new { hours = 8 }), "status");
        await OrdersTestSupport.AssertValidationError(await Save(id, "2026-02-03", new { status = "Present", hours = 25 }), "hours");
        await OrdersTestSupport.AssertValidationError(await Save(id, "2026-02-03", new { status = "Present", hours = -1 }), "hours");
        await OrdersTestSupport.AssertValidationError(await Save(id, "2026-02-03", new { status = "Present", notes = new string('x', 501) }), "notes");
        Assert.Equal(HttpStatusCode.NotFound, (await Save(99999, "2026-02-03", new { status = "Present" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync("/api/attendance/99999/2026-02-03")).StatusCode);
    }

    [Theory]
    [InlineData("")]
    [InlineData("2026-13")]
    [InlineData("2026-1")]
    [InlineData("abc")]
    public async Task Month_RejectsInvalidValue(string month) =>
        await OrdersTestSupport.AssertValidationError(await client.GetAsync($"/api/attendance?month={month}"), "month");

    [Fact]
    public async Task Month_ComputesSummaryOnlyForThatMonth()
    {
        var id = await CreateEmployee("Ala", "Podsumowanie");
        await Save(id, "2026-06-01", new { status = "Present", hours = 8 });
        await Save(id, "2026-06-02", new { status = "Present", hours = 10.5 });
        await Save(id, "2026-06-03", new { status = "Present" });
        await Save(id, "2026-06-04", new { status = "Vacation", hours = 8 });
        await Save(id, "2026-06-05", new { status = "SickLeave" });
        await Save(id, "2026-06-08", new { status = "Absent" });
        await Save(id, "2026-06-09", new { status = "Excused" });
        await Save(id, "2026-06-30", new { status = "Present", hours = 8 });
        await Save(id, "2026-05-31", new { status = "Present", hours = 8 });
        await Save(id, "2026-07-01", new { status = "Present", hours = 8 });

        var row = Assert.Single((await Month("2026-06")).Employees, x => x.Id == id);

        Assert.Equal(new AttendanceSummaryDto(4, 26.5m, 1, 1, 1), row.Summary);
        Assert.Equal(8, row.Entries.Count);
        Assert.Equal(AttendanceStatus.Excused, row.Entries.Single(x => x.Date.Day == 9).Status);
    }

    [Fact]
    public async Task Month_ListsInactiveEmployeesOnlyWhenTheyHaveEntries()
    {
        var withEntry = await CreateEmployee("Nieaktywny", "ZWpisem", isActive: false);
        var without = await CreateEmployee("Nieaktywny", "BezWpisu", isActive: false);
        await Save(withEntry, "2026-08-03", new { status = "Present", hours = 8 });

        var august = (await Month("2026-08")).Employees;
        var september = (await Month("2026-09")).Employees;

        Assert.Contains(august, x => x.Id == withEntry && !x.IsActive);
        Assert.DoesNotContain(august, x => x.Id == without);
        Assert.DoesNotContain(september, x => x.Id == withEntry);
    }

    [Fact]
    public async Task Month_OrdersEmployeesByDisplayOrderThenName()
    {
        var b = await CreateEmployee("Bartek", "Zzz", order: 900);
        var a = await CreateEmployee("Anna", "Zzz", order: 900);
        var first = await CreateEmployee("Pierwszy", "Zzz", order: 899);

        var ids = (await Month("2026-10")).Employees.Select(x => x.Id).ToList();

        Assert.True(ids.IndexOf(first) < ids.IndexOf(a));
        Assert.True(ids.IndexOf(a) < ids.IndexOf(b));
    }
}
