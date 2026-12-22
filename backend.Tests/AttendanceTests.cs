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
        await Save(id, "2026-03-02", new { status = "Present" });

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

        var created = await Save(id, "2026-04-10", new { status = "Present" });
        var updated = await Save(id, "2026-04-10", new { status = "Present", notes = " nadgodziny ", startTime = "07:00", endTime = "17:00" });

        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var entry = await DictionaryEditSupport.Read<AttendanceEntryDto>(updated);
        Assert.Equal(new AttendanceEntryDto(new DateOnly(2026, 4, 10), AttendanceStatus.Present, 10, "nadgodziny", "07:00", "17:00"), entry);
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
    public async Task SaveEntry_IgnoresManualHoursAndAlwaysComputesThemFromTimes()
    {
        var id = await CreateEmployee("Nadgodziny", "Reczne");

        var entry = await DictionaryEditSupport.Read<AttendanceEntryDto>(await Save(id, "2026-11-03", new { status = "Present", hours = 10, startTime = "06:00", endTime = "15:00" }));

        Assert.Equal(9, entry.Hours);
        Assert.Equal("06:00", entry.StartTime);
    }

    [Fact]
    public async Task SaveEntry_UsesTheDefaultWorkdayWhenTimesAreMissing()
    {
        var id = await CreateEmployee("Domyslne", "Godziny");

        var none = await DictionaryEditSupport.Read<AttendanceEntryDto>(await Save(id, "2026-11-04", new { status = "Present" }));
        var onlyStart = await DictionaryEditSupport.Read<AttendanceEntryDto>(await Save(id, "2026-11-05", new { status = "Present", startTime = "08:00" }));
        var onlyEnd = await DictionaryEditSupport.Read<AttendanceEntryDto>(await Save(id, "2026-11-06", new { status = "Present", endTime = "12:30" }));

        Assert.Equal(("07:00", "15:00", 8m), (none.StartTime, none.EndTime, none.Hours));
        Assert.Equal(("08:00", "15:00", 7m), (onlyStart.StartTime, onlyStart.EndTime, onlyStart.Hours));
        Assert.Equal(("07:00", "12:30", 5.5m), (onlyEnd.StartTime, onlyEnd.EndTime, onlyEnd.Hours));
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
        await OrdersTestSupport.AssertValidationError(await Save(id, "2026-11-06", new { status = "Present", startTime = "16:00" }), "endTime");
        Assert.Equal(HttpStatusCode.OK, (await Save(id, "2026-11-06", new { status = "Vacation", startTime = "16:00", endTime = "08:00" })).StatusCode);
    }

    [Fact]
    public async Task SaveEntry_BlankTimesFallBackToTheDefaultWorkday()
    {
        var id = await CreateEmployee("Czyszczenie", "Czasu");
        await Save(id, "2026-11-09", new { status = "Present", startTime = "08:00", endTime = "16:00" });

        var entry = await DictionaryEditSupport.Read<AttendanceEntryDto>(await Save(id, "2026-11-09", new { status = "Present", startTime = "", endTime = (string?)null }));

        Assert.Equal(("07:00", "15:00", 8m), (entry.StartTime, entry.EndTime, entry.Hours));
    }

    [Fact]
    public async Task SaveEntry_SwitchingToAnAbsenceZeroesTimesAndHours()
    {
        var id = await CreateEmployee("Zmiana", "Statusu");
        await Save(id, "2026-11-10", new { status = "Present", startTime = "06:00", endTime = "16:00" });

        var entry = await DictionaryEditSupport.Read<AttendanceEntryDto>(await Save(id, "2026-11-10", new { status = "SickLeave" }));
        var row = Assert.Single((await Month("2026-11")).Employees, x => x.Id == id);

        Assert.Equal(AttendanceStatus.SickLeave, entry.Status);
        Assert.Null(entry.StartTime);
        Assert.Null(entry.EndTime);
        Assert.Null(entry.Hours);
        Assert.Equal(0, row.Summary.TotalHours);
    }

    [Fact]
    public async Task ClearEntry_HidesTheDayKeepsTheRowAndIsIdempotent()
    {
        var id = await CreateEmployee("Iga", "Czysta");
        await Save(id, "2026-05-04", new { status = "Vacation" });

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/attendance/{id}/2026-05-04")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"/api/attendance/{id}/2026-05-04")).StatusCode);

        Assert.Empty(Assert.Single((await Month("2026-05")).Employees, x => x.Id == id).Entries);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var removed = await db.AttendanceEntries.SingleAsync(x => x.EmployeeId == id);
        Assert.NotNull(removed.RemovedAt);
        Assert.Equal(AttendanceStatus.Vacation, removed.Status);
    }

    [Fact]
    public async Task ClearedEntry_IsNotPaidAndSavingTheDayAgainAddsANewRow()
    {
        var id = await CreateEmployee("Ola", "Ponowna");
        (await client.PostAsJsonAsync($"/api/employees/{id}/rates", new { effectiveFrom = "2026-05-01", hourlyRate = 10 })).EnsureSuccessStatusCode();
        await Save(id, "2026-05-04", new { status = "Present" });
        (await client.DeleteAsync($"/api/attendance/{id}/2026-05-04")).EnsureSuccessStatusCode();

        var cleared = Assert.Single((await Month("2026-05")).Employees, x => x.Id == id);
        Assert.Equal(0m, cleared.Pay.Total);
        Assert.Equal(0, cleared.Summary.PresentDays);

        Assert.Equal(HttpStatusCode.OK, (await Save(id, "2026-05-04", new { status = "SickLeave" })).StatusCode);

        var saved = Assert.Single((await Month("2026-05")).Employees, x => x.Id == id);
        Assert.Equal(AttendanceStatus.SickLeave, Assert.Single(saved.Entries).Status);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var rows = await db.AttendanceEntries.Where(x => x.EmployeeId == id).OrderBy(x => x.Id).ToListAsync();
        Assert.Equal([AttendanceStatus.Present, AttendanceStatus.SickLeave], rows.Select(x => x.Status));
        Assert.Equal([true, false], rows.Select(x => x.RemovedAt is not null));
    }

    [Fact]
    public async Task InactiveEmployee_WithOnlyClearedEntriesIsNotListed()
    {
        var id = await CreateEmployee("Ula", "Nieaktywna", isActive: false);
        await Save(id, "2026-05-04", new { status = "Present" });
        (await client.DeleteAsync($"/api/attendance/{id}/2026-05-04")).EnsureSuccessStatusCode();

        Assert.DoesNotContain((await Month("2026-05")).Employees, x => x.Id == id);
    }

    [Fact]
    public async Task SaveEntry_Validates()
    {
        var id = await CreateEmployee("Tomek", "Walidacja");

        await OrdersTestSupport.AssertValidationError(await Save(id, "2026-02-30", new { status = "Present" }), "date");
        await OrdersTestSupport.AssertValidationError(await Save(id, "jutro", new { status = "Present" }), "date");
        await OrdersTestSupport.AssertValidationError(await Save(id, "2026-02-03", new { notes = "x" }), "status");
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
        await Save(id, "2026-06-01", new { status = "Present" });
        await Save(id, "2026-06-02", new { status = "Present", startTime = "06:00", endTime = "16:30" });
        await Save(id, "2026-06-03", new { status = "Present" });
        await Save(id, "2026-06-10", new { status = "Vacation" });
        await Save(id, "2026-06-05", new { status = "SickLeave" });
        await Save(id, "2026-06-08", new { status = "Absent" });
        await Save(id, "2026-06-09", new { status = "Excused" });
        await Save(id, "2026-06-30", new { status = "Present" });
        await Save(id, "2026-05-31", new { status = "Present" });
        await Save(id, "2026-07-01", new { status = "Present" });

        var row = Assert.Single((await Month("2026-06")).Employees, x => x.Id == id);

        Assert.Equal(new AttendanceSummaryDto(4, 34.5m, 1, 1, 1), row.Summary);
        Assert.Equal(8, row.Entries.Count);
        Assert.Equal(AttendanceStatus.Excused, row.Entries.Single(x => x.Date.Day == 9).Status);
    }

    [Fact]
    public async Task Month_ListsInactiveEmployeesOnlyWhenTheyHaveEntries()
    {
        var withEntry = await CreateEmployee("Nieaktywny", "ZWpisem", isActive: false);
        var without = await CreateEmployee("Nieaktywny", "BezWpisu", isActive: false);
        await Save(withEntry, "2026-08-03", new { status = "Present" });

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

    [Fact]
    public async Task Employees_ReorderSetsDisplayOrderFromTheGivenIds()
    {
        var a = await CreateEmployee("Aaa", "Reorder");
        var b = await CreateEmployee("Bbb", "Reorder");
        var c = await CreateEmployee("Ccc", "Reorder");

        var response = await client.PutAsJsonAsync("/api/employees/order", new { ids = new[] { c, a, b } });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var listed = (await client.GetFromJsonAsync<List<EmployeeDto>>("/api/employees", OrdersTestSupport.Json))!.Select(x => x.Id).ToList();
        Assert.True(listed.IndexOf(c) < listed.IndexOf(a));
        Assert.True(listed.IndexOf(a) < listed.IndexOf(b));
        var month = (await Month("2026-10")).Employees.Select(x => x.Id).ToList();
        Assert.True(month.IndexOf(c) < month.IndexOf(a));
        Assert.True(month.IndexOf(a) < month.IndexOf(b));
    }

    [Fact]
    public async Task Employees_ReorderValidatesIds()
    {
        var a = await CreateEmployee("Ddd", "Reorder");

        await OrdersTestSupport.AssertValidationError(await client.PutAsJsonAsync("/api/employees/order", new { ids = Array.Empty<int>() }), "ids");
        await OrdersTestSupport.AssertValidationError(await client.PutAsJsonAsync("/api/employees/order", new { ids = new[] { a, a } }), "ids");
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync("/api/employees/order", new { ids = new[] { a, 99999 } })).StatusCode);
    }

    [Theory]
    [InlineData("2026-05-02")]
    [InlineData("2026-05-10")]
    [InlineData("2026-11-11")]
    [InlineData("2026-12-24")]
    [InlineData("2026-04-06")]
    [InlineData("2026-06-04")]
    public async Task SaveEntry_OnADayOffAcceptsOnlyWorkHoursOrSickLeave(string date)
    {
        var id = await CreateEmployee("Dzien", "Wolny");

        foreach (var status in new[] { "Vacation", "Absent", "Excused" })
        {
            await OrdersTestSupport.AssertValidationError(await Save(id, date, new { status }), "status");
        }

        var sick = await DictionaryEditSupport.Read<AttendanceEntryDto>(await Save(id, date, new { status = "SickLeave" }));
        Assert.Equal((AttendanceStatus.SickLeave, null), (sick.Status, sick.Hours));

        var entry = await DictionaryEditSupport.Read<AttendanceEntryDto>(await Save(id, date, new { status = "Present", startTime = "08:00", endTime = "14:00" }));

        Assert.Equal((AttendanceStatus.Present, 6m), (entry.Status, entry.Hours));
        var row = Assert.Single((await Month(date[..7])).Employees, x => x.Id == id);
        Assert.Equal(new AttendanceSummaryDto(1, 6m, 0, 0, 0), row.Summary);
        Assert.Equal(6m, row.Pay.WorkHours);
    }

    [Fact]
    public async Task Month_HidesStoredAbsencesButShowsSickLeaveOnDaysOff()
    {
        var active = await CreateEmployee("Stare", "Wpisy");
        var inactive = await CreateEmployee("Stare", "Nieaktywne", isActive: false);
        (await client.PostAsJsonAsync($"/api/employees/{active}/rates", new { effectiveFrom = "2027-05-01", hourlyRate = 10 })).EnsureSuccessStatusCode();
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.AttendanceEntries.AddRange(
                new AttendanceEntry { EmployeeId = active, Date = new DateOnly(2027, 5, 1), Status = AttendanceStatus.SickLeave },
                new AttendanceEntry { EmployeeId = active, Date = new DateOnly(2027, 5, 3), Status = AttendanceStatus.Vacation },
                new AttendanceEntry { EmployeeId = active, Date = new DateOnly(2027, 5, 4), Status = AttendanceStatus.SickLeave },
                new AttendanceEntry { EmployeeId = active, Date = new DateOnly(2027, 5, 5), Status = AttendanceStatus.Vacation },
                new AttendanceEntry { EmployeeId = active, Date = new DateOnly(2027, 5, 8), Status = AttendanceStatus.Absent },
                new AttendanceEntry { EmployeeId = active, Date = new DateOnly(2027, 5, 9), Status = AttendanceStatus.Excused },
                new AttendanceEntry { EmployeeId = inactive, Date = new DateOnly(2027, 5, 2), Status = AttendanceStatus.SickLeave });
            await db.SaveChangesAsync();
        }

        var month = (await Month("2027-05")).Employees;

        var row = Assert.Single(month, x => x.Id == active);
        Assert.Equal([new DateOnly(2027, 5, 1), new DateOnly(2027, 5, 4), new DateOnly(2027, 5, 5)], row.Entries.Select(x => x.Date));
        Assert.Equal(new AttendanceSummaryDto(0, 0, 1, 2, 0), row.Summary);
        Assert.Equal((2, 89.60m, 1, 8m, 80m, 169.60m), (row.Pay.SickLeaveDays, row.Pay.SickLeavePay, row.Pay.VacationDays, row.Pay.VacationHours, row.Pay.VacationPay, row.Pay.Total));
        Assert.Equal(1, Assert.Single(month, x => x.Id == inactive).Summary.SickLeaveDays);
        using var check = factory.Services.CreateScope();
        var stored = await check.ServiceProvider.GetRequiredService<AppDbContext>().AttendanceEntries
            .Where(x => x.EmployeeId == active || x.EmployeeId == inactive).ToListAsync();
        Assert.Equal(7, stored.Count);
        Assert.All(stored, x => Assert.Null(x.RemovedAt));
    }
}
