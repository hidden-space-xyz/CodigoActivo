using System.Net;
using System.Text.Json;
using AwesomeAssertions;
using CodigoActivo.API.Activities.Contracts;
using CodigoActivo.API.Errors;
using CodigoActivo.Application.Activities.Contracts;
using CodigoActivo.Application.Activities.Erasure;
using CodigoActivo.Application.Common.Catalogs;
using CodigoActivo.Domain.Activities;
using CodigoActivo.Domain.Common;
using CodigoActivo.Domain.Events;
using CodigoActivo.Domain.Users;
using CodigoActivo.Infrastructure.Database.Context;
using CodigoActivo.Infrastructure.DataHistory;
using CodigoActivo.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace CodigoActivo.IntegrationTests.Controllers;

public sealed class ActivitiesAssignmentTests(CodigoActivoWebAppFactory factory)
    : IntegrationTestBase(factory)
{
    private static readonly DateTimeOffset OpenSignupStart = new(
        2026,
        7,
        1,
        0,
        0,
        0,
        TimeSpan.Zero
    );
    private static readonly DateTimeOffset OpenSignupEnd = new(2026, 7, 30, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset ClosedSignupStart = new(
        2026,
        6,
        1,
        0,
        0,
        0,
        TimeSpan.Zero
    );
    private static readonly DateTimeOffset ClosedSignupEnd = new(
        2026,
        6,
        30,
        0,
        0,
        0,
        TimeSpan.Zero
    );
    private static readonly DateTimeOffset ActivityStart = new(
        2026,
        7,
        10,
        10,
        0,
        0,
        TimeSpan.Zero
    );
    private static readonly DateTimeOffset ActivityEnd = new(2026, 7, 10, 12, 0, 0, TimeSpan.Zero);

    private async Task<(Guid EventId, Guid ActivityId)> SeedActivityAsync(
        bool openSignup = true,
        DateTimeOffset? activityStart = null,
        DateTimeOffset? activityEnd = null
    )
    {
        var thumb = await SeedThumbnailAsync();
        var eventId = Guid.NewGuid();
        var activityId = Guid.NewGuid();
        await Factory.SeedAsync(db =>
        {
            db.Events.Add(
                TestEntities.New<Event>(
                    new
                    {
                        Id = eventId,
                        EventStartsAt = new DateOnly(2026, 7, 1),
                        EventEndsAt = new DateOnly(2026, 7, 31),
                        SignupStartsAt = openSignup ? OpenSignupStart : ClosedSignupStart,
                        SignupEndsAt = openSignup ? OpenSignupEnd : ClosedSignupEnd,
                        ThumbnailId = thumb,
                        CreatedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
                    }
                )
            );
            db.Activities.Add(
                TestEntities.New<Activity>(
                    new
                    {
                        Id = activityId,
                        Title = "Actividad",
                        Description = "Descripcion",
                        ActivityStartsAt = activityStart ?? ActivityStart,
                        ActivityEndsAt = activityEnd ?? ActivityEnd,
                        EventId = eventId,
                        ThumbnailId = thumb,
                        CreatedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
                    }
                )
            );
            return Task.CompletedTask;
        });
        return (eventId, activityId);
    }

    private Task SeedAssignmentAsync(
        Guid activityId,
        Guid userId,
        Guid? roleId = null,
        Guid? statusId = null
    )
    {
        return Factory.SeedAsync(db =>
        {
            db.Assignments.Add(
                Persisted.As<Assignment>(
                    new
                    {
                        ActivityId = activityId,
                        UserId = userId,
                        Role = CatalogIds.ActivityRoles.ValueOf(
                            roleId ?? KnownIds.ActivityRoleTypes.Leader
                        ),
                        Status = CatalogIds.AssignmentStatuses.ValueOf(
                            statusId ?? KnownIds.AssignmentStatusTypes.Requested
                        ),
                    }
                )
            );
            return Task.CompletedTask;
        });
    }

    private Task<Assignment?> FindAssignmentAsync(Guid activityId, Guid userId)
    {
        return Factory.QueryAsync(db =>
            db.Assignments.FirstOrDefaultAsync(
                a => a.ActivityId == ActivityId.From(activityId) && a.UserId == UserId.From(userId),
                Ct
            )
        );
    }

    [Fact]
    public async Task ActivityRemovalTakesASignupAddedAfterTheActivityWasLoaded()
    {
        var (_, activityId) = await SeedActivityAsync();
        await SeedAssignmentAsync(activityId, TestSeedData.Users.AdminId);
        await using var scope = Factory.Services.CreateAsyncScope();
        var activities = scope.ServiceProvider.GetRequiredService<IActivityRepository>();
        var activity = (await activities.GetByIdAsync(ActivityId.From(activityId), Ct))!;
        await SeedAssignmentAsync(activityId, TestSeedData.Users.MemberId);

        activities.Remove(activity);
        await scope
            .ServiceProvider.GetRequiredService<ParticipationEraser>()
            .EraseAsync(ParticipationDeletion.OfActivity(activity), Ct);

        (await FindAsync<Activity>(activityId)).Should().BeNull();
        (await FindAssignmentAsync(activityId, TestSeedData.Users.MemberId)).Should().BeNull();
        (await DataHistoryAsync())
            .Where(item =>
                item.Entry.Entity == nameof(Assignment)
                && item.Record.Operation is DataHistoryOperation.Deleted
                && ((JsonElement)item.Record.Values[nameof(Assignment.ActivityId)]!).GetGuid()
                    == activityId
            )
            .Select(item => ((JsonElement)item.Record.Values[nameof(Assignment.UserId)]!).GetGuid())
            .Should()
            .BeEquivalentTo([TestSeedData.Users.AdminId, TestSeedData.Users.MemberId]);
    }

    [Fact]
    public async Task AssignSelfMemberPersistsRequestedAssignment()
    {
        var (_, activityId) = await SeedActivityAsync();
        var client = await LoginAsMemberAsync();
        var request = new AssignRequest(KnownIds.ActivityRoleTypes.Leader);

        var response = await client.PatchJsonAsync(
            $"/api/activities/{activityId}/{TestSeedData.Users.MemberId}/assign",
            request,
            Ct
        );

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.ReadJsonAsync<AssignmentResponse>(Ct);
        body!.UserId.Should().Be(TestSeedData.Users.MemberId);
        body.Status.Id.Should().Be(KnownIds.AssignmentStatusTypes.Requested);
        var stored = await FindAssignmentAsync(activityId, TestSeedData.Users.MemberId);
        stored!.Role.Should().Be(ActivityRole.Leader);
    }

    [Fact]
    public async Task AssignSelfMemberStartedActivityWithOpenSignupReturnsBadRequest()
    {
        var (_, activityId) = await SeedActivityAsync(
            activityStart: new DateTimeOffset(2026, 7, 4, 10, 0, 0, TimeSpan.Zero),
            activityEnd: new DateTimeOffset(2026, 7, 4, 13, 0, 0, TimeSpan.Zero)
        );
        var client = await LoginAsMemberAsync();

        var response = await client.PatchJsonAsync(
            $"/api/activities/{activityId}/{TestSeedData.Users.MemberId}/assign",
            new AssignRequest(KnownIds.ActivityRoleTypes.Participant),
            Ct
        );

        await response.ShouldBeBadRequestAsync(ErrorCode.ActivityAlreadyStarted);
        (await FindAssignmentAsync(activityId, TestSeedData.Users.MemberId)).Should().BeNull();
    }

    [Fact]
    public async Task UnassignSelfMemberStartedActivityKeepsAssignment()
    {
        var (_, activityId) = await SeedActivityAsync(
            activityStart: new DateTimeOffset(2026, 7, 4, 10, 0, 0, TimeSpan.Zero),
            activityEnd: new DateTimeOffset(2026, 7, 4, 13, 0, 0, TimeSpan.Zero)
        );
        await SeedAssignmentAsync(activityId, TestSeedData.Users.MemberId);
        var client = await LoginAsMemberAsync();

        var response = await client.PatchJsonAsync(
            $"/api/activities/{activityId}/{TestSeedData.Users.MemberId}/unassign",
            ct: Ct
        );

        await response.ShouldBeBadRequestAsync(ErrorCode.ActivityAlreadyStarted);
        (await FindAssignmentAsync(activityId, TestSeedData.Users.MemberId)).Should().NotBeNull();
    }

    [Fact]
    public async Task AssignConcurrentSignupsWithDifferentRolesKeepASingleAssignment()
    {
        var (_, activityId) = await SeedActivityAsync();
        var client = await LoginAsMemberAsync();
        await client.FetchCsrfTokenAsync(Ct);
        var path = $"/api/activities/{activityId}/{TestSeedData.Users.MemberId}/assign";

        var responses = await Task.WhenAll(
            client.PatchJsonAsync(path, new AssignRequest(KnownIds.ActivityRoleTypes.Leader), Ct),
            client.PatchJsonAsync(
                path,
                new AssignRequest(KnownIds.ActivityRoleTypes.Participant),
                Ct
            )
        );

        responses
            .Select(r => r.StatusCode)
            .Should()
            .BeEquivalentTo([HttpStatusCode.OK, HttpStatusCode.Conflict]);
        await responses
            .Single(r => r.StatusCode == HttpStatusCode.Conflict)
            .ShouldBeConflictAsync(ErrorCode.ActivityAssignmentAlreadyExists);
        var stored = await Factory.QueryAsync(db =>
            db.Assignments.CountAsync(
                a =>
                    a.ActivityId == ActivityId.From(activityId)
                    && a.UserId == UserId.From(TestSeedData.Users.MemberId),
                Ct
            )
        );
        stored.Should().Be(1);
    }

    [Fact]
    public async Task AssignSignupCommittedFirstByAnotherRequestAnswersConflictAndLogsNothing()
    {
        var (_, activityId) = await SeedActivityAsync();
        var rival = new RivalSignupInterceptor();
        await using var host = Factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services =>
                services.ConfigureDbContext<CodigoActivoDbContext>(options =>
                    options.AddInterceptors(rival)
                )
            )
        );
        using var client = await LoginAsync(host, TestSeedData.MemberCredentials);
        rival.RunOnceBeforeASignupIsSaved(() =>
            SeedAssignmentAsync(activityId, TestSeedData.Users.MemberId)
        );

        using var response = await client.PatchJsonAsync(
            $"/api/activities/{activityId}/{TestSeedData.Users.MemberId}/assign",
            new AssignRequest(KnownIds.ActivityRoleTypes.Participant),
            Ct
        );

        await response.ShouldBeConflictAsync(ErrorCode.ActivityAssignmentAlreadyExists);
        Factory.Logs.Collector.GetSnapshot().Should().BeEmpty();
    }

    [Fact]
    public async Task AssignActivityMissingReturnsNotFound()
    {
        var client = await LoginAsMemberAsync();
        var request = new AssignRequest(KnownIds.ActivityRoleTypes.Leader);

        var response = await client.PatchJsonAsync(
            $"/api/activities/{Guid.NewGuid()}/{TestSeedData.Users.MemberId}/assign",
            request,
            Ct
        );

        await response.ShouldBeNotFoundAsync(ErrorCode.ActivityNotFound);
    }

    [Fact]
    public async Task AssignChildAsLeaderReturnsBadRequest()
    {
        var (_, activityId) = await SeedActivityAsync();
        var client = await LoginAsMemberAsync();
        var request = new AssignRequest(KnownIds.ActivityRoleTypes.Leader);

        var response = await client.PatchJsonAsync(
            $"/api/activities/{activityId}/{TestSeedData.Users.MemberChildId}/assign",
            request,
            Ct
        );

        await response.ShouldBeBadRequestAsync(ErrorCode.ActivityRoleNotAllowed);
        (await FindAssignmentAsync(activityId, TestSeedData.Users.MemberChildId)).Should().BeNull();
    }

    [Fact]
    public async Task AssignNonHouseholdUserReturnsForbidden()
    {
        var (_, activityId) = await SeedActivityAsync();
        var client = await LoginAsMemberAsync();
        var request = new AssignRequest(KnownIds.ActivityRoleTypes.Leader);

        var response = await client.PatchJsonAsync(
            $"/api/activities/{activityId}/{TestSeedData.Users.OtherId}/assign",
            request,
            Ct
        );

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task AssignAnotherUserAsAdminReturnsForbiddenAndSignsNobodyUp()
    {
        var (_, activityId) = await SeedActivityAsync();
        var client = await LoginAsAdminAsync();
        var request = new AssignRequest(KnownIds.ActivityRoleTypes.Participant);

        var response = await client.PatchJsonAsync(
            $"/api/activities/{activityId}/{TestSeedData.Users.MemberId}/assign",
            request,
            Ct
        );

        await response.ShouldBeForbiddenAsync(ErrorCode.AccessDenied);
        (await FindAssignmentAsync(activityId, TestSeedData.Users.MemberId)).Should().BeNull();
    }

    [Fact]
    public async Task AssignHouseholdSelfAndChildCreatesBothAssignmentsWithoutEmail()
    {
        var (_, activityId) = await SeedActivityAsync();
        var client = await LoginAsMemberAsync();
        var request = new AssignHouseholdRequest([
            new(TestSeedData.Users.MemberId, KnownIds.ActivityRoleTypes.Leader),
            new(TestSeedData.Users.MemberChildId, KnownIds.ActivityRoleTypes.Participant),
        ]);

        var response = await client.PostJsonAsync(
            $"/api/activities/{activityId}/assign-household",
            request,
            Ct
        );

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var created = await response.ReadJsonAsync<IReadOnlyList<AssignmentResponse>>(Ct);
        created!.Should().HaveCount(2);
        var member = await FindAssignmentAsync(activityId, TestSeedData.Users.MemberId);
        member!.Role.Should().Be(ActivityRole.Leader);
        var child = await FindAssignmentAsync(activityId, TestSeedData.Users.MemberChildId);
        child!.Role.Should().Be(ActivityRole.Participant);
        Factory.EmailSender.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task AssignHouseholdListLongerThanAnyHouseholdReturnsBadRequest()
    {
        var (_, activityId) = await SeedActivityAsync();
        var client = await LoginAsMemberAsync();
        var request = new AssignHouseholdRequest([
            .. Enumerable
                .Range(0, Household.MaxMembers + 1)
                .Select(_ => new HouseholdAssignmentRequest(
                    Guid.NewGuid(),
                    KnownIds.ActivityRoleTypes.Participant
                )),
        ]);

        var response = await client.PostJsonAsync(
            $"/api/activities/{activityId}/assign-household",
            request,
            Ct
        );

        await response.ShouldBeBadRequestAsync(ErrorCode.RequestValidationFailed);
    }

    [Fact]
    public async Task ChangeStatusConfirmedForDependentMinorEmailsTheDecisionToTheGuardian()
    {
        var (_, activityId) = await SeedActivityAsync();
        await SeedAssignmentAsync(
            activityId,
            TestSeedData.Users.MemberChildId,
            KnownIds.ActivityRoleTypes.Participant
        );
        var client = await LoginAsAdminAsync();
        var request = new ChangeAssignmentStatusRequest(
            KnownIds.AssignmentStatusTypes.Confirmed,
            KnownIds.ActivityRoleTypes.Participant
        );

        var response = await client.PatchJsonAsync(
            $"/api/activities/{activityId}/{TestSeedData.Users.MemberChildId}/change-status",
            request,
            Ct
        );

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var message = Factory.EmailSender.Sent.Should().ContainSingle().Which;
        message.ToAddress.Should().Be(TestSeedData.MemberEmail);
        message.Subject.Should().Be("Inscripción confirmada: Actividad");
        message
            .TextBody.Should()
            .Contain("la inscripción de Mateo Miembro")
            .And.Contain("Rol: Participante");
    }

    [Fact]
    public async Task UnassignSelfMemberSignupOpenRemovesAssignment()
    {
        var (_, activityId) = await SeedActivityAsync();
        await SeedAssignmentAsync(activityId, TestSeedData.Users.MemberId);
        var client = await LoginAsMemberAsync();

        var response = await client.PatchJsonAsync(
            $"/api/activities/{activityId}/{TestSeedData.Users.MemberId}/unassign",
            ct: Ct
        );

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await FindAssignmentAsync(activityId, TestSeedData.Users.MemberId)).Should().BeNull();
    }

    [Fact]
    public async Task ChangeStatusOfASignupSwappedForAnotherRoleSinceItWasReviewedReturnsConflict()
    {
        var (_, activityId) = await SeedActivityAsync();
        var member = await LoginAsMemberAsync();
        var admin = await LoginAsAdminAsync();
        var signup = $"/api/activities/{activityId}/{TestSeedData.Users.MemberId}";
        using var asParticipant = await member.PatchJsonAsync(
            $"{signup}/assign",
            new AssignRequest(KnownIds.ActivityRoleTypes.Participant),
            Ct
        );
        using var left = await member.PatchJsonAsync($"{signup}/unassign", body: null, Ct);
        using var asLeader = await member.PatchJsonAsync(
            $"{signup}/assign",
            new AssignRequest(KnownIds.ActivityRoleTypes.Leader),
            Ct
        );
        asLeader.StatusCode.Should().Be(HttpStatusCode.OK);

        using var response = await admin.PatchJsonAsync(
            $"{signup}/change-status",
            new ChangeAssignmentStatusRequest(
                KnownIds.AssignmentStatusTypes.Confirmed,
                KnownIds.ActivityRoleTypes.Participant
            ),
            Ct
        );

        await response.ShouldBeConflictAsync(ErrorCode.ActivityAssignmentRoleChanged);
        var stored = await FindAssignmentAsync(activityId, TestSeedData.Users.MemberId);
        stored!.Role.Should().Be(ActivityRole.Leader);
        stored.Status.Should().Be(AssignmentStatus.Requested);
    }

    [Fact]
    public async Task ChangeStatusAdminUpdatesAndPersistsStatus()
    {
        var (_, activityId) = await SeedActivityAsync();
        await SeedAssignmentAsync(activityId, TestSeedData.Users.MemberId);
        var client = await LoginAsAdminAsync();
        var request = new ChangeAssignmentStatusRequest(
            KnownIds.AssignmentStatusTypes.Confirmed,
            KnownIds.ActivityRoleTypes.Leader
        );

        var response = await client.PatchJsonAsync(
            $"/api/activities/{activityId}/{TestSeedData.Users.MemberId}/change-status",
            request,
            Ct
        );

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.ReadJsonAsync<AssignmentResponse>(Ct);
        body!.Status.Id.Should().Be(KnownIds.AssignmentStatusTypes.Confirmed);
        var stored = await FindAssignmentAsync(activityId, TestSeedData.Users.MemberId);
        stored!.Status.Should().Be(AssignmentStatus.Confirmed);
    }

    [Fact]
    public async Task ChangeRoleAdminUpdatesAndPersistsRole()
    {
        var (_, activityId) = await SeedActivityAsync();
        await SeedAssignmentAsync(
            activityId,
            TestSeedData.Users.MemberId,
            KnownIds.ActivityRoleTypes.Leader
        );
        var client = await LoginAsAdminAsync();
        var request = new ChangeAssignmentRoleRequest(KnownIds.ActivityRoleTypes.Volunteer);

        var response = await client.PatchJsonAsync(
            $"/api/activities/{activityId}/{TestSeedData.Users.MemberId}/change-role",
            request,
            Ct
        );

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.ReadJsonAsync<AssignmentResponse>(Ct);
        body!.RoleTypeId.Should().Be(KnownIds.ActivityRoleTypes.Volunteer);
        var stored = await FindAssignmentAsync(activityId, TestSeedData.Users.MemberId);
        stored!.Role.Should().Be(ActivityRole.Volunteer);
    }

    [Fact]
    public async Task ChangeRoleAdminSetsLeaderForParticipantTypeUserReturnsBadRequest()
    {
        var (_, activityId) = await SeedActivityAsync();
        await SeedAssignmentAsync(
            activityId,
            TestSeedData.Users.MemberChildId,
            KnownIds.ActivityRoleTypes.Participant
        );
        var client = await LoginAsAdminAsync();
        var request = new ChangeAssignmentRoleRequest(KnownIds.ActivityRoleTypes.Leader);

        var response = await client.PatchJsonAsync(
            $"/api/activities/{activityId}/{TestSeedData.Users.MemberChildId}/change-role",
            request,
            Ct
        );

        await response.ShouldBeBadRequestAsync(ErrorCode.ActivityRoleNotAllowed);
        var stored = await FindAssignmentAsync(activityId, TestSeedData.Users.MemberChildId);
        stored!.Role.Should().Be(ActivityRole.Participant);
    }

    [Fact]
    public async Task OverlapsConflictingActivityForSelfReturnsOverlap()
    {
        var (_, targetId) = await SeedActivityAsync(
            activityStart: new DateTimeOffset(2026, 7, 10, 10, 0, 0, TimeSpan.Zero),
            activityEnd: new DateTimeOffset(2026, 7, 10, 12, 0, 0, TimeSpan.Zero)
        );
        var (_, otherId) = await SeedActivityAsync(
            activityStart: new DateTimeOffset(2026, 7, 10, 11, 0, 0, TimeSpan.Zero),
            activityEnd: new DateTimeOffset(2026, 7, 10, 13, 0, 0, TimeSpan.Zero)
        );
        await SeedAssignmentAsync(otherId, TestSeedData.Users.MemberId);
        var client = await LoginAsMemberAsync();

        var response = await client.GetAsync(
            TestUri.Rel($"/api/activities/{targetId}/overlaps/{TestSeedData.Users.MemberId}"),
            Ct
        );

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.ReadJsonAsync<TimeOverlapResponse>(Ct);
        body!.HasOverlaps.Should().BeTrue();
        body.Overlaps.Should().ContainSingle(o => o.ActivityId == otherId);
    }

    [Fact]
    public async Task HouseholdAssignmentsMemberAndChildrenAssignedReturnsBothOrderedByFirstName()
    {
        var (eventId, activityId) = await SeedActivityAsync();
        await SeedAssignmentAsync(activityId, TestSeedData.Users.MemberChildId);
        await SeedAssignmentAsync(activityId, TestSeedData.Users.MemberId);
        var client = await LoginAsMemberAsync();

        var response = await client.GetAsync(
            TestUri.Rel($"/api/activities/household-assignments/{eventId}"),
            Ct
        );

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.ReadJsonAsync<IReadOnlyList<HouseholdMemberAssignmentResponse>>(
            Ct
        );
        body!
            .Select(a => a.UserId)
            .Should()
            .Equal(TestSeedData.Users.MemberId, TestSeedData.Users.MemberChildId);
        body!.Select(a => a.FirstName).Should().Equal("Marta", "Mateo");
    }

    [Fact]
    public async Task AssignUnknownRoleTypeIsRefusedAsAnInvalidRequest()
    {
        var (_, activityId) = await SeedActivityAsync();
        var client = await LoginAsMemberAsync();
        var request = new AssignRequest(Guid.NewGuid());

        var response = await client.PatchJsonAsync(
            $"/api/activities/{activityId}/{TestSeedData.Users.MemberId}/assign",
            request,
            Ct
        );

        await response.ShouldBeBadRequestAsync(ErrorCode.RequestValidationFailed);
        (await FindAssignmentAsync(activityId, TestSeedData.Users.MemberId)).Should().BeNull();
    }

    [Fact]
    public async Task AssignHouseholdUnknownRoleTypeIsRefusedAsAnInvalidRequest()
    {
        var (_, activityId) = await SeedActivityAsync();
        var client = await LoginAsMemberAsync();
        var request = new AssignHouseholdRequest([
            new(TestSeedData.Users.MemberChildId, Guid.NewGuid()),
        ]);

        var response = await client.PostJsonAsync(
            $"/api/activities/{activityId}/assign-household",
            request,
            Ct
        );

        await response.ShouldBeBadRequestAsync(ErrorCode.RequestValidationFailed);
        (await FindAssignmentAsync(activityId, TestSeedData.Users.MemberChildId)).Should().BeNull();
    }

    [Fact]
    public async Task ChangeSignupUnknownRoleOrStatusIsRefusedAsAnInvalidRequest()
    {
        var (_, activityId) = await SeedActivityAsync();
        await SeedAssignmentAsync(
            activityId,
            TestSeedData.Users.MemberId,
            KnownIds.ActivityRoleTypes.Leader
        );
        var client = await LoginAsAdminAsync();
        var signup = $"/api/activities/{activityId}/{TestSeedData.Users.MemberId}";

        using var roleResponse = await client.PatchJsonAsync(
            $"{signup}/change-role",
            new ChangeAssignmentRoleRequest(Guid.NewGuid()),
            Ct
        );
        using var statusResponse = await client.PatchJsonAsync(
            $"{signup}/change-status",
            new ChangeAssignmentStatusRequest(Guid.NewGuid(), KnownIds.ActivityRoleTypes.Leader),
            Ct
        );

        await roleResponse.ShouldBeBadRequestAsync(ErrorCode.RequestValidationFailed);
        await statusResponse.ShouldBeBadRequestAsync(ErrorCode.RequestValidationFailed);
        var stored = await FindAssignmentAsync(activityId, TestSeedData.Users.MemberId);
        stored!.Role.Should().Be(ActivityRole.Leader);
    }

    [Fact]
    public async Task AssignHouseholdChildAsLeaderReturnsBadRequest()
    {
        var (_, activityId) = await SeedActivityAsync();
        var client = await LoginAsMemberAsync();
        var request = new AssignHouseholdRequest([
            new(TestSeedData.Users.MemberId, KnownIds.ActivityRoleTypes.Leader),
            new(TestSeedData.Users.MemberChildId, KnownIds.ActivityRoleTypes.Leader),
        ]);

        var response = await client.PostJsonAsync(
            $"/api/activities/{activityId}/assign-household",
            request,
            Ct
        );

        await response.ShouldBeBadRequestAsync(ErrorCode.ActivityRoleNotAllowed);
        (await FindAssignmentAsync(activityId, TestSeedData.Users.MemberId)).Should().BeNull();
        (await FindAssignmentAsync(activityId, TestSeedData.Users.MemberChildId)).Should().BeNull();
    }

    [Fact]
    public async Task SignupRolesMemberWithChildReturnsRolesPerHouseholdMember()
    {
        var client = await LoginAsMemberAsync();

        var response = await client.GetAsync(TestUri.Rel("/api/activities/signup-roles"), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.ReadJsonAsync<IReadOnlyList<HouseholdSignupRolesResponse>>(Ct);
        body.Should().HaveCount(2);
        var self = body.Single(m => m.UserId == TestSeedData.Users.MemberId);
        self.Roles.Select(r => r.Id)
            .Should()
            .Equal(
                KnownIds.ActivityRoleTypes.Participant,
                KnownIds.ActivityRoleTypes.Volunteer,
                KnownIds.ActivityRoleTypes.Leader
            );
        self.Roles.Select(r => r.Name).Should().Equal("Participante", "Voluntario", "Líder");
        var child = body.Single(m => m.UserId == TestSeedData.Users.MemberChildId);
        child
            .Roles.Select(r => r.Id)
            .Should()
            .Equal(KnownIds.ActivityRoleTypes.Participant, KnownIds.ActivityRoleTypes.Volunteer);
        child.Roles.Select(r => r.Name).Should().Equal("Participante", "Voluntario");
    }

    private sealed class RivalSignupInterceptor : SaveChangesInterceptor
    {
        private Func<Task>? rival;

        public void RunOnceBeforeASignupIsSaved(Func<Task> action)
        {
            rival = action;
        }

        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default
        )
        {
            var savesASignup = eventData
                .Context?.ChangeTracker.Entries<Assignment>()
                .Any(entry => entry.State == EntityState.Added)
                ?? false;
            if (savesASignup && Interlocked.Exchange(ref rival, null) is { } action)
            {
                await action();
            }

            return result;
        }
    }
}
