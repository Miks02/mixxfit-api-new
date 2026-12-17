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
                WeightEntry.Create(Guid.NewGuid(), admin.Id, weight, now.AddDays(-2), now) is not WeightEntry entry)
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
}
