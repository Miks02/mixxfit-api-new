using System.Net;
using System.Net.Http.Json;
using AwesomeAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MixxFit.Api.Domain.Entities.WeightEntries;
using MixxFit.Api.Domain.Entities.WeightGoals;
using MixxFit.Api.Features.WeightTracking.Entries.LogWeight;
using MixxFit.Api.Features.WeightTracking.Goals.SetGoal;
using MixxFit.Api.Infrastructure.Persistence;
using MixxFit.IntegrationTests.Common;
using MixxFit.IntegrationTests.Features.Authentication;

namespace MixxFit.IntegrationTests.Features.WeightTracking.Entries;

public class LogWeightTests(IntegrationTestFactory factory) : IClassFixture<IntegrationTestFactory>, IAsyncLifetime
{
    private const string Url = "/weight-tracking/entries";
    private const string GoalsUrl = "/weight-tracking/goals";

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    /// <summary>
    /// Noon of the day <paramref name="daysAgo"/> days before today. Entries must not share a day (one per day rule),
    /// and the fake clock can be at any time of day, so tests count in whole days.
    /// </summary>
    private DateTimeOffset DaysAgo(int daysAgo)
        => new DateTimeOffset(factory.Time.GetUtcNow().UtcDateTime.Date, TimeSpan.Zero).AddDays(-daysAgo).AddHours(12);

    private static LogWeightRequest CreateRequest(decimal weight, DateTimeOffset measuredAt) => new()
    {
        Id = Guid.NewGuid(),
        Weight = weight,
        MeasuredAt = measuredAt
    };

    private static async Task<EndpointResponse<LogWeightResponse>> LogWeightAsync(HttpClient client, LogWeightRequest request)
        => await (await client.PostAsJsonAsync(Url, request, HttpResponseExtensions.JsonOptions,
            TestContext.Current.CancellationToken)).ToEndpointResponse<LogWeightResponse>();

    private static SetGoalRequest CreateGoalRequest(DateTimeOffset goalSetAt, GoalType type = GoalType.Lose,
        decimal target = 75, decimal start = 80) => new()
    {
        Id = Guid.NewGuid(),
        StartingWeight = new() { Id = Guid.NewGuid(), Weight = start },
        TargetWeight = target,
        GoalType = type,
        GoalSetAt = goalSetAt
    };

    private static async Task<EndpointResponse<SetGoalResponse>> SetGoalAsync(HttpClient client, SetGoalRequest request)
        => await (await client.PostAsJsonAsync(GoalsUrl, request, HttpResponseExtensions.JsonOptions,
            TestContext.Current.CancellationToken)).ToEndpointResponse<SetGoalResponse>();

    private static async Task<SetGoalRequest> CreateGoalAsync(HttpClient client, DateTimeOffset goalSetAt,
        GoalType type = GoalType.Lose, decimal target = 75, decimal start = 80)
    {
        var request = CreateGoalRequest(goalSetAt, type, target, start);
        (await SetGoalAsync(client, request)).Response.EnsureSuccessStatusCode();
        return request;
    }

    private async Task<(List<WeightGoal> Goals, List<WeightEntry> Entries)> ReadStateAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var ct = TestContext.Current.CancellationToken;

        var goals = await db.WeightGoals.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct);
        var entries = await db.WeightEntries.IgnoreQueryFilters().AsNoTracking().ToListAsync(ct);

        return (goals, entries);
    }

    private async Task<WeightGoal> ReadGoalAsync(Guid id)
        => (await ReadStateAsync()).Goals.Single(g => g.Id == id);

    #region Basics

    [Fact]
    public async Task LogWeight_WithoutAccessToken_ShouldReturnUnauthorized()
    {
        using var client = factory.CreateHttpsClient();

        var result = await LogWeightAsync(client, CreateRequest(80, DaysAgo(1)));

        result.Response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task LogWeight_WithoutGoal_ShouldCreateEntryWithoutCompletedGoal()
    {
        var (client, _) = await factory.CreateAdminMobileClientAsync();
        var admin = await factory.GetUserAsync(TestConstants.AdminEmail);
        var request = CreateRequest(80, DaysAgo(1));

        var result = await LogWeightAsync(client, request);

        result.Response.StatusCode.Should().Be(HttpStatusCode.Created);
        result.Response.Headers.Location!.ToString().Should().Be($"{Url}/{request.Id}");
        result.Data!.Id.Should().Be(request.Id);
        result.Data.Weight.Should().Be(80);
        result.Data.MeasuredAt.Should().Be(request.MeasuredAt.UtcDateTime);
        result.Data.CompletedGoal.Should().BeFalse();
        result.Data.CompletedGoalId.Should().BeNull();

        var (_, entries) = await ReadStateAsync();
        var entry = entries.Should().ContainSingle().Subject;
        entry.Id.Should().Be(request.Id);
        entry.FitnessProfileId.Should().Be(admin.Id);
        entry.Weight.Value.Should().Be(80);
        entry.MeasuredAt.Should().Be(request.MeasuredAt.UtcDateTime);
    }

    [Fact]
    public async Task LogWeight_WithEmptyFields_ShouldReturnValidationErrors()
    {
        var (client, _) = await factory.CreateAdminMobileClientAsync();

        var result = await LogWeightAsync(client, new LogWeightRequest());

        result.Response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await result.Response.ReadValidationProblemAsync();
        problem.Errors.Keys.Should().BeEquivalentTo("Id", "Weight", "MeasuredAt");
    }

    [Theory]
    [InlineData(19.999)]
    [InlineData(500.001)]
    public async Task LogWeight_WithWeightOutOfRangeAndFutureDate_ShouldReturnValidationErrors(double weight)
    {
        var (client, _) = await factory.CreateAdminMobileClientAsync();
        var request = CreateRequest((decimal)weight, factory.Time.GetUtcNow().AddSeconds(1));

        var result = await LogWeightAsync(client, request);

        result.Response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await result.Response.ReadValidationProblemAsync();
        problem.Errors.Keys.Should().BeEquivalentTo("Weight", "MeasuredAt");
        (await ReadStateAsync()).Entries.Should().BeEmpty();
    }

    [Fact]
    public async Task LogWeight_SameRequestTwice_ShouldReturnStoredEntryWithCompletedGoalWithoutWriting()
    {
        var (client, _) = await factory.CreateAdminMobileClientAsync();
        var goal = await CreateGoalAsync(client, DaysAgo(10));
        var request = CreateRequest(75, DaysAgo(1));
        var first = await LogWeightAsync(client, request);
        first.Data!.CompletedGoalId.Should().Be(goal.Id);
        var goalBefore = await ReadGoalAsync(goal.Id);
        factory.Time.Advance(TimeSpan.FromMinutes(5));

        var retry = await LogWeightAsync(client, request);

        retry.Response.StatusCode.Should().Be(HttpStatusCode.Created);
        retry.Data.Should().BeEquivalentTo(first.Data);

        var (goals, entries) = await ReadStateAsync();
        goals.Single(g => g.Id == goal.Id).Version.Should().Be(goalBefore.Version);
        entries.Should().HaveCount(2).And.ContainSingle(e => e.Id == request.Id);
    }

    [Fact]
    public async Task LogWeight_SameIdWithChangedData_ShouldReturnConflict()
    {
        var (client, _) = await factory.CreateAdminMobileClientAsync();
        var request = CreateRequest(80, DaysAgo(1));
        (await LogWeightAsync(client, request)).Response.EnsureSuccessStatusCode();

        var result = await LogWeightAsync(client, request with { Weight = 79 });

        result.Response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        result.ProblemDetails.ErrorCode().Should().Be("WeightEntry.AlreadyExists");
        (await ReadStateAsync()).Entries.Should().ContainSingle().Which.Weight.Value.Should().Be(80);
    }

    [Fact]
    public async Task LogWeight_SecondEntryOnSameDay_ShouldReturnConflict()
    {
        var (client, _) = await factory.CreateAdminMobileClientAsync();
        var first = CreateRequest(80, DaysAgo(1));
        (await LogWeightAsync(client, first)).Response.EnsureSuccessStatusCode();

        var result = await LogWeightAsync(client, CreateRequest(79, DaysAgo(1).AddHours(1)));

        result.Response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        result.ProblemDetails.ErrorCode().Should().Be("WeightEntry.OverlappingWeightEntry");
        (await ReadStateAsync()).Entries.Should().ContainSingle().Which.Id.Should().Be(first.Id);
    }

    #endregion

    #region Active goal

    [Theory]
    [InlineData(GoalType.Lose, 75, 75)]
    [InlineData(GoalType.Lose, 75, 70)]
    [InlineData(GoalType.Gain, 85, 85)]
    [InlineData(GoalType.Gain, 85, 90)]
    public async Task LogWeight_ReachingActiveGoal_ShouldCompleteItAndReturnItsId(GoalType type, int target, int weight)
    {
        var (client, _) = await factory.CreateAdminMobileClientAsync();
        var goal = await CreateGoalAsync(client, DaysAgo(10), type, target);
        var request = CreateRequest(weight, DaysAgo(1));

        var result = await LogWeightAsync(client, request);

        result.Response.StatusCode.Should().Be(HttpStatusCode.Created);
        result.Data!.CompletedGoal.Should().BeTrue();
        result.Data.CompletedGoalId.Should().Be(goal.Id);

        var stored = await ReadGoalAsync(goal.Id);
        stored.GoalStatus.Should().Be(GoalStatus.Reached);
        stored.GoalReachedAt.Should().Be(request.MeasuredAt.UtcDateTime);
    }

    [Theory]
    [InlineData(GoalType.Lose, 75, 75.001)]
    [InlineData(GoalType.Gain, 85, 84.999)]
    [InlineData(GoalType.Maintain, 80, 80)]
    public async Task LogWeight_NotReachingActiveGoal_ShouldKeepItInProgress(GoalType type, int target, double weight)
    {
        var (client, _) = await factory.CreateAdminMobileClientAsync();
        var goal = await CreateGoalAsync(client, DaysAgo(10), type, target);

        var result = await LogWeightAsync(client, CreateRequest((decimal)weight, DaysAgo(1)));

        result.Response.StatusCode.Should().Be(HttpStatusCode.Created);
        result.Data!.CompletedGoalId.Should().BeNull();

        var stored = await ReadGoalAsync(goal.Id);
        stored.GoalStatus.Should().Be(GoalStatus.InProgress);
        stored.GoalReachedAt.Should().BeNull();
    }

    [Fact]
    public async Task LogWeight_MeasuredBeforeAnyGoal_ShouldNotCompleteGoal()
    {
        var (client, _) = await factory.CreateAdminMobileClientAsync();
        var goal = await CreateGoalAsync(client, DaysAgo(5));

        var result = await LogWeightAsync(client, CreateRequest(70, DaysAgo(6)));

        result.Response.StatusCode.Should().Be(HttpStatusCode.Created);
        result.Data!.CompletedGoalId.Should().BeNull();
        (await ReadGoalAsync(goal.Id)).GoalStatus.Should().Be(GoalStatus.InProgress);
    }

    [Fact]
    public async Task LogWeight_ReachingTarget_ShouldNotTouchAnotherUsersGoal()
    {
        var (adminClient, _) = await factory.CreateAdminMobileClientAsync();
        var adminGoal = await CreateGoalAsync(adminClient, DaysAgo(10));
        await factory.CreateClientUserAsync();
        var (otherClient, _) = await factory.CreateMobileClientAsync(TestConstants.ClientEmail, TestConstants.ClientPassword);

        var result = await LogWeightAsync(otherClient, CreateRequest(70, DaysAgo(1)));

        result.Response.StatusCode.Should().Be(HttpStatusCode.Created);
        result.Data!.CompletedGoalId.Should().BeNull();
        (await ReadGoalAsync(adminGoal.Id)).GoalStatus.Should().Be(GoalStatus.InProgress);
    }

    #endregion

    #region Inactive and reached goals

    [Fact]
    public async Task LogWeight_ReachingInactiveGoalBeforeItWasReplaced_ShouldCompleteOldGoalAndKeepCurrentGoal()
    {
        var (client, _) = await factory.CreateAdminMobileClientAsync();
        var old = await CreateGoalAsync(client, DaysAgo(20));
        var current = await CreateGoalAsync(client, DaysAgo(10), target: 70, start: 78);
        var request = CreateRequest(75, DaysAgo(15));

        var result = await LogWeightAsync(client, request);

        result.Response.StatusCode.Should().Be(HttpStatusCode.Created);
        result.Data!.CompletedGoalId.Should().Be(old.Id);

        var (goals, _) = await ReadStateAsync();
        var oldGoal = goals.Single(g => g.Id == old.Id);
        oldGoal.GoalStatus.Should().Be(GoalStatus.Reached);
        oldGoal.GoalReachedAt.Should().Be(request.MeasuredAt.UtcDateTime);
        oldGoal.DeactivatedAt.Should().Be(current.GoalSetAt.UtcDateTime);
        var currentGoal = goals.Single(g => g.Id == current.Id);
        currentGoal.GoalStatus.Should().Be(GoalStatus.InProgress);
        currentGoal.GoalReachedAt.Should().BeNull();
    }

    [Fact]
    public async Task LogWeight_MeasuredAfterGoalWasReplaced_ShouldBelongToCurrentGoalOnly()
    {
        var (client, _) = await factory.CreateAdminMobileClientAsync();
        var old = await CreateGoalAsync(client, DaysAgo(20));
        var current = await CreateGoalAsync(client, DaysAgo(10), target: 70, start: 78);

        // Reaches the old goal's target (75) but not the current one (70).
        var result = await LogWeightAsync(client, CreateRequest(74, DaysAgo(5)));

        result.Response.StatusCode.Should().Be(HttpStatusCode.Created);
        result.Data!.CompletedGoalId.Should().BeNull();

        var (goals, _) = await ReadStateAsync();
        goals.Single(g => g.Id == old.Id).GoalStatus.Should().Be(GoalStatus.Inactive);
        goals.Single(g => g.Id == current.Id).GoalStatus.Should().Be(GoalStatus.InProgress);
    }

    [Fact]
    public async Task LogWeight_ReachingCurrentGoal_ShouldCompleteCurrentGoalAndLeaveOldGoalInactive()
    {
        var (client, _) = await factory.CreateAdminMobileClientAsync();
        var old = await CreateGoalAsync(client, DaysAgo(20));
        var current = await CreateGoalAsync(client, DaysAgo(10), target: 70, start: 78);

        var result = await LogWeightAsync(client, CreateRequest(70, DaysAgo(5)));

        result.Data!.CompletedGoalId.Should().Be(current.Id);

        var (goals, _) = await ReadStateAsync();
        goals.Single(g => g.Id == old.Id).GoalStatus.Should().Be(GoalStatus.Inactive);
        goals.Single(g => g.Id == current.Id).GoalStatus.Should().Be(GoalStatus.Reached);
    }

    [Theory]
    [InlineData(7)]
    [InlineData(3)]
    public async Task LogWeight_ReachingAlreadyReachedGoal_ShouldNotCompleteItAgain(int daysAgo)
    {
        var (client, _) = await factory.CreateAdminMobileClientAsync();
        var goal = await CreateGoalAsync(client, DaysAgo(10));
        var reaching = CreateRequest(75, DaysAgo(5));
        (await LogWeightAsync(client, reaching)).Response.EnsureSuccessStatusCode();

        // Day 7 is before GoalReachedAt (still the goal's period), day 3 is after it (no goal).
        var result = await LogWeightAsync(client, CreateRequest(70, DaysAgo(daysAgo)));

        result.Response.StatusCode.Should().Be(HttpStatusCode.Created);
        result.Data!.CompletedGoalId.Should().BeNull();

        var stored = await ReadGoalAsync(goal.Id);
        stored.GoalStatus.Should().Be(GoalStatus.Reached);
        stored.GoalReachedAt.Should().Be(reaching.MeasuredAt.UtcDateTime);
    }

    [Fact]
    public async Task LogWeight_MeasuredAfterReachedGoal_ShouldBelongToNextGoal()
    {
        var (client, _) = await factory.CreateAdminMobileClientAsync();
        var first = await CreateGoalAsync(client, DaysAgo(20));
        (await LogWeightAsync(client, CreateRequest(75, DaysAgo(15)))).Response.EnsureSuccessStatusCode();
        var next = await CreateGoalAsync(client, DaysAgo(10), target: 70, start: 75);

        var result = await LogWeightAsync(client, CreateRequest(70, DaysAgo(5)));

        result.Data!.CompletedGoalId.Should().Be(next.Id);
        (await ReadGoalAsync(first.Id)).GoalReachedAt.Should().Be(DaysAgo(15).UtcDateTime);
    }

    #endregion

    #region Races

    /// <summary>Sends the requests in parallel and holds their saves until all of them have read the same state.</summary>
    private async Task<EndpointResponse<LogWeightResponse>[]> RaceAsync(params (HttpClient Client, LogWeightRequest Request)[] calls)
    {
        factory.SaveBarrier.ArmFor<WeightEntry>(calls.Length);

        return await Task.WhenAll(calls.Select(c => LogWeightAsync(c.Client, c.Request)));
    }

    [Fact]
    public async Task LogWeight_IdenticalRequestsInParallel_ReachingGoal_ShouldCreateOneEntryAndReturnGoalToBoth()
    {
        var (mobile, _) = await factory.CreateAdminMobileClientAsync();
        var (web, _) = await factory.CreateAdminWebClientAsync();
        var goal = await CreateGoalAsync(mobile, DaysAgo(10));
        var request = CreateRequest(75, DaysAgo(1));

        var results = await RaceAsync((mobile, request), (web, request));

        results.Should().AllSatisfy(r =>
        {
            r.Response.StatusCode.Should().Be(HttpStatusCode.Created);
            r.Data!.Id.Should().Be(request.Id);
            r.Data.CompletedGoalId.Should().Be(goal.Id);
        });

        var (goals, entries) = await ReadStateAsync();
        entries.Should().ContainSingle(e => e.Id == request.Id);
        var stored = goals.Single(g => g.Id == goal.Id);
        stored.GoalStatus.Should().Be(GoalStatus.Reached);
        stored.GoalReachedAt.Should().Be(request.MeasuredAt.UtcDateTime);
    }

    [Fact]
    public async Task LogWeight_DifferentEntriesOnSameDayInParallel_ShouldKeepWinnerAndReturnOverlapToLoser()
    {
        var (mobile, _) = await factory.CreateAdminMobileClientAsync();
        var (web, _) = await factory.CreateAdminWebClientAsync();
        var a = CreateRequest(80, DaysAgo(1));
        var b = CreateRequest(79, DaysAgo(1).AddHours(1));

        var results = await RaceAsync((mobile, a), (web, b));

        var winner = results.Should().ContainSingle(r => r.Response.StatusCode == HttpStatusCode.Created).Subject;
        var loser = results.Should().ContainSingle(r => r.Response.StatusCode == HttpStatusCode.Conflict).Subject;
        loser.ProblemDetails.ErrorCode().Should().Be("WeightEntry.OverlappingWeightEntry");

        (await ReadStateAsync()).Entries.Should().ContainSingle().Which.Id.Should().Be(winner.Data!.Id);
    }

    [Fact]
    public async Task LogWeight_DifferentEntriesInParallel_BothReachingGoal_ShouldCompleteGoalOnceAndAcceptLoserOnRetry()
    {
        var (mobile, _) = await factory.CreateAdminMobileClientAsync();
        var (web, _) = await factory.CreateAdminWebClientAsync();
        var goal = await CreateGoalAsync(mobile, DaysAgo(10));
        var a = CreateRequest(75, DaysAgo(2));
        var b = CreateRequest(74, DaysAgo(1));

        var results = await RaceAsync((mobile, a), (web, b));

        var winner = results.Should().ContainSingle(r => r.Response.StatusCode == HttpStatusCode.Created).Subject;
        var loser = results.Should().ContainSingle(r => r.Response.StatusCode == HttpStatusCode.Conflict).Subject;
        loser.ProblemDetails.ErrorCode().Should().Be("WeightEntry.ConcurrencyError");
        winner.Data!.CompletedGoalId.Should().Be(goal.Id);
        var winnerRequest = winner.Data.Id == a.Id ? a : b;
        var loserRequest = winnerRequest == a ? b : a;

        (await ReadStateAsync()).Entries.Should().NotContain(e => e.Id == loserRequest.Id);

        var retry = await LogWeightAsync(mobile, loserRequest);

        retry.Response.StatusCode.Should().Be(HttpStatusCode.Created);
        retry.Data!.CompletedGoalId.Should().BeNull();

        var (goals, entries) = await ReadStateAsync();
        entries.Should().Contain(e => e.Id == a.Id).And.Contain(e => e.Id == b.Id);
        var stored = goals.Single(g => g.Id == goal.Id);
        stored.GoalStatus.Should().Be(GoalStatus.Reached);
        stored.GoalReachedAt.Should().Be(winnerRequest.MeasuredAt.UtcDateTime);
    }

    /// <summary>
    /// LogWeight completes the active goal while SetGoal replaces it. Both change the same goal, so one of them gets a
    /// 409. After the loser retries, the old goal is reached and the new goal is active, whichever order it happened in.
    /// </summary>
    [Fact]
    public async Task LogWeight_InParallelWithSetGoal_ShouldCompleteOldGoalAndKeepNewGoalActiveAfterRetry()
    {
        var (mobile, _) = await factory.CreateAdminMobileClientAsync();
        var (web, _) = await factory.CreateAdminWebClientAsync();
        // No measurement in the 7 days before the new goal, so SetGoal also adds a WeightEntry and meets the barrier.
        var old = await CreateGoalAsync(mobile, DaysAgo(30));
        var log = CreateRequest(75, DaysAgo(1));
        var replacement = CreateGoalRequest(factory.Time.GetUtcNow(), target: 70, start: 76);

        factory.SaveBarrier.ArmFor<WeightEntry>(2);
        var logTask = LogWeightAsync(mobile, log);
        var goalTask = SetGoalAsync(web, replacement);
        var logResult = await logTask;
        var goalResult = await goalTask;

        var statuses = new[] { logResult.Response.StatusCode, goalResult.Response.StatusCode };
        statuses.Should().BeEquivalentTo(new[] { HttpStatusCode.Created, HttpStatusCode.Conflict });

        if (logResult.Response.StatusCode == HttpStatusCode.Conflict)
        {
            logResult.ProblemDetails.ErrorCode().Should().Be("WeightEntry.ConcurrencyError");
            logResult = await LogWeightAsync(mobile, log);
        }
        else
        {
            goalResult.ProblemDetails.ErrorCode().Should().Be("WeightGoal.ConcurrencyError");
            goalResult = await SetGoalAsync(web, replacement);
        }

        logResult.Response.StatusCode.Should().Be(HttpStatusCode.Created);
        logResult.Data!.CompletedGoalId.Should().Be(old.Id);
        goalResult.Response.StatusCode.Should().Be(HttpStatusCode.Created);

        var (goals, entries) = await ReadStateAsync();
        var oldGoal = goals.Single(g => g.Id == old.Id);
        oldGoal.GoalStatus.Should().Be(GoalStatus.Reached);
        oldGoal.GoalReachedAt.Should().Be(log.MeasuredAt.UtcDateTime);
        goals.Single(g => g.Id == replacement.Id).GoalStatus.Should().Be(GoalStatus.InProgress);
        entries.Should().ContainSingle(e => e.Id == log.Id);
    }

    #endregion
}
