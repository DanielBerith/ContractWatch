using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using ContractWatch.Application.Common;
using ContractWatch.Application.Contracts;
using ContractWatch.Application.Counterparties;
using ContractWatch.Application.Lifecycle;
using ContractWatch.Domain.Contracts;
using ContractWatch.Domain.Contracts.Events;

namespace ContractWatch.IntegrationTests;

public class ContractLifecycleApiTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static DateTimeOffset Utc(int year, int month, int day, int hour = 9) => new(year, month, day, hour, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Auto_renewing_contract_goes_through_activation_notice_window_and_renewal()
    {
        await using var factory = new ContractWatchApiFactory(Utc(2026, 1, 10));
        using var client = factory.CreateClient();

        var counterparty = await CreateCounterpartyAsync(client, "Test Supplier A");

        // Term ends 2026-02-28 with 30 days notice -> notice deadline 2026-01-29, 19 days from "today".
        var createResponse = await client.PostAsJsonAsync("/api/contracts", NewContract(counterparty.Id, new DateOnly(2026, 2, 28), autoRenew: true, renewalMonths: 12, noticeDays: 30), Json, Ct);
        var draft = await ReadAsync<ContractDto>(createResponse, HttpStatusCode.Created);
        Assert.Equal($"/api/contracts/{draft.Id}", createResponse.Headers.Location?.OriginalString);
        Assert.Equal(ContractStatus.Draft, draft.Status);
        Assert.Equal(new DateOnly(2026, 1, 29), draft.NoticeDeadline);
        Assert.DoesNotContain((await GetUpcomingAsync(client, 30)).Items, d => d.ContractId == draft.Id);

        var active = await ReadAsync<ContractDto>(await client.PostAsync($"/api/contracts/{draft.Id}/activate", null, Ct), HttpStatusCode.OK);
        Assert.Equal(ContractStatus.Active, active.Status);
        Assert.Equal(new DateOnly(2026, 1, 10), active.ActivatedOn);
        Assert.Equal(19, active.DaysUntilNoticeDeadline);

        var upcoming = Assert.Single((await GetUpcomingAsync(client, 30)).Items, d => d.ContractId == draft.Id);
        Assert.Equal(19, upcoming.DaysUntilDeadline);
        Assert.Equal("Test Supplier A", upcoming.CounterpartyName);
        Assert.DoesNotContain((await GetUpcomingAsync(client, 18)).Items, d => d.ContractId == draft.Id);

        // Daily job today: the deadline is within the 30-day lead time, so the notice window opens once.
        var firstRun = await factory.RunLifecycleJobAsync(Ct);
        Assert.Equal(new LifecycleRunResult(new DateOnly(2026, 1, 10), 0, 0, 1, 0), firstRun);
        var secondRun = await factory.RunLifecycleJobAsync(Ct);
        Assert.Equal(0, secondRun.NoticeWindowsEntered);
        Assert.Single(factory.Events.All.OfType<ContractEnteredNoticeWindow>(), e => e.ContractId == draft.Id);

        // Nobody gave notice. The day after the end date, the job renews the contract.
        factory.Clock.SetUtcNow(Utc(2026, 3, 1, hour: 0));
        var renewalRun = await factory.RunLifecycleJobAsync(Ct);
        Assert.Equal(1, renewalRun.Renewed);

        var renewed = await ReadAsync<ContractDto>(await client.GetAsync($"/api/contracts/{draft.Id}", Ct), HttpStatusCode.OK);
        Assert.Equal(ContractStatus.Active, renewed.Status);
        Assert.Equal(new DateOnly(2027, 2, 28), renewed.EndDate);
        Assert.Equal(new DateOnly(2027, 1, 29), renewed.NoticeDeadline);
        Assert.Equal(1, renewed.RenewalCount);
        var renewal = Assert.Single(renewed.Renewals);
        Assert.Equal(new RenewalHistoryDto(1, new DateOnly(2026, 2, 28), new DateOnly(2026, 3, 1), new DateOnly(2027, 2, 28), new DateOnly(2026, 3, 1)), renewal);
        Assert.Single(factory.Events.All.OfType<ContractRenewed>(), e => e.ContractId == draft.Id && e.NewEndDate == new DateOnly(2027, 2, 28));

        // Every change is in the audit log, with who made it and what changed.
        var audit = await ReadAsync<List<AuditEntryDto>>(await client.GetAsync($"/api/contracts/{draft.Id}/audit-log", Ct), HttpStatusCode.OK);
        Assert.Equal(new[] { "Created", "Activated", "NoticeWindowEntered", "Renewed" }, audit.Select(a => a.Action));
        Assert.Equal(new[] { "anonymous", "anonymous", "system", "system" }, audit.Select(a => a.Actor));
        Assert.Equal("Draft", audit[1].Changes["status"].Old?.GetString());
        Assert.Equal("Active", audit[1].Changes["status"].New?.GetString());
        Assert.Equal("2026-02-28", audit[3].Changes["endDate"].Old?.GetString());
        Assert.Equal("2027-02-28", audit[3].Changes["endDate"].New?.GetString());
    }

    [Fact]
    public async Task Notice_makes_the_contract_expire_and_invalid_transitions_are_rejected()
    {
        await using var factory = new ContractWatchApiFactory(Utc(2026, 1, 10));
        using var client = factory.CreateClient();

        var counterparty = await CreateCounterpartyAsync(client, "Test Supplier B");
        var contract = await ReadAsync<ContractDto>(
            await client.PostAsJsonAsync("/api/contracts", NewContract(counterparty.Id, new DateOnly(2026, 3, 31), autoRenew: true, renewalMonths: 12, noticeDays: 30), Json, Ct),
            HttpStatusCode.Created);
        var id = contract.Id;

        await AssertProblemAsync(await client.PostAsync($"/api/contracts/{id}/notice", null, Ct), HttpStatusCode.Conflict, "contract.invalid_transition");

        await ReadAsync<ContractDto>(await client.PostAsync($"/api/contracts/{id}/activate", null, Ct), HttpStatusCode.OK);
        await AssertProblemAsync(await client.PostAsync($"/api/contracts/{id}/activate", null, Ct), HttpStatusCode.Conflict, "contract.invalid_transition");

        var noticed = await ReadAsync<ContractDto>(
            await client.PostAsJsonAsync($"/api/contracts/{id}/notice", new GiveNoticeRequest(null, "Sent by registered mail."), Json, Ct),
            HttpStatusCode.OK);
        Assert.Equal(new DateOnly(2026, 1, 10), noticed.NoticeGivenOn);
        await AssertProblemAsync(await client.PostAsJsonAsync($"/api/contracts/{id}/notice", new GiveNoticeRequest(null, null), Json, Ct), (HttpStatusCode)422, "contract.notice_already_given");

        // A decision has been made, so the contract is no longer listed as needing one (unless asked).
        Assert.DoesNotContain((await GetUpcomingAsync(client, 90)).Items, d => d.ContractId == id);
        Assert.Contains((await GetUpcomingAsync(client, 90, includeNoticeGiven: true)).Items, d => d.ContractId == id);

        factory.Clock.SetUtcNow(Utc(2026, 4, 1, hour: 0));
        var run = await factory.RunLifecycleJobAsync(Ct);
        Assert.Equal(1, run.Expired);
        Assert.Equal(0, run.Renewed);
        Assert.Single(factory.Events.All.OfType<ContractExpired>(), e => e.ContractId == id && e.Reason == ExpiryReason.NoticeGiven);

        var expired = await ReadAsync<ContractDto>(await client.GetAsync($"/api/contracts/{id}", Ct), HttpStatusCode.OK);
        Assert.Equal(ContractStatus.Expired, expired.Status);
        Assert.Empty(expired.Renewals);

        await AssertProblemAsync(await client.PostAsJsonAsync($"/api/contracts/{id}/terminate", new TerminateContractRequest("Too late"), Json, Ct), HttpStatusCode.Conflict, "contract.invalid_transition");
        await AssertProblemAsync(await client.PostAsync($"/api/contracts/{id}/activate", null, Ct), HttpStatusCode.Conflict, "contract.invalid_transition");
        await AssertProblemAsync(await client.PutAsJsonAsync($"/api/contracts/{id}", NewContract(counterparty.Id, new DateOnly(2027, 3, 31), true, 12, 30), Json, Ct), HttpStatusCode.Conflict, "contract.invalid_transition");
    }

    [Fact]
    public async Task Invalid_requests_return_problem_details()
    {
        await using var factory = new ContractWatchApiFactory(Utc(2026, 1, 10));
        using var client = factory.CreateClient();

        var invalid = new ContractRequest(
            Title: " ",
            Reference: null,
            Description: null,
            CounterpartyId: null,
            Owner: new OwnerInput("Test Owner", "not-an-email"),
            StartDate: new DateOnly(2026, 5, 1),
            EndDate: new DateOnly(2026, 4, 30),
            Value: new MoneyInput(-1m, "EURO"),
            RenewalTerms: new RenewalTermsInput(true, null, 30));
        var errors = await AssertValidationProblemAsync(await client.PostAsJsonAsync("/api/contracts", invalid, Json, Ct));
        Assert.Equivalent(
            new[] { "title", "counterpartyId", "owner.email", "endDate", "value.amount", "value.currency", "renewalTerms.renewalLengthMonths" },
            errors.EnumerateObject().Select(p => p.Name).ToArray());

        var unknownCounterparty = NewContract(Guid.NewGuid(), new DateOnly(2026, 12, 31), false, null, 30);
        errors = await AssertValidationProblemAsync(await client.PostAsJsonAsync("/api/contracts", unknownCounterparty, Json, Ct));
        Assert.True(errors.TryGetProperty("counterpartyId", out _));

        errors = await AssertValidationProblemAsync(await client.GetAsync("/api/contracts?status=bogus&pageSize=500", Ct));
        Assert.True(errors.TryGetProperty("status", out _));
        Assert.True(errors.TryGetProperty("pageSize", out _));

        await ReadAsync<PagedResult<ContractSummaryDto>>(await client.GetAsync("/api/contracts?status=active&sortBy=noticedeadline", Ct), HttpStatusCode.OK);

        await AssertProblemAsync(await client.GetAsync($"/api/contracts/{Guid.NewGuid()}", Ct), HttpStatusCode.NotFound, "not_found");

        await CreateCounterpartyAsync(client, "Test Supplier C");
        await AssertProblemAsync(await client.PostAsJsonAsync("/api/counterparties", new CounterpartyRequest(" test SUPPLIER c ", null, null), Json, Ct), HttpStatusCode.Conflict, "counterparty.duplicate_name");
    }

    private static ContractRequest NewContract(Guid counterpartyId, DateOnly endDate, bool autoRenew, int? renewalMonths, int noticeDays) => new(
        Title: "Managed hosting",
        Reference: "REF-1",
        Description: null,
        CounterpartyId: counterpartyId,
        Owner: new OwnerInput("Test Owner", "test.owner@example.com"),
        StartDate: endDate.AddMonths(-12).AddDays(1),
        EndDate: endDate,
        Value: new MoneyInput(12_000m, "EUR"),
        RenewalTerms: new RenewalTermsInput(autoRenew, renewalMonths, noticeDays));

    private static async Task<CounterpartyDto> CreateCounterpartyAsync(HttpClient client, string name) =>
        await ReadAsync<CounterpartyDto>(
            await client.PostAsJsonAsync("/api/counterparties", new CounterpartyRequest(name, null, "contracts@example.com"), Json, Ct),
            HttpStatusCode.Created);

    private static async Task<PagedResult<UpcomingNoticeDeadlineDto>> GetUpcomingAsync(HttpClient client, int withinDays, bool includeNoticeGiven = false) =>
        await ReadAsync<PagedResult<UpcomingNoticeDeadlineDto>>(
            await client.GetAsync($"/api/contracts/upcoming-notice-deadlines?withinDays={withinDays}&includeNoticeGiven={includeNoticeGiven}", Ct),
            HttpStatusCode.OK);

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response, HttpStatusCode expectedStatus)
    {
        var body = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(response.StatusCode == expectedStatus, $"Expected {(int)expectedStatus} but got {(int)response.StatusCode}: {body}");
        return JsonSerializer.Deserialize<T>(body, Json)!;
    }

    private static async Task AssertProblemAsync(HttpResponseMessage response, HttpStatusCode expectedStatus, string expectedCode)
    {
        using var problem = JsonDocument.Parse(await ReadBodyAsync(response, expectedStatus));
        Assert.Equal(expectedCode, problem.RootElement.GetProperty("code").GetString());
    }

    private static async Task<JsonElement> AssertValidationProblemAsync(HttpResponseMessage response)
    {
        using var problem = JsonDocument.Parse(await ReadBodyAsync(response, HttpStatusCode.BadRequest));
        return problem.RootElement.GetProperty("errors").Clone();
    }

    private static async Task<string> ReadBodyAsync(HttpResponseMessage response, HttpStatusCode expectedStatus)
    {
        var body = await response.Content.ReadAsStringAsync(Ct);
        Assert.True(response.StatusCode == expectedStatus, $"Expected {(int)expectedStatus} but got {(int)response.StatusCode}: {body}");
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        return body;
    }
}
