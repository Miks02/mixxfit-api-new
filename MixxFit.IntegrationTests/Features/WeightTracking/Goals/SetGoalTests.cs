using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MixxFit.Api.Domain.Entities.ValueObjects.Weights;
using MixxFit.Api.Domain.Entities.WeightEntries;
using MixxFit.Api.Domain.Entities.WeightGoals;
using MixxFit.Api.Features.WeightTracking.Goals.SetGoal;
using MixxFit.Api.Infrastructure.Persistence;
using MixxFit.IntegrationTests.Common;
using MixxFit.IntegrationTests.Features.Authentication;

namespace MixxFit.IntegrationTests.Features.WeightTracking.Goals;

public class SetGoalTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>, IAsyncLifetime
{
    private const string Url = "/weight-tracking/goals";

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    private SetGoalRequest CreateRequest(GoalType type = GoalType.Lose, decimal target = 75, decimal start = 80) => new()
    {
        Id = Guid.NewGuid(),
        StartingWeight = new() { Id = Guid.NewGuid(), Weight = start },
        TargetWeight = target,
        GoalType = type,
        GoalSetAt = factory.Time.GetUtcNow().ToOffset(TimeSpan.FromHours(1))
    };

    private static async Task<EndpointResponse<SetGoalResponse>> SetGoalAsync(HttpClient client, SetGoalRequest request)
        => await (await client.PostAsJsonAsync(Url, request, HttpResponseExtensions.JsonOptions,
            TestContext.Current.CancellationToken)).ToEndpointResponse<SetGoalResponse>();

    [Fact]
    public async Task SetGoal_WithoutAccessToken_ShouldReturnUnauthorized()
    {
        using var client = factory.CreateHttpsClient();

        var result = await SetGoalAsync(client, CreateRequest());

        result.Response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData(GoalType.Lose, 75)]
    [InlineData(GoalType.Gain, 85)]
    [InlineData(GoalType.Maintain, 78)]
    [InlineData(GoalType.Maintain, 80)]
    [InlineData(GoalType.Maintain, 82)]
    public async Task SetGoal_WithNoMeasurements_ShouldCreateGoalAndStartingWeight(GoalType type, int target)
    {
        var (client, _) = await factory.CreateAdminMobileClientAsync();
        var admin = await factory.GetUserAsync(TestConstants.AdminEmail);
        var request = CreateRequest(type, target);

        var result = await SetGoalAsync(client, request);

        result.Response.StatusCode.Should().Be(HttpStatusCode.Created);
        result.Response.Headers.Location!.ToString().Should().Be($"{Url}/{request.Id}");
        result.Data.Should().BeEquivalentTo(new SetGoalResponse
        {
            Id = request.Id,
            GoalType = type,
            StartingWeight = 80,
            TargetWeight = target,
            GoalSetAt = request.GoalSetAt.UtcDateTime
        });
        result.Data!.GoalSetAt.Kind.Should().Be(DateTimeKind.Utc);

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var entry = await db.WeightEntries.SingleAsync(TestContext.Current.CancellationToken);
        entry.Id.Should().Be(request.StartingWeight.Id);
        entry.FitnessProfileId.Should().Be(admin.Id);
        entry.Weight.Value.Should().Be(80);
        entry.MeasuredAt.Should().Be(request.GoalSetAt.UtcDateTime);

        var goal = await db.WeightGoals.SingleAsync(TestContext.Current.CancellationToken);
        goal.Id.Should().Be(request.Id);
        goal.FitnessProfileId.Should().Be(admin.Id);
        goal.GoalType.Should().Be(type);
        goal.StartingWeight.Value.Should().Be(80);
        goal.TargetWeight.Value.Should().Be(target);
        goal.GoalSetAt.Should().Be(request.GoalSetAt.UtcDateTime);
        goal.GoalStatus.Should().Be(GoalStatus.InProgress);
        goal.DeactivatedAt.Should().BeNull();
        goal.GoalReachedAt.Should().BeNull();
    }

    [Fact]
    public async Task SetGoal_WithExistingGoals_ShouldUseLatestUserMeasurementAndDeactivateOnlyOwnActiveGoal()
    {
        var (client, _) = await factory.CreateAdminWebClientAsync();
        var admin = await factory.GetUserAsync(TestConstants.AdminEmail);
        var first = CreateRequest() with { GoalSetAt = factory.Time.GetUtcNow().AddDays(-3) };
        (await SetGoalAsync(client, first)).Response.EnsureSuccessStatusCode();

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var now = factory.Time.GetUtcNow().UtcDateTime;
            if (Weight.FromKilograms(77) is not Weight weight ||
                WeightEntry.Create(Guid.NewGuid(), admin.Id, weight, null, now.AddDays(-2), now) is not WeightEntry entry)
                throw new InvalidOperationException();

            db.WeightEntries.Add(entry);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
        }

        await factory.CreateClientUserAsync();
        var (otherClient, _) = await factory.CreateMobileClientAsync(TestConstants.ClientEmail, TestConstants.ClientPassword);
        var other = CreateRequest(start: 90) with { GoalSetAt = factory.Time.GetUtcNow().AddDays(-1) };
        (await SetGoalAsync(otherClient, other)).Response.EnsureSuccessStatusCode();
        var next = CreateRequest(start: 70);

        var result = await SetGoalAsync(client, next);

        result.Response.StatusCode.Should().Be(HttpStatusCode.Created);
        result.Data!.StartingWeight.Should().Be(77);

        await using var readScope = factory.Services.CreateAsyncScope();
        var context = readScope.ServiceProvider.GetRequiredService<AppDbContext>();
        var goals = await context.WeightGoals.ToDictionaryAsync(g => g.Id, TestContext.Current.CancellationToken);
        goals.Should().HaveCount(3);
        goals[first.Id].GoalStatus.Should().Be(GoalStatus.Inactive);
        goals[first.Id].DeactivatedAt.Should().Be(next.GoalSetAt.UtcDateTime);
        goals[next.Id].GoalStatus.Should().Be(GoalStatus.InProgress);
        goals[next.Id].StartingWeight.Value.Should().Be(77);
        goals[other.Id].GoalStatus.Should().Be(GoalStatus.InProgress);
        goals[other.Id].DeactivatedAt.Should().BeNull();
        goals[other.Id].StartingWeight.Value.Should().Be(90);
        (await context.WeightEntries.CountAsync(TestContext.Current.CancellationToken)).Should().Be(3);
    }

    [Theory]
    [InlineData(GoalType.Lose, 80, 81, "WeightGoal.InvalidGoalType")]
    [InlineData(GoalType.Gain, 80, 79, "WeightGoal.InvalidGoalType")]
    [InlineData(GoalType.Lose, 80, 80, "WeightGoal.EqualWeights")]
    [InlineData(GoalType.Gain, 80, 80, "WeightGoal.EqualWeights")]
    [InlineData(GoalType.Gain, 80, 80.0004, "WeightGoal.EqualWeights")]
    [InlineData(GoalType.Lose, 80, 79.9996, "WeightGoal.EqualWeights")]
    [InlineData(GoalType.Maintain, 80, 77.999, "WeightGoal.MaintainTargetOutOfRange")]
    [InlineData(GoalType.Maintain, 80, 82.001, "WeightGoal.MaintainTargetOutOfRange")]
    [InlineData(GoalType.Gain, 19, 75, "Weight.MinBodyWeightExceeded")]
    [InlineData(GoalType.Lose, 501, 75, "Weight.MaxBodyWeightExceeded")]
    public async Task SetGoal_WithInvalidWeights_ShouldReturnErrorWithoutSaving(
        GoalType type, int start, double target, string errorCode)
    {
        var (client, _) = await factory.CreateAdminMobileClientAsync();

        var result = await SetGoalAsync(client, CreateRequest(type, (decimal)target, start));

        result.Response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        result.ProblemDetails.ErrorCode().Should().Be(errorCode);
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        (await db.WeightEntries.AnyAsync(TestContext.Current.CancellationToken)).Should().BeFalse();
        (await db.WeightGoals.AnyAsync(TestContext.Current.CancellationToken)).Should().BeFalse();
    }

    /// <summary>
    /// Columns keep 3 decimals. Without rounding in <see cref="Weight"/>, a Gain from 80 to 80.0004 passed the domain
    /// check, became 80.000 vs 80.000 in Postgres and failed the check constraint with a 500.
    /// </summary>
    [Theory]
    [InlineData(GoalType.Gain, "79.9996", "80.0005", "80", "80.001")]
    [InlineData(GoalType.Lose, "80.0004", "79.9994", "80", "79.999")]
    [InlineData(GoalType.Maintain, "80", "82.0004", "80", "82")]
    [InlineData(GoalType.Maintain, "80", "77.9995", "80", "78")]
    public async Task SetGoal_WithMoreThanThreeDecimals_ShouldStoreRoundedWeights(
        GoalType type, string start, string target, string roundedStart, string roundedTarget)
    {
        // Strings, because a double literal such as 80.0005 is not exact and would round the other way.
        var expectedStart = decimal.Parse(roundedStart, CultureInfo.InvariantCulture);
        var expectedTarget = decimal.Parse(roundedTarget, CultureInfo.InvariantCulture);
        var (client, _) = await factory.CreateAdminMobileClientAsync();
        var request = CreateRequest(type, decimal.Parse(target, CultureInfo.InvariantCulture),
            decimal.Parse(start, CultureInfo.InvariantCulture));

        var result = await SetGoalAsync(client, request);

        result.Response.StatusCode.Should().Be(HttpStatusCode.Created);
        result.Data!.StartingWeight.Should().Be(expectedStart);
        result.Data.TargetWeight.Should().Be(expectedTarget);

        var (goals, entries) = await ReadStateAsync();
        var goal = goals.Should().ContainSingle().Subject;
        goal.StartingWeight.Value.Should().Be(expectedStart);
        goal.TargetWeight.Value.Should().Be(expectedTarget);
        entries.Should().ContainSingle().Which.Weight.Value.Should().Be(expectedStart);
    }

    [Fact]
    public async Task SetGoal_WithInvalidReplacement_ShouldKeepExistingGoalActive()
    {
        var (client, _) = await factory.CreateAdminMobileClientAsync();
        var first = CreateRequest();
        (await SetGoalAsync(client, first)).Response.EnsureSuccessStatusCode();

        var result = await SetGoalAsync(client, CreateRequest(target: 85, start: 90));

        result.Response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        result.ProblemDetails.ErrorCode().Should().Be("WeightGoal.InvalidGoalType");
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var goal = await db.WeightGoals.SingleAsync(TestContext.Current.CancellationToken);
        goal.Id.Should().Be(first.Id);
        goal.GoalStatus.Should().Be(GoalStatus.InProgress);
        goal.DeactivatedAt.Should().BeNull();
    }

    [Fact]
    public async Task SetGoal_WithEmptyFields_ShouldReturnValidationErrors()
    {
        var (client, _) = await factory.CreateAdminMobileClientAsync();
        var request = new SetGoalRequest { StartingWeight = new(), GoalType = (GoalType)99 };

        var result = await SetGoalAsync(client, request);

        result.Response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await result.Response.ReadValidationProblemAsync();
        problem.Errors.Keys.Should().BeEquivalentTo(
            "Id", "StartingWeight.Id", "StartingWeight.Weight", "TargetWeight", "GoalType", "GoalSetAt");
    }

    [Fact]
    public async Task SetGoal_WithNegativeWeightsAndFutureDate_ShouldReturnValidationErrors()
    {
        var (client, _) = await factory.CreateAdminMobileClientAsync();
        var request = CreateRequest(start: -1, target: -2) with { GoalSetAt = factory.Time.GetUtcNow().AddSeconds(1) };

        var result = await SetGoalAsync(client, request);

        result.Response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await result.Response.ReadValidationProblemAsync();
        problem.Errors.Keys.Should().BeEquivalentTo("StartingWeight.Weight", "TargetWeight", "GoalSetAt");
    }

    private const string ConcurrencyErrorCode = "WeightGoal.ConcurrencyError";

    private async Task<(List<WeightGoal> Goals, List<WeightEntry> Entries)> ReadStateAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ct = TestContext.Current.CancellationToken;

        var goals = await db.WeightGoals.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct);
        var entries = await db.WeightEntries.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct);

        return (goals, entries);
    }

    /// <summary>Sends the requests in parallel and holds their saves until all of them have read the same state.</summary>
    private async Task<EndpointResponse<SetGoalResponse>[]> RaceAsync(params (HttpClient Client, SetGoalRequest Request)[] calls)
    {
        factory.SaveBarrier.ArmFor<WeightGoal>(calls.Length);

        return await Task.WhenAll(calls.Select(c => SetGoalAsync(c.Client, c.Request)));
    }

    [Fact]
    public async Task SetGoal_SameRequestTwice_ShouldReturnStoredGoalWithoutWriting()
    {
        var (client, _) = await factory.CreateAdminMobileClientAsync();
        var request = CreateRequest();
        var first = await SetGoalAsync(client, request);
        first.Response.StatusCode.Should().Be(HttpStatusCode.Created);
        var (goalsBefore, _) = await ReadStateAsync();
        factory.Time.Advance(TimeSpan.FromMinutes(5));

        var retry = await SetGoalAsync(client, request);

        retry.Response.StatusCode.Should().Be(HttpStatusCode.Created);
        retry.Response.Headers.Location.Should().Be(first.Response.Headers.Location);
        retry.Data.Should().BeEquivalentTo(first.Data);

        var (goals, entries) = await ReadStateAsync();
        var goal = goals.Should().ContainSingle().Subject;
        goal.Version.Should().Be(goalsBefore.Single().Version);
        goal.UpdatedAt.Should().BeNull();
        entries.Should().ContainSingle().Which.Id.Should().Be(request.StartingWeight.Id);
    }

    [Fact]
    public async Task SetGoal_ReplayAfterGoalWasReplaced_ShouldReturnInactiveGoalWithoutReactivatingIt()
    {
        var (client, _) = await factory.CreateAdminMobileClientAsync();
        var first = CreateRequest() with { GoalSetAt = factory.Time.GetUtcNow().AddMinutes(-10) };
        (await SetGoalAsync(client, first)).Response.EnsureSuccessStatusCode();
        var second = CreateRequest(target: 70);
        (await SetGoalAsync(client, second)).Response.EnsureSuccessStatusCode();

        var replay = await SetGoalAsync(client, first);

        replay.Response.StatusCode.Should().Be(HttpStatusCode.Created);
        replay.Response.Headers.Location!.ToString().Should().Be($"{Url}/{first.Id}");
        replay.Data.Should().BeEquivalentTo(new SetGoalResponse
        {
            Id = first.Id,
            GoalType = GoalType.Lose,
            StartingWeight = 80,
            TargetWeight = 75,
            GoalSetAt = first.GoalSetAt.UtcDateTime,
            GoalStatus = GoalStatus.Inactive
        });

        var (goals, entries) = await ReadStateAsync();
        goals.Should().HaveCount(2);
        var replaced = goals.Single(g => g.Id == first.Id);
        replaced.GoalStatus.Should().Be(GoalStatus.Inactive);
        replaced.DeactivatedAt.Should().Be(second.GoalSetAt.UtcDateTime);
        goals.Single(g => g.Id == second.Id).GoalStatus.Should().Be(GoalStatus.InProgress);
        entries.Should().ContainSingle().Which.Id.Should().Be(first.StartingWeight.Id);
    }

    [Fact]
    public async Task SetGoal_SameIdWithChangedData_ShouldReturnStoredGoalAndChangeNothing()
    {
        var (client, _) = await factory.CreateAdminMobileClientAsync();
        var original = CreateRequest();
        var created = await SetGoalAsync(client, original);
        created.Response.StatusCode.Should().Be(HttpStatusCode.Created);
        var (goalsBefore, _) = await ReadStateAsync();
        var changed = original with
        {
            TargetWeight = 95,
            GoalType = GoalType.Gain,
            StartingWeight = new() { Id = Guid.NewGuid(), Weight = 90 },
            GoalSetAt = original.GoalSetAt.AddMinutes(-30)
        };

        var result = await SetGoalAsync(client, changed);

        result.Response.StatusCode.Should().Be(HttpStatusCode.Created);
        result.Data.Should().BeEquivalentTo(created.Data);

        var (goals, entries) = await ReadStateAsync();
        goals.Should().ContainSingle().Which.Should().BeEquivalentTo(goalsBefore.Single(),
            o => o.Excluding(g => g.FitnessProfile));
        entries.Should().ContainSingle().Which.Id.Should().Be(original.StartingWeight.Id);
    }

    [Fact]
    public async Task SetGoal_WithIdOfAnotherUsersGoal_ShouldReturnConflictWithoutLeakingOrChangingGoals()
    {
        var (adminClient, _) = await factory.CreateAdminMobileClientAsync();
        var adminGoal = CreateRequest();
        (await SetGoalAsync(adminClient, adminGoal)).Response.EnsureSuccessStatusCode();

        var clientUser = await factory.CreateClientUserAsync();
        var (otherClient, _) = await factory.CreateMobileClientAsync(TestConstants.ClientEmail, TestConstants.ClientPassword);
        var ownGoal = CreateRequest(target: 85, start: 90);
        (await SetGoalAsync(otherClient, ownGoal)).Response.EnsureSuccessStatusCode();
        var (goalsBefore, entriesBefore) = await ReadStateAsync();

        var result = await SetGoalAsync(otherClient, CreateRequest(target: 80, start: 90) with { Id = adminGoal.Id });

        result.Response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        result.ProblemDetails.ErrorCode().Should().Be(ConcurrencyErrorCode);
        var body = await result.Response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        body.Should().NotContain(adminGoal.Id.ToString());

        var (goals, entries) = await ReadStateAsync();
        goals.Should().BeEquivalentTo(goalsBefore, o => o.Excluding(g => g.FitnessProfile));
        var own = goals.Single(g => g.Id == ownGoal.Id);
        own.FitnessProfileId.Should().Be(clientUser.Id);
        own.GoalStatus.Should().Be(GoalStatus.InProgress);
        own.DeactivatedAt.Should().BeNull();
        entries.Should().BeEquivalentTo(entriesBefore, o => o.Excluding(e => e.FitnessProfile));
    }

    [Fact]
    public async Task SetGoal_WithIdOfDeletedGoal_ShouldReturnConflictWithoutRestoringIt()
    {
        var (client, _) = await factory.CreateAdminMobileClientAsync();
        var request = CreateRequest();
        (await SetGoalAsync(client, request)).Response.EnsureSuccessStatusCode();

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var now = factory.Time.GetUtcNow().UtcDateTime;
            await db.WeightGoals.Where(g => g.Id == request.Id).ExecuteUpdateAsync(s => s
                .SetProperty(g => g.IsDeleted, true)
                .SetProperty(g => g.DeletedAt, now), TestContext.Current.CancellationToken);
        }

        var replay = await SetGoalAsync(client, request);

        replay.Response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        replay.ProblemDetails.ErrorCode().Should().Be(ConcurrencyErrorCode);

        var (goals, entries) = await ReadStateAsync();
        var goal = goals.Should().ContainSingle().Subject;
        goal.IsDeleted.Should().BeTrue();
        entries.Should().ContainSingle().Which.Id.Should().Be(request.StartingWeight.Id);
    }

    [Fact]
    public async Task SetGoal_IdenticalRequestsInParallel_WithoutMeasurements_ShouldCreateOneGoalAndOneEntry()
    {
        var (first, _) = await factory.CreateAdminMobileClientAsync();
        var (second, _) = await factory.CreateAdminMobileClientAsync();
        var request = CreateRequest();

        var results = await RaceAsync((first, request), (second, request));

        results.Should().AllSatisfy(r =>
        {
            r.Response.StatusCode.Should().Be(HttpStatusCode.Created);
            r.Response.Headers.Location!.ToString().Should().Be($"{Url}/{request.Id}");
            r.Data!.Id.Should().Be(request.Id);
            r.Data.GoalStatus.Should().Be(GoalStatus.InProgress);
        });
        results[0].Data.Should().BeEquivalentTo(results[1].Data);

        var (goals, entries) = await ReadStateAsync();
        goals.Should().ContainSingle().Which.Id.Should().Be(request.Id);
        entries.Should().ContainSingle().Which.Id.Should().Be(request.StartingWeight.Id);
    }

    [Fact]
    public async Task SetGoal_IdenticalRequestsInParallel_WithActiveGoal_ShouldReplaceItOnce()
    {
        var (first, _) = await factory.CreateAdminMobileClientAsync();
        var (second, _) = await factory.CreateAdminWebClientAsync();
        var previous = CreateRequest() with { GoalSetAt = factory.Time.GetUtcNow().AddDays(-1) };
        (await SetGoalAsync(first, previous)).Response.EnsureSuccessStatusCode();
        var request = CreateRequest(target: 70);

        var results = await RaceAsync((first, request), (second, request));

        results.Should().AllSatisfy(r =>
        {
            r.Response.StatusCode.Should().Be(HttpStatusCode.Created);
            r.Data!.Id.Should().Be(request.Id);
            r.Data.GoalStatus.Should().Be(GoalStatus.InProgress);
        });

        var (goals, entries) = await ReadStateAsync();
        goals.Should().HaveCount(2);
        var replaced = goals.Single(g => g.Id == previous.Id);
        replaced.GoalStatus.Should().Be(GoalStatus.Inactive);
        replaced.DeactivatedAt.Should().Be(request.GoalSetAt.UtcDateTime);
        goals.Single(g => g.Id == request.Id).GoalStatus.Should().Be(GoalStatus.InProgress);
        entries.Should().ContainSingle().Which.Id.Should().Be(previous.StartingWeight.Id);
    }

    [Fact]
    public async Task SetGoal_DifferentGoalsInParallel_WithoutMeasurements_ShouldKeepWinnerAndReturnConflictToLoser()
    {
        var (mobile, _) = await factory.CreateAdminMobileClientAsync();
        var (web, _) = await factory.CreateAdminWebClientAsync();
        var a = CreateRequest();
        var b = CreateRequest(GoalType.Gain, target: 85);

        var results = await RaceAsync((mobile, a), (web, b));

        var winner = results.Should().ContainSingle(r => r.Response.StatusCode == HttpStatusCode.Created).Subject;
        var loser = results.Should().ContainSingle(r => r.Response.StatusCode == HttpStatusCode.Conflict).Subject;
        loser.ProblemDetails.ErrorCode().Should().Be(ConcurrencyErrorCode);
        var winnerRequest = winner.Data!.Id == a.Id ? a : b;

        var (goals, entries) = await ReadStateAsync();
        var goal = goals.Should().ContainSingle().Subject;
        goal.Id.Should().Be(winnerRequest.Id);
        goal.GoalStatus.Should().Be(GoalStatus.InProgress);
        entries.Should().ContainSingle().Which.Id.Should().Be(winnerRequest.StartingWeight.Id);
    }

    [Fact]
    public async Task SetGoal_DifferentGoalsInParallel_WithActiveGoal_ShouldLeaveExactlyOneActiveGoal()
    {
        var (mobile, _) = await factory.CreateAdminMobileClientAsync();
        var (web, _) = await factory.CreateAdminWebClientAsync();
        var previous = CreateRequest() with { GoalSetAt = factory.Time.GetUtcNow().AddDays(-1) };
        (await SetGoalAsync(mobile, previous)).Response.EnsureSuccessStatusCode();
        var a = CreateRequest(target: 70);
        var b = CreateRequest(GoalType.Gain, target: 85) with { GoalSetAt = factory.Time.GetUtcNow().AddMinutes(-1) };

        var results = await RaceAsync((mobile, a), (web, b));

        var winner = results.Should().ContainSingle(r => r.Response.StatusCode == HttpStatusCode.Created).Subject;
        var loser = results.Should().ContainSingle(r => r.Response.StatusCode == HttpStatusCode.Conflict).Subject;
        loser.ProblemDetails.ErrorCode().Should().Be(ConcurrencyErrorCode);
        var winnerRequest = winner.Data!.Id == a.Id ? a : b;
        var loserRequest = winnerRequest == a ? b : a;

        var (goals, entries) = await ReadStateAsync();
        goals.Should().HaveCount(2);
        goals.Should().NotContain(g => g.Id == loserRequest.Id);
        goals.Should().ContainSingle(g => g.GoalStatus == GoalStatus.InProgress).Which.Id.Should().Be(winnerRequest.Id);
        var replaced = goals.Single(g => g.Id == previous.Id);
        replaced.GoalStatus.Should().Be(GoalStatus.Inactive);
        replaced.DeactivatedAt.Should().Be(winnerRequest.GoalSetAt.UtcDateTime);
        entries.Should().ContainSingle().Which.Id.Should().Be(previous.StartingWeight.Id);
    }

    private const decimal ExistingWeight = 77;

    private async Task<WeightEntry> AddEntryAsync(string userId, decimal kilograms, DateTime measuredAt)
    {
        var now = factory.Time.GetUtcNow().UtcDateTime;
        if (Weight.FromKilograms(kilograms) is not Weight weight ||
            WeightEntry.Create(Guid.NewGuid(), userId, weight, null, measuredAt, now) is not WeightEntry entry)
            throw new InvalidOperationException("Invalid test weight entry.");

        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.WeightEntries.Add(entry);
        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        return entry;
    }

    /// <summary>
    /// The latest measurement in (GoalSetAt - 7 days, GoalSetAt] is the starting weight; otherwise the weight from the
    /// request is stored as a new measurement at GoalSetAt. Postgres keeps microseconds, so one microsecond is the step.
    /// </summary>
    [Theory]
    [InlineData(0, 0, true)]
    [InlineData(6, 0, true)]
    [InlineData(7, 1, true)]
    [InlineData(7, 0, false)]
    [InlineData(8, 0, false)]
    public async Task SetGoal_WithMeasurementBeforeGoal_ShouldUseItOnlyWithinMaxAge(
        int daysBeforeGoal, int microsecondsAdjustment, bool usesExisting)
    {
        var (client, _) = await factory.CreateAdminMobileClientAsync();
        var admin = await factory.GetUserAsync(TestConstants.AdminEmail);
        var request = CreateRequest(target: 70, start: 80);
        var measuredAt = request.GoalSetAt.UtcDateTime
            .AddDays(-daysBeforeGoal)
            .AddMicroseconds(microsecondsAdjustment);
        var existing = await AddEntryAsync(admin.Id, ExistingWeight, measuredAt);

        var result = await SetGoalAsync(client, request);

        result.Response.StatusCode.Should().Be(HttpStatusCode.Created);
        result.Data!.StartingWeight.Should().Be(usesExisting ? ExistingWeight : 80);

        var (goals, entries) = await ReadStateAsync();
        goals.Should().ContainSingle().Which.StartingWeight.Value.Should().Be(usesExisting ? ExistingWeight : 80);
        if (usesExisting)
        {
            entries.Should().ContainSingle().Which.Id.Should().Be(existing.Id);
            return;
        }

        entries.Should().HaveCount(2);
        entries.Should().ContainSingle(e => e.Id == existing.Id).Which.Weight.Value.Should().Be(ExistingWeight);
        var created = entries.Single(e => e.Id == request.StartingWeight.Id);
        created.Weight.Value.Should().Be(80);
        created.MeasuredAt.Should().Be(request.GoalSetAt.UtcDateTime);
    }

    [Fact]
    public async Task SetGoal_WithOnlyMeasurementsAfterGoal_ShouldStoreWeightFromRequest()
    {
        var (client, _) = await factory.CreateAdminMobileClientAsync();
        var admin = await factory.GetUserAsync(TestConstants.AdminEmail);
        var request = CreateRequest(target: 70, start: 80) with { GoalSetAt = factory.Time.GetUtcNow().AddDays(-2) };
        // The next day: a later measurement on the goal's own day would break the one entry per day rule.
        await AddEntryAsync(admin.Id, ExistingWeight, request.GoalSetAt.UtcDateTime.AddDays(1));

        var result = await SetGoalAsync(client, request);

        result.Response.StatusCode.Should().Be(HttpStatusCode.Created);
        result.Data!.StartingWeight.Should().Be(80);
        var (_, entries) = await ReadStateAsync();
        entries.Should().HaveCount(2);
        entries.Should().ContainSingle(e => e.Id == request.StartingWeight.Id)
            .Which.MeasuredAt.Should().Be(request.GoalSetAt.UtcDateTime);
    }

    /// <summary>
    /// An offline goal that arrives 9 days late: the measurement was fresh when the goal was set, even though it is
    /// older than the max age by the server clock.
    /// </summary>
    [Fact]
    public async Task SetGoal_ArrivingLate_ShouldMeasureMaxAgeFromGoalSetAtNotFromArrival()
    {
        var (client, _) = await factory.CreateAdminMobileClientAsync();
        var admin = await factory.GetUserAsync(TestConstants.AdminEmail);
        var request = CreateRequest(target: 70, start: 80) with { GoalSetAt = factory.Time.GetUtcNow().AddDays(-9) };
        var existing = await AddEntryAsync(admin.Id, ExistingWeight, request.GoalSetAt.UtcDateTime.AddDays(-1));
        await AddEntryAsync(admin.Id, 75, factory.Time.GetUtcNow().UtcDateTime.AddDays(-1));

        var result = await SetGoalAsync(client, request);

        result.Response.StatusCode.Should().Be(HttpStatusCode.Created);
        result.Data!.StartingWeight.Should().Be(ExistingWeight);
        var (_, entries) = await ReadStateAsync();
        entries.Should().HaveCount(2).And.NotContain(e => e.Id == request.StartingWeight.Id);
        entries.Should().Contain(e => e.Id == existing.Id);
    }

    [Fact]
    public async Task SetGoal_WithDeletedMeasurement_ShouldIgnoreItAndUseLatestActiveOne()
    {
        var (client, _) = await factory.CreateAdminMobileClientAsync();
        var admin = await factory.GetUserAsync(TestConstants.AdminEmail);
        var request = CreateRequest(target: 70, start: 80);
        var older = await AddEntryAsync(admin.Id, ExistingWeight, request.GoalSetAt.UtcDateTime.AddDays(-2));
        var deleted = await AddEntryAsync(admin.Id, 76, request.GoalSetAt.UtcDateTime.AddHours(-1));

        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var now = factory.Time.GetUtcNow().UtcDateTime;
            await db.WeightEntries.Where(e => e.Id == deleted.Id).ExecuteUpdateAsync(s => s
                .SetProperty(e => e.IsDeleted, true)
                .SetProperty(e => e.DeletedAt, now), TestContext.Current.CancellationToken);
        }

        var result = await SetGoalAsync(client, request);

        result.Response.StatusCode.Should().Be(HttpStatusCode.Created);
        result.Data!.StartingWeight.Should().Be(ExistingWeight);
        var (goals, entries) = await ReadStateAsync();
        goals.Should().ContainSingle().Which.StartingWeight.Value.Should().Be(ExistingWeight);
        entries.Should().HaveCount(2).And.NotContain(e => e.Id == request.StartingWeight.Id);
        entries.Should().ContainSingle(e => e.Id == older.Id).Which.IsDeleted.Should().BeFalse();
    }
}
