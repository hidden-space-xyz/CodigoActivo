using System.Globalization;
using System.Text.Json;
using AwesomeAssertions;
using CodigoActivo.Application.Common.Validation;
using CodigoActivo.Application.Files;
using CodigoActivo.Domain.Activities;
using CodigoActivo.Domain.Common;
using CodigoActivo.Domain.Events;
using CodigoActivo.Domain.Files;
using CodigoActivo.Domain.Inventory;
using CodigoActivo.Domain.Legal;
using CodigoActivo.Domain.Resources;
using CodigoActivo.Domain.TermsDecisions;
using CodigoActivo.Domain.TermsDocuments;
using CodigoActivo.Domain.Users;
using CodigoActivo.Infrastructure.Database.Seeders;
using CodigoActivo.UnitTests.TestSupport;
using Xunit;

namespace CodigoActivo.UnitTests.Infrastructure.Seeders;

public sealed class DemoDataSeederTests
{
    private readonly TestClock clock = new(
        new DateTimeOffset(2026, 7, 7, 10, 0, 0, TimeSpan.Zero),
        new DateOnly(2026, 7, 7)
    );

    private readonly User administrator;

    private readonly DemoGraph graph;

    public DemoDataSeederTests()
    {
        administrator = User.CreateInitialAdministrator(
            EmailAddress.FromStored("admin@test.local"),
            "hash",
            clock.UtcNow
        );
        graph = DemoDataSeeder.BuildGraph(clock, new FakePasswordHasher(), administrator);
    }

    private List<Assignment> Assignments =>
        [.. graph.Activities.SelectMany(activity => activity.Assignments)];

    private List<EventTermsDocument> EventTermsDocuments =>
        [.. graph.Events.SelectMany(ev => ev.TermsDocuments)];

    private List<EventCategory> EventCategories =>
        [.. graph.Events.SelectMany(ev => ev.Categories)];

    [Fact]
    public void UserIdsListEveryDemoAccount()
    {
        DemoDataSeeder
            .UserIds.Should()
            .BeEquivalentTo(
                graph.Users.Where(user => user.Id != administrator.Id).Select(user => user.Id)
            );
    }

    [Fact]
    public void BuildGraphAdultsGetARandomThrowawayPasswordThatChangesEveryRun()
    {
        var adults = graph.Users.Where(user => user.ParentId is null).ToList();
        var hashes = adults.Select(user => user.PasswordHash).Distinct().ToList();

        adults.Should().NotBeEmpty();
        hashes.Should().ContainSingle("one random password is hashed per seeding run");
        var password = hashes[0]![FakePasswordHasher.Prefix.Length..];
        Convert
            .FromBase64String(password)
            .Should()
            .HaveCount(32, "the password carries 32 bytes of entropy");

        var rerun = DemoDataSeeder.BuildGraph(clock, new FakePasswordHasher(), administrator);
        rerun
            .Users.First(user => user.ParentId is null)
            .PasswordHash.Should()
            .NotBe(hashes[0], "the password must not be predictable across runs");
    }

    private static DateTimeOffset OpensAt(Event ev)
    {
        return ev.SignupWindow.EarlyStartsAt ?? ev.SignupWindow.StartsAt;
    }

    private DateOnly LocalDate(DateTimeOffset value)
    {
        return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(value, clock.TimeZone).DateTime);
    }

    private static bool HasQuantityColumn(InventoryCategory category)
    {
        return category.Columns.Any(column => column.Type is InventoryColumnType.Quantity);
    }

    [Fact]
    public void BuildGraphDefaultProducesExpectedCounts()
    {
        graph.Users.Should().HaveCount(32);
        graph.Events.Should().HaveCount(21);
        graph.Activities.Should().HaveCount(100);
        Assignments.Should().HaveCount(475, "the last event has not opened its signup yet");
        graph.Ratings.Should().HaveCount(37);
        graph.News.Should().HaveCount(10);
        graph.Resources.Should().HaveCount(26);
        graph.Partners.Should().HaveCount(10);
        graph.CategoryTypes.Should().HaveCount(8);
        graph.TermsDocuments.Should().HaveCount(2);
        graph.LegalPolicies.Should().HaveCount(2);
        graph.InventoryCategories.Should().HaveCount(7);
        graph.InventoryCategories.Sum(category => category.Entries.Count).Should().Be(66);
        graph.Files.Should().HaveCount(188);
    }

    [Fact]
    public void BuildGraphDefaultInventoryUsesEveryColumnType()
    {
        graph
            .InventoryCategories.SelectMany(category => category.Columns)
            .Select(column => column.Type)
            .Distinct()
            .Should()
            .BeEquivalentTo(Enum.GetValues<InventoryColumnType>());
    }

    [Fact]
    public void BuildGraphDefaultInventoryTotalsAddUpQuantitiesOrCountEntries()
    {
        var withEntries = graph.InventoryCategories.Where(category => category.Entries.Count > 0);

        withEntries.Should().Contain(category => !HasQuantityColumn(category));
        withEntries.Should().Contain(category => HasQuantityColumn(category));
        withEntries
            .SelectMany(category => category.Entries)
            .Should()
            .Contain(entry => entry.Quantity == 0);
    }

    [Fact]
    public void BuildGraphDefaultOneInventoryCategoryWaitsForItsFirstEntry()
    {
        graph
            .InventoryCategories.Should()
            .ContainSingle(category => category.Entries.Count == 0)
            .Which.Columns.Should()
            .NotBeEmpty();
    }

    [Fact]
    public void BuildGraphDefaultInventoryDatesFallBeforeAndAfterTheDayOfSeeding()
    {
        var dates = graph
            .InventoryCategories.SelectMany(category =>
                category
                    .Columns.Where(column => column.Type is InventoryColumnType.Date)
                    .SelectMany(column =>
                        category.Entries.Select(entry => entry.Values.Of(column.Id))
                    )
            )
            .OfType<string>()
            .Select(value => DateOnly.ParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture))
            .ToList();

        dates.Should().Contain(day => day < clock.Today);
        dates.Should().Contain(day => day > clock.Today);
    }

    [Fact]
    public void BuildGraphDefaultPublishesTwoTextOnlyVersionsOfEachLegalPolicy()
    {
        graph
            .LegalPolicies.Select(policy => policy.Kind)
            .Should()
            .BeEquivalentTo([LegalPolicyKind.Privacy, LegalPolicyKind.Cookies]);
        graph
            .LegalPolicies.Should()
            .AllSatisfy(policy =>
            {
                policy.Version.Should().Be(LegalPolicy.FirstVersion + 1);
                policy.PreviousVersions.Should().ContainSingle();
                policy.PublishedAt.Should().BeBefore(clock.UtcNow);
                RichTextAllowlist
                    .IsAllowed(policy.Content.Json, allowImages: false)
                    .Should()
                    .BeTrue();
                policy.Content.IsEmpty.Should().BeFalse();
            });
    }

    [Fact]
    public void BuildGraphDefaultOneUpcomingEventWaitsForItsActivitiesAndTheRestHaveFive()
    {
        var activitiesPerEvent = graph.Activities.GroupBy(a => a.EventId).ToList();

        activitiesPerEvent.Should().HaveCount(graph.Events.Count - 1);
        activitiesPerEvent.Should().OnlyContain(g => g.Take(6).Count() == 5);
        var withActivities = activitiesPerEvent.Select(g => g.Key).ToHashSet();
        graph
            .Events.Should()
            .ContainSingle(ev => !withActivities.Contains(ev.Id))
            .Which.Calendar.Start.Should()
            .BeAfter(clock.Today);
    }

    [Fact]
    public void BuildGraphDefaultEventSchedulesAreCoherent()
    {
        graph
            .Events.Should()
            .AllSatisfy(ev =>
            {
                ev.Calendar.End.Should().BeOnOrAfter(ev.Calendar.Start);
                ev.SignupWindow.EndsAt.Should().BeAfter(ev.SignupWindow.StartsAt);
                LocalDate(ev.SignupWindow.StartsAt).Should().BeOnOrBefore(ev.Calendar.End);
                ev.CreatedAt.Should().BeOnOrBefore(OpensAt(ev));
                ev.CreatedAt.Should().BeOnOrBefore(clock.UtcNow);
            });
    }

    [Fact]
    public void BuildGraphDefaultLeavesSixUpcomingEventsAndFinishesTheRest()
    {
        var upcoming = graph.Events.Where(e => e.Calendar.End >= clock.Today).ToList();
        var finished = graph.Events.Where(e => e.Calendar.End < clock.Today).ToList();

        upcoming.Should().HaveCount(6);
        finished.Should().HaveCount(15);
    }

    [Fact]
    public void BuildGraphDefaultReachesEveryEventStage()
    {
        graph
            .Events.Select(ev =>
                EventTimeline.StageAt(
                    ev.Calendar.End,
                    ev.SignupWindow.EarlyStartsAt,
                    ev.SignupWindow.StartsAt,
                    ev.SignupWindow.EndsAt,
                    clock.UtcNow,
                    clock.Today
                )
            )
            .Distinct()
            .Should()
            .BeEquivalentTo(Enum.GetValues<EventStage>());
    }

    [Fact]
    public void BuildGraphAnyDayShowsTheEventsAndNewsOfTwoYears()
    {
        graph
            .Events.Select(ev => ev.Calendar.Start.Year)
            .Distinct()
            .Should()
            .HaveCountGreaterThan(1);
        graph.News.Select(item => item.CreatedAt.Year).Distinct().Should().HaveCountGreaterThan(1);
    }

    [Fact]
    public void BuildGraphDefaultKeepsMoreResourcesThanOnePublicPage()
    {
        graph.Resources.Should().HaveCountGreaterThan(25);
    }

    [Fact]
    public void BuildGraphDefaultEarlySignupsBelongToEntitledPeople()
    {
        var earlyOnly = graph
            .Events.Where(ev => ev.SignupPhaseAt(clock.UtcNow) is SignupPhase.EarlyOnly)
            .Select(ev => ev.Id)
            .ToHashSet();
        var activities = graph
            .Activities.Where(activity => earlyOnly.Contains(activity.EventId))
            .ToList();
        var people = graph.Users.Append(administrator).ToDictionary(user => user.Id);

        activities.SelectMany(activity => activity.Assignments).Should().NotBeEmpty();
        activities
            .SelectMany(activity => activity.Assignments)
            .Select(assignment => people[assignment.UserId])
            .Should()
            .AllSatisfy(person =>
                EarlySignup
                    .IsEntitled(person, person.ParentId is { } guardian ? people[guardian] : null)
                    .Should()
                    .BeTrue()
            );
    }

    [Fact]
    public void BuildGraphDefaultActivitiesOfAnUpcomingEventOverlapWithAPersonInBoth()
    {
        var eventsById = graph.Events.ToDictionary(ev => ev.Id);
        var upcoming = graph
            .Activities.Where(activity =>
                activity.Assignments.Count > 0
                && eventsById[activity.EventId].Calendar.End >= clock.Today
            )
            .ToList();

        var overlapping = upcoming.SelectMany(first =>
            upcoming.Where(second =>
                first.Id != second.Id
                && first.EventId == second.EventId
                && first.Schedule.StartsAt < second.Schedule.EndsAt
                && second.Schedule.StartsAt < first.Schedule.EndsAt
                && first
                    .Assignments.Where(a => a.Status != AssignmentStatus.Denied)
                    .Select(a => a.UserId)
                    .Intersect(
                        second
                            .Assignments.Where(a => a.Status != AssignmentStatus.Denied)
                            .Select(a => a.UserId)
                    )
                    .Any()
            )
        );

        overlapping.Should().NotBeEmpty();
    }

    [Fact]
    public void BuildGraphDefaultPeopleTookPartInOneEventOrInMany()
    {
        var since = clock.Today.AddMonths(-12);
        var eventByActivity = graph.Activities.ToDictionary(a => a.Id, a => a.EventId);
        var eventsById = graph.Events.ToDictionary(ev => ev.Id);
        var eventsPerPerson = Assignments
            .Where(a =>
                a.Status == AssignmentStatus.Confirmed
                && eventsById[eventByActivity[a.ActivityId]].Calendar.End < clock.Today
                && eventsById[eventByActivity[a.ActivityId]].Calendar.Start >= since
            )
            .GroupBy(a => a.UserId)
            .Select(person => person.Select(a => eventByActivity[a.ActivityId]).Distinct().Count())
            .ToList();

        eventsPerPerson.Should().Contain(1).And.Contain(2);
        eventsPerPerson.Should().Contain(count => count >= 3 && count <= 5);
        eventsPerPerson.Should().Contain(count => count >= 6);
    }

    [Fact]
    public void BuildGraphDefaultFeaturesExactlyOneUpcomingEvent()
    {
        var featured = graph.Events.Where(e => e.Featured).ToList();

        featured.Should().ContainSingle();
        featured[0].Calendar.End.Should().BeOnOrAfter(clock.Today);
    }

    [Fact]
    public void BuildGraphDefaultFeaturesExactlyOneNewsItem()
    {
        graph.News.Should().ContainSingle(a => a.Featured);
    }

    [Fact]
    public void BuildGraphDefaultKeepsSomeUpcomingSignupsOpen()
    {
        var open = graph.Events.Where(e =>
            e.Calendar.End >= clock.Today
            && e.SignupWindow.StartsAt <= clock.UtcNow
            && e.SignupWindow.EndsAt >= clock.UtcNow
        );

        open.Should().NotBeEmpty();
    }

    [Fact]
    public void BuildGraphDefaultSignupTimestampsAreCoherent()
    {
        var eventByActivity = graph.Activities.ToDictionary(a => a.Id, a => a.EventId);
        var eventsById = graph.Events.ToDictionary(e => e.Id);

        Assignments
            .Should()
            .AllSatisfy(assignment =>
            {
                var ev = eventsById[eventByActivity[assignment.ActivityId]];
                assignment.CreatedAt.Should().BeOnOrAfter(ev.CreatedAt);
                assignment.CreatedAt.Should().BeOnOrBefore(ev.SignupWindow.EndsAt);
                assignment.CreatedAt.Should().BeOnOrBefore(clock.UtcNow);
            });
    }

    [Fact]
    public void BuildGraphDefaultEveryEventReferencesSeededTermsDocument()
    {
        var termsDocumentIds = graph.TermsDocuments.Select(t => t.Id).ToHashSet();
        var eventIds = graph.Events.Select(e => e.Id).ToHashSet();
        var referencedIds = EventTermsDocuments.Select(d => d.TermsDocumentId).ToHashSet();

        graph.TermsDocuments.Select(t => t.Name).Should().OnlyHaveUniqueItems();
        EventTermsDocuments
            .Select(d => d.EventId)
            .ToHashSet()
            .Should()
            .BeEquivalentTo(eventIds, "every event links the seeded terms documents");
        EventTermsDocuments
            .Should()
            .OnlyContain(d =>
                d.IsRequired
                == (
                    graph.TermsDocuments.Single(t => t.Id == d.TermsDocumentId).Kind
                    == TermsDocumentKind.Conditions
                )
            );
        graph
            .TermsDocuments.Select(t => t.Kind)
            .Should()
            .BeEquivalentTo([TermsDocumentKind.Conditions, TermsDocumentKind.Consent]);
        referencedIds.Should().BeEquivalentTo(termsDocumentIds);
    }

    [Fact]
    public void BuildGraphDefaultEachEventReferencesExistingCategory()
    {
        var categoryIds = graph.CategoryTypes.Select(c => c.Id).ToHashSet();
        var linkedEventIds = EventCategories.Select(x => x.EventId).ToHashSet();

        graph.Events.Should().OnlyContain(ev => linkedEventIds.Contains(ev.Id));
        EventCategories.Should().OnlyContain(x => categoryIds.Contains(x.EventCategoryTypeId));
    }

    [Fact]
    public void BuildGraphDefaultActivitiesFallWithinEventRange()
    {
        var eventsById = graph.Events.ToDictionary(e => e.Id);

        graph
            .Activities.Should()
            .AllSatisfy(activity =>
            {
                var ev = eventsById[activity.EventId];
                activity.Schedule.EndsAt.Should().BeAfter(activity.Schedule.StartsAt);
                LocalDate(activity.Schedule.StartsAt).Should().BeOnOrAfter(ev.Calendar.Start);
                LocalDate(activity.Schedule.EndsAt).Should().BeOnOrBefore(ev.Calendar.End);
            });
    }

    [Fact]
    public void BuildGraphDefaultEachActivityHasFiveDistinctUsers()
    {
        var openEventIds = graph
            .Events.Where(ev => OpensAt(ev) < clock.UtcNow)
            .Select(ev => ev.Id)
            .ToHashSet();
        var byActivity = Assignments.GroupBy(x => x.ActivityId).ToList();

        byActivity
            .Should()
            .HaveCount(graph.Activities.Count(activity => openEventIds.Contains(activity.EventId)));
        byActivity
            .Should()
            .OnlyContain(g => g.Select(x => x.UserId).Distinct().Take(6).Count() == 5);
    }

    [Fact]
    public void BuildGraphDefaultSignupsFallInsideTheOpenSignupWindow()
    {
        var events = graph.Events.ToDictionary(ev => ev.Id);

        graph
            .Activities.Where(activity => activity.Assignments.Count > 0)
            .Should()
            .OnlyContain(activity =>
                OpensAt(events[activity.EventId]) < clock.UtcNow
                && activity.Assignments.All(assignment =>
                    assignment.CreatedAt >= OpensAt(events[activity.EventId])
                    && assignment.CreatedAt <= events[activity.EventId].SignupWindow.EndsAt
                    && assignment.CreatedAt <= clock.UtcNow
                )
            );
        graph
            .Activities.Where(activity => OpensAt(events[activity.EventId]) >= clock.UtcNow)
            .Should()
            .OnlyContain(activity => activity.Assignments.Count == 0);
    }

    [Fact]
    public void BuildGraphDefaultEachActivityHasExactlyOneLeader()
    {
        var byActivity = Assignments.GroupBy(x => x.ActivityId).ToList();

        byActivity
            .Should()
            .OnlyContain(g => g.Where(x => x.Role == ActivityRole.Leader).Take(2).Count() == 1);
    }

    [Fact]
    public void BuildGraphDefaultLeaderAssignmentsBelongToMemberTypeUsers()
    {
        var memberIds = graph
            .Users.Where(u => u.UserType == UserType.Member)
            .Select(u => u.Id)
            .Append(administrator.Id)
            .ToHashSet();

        var leaders = Assignments.Where(x => x.Role == ActivityRole.Leader).ToList();

        leaders.Should().NotBeEmpty();
        leaders.Should().OnlyContain(x => memberIds.Contains(x.UserId));
    }

    [Fact]
    public void BuildGraphDefaultAssignmentsHaveUniqueKeysAndKnownUsers()
    {
        var userIds = graph.Users.Select(u => u.Id).Append(administrator.Id).ToHashSet();

        Assignments.Select(x => (x.UserId, x.ActivityId, x.Role)).Should().OnlyHaveUniqueItems();
        Assignments.Should().OnlyContain(x => userIds.Contains(x.UserId));
    }

    [Fact]
    public void BuildGraphDefaultRoleCapacitiesAreDeterministicAndFromTheCatalog()
    {
        var catalog = new HashSet<ActivityRole>
        {
            ActivityRole.Leader,
            ActivityRole.Volunteer,
            ActivityRole.Participant,
        };
        var withCapacities = graph.Activities.Where(a => a.RoleCapacities.Count > 0).ToList();

        withCapacities.Should().NotBeEmpty();
        graph.Activities.Should().Contain(a => a.RoleCapacities.Count == 0);
        withCapacities
            .SelectMany(a => a.RoleCapacities)
            .Should()
            .OnlyContain(c => c.DesiredCount >= 1 && catalog.Contains(c.Role));
        withCapacities
            .Should()
            .AllSatisfy(a => a.RoleCapacities.Select(c => c.Role).Should().OnlyHaveUniqueItems());
    }

    [Fact]
    public void BuildGraphDefaultSomeActivitiesExceedTheirDesiredCounts()
    {
        var overSubscribed = graph.Activities.Where(activity =>
            activity.RoleCapacities.Any(capacity =>
                Assignments
                    .Where(x =>
                        x.ActivityId == activity.Id
                        && x.Role == capacity.Role
                        && x.Status != AssignmentStatus.Denied
                    )
                    .Skip(capacity.DesiredCount)
                    .Any()
            )
        );

        overSubscribed.Should().NotBeEmpty();
    }

    [Fact]
    public void BuildGraphDefaultStaffAreMembersAndTheAdministratorKeepsDataProtection()
    {
        var staff = graph.Users.Where(u => u.StaffRole != StaffRole.None).ToList();

        staff
            .Select(u => u.StaffRole)
            .Should()
            .Contain(StaffRole.Editor)
            .And.Contain(StaffRole.Administrator);
        staff
            .Should()
            .OnlyContain(u => u.UserType == UserType.Member && u.Status == UserStatus.Active);
        graph.Users.Should().NotContain(u => u.IsPrivacyOfficer);
    }

    [Fact]
    public void BuildGraphDefaultOnlyStaffUseAnAuthenticator()
    {
        graph
            .Users.Where(u => u.TwoFactorMethod == TwoFactorMethod.Authenticator)
            .Should()
            .NotBeEmpty()
            .And.OnlyContain(u => u.StaffRole == StaffRole.Administrator);
    }

    [Fact]
    public void BuildGraphDefaultEmailsAndPhonesAreUnique()
    {
        graph
            .Users.Where(u => u.Email is not null)
            .Select(u => u.Email)
            .Should()
            .OnlyHaveUniqueItems();
        graph
            .Users.Where(u => u.Phone is not null)
            .Select(u => u.Phone)
            .Should()
            .OnlyHaveUniqueItems();
    }

    [Fact]
    public void BuildGraphDefaultAdultsHaveUniqueValidNationalIdsAndNoBirthDate()
    {
        var adults = graph.Users.Where(u => u.ParentId is null).ToList();

        adults.Should().NotBeEmpty();
        adults
            .Should()
            .AllSatisfy(adult =>
            {
                adult.BirthDate.Should().BeNull();
                adult.NationalId!.Value.Should().HaveLength(9);
                SpanishNationalId.IsValid(adult.NationalId!.Value).Should().BeTrue();
            });
        adults.Select(u => u.NationalId).Should().OnlyHaveUniqueItems();
        adults.Should().Contain(u => u.NewsConsent);
        adults.Should().Contain(u => !u.NewsConsent);
    }

    [Fact]
    public void BuildGraphDefaultAdultsAreVerifiedAccountsOfEveryTypeThatCanSignIn()
    {
        var adults = graph.Users.Where(u => u.ParentId is null).ToList();

        adults.Should().NotBeEmpty();
        adults
            .Should()
            .AllSatisfy(adult =>
            {
                adult.Status.Should().Be(UserStatus.Active);
                adult.CanSignIn.Should().BeTrue();
                adult.VerificationCode.Hash.Should().BeNull();
                adult.LastLoginAt.Should().NotBeNull().And.BeOnOrBefore(clock.UtcNow);
            });
        adults
            .Select(u => u.UserType)
            .Distinct()
            .Should()
            .BeEquivalentTo([UserType.Member, UserType.Sponsor, UserType.Participant]);
    }

    [Fact]
    public void BuildGraphAnotherDayChildrenAreStillMinorsOnThatDay()
    {
        var later = new TestClock(
            new DateTimeOffset(2040, 3, 15, 10, 0, 0, TimeSpan.Zero),
            new DateOnly(2040, 3, 15)
        );

        var children = DemoDataSeeder
            .BuildGraph(later, new FakePasswordHasher(), administrator)
            .Users.Where(u => u.ParentId is not null)
            .ToList();

        children.Should().NotBeEmpty();
        children
            .Should()
            .AllSatisfy(child =>
            {
                child.BirthDate.Should().NotBeNull();
                child.BirthDate!.Value.IsMinor(later.Today).Should().BeTrue();
                child.BirthDate.Value.AgeOn(later.Today).Should().BeInRange(4, 14);
            });
    }

    [Fact]
    public void BuildGraphDefaultChildrenAreDependentParticipantsWithoutCredentials()
    {
        var guardianIds = graph
            .Users.Where(u => u.ParentId is null)
            .Select(u => u.Id)
            .Append(administrator.Id)
            .ToHashSet();
        var children = graph.Users.Where(u => u.ParentId is not null).ToList();

        children.Should().NotBeEmpty();
        children
            .Should()
            .AllSatisfy(child =>
            {
                child.Email.Should().BeNull();
                child.Phone.Should().BeNull();
                child.PasswordHash.Should().BeNull();
                child.Status.Should().Be(UserStatus.Dependent);
                child.UserType.Should().Be(UserType.Participant);
                child.BirthDate.Should().NotBeNull();
                child.BirthDate!.Value.Year.Should().BeGreaterThan(2008);
                child.NationalId.Should().BeNull();
                child.NewsConsent.Should().BeFalse();
                guardianIds.Should().Contain(child.ParentId!.Value);
            });
    }

    [Fact]
    public void BuildGraphDefaultAdministratorHasTwoChildrenSignedUpForPastAndUpcomingActivities()
    {
        var eventByActivity = graph.Activities.ToDictionary(a => a.Id, a => a.EventId);
        var eventsById = graph.Events.ToDictionary(e => e.Id);
        var children = graph.Users.Where(u => u.ParentId == administrator.Id).ToList();

        children.Should().HaveCount(2);
        children
            .Should()
            .AllSatisfy(child =>
            {
                var signups = Assignments
                    .Where(a => a.UserId == child.Id)
                    .Select(a => (a.Status, Event: eventsById[eventByActivity[a.ActivityId]]))
                    .ToList();
                signups
                    .Should()
                    .Contain(
                        s =>
                            s.Status == AssignmentStatus.Confirmed
                            && s.Event.Calendar.End < clock.Today,
                        "the child took part in finished events"
                    );
                signups
                    .Should()
                    .Contain(
                        s =>
                            s.Status == AssignmentStatus.Confirmed
                            && s.Event.Calendar.End >= clock.Today,
                        "the child is signed up for upcoming events"
                    );
            });
    }

    [Fact]
    public void BuildGraphDefaultAdministratorSignsUpWithEveryStatusAndLeadsAnUpcomingActivity()
    {
        var eventsById = graph.Events.ToDictionary(e => e.Id);
        var own = graph
            .Activities.SelectMany(activity =>
                activity
                    .Assignments.Where(a => a.UserId == administrator.Id)
                    .Select(a => (a.Status, a.Role, Event: eventsById[activity.EventId]))
            )
            .ToList();

        own.Select(signup => signup.Status)
            .Distinct()
            .Should()
            .BeEquivalentTo(Enum.GetValues<AssignmentStatus>());
        own.Should()
            .Contain(signup =>
                signup.Role == ActivityRole.Leader
                && signup.Status == AssignmentStatus.Confirmed
                && signup.Event.Calendar.End >= clock.Today
            );
    }

    [Fact]
    public void BuildGraphDefaultAdministratorRatedAFinishedEventAndAnotherWaitsForItsRating()
    {
        var eventsById = graph.Events.ToDictionary(e => e.Id);
        var attended = graph
            .Activities.Where(activity =>
                eventsById[activity.EventId].Calendar.End < clock.Today
                && activity.Assignments.Any(a =>
                    a.UserId == administrator.Id && a.Status == AssignmentStatus.Confirmed
                )
            )
            .Select(activity => activity.EventId)
            .Distinct()
            .ToList();
        var rated = graph
            .Ratings.Where(rating => rating.UserId == administrator.Id)
            .Select(rating => rating.EventId)
            .ToList();

        rated.Should().ContainSingle();
        attended.Should().Contain(rated).And.HaveCountGreaterThan(rated.Count);
    }

    [Fact]
    public void BuildGraphDefaultEverySignedUpPersonDecidedBothDocumentsOfTheirEvent()
    {
        var eventByActivity = graph.Activities.ToDictionary(a => a.Id, a => a.EventId);
        var signedUp = Assignments
            .Select(a => (EventId: eventByActivity[a.ActivityId], a.UserId))
            .Distinct()
            .ToList();

        graph.TermsDecisions.Should().HaveCount(signedUp.Count * graph.TermsDocuments.Count);
        graph
            .TermsDecisions.Select(d => (d.EventId, d.UserId))
            .Distinct()
            .Should()
            .BeEquivalentTo(signedUp);
        graph
            .TermsDecisions.Select(d => (d.EventId, d.UserId, d.TermsDocumentId))
            .Should()
            .OnlyHaveUniqueItems();
    }

    [Fact]
    public void BuildGraphDefaultConditionsAreAcceptedWithoutSignatureOnTheVersionOfTheirTime()
    {
        var conditions = graph.TermsDocuments.Single(t => t.Kind == TermsDocumentKind.Conditions);
        var decisions = graph
            .TermsDecisions.Where(d => d.TermsDocumentId == conditions.Id)
            .ToList();

        conditions.Version.Should().Be(TermsDocument.FirstVersion + 1);
        conditions.PreviousVersions.Should().ContainSingle();
        decisions.Should().OnlyContain(d => d.Accepted && d.Signature == null);
        decisions
            .Select(d => d.TermsDocumentVersion)
            .Distinct()
            .Should()
            .BeEquivalentTo([TermsDocument.FirstVersion, conditions.Version]);
    }

    [Fact]
    public void BuildGraphDefaultConsentsAreGivenDeclinedOrWithdrawnWithTheNoticeAlreadySent()
    {
        var consent = graph.TermsDocuments.Single(t => t.Kind == TermsDocumentKind.Consent);
        var decisions = graph.TermsDecisions.Where(d => d.TermsDocumentId == consent.Id).ToList();

        decisions.Should().OnlyContain(d => !d.WithdrawalNoticePending);
        decisions.Should().OnlyContain(d => d.Accepted == (d.Signature != null));
        decisions.Should().OnlyContain(d => d.DecidedAt <= clock.UtcNow);
        decisions.Should().Contain(d => d.Accepted);
        decisions.Should().Contain(d => !d.Accepted && d.Changes.Count == 1);
        decisions
            .Should()
            .Contain(d => !d.Accepted && d.Changes.Count == 2 && d.Changes.First().Accepted);
    }

    [Fact]
    public void BuildGraphDefaultGuardiansDecideForMinorsExceptTheConsentsFromFourteen()
    {
        var people = graph.Users.Append(administrator).ToDictionary(user => user.Id);
        var ofMinors = graph
            .TermsDecisions.Where(d => people[d.UserId].ParentId is not null)
            .ToList();

        ofMinors.Should().NotBeEmpty();
        ofMinors
            .Where(d => d.TermsDocumentId == graph.TermsDocuments[0].Id)
            .Should()
            .OnlyContain(d => d.DecidedById == people[d.UserId].ParentId);
        ofMinors.Should().Contain(d => d.DecidedById == d.UserId);
        graph
            .TermsDecisions.Where(d => people[d.UserId].ParentId is null)
            .Should()
            .OnlyContain(d => d.DecidedById == d.UserId);
    }

    [Fact]
    public void BuildGraphDefaultAdministratorHouseholdShowsEveryConsentState()
    {
        var household = graph
            .Users.Where(user => user.ParentId == administrator.Id)
            .Select(user => user.Id)
            .Append(administrator.Id)
            .ToHashSet();
        var consent = graph.TermsDocuments.Single(t => t.Kind == TermsDocumentKind.Consent);
        var decisions = graph
            .TermsDecisions.Where(d =>
                household.Contains(d.UserId) && d.TermsDocumentId == consent.Id
            )
            .ToList();

        decisions.Should().Contain(d => d.Accepted);
        decisions.Should().Contain(d => !d.Accepted && d.Changes.Count == 1);
        decisions.Should().Contain(d => !d.Accepted && d.Changes.Count == 2);
    }

    [Fact]
    public void BuildGraphDefaultChildrenReachTheYoungestProfileOfTheDashboard()
    {
        var children = graph.Users.Where(u => u.ParentId is not null).ToList();

        children.Should().Contain(child => child.BirthDate!.Value.AgeOn(clock.Today) <= 5);
        children.Should().Contain(child => child.Gender == Gender.PreferNotToSay);
    }

    [Fact]
    public void BuildGraphDefaultSomeAdultsHaveASecondaryPhone()
    {
        var adults = graph.Users.Where(u => u.ParentId is null).ToList();

        adults.Should().Contain(u => u.SecondaryPhone != null);
        adults.Should().Contain(u => u.SecondaryPhone == null);
    }

    [Fact]
    public void BuildGraphDefaultFileIdsAreUniqueAndUploadedByTheDemoContentAuthor()
    {
        var demoAuthor = graph.Users.Single(u => u.FirstName == "Lucía");

        graph.Files.Select(f => f.Id).Should().OnlyHaveUniqueItems();
        demoAuthor.StaffRole.Should().Be(StaffRole.Editor);
        graph.Files.Should().OnlyContain(f => f.UploadedBy == demoAuthor.Id);
    }

    [Fact]
    public void BuildGraphDefaultEveryThumbnailReferencesSeededFile()
    {
        var fileIds = graph.Files.Select(f => f.Id).ToHashSet();

        graph.Events.Should().OnlyContain(e => fileIds.Contains(e.ThumbnailId));
        graph.Activities.Should().OnlyContain(a => fileIds.Contains(a.ThumbnailId));
        graph.News.Should().OnlyContain(a => fileIds.Contains(a.ThumbnailId));
        graph.Resources.Should().OnlyContain(r => fileIds.Contains(r.ThumbnailId));
        graph.Partners.Should().OnlyContain(p => fileIds.Contains(p.ThumbnailId));
    }

    [Fact]
    public void BuildGraphDefaultGivesEveryPartnerLogoItsOwnHue()
    {
        graph.LogoHues.Keys.Should().BeEquivalentTo(graph.Partners.Select(p => p.ThumbnailId));
        graph.LogoHues.Values.Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void BuildGraphDefaultEmbeddedEventImagesReferenceSeededFiles()
    {
        var fileIds = graph.Files.Select(f => f.Id).ToHashSet();

        graph
            .Events.Should()
            .AllSatisfy(ev =>
            {
                var referenced = RichTextFileReferences.Extract(ev.Description);
                referenced.Should().NotBeEmpty();
                referenced.Should().OnlyContain(id => fileIds.Contains(id));
            });
    }

    [Fact]
    public void BuildGraphDefaultRichTextDescriptionsAreValidJsonDocuments()
    {
        var richText = graph
            .Events.Select(e => e.Description)
            .Concat(graph.News.Select(a => a.Description))
            .Concat(graph.Resources.Where(r => r.Url is null).Select(r => r.Description))
            .Concat(graph.TermsDocuments.Select(t => t.Description));

        richText
            .Should()
            .AllSatisfy(value =>
            {
                using var doc = JsonDocument.Parse(value.Json);
                doc.RootElement.GetProperty("type").GetString().Should().Be("doc");
            });
    }

    [Fact]
    public void BuildGraphDefaultRatingsOnlyTargetFinishedEvents()
    {
        var eventsById = graph.Events.ToDictionary(e => e.Id);

        graph.Ratings.Should().NotBeEmpty();
        graph
            .Ratings.Should()
            .AllSatisfy(rating =>
                eventsById[rating.EventId].Calendar.End.Should().BeBefore(clock.Today)
            );
    }

    [Fact]
    public void BuildGraphDefaultSomeFinishedEventsHaveNoRatings()
    {
        var ratedEventIds = graph.Ratings.Select(r => r.EventId).ToHashSet();
        var finished = graph.Events.Where(e => e.Calendar.End < clock.Today).ToList();

        finished.Should().Contain(ev => ratedEventIds.Contains(ev.Id));
        finished.Should().Contain(ev => !ratedEventIds.Contains(ev.Id));
    }

    [Fact]
    public void BuildGraphDefaultRatingsMixAnsweredAndBlankOpinions()
    {
        graph.Ratings.Should().Contain(r => r.MostLiked == null);
        graph.Ratings.Should().Contain(r => r.MostLiked != null);
        graph.Ratings.Should().Contain(r => r.Score == null);
    }

    [Fact]
    public void BuildGraphDefaultResourcesMatchTheirTypeContract()
    {
        var external = graph.Resources.Where(r => r.Url is not null).ToList();
        var internals = graph.Resources.Where(r => r.Url is null).ToList();

        external.Should().NotBeEmpty();
        external
            .Should()
            .AllSatisfy(r =>
            {
                r.ResourceType.Should().Be(ResourceType.External);
                r.Description.Json.Should().Be("{}");
                Uri.TryCreate(r.Url, UriKind.Absolute, out var uri).Should().BeTrue();
                uri!.Scheme.Should().Be(Uri.UriSchemeHttps);
            });

        internals.Should().NotBeEmpty();
        internals
            .Should()
            .AllSatisfy(r =>
            {
                r.ResourceType.Should().Be(ResourceType.Internal);
                r.Description.IsEmpty.Should().BeFalse();
            });
    }
}
