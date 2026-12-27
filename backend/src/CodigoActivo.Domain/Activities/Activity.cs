using CodigoActivo.Domain.Events;
using CodigoActivo.Domain.Files;
using CodigoActivo.Domain.Users;

namespace CodigoActivo.Domain.Activities;

/// <summary>
/// Activity of an event that people sign up to. It owns the desired number of people per role and
/// the signups: a person holds at most one signup per activity, which starts as requested and is
/// later confirmed or denied.
/// </summary>
public class Activity : AuditableEntity<ActivityId>
{
    private readonly List<ActivityRoleCapacity> roleCapacities = [];
    private readonly List<Assignment> assignments = [];

    private Activity() { }

    /// <summary>
    /// Gets the title displayed to users.
    /// </summary>
    public string Title { get; private set; } = string.Empty;

    /// <summary>
    /// Gets the plain-text description.
    /// </summary>
    public string Description { get; private set; } = string.Empty;

    /// <summary>
    /// Gets where the activity takes place.
    /// </summary>
    public string Location { get; private set; } = string.Empty;

    /// <summary>
    /// Gets when the activity starts and ends, in UTC.
    /// </summary>
    public ActivitySchedule Schedule =>
        ActivitySchedule.FromStored(ActivityStartsAt, ActivityEndsAt);

    /// <summary>
    /// Gets the identifier of the event the activity belongs to.
    /// </summary>
    public EventId EventId { get; private set; }

    /// <summary>
    /// Gets whether the activity takes place in person or online.
    /// </summary>
    public ActivityModality Modality { get; private set; }

    /// <summary>
    /// Gets the identifier of the thumbnail file.
    /// </summary>
    public StoredFileId ThumbnailId { get; private set; }

    /// <summary>
    /// Gets the desired number of people per role.
    /// </summary>
    public IReadOnlyCollection<ActivityRoleCapacity> RoleCapacities => roleCapacities;

    /// <summary>
    /// Gets the signups of the activity.
    /// </summary>
    public IReadOnlyCollection<Assignment> Assignments => assignments;

    private DateTimeOffset ActivityStartsAt { get; set; }

    private DateTimeOffset ActivityEndsAt { get; set; }

    /// <summary>
    /// Creates an activity in an event and raises <see cref="ActivityCreated"/>.
    /// </summary>
    /// <param name="eventId">Identifier of the event.</param>
    /// <param name="details">Title, description, place, modality and thumbnail.</param>
    /// <param name="schedule">When the activity takes place.</param>
    /// <param name="capacities">Desired number of people per role.</param>
    /// <param name="authorId">Identifier of the user who creates it.</param>
    /// <param name="now">Current time.</param>
    /// <returns>The new activity.</returns>
    public static Activity Create(
        EventId eventId,
        ActivityDetails details,
        ActivitySchedule schedule,
        RoleCapacityPlan capacities,
        UserId authorId,
        DateTimeOffset now
    )
    {
        var activity = new Activity { EventId = eventId };
        activity.Apply(details, schedule, capacities);
        activity.RecordCreation(authorId, now);
        activity.Raise(new ActivityCreated(activity.Id));
        return activity;
    }

    /// <summary>
    /// Replaces the activity, keeping its signups, and raises <see cref="ActivityUpdated"/>, which
    /// releases the previous thumbnail when it was replaced.
    /// </summary>
    /// <param name="details">New title, description, place, modality and thumbnail.</param>
    /// <param name="schedule">When the activity takes place from now on.</param>
    /// <param name="capacities">Desired number of people per role from now on.</param>
    /// <param name="editorId">Identifier of the user who edits it.</param>
    /// <param name="now">Current time.</param>
    public void Update(
        ActivityDetails details,
        ActivitySchedule schedule,
        RoleCapacityPlan capacities,
        UserId editorId,
        DateTimeOffset now
    )
    {
        var previousThumbnailId = ThumbnailId;
        Apply(details, schedule, capacities);
        RecordUpdate(editorId, now);
        Raise(
            new ActivityUpdated(Id, previousThumbnailId == ThumbnailId ? [] : [previousThumbnailId])
        );
    }

    /// <summary>
    /// Tells whether the activity has already begun, after which only an administrator can sign
    /// people up for it or withdraw them from it.
    /// </summary>
    /// <param name="now">Current time.</param>
    /// <returns><see langword="true"/> from the moment the activity starts.</returns>
    public bool HasStartedBy(DateTimeOffset now)
    {
        return now >= ActivityStartsAt;
    }

    /// <summary>
    /// Finds the signup of a person.
    /// </summary>
    /// <param name="userId">Identifier of the person.</param>
    /// <returns>The signup, or <see langword="null"/> when the person is not signed up.</returns>
    public Assignment? AssignmentOf(UserId userId)
    {
        return assignments.FirstOrDefault(assignment => assignment.UserId == userId);
    }

    /// <summary>
    /// Tells whether a person may still sign up, which a person already signed up may not.
    /// </summary>
    /// <param name="userId">Identifier of the person.</param>
    /// <returns>
    /// Success, or <see cref="DomainErrorCode.ActivityAssignmentAlreadyExists"/> when the person is
    /// already signed up.
    /// </returns>
    public Result EnsureMaySignUp(UserId userId)
    {
        return AssignmentOf(userId) is null
            ? Result.Success()
            : Error.Conflict(DomainErrorCode.ActivityAssignmentAlreadyExists);
    }

    /// <summary>
    /// Signs a person up with a role, pending a decision, and raises
    /// <see cref="AssignmentRequested"/>.
    /// </summary>
    /// <param name="userId">Identifier of the person.</param>
    /// <param name="role">Role asked for.</param>
    /// <param name="now">Current time.</param>
    /// <returns>
    /// Success, or <see cref="DomainErrorCode.ActivityAssignmentAlreadyExists"/> when the person is
    /// already signed up.
    /// </returns>
    public Result RequestAssignment(UserId userId, ActivityRole role, DateTimeOffset now)
    {
        var allowed = EnsureMaySignUp(userId);
        if (allowed.IsFailure)
        {
            return allowed;
        }

        assignments.Add(new Assignment(userId, Id, role, AssignmentStatus.Requested, now));
        Raise(new AssignmentRequested(Id, userId, role));
        return Result.Success();
    }

    /// <summary>
    /// Removes the signup of a person and raises <see cref="AssignmentWithdrawn"/>.
    /// </summary>
    /// <param name="userId">Identifier of the person.</param>
    /// <returns>
    /// Success, or <see cref="DomainErrorCode.ActivityAssignmentNotFound"/> when the person is not
    /// signed up.
    /// </returns>
    public Result Unassign(UserId userId)
    {
        var assignment = AssignmentOf(userId);
        if (assignment is null)
        {
            return Error.NotFound(DomainErrorCode.ActivityAssignmentNotFound);
        }

        assignments.Remove(assignment);
        Raise(new AssignmentWithdrawn(Id, userId));
        return Result.Success();
    }

    /// <summary>
    /// Moves the signup of a person to another role, keeping its status and date, and raises
    /// <see cref="AssignmentRoleChanged"/> when the role changes.
    /// </summary>
    /// <param name="userId">Identifier of the signed-up person.</param>
    /// <param name="role">New role.</param>
    /// <returns>
    /// Whether the role changed, or <see cref="DomainErrorCode.ActivityAssignmentNotFound"/> when
    /// the person is not signed up.
    /// </returns>
    public Result<bool> ChangeAssignmentRole(UserId userId, ActivityRole role)
    {
        var assignment = AssignmentOf(userId);
        if (assignment is null)
        {
            return Error.NotFound(DomainErrorCode.ActivityAssignmentNotFound);
        }

        if (assignment.Role == role)
        {
            return false;
        }

        assignment.ChangeRole(role);
        Raise(new AssignmentRoleChanged(Id, userId, role));
        return true;
    }

    /// <summary>
    /// Changes the status of the signup of a person and raises
    /// <see cref="AssignmentStatusChanged"/> when the status changes.
    /// </summary>
    /// <param name="userId">Identifier of the signed-up person.</param>
    /// <param name="reviewedRole">
    /// Role the signup had when it was reviewed: the person may have signed up again with another
    /// one since.
    /// </param>
    /// <param name="status">New status.</param>
    /// <returns>
    /// The status the signup had before,
    /// <see cref="DomainErrorCode.ActivityAssignmentNotFound"/> when the person is not signed up,
    /// or <see cref="DomainErrorCode.ActivityAssignmentRoleChanged"/> when the role is another one.
    /// </returns>
    public Result<AssignmentStatus> ChangeAssignmentStatus(
        UserId userId,
        ActivityRole reviewedRole,
        AssignmentStatus status
    )
    {
        var assignment = AssignmentOf(userId);
        if (assignment is null)
        {
            return Error.NotFound(DomainErrorCode.ActivityAssignmentNotFound);
        }

        if (assignment.Role != reviewedRole)
        {
            return Error.Conflict(DomainErrorCode.ActivityAssignmentRoleChanged);
        }

        var previous = assignment.Status;
        assignment.ChangeStatus(status);
        if (previous != status)
        {
            Raise(new AssignmentStatusChanged(Id, userId, previous, status, assignment.Role));
        }

        return previous;
    }

    /// <summary>
    /// Raises <see cref="ActivityDeleted"/> before the activity is removed, so its thumbnail is
    /// released once it is gone.
    /// </summary>
    public void Delete()
    {
        Raise(new ActivityDeleted(Id, [ThumbnailId]));
    }

    private void Apply(
        ActivityDetails details,
        ActivitySchedule schedule,
        RoleCapacityPlan capacities
    )
    {
        ArgumentNullException.ThrowIfNull(details);
        ArgumentNullException.ThrowIfNull(schedule);
        ArgumentNullException.ThrowIfNull(capacities);

        Title = details.Title.Trim();
        Description = details.Description;
        Location = details.Location.Trim();
        Modality = details.Modality;
        ThumbnailId = details.ThumbnailId;
        ActivityStartsAt = schedule.StartsAt;
        ActivityEndsAt = schedule.EndsAt;
        SyncRoleCapacities(capacities);
    }

    private void SyncRoleCapacities(RoleCapacityPlan plan)
    {
        var desiredByRole = plan.Items.ToDictionary(item => item.Role, item => item.DesiredCount);
        roleCapacities.RemoveAll(capacity => !desiredByRole.ContainsKey(capacity.Role));

        foreach (var (role, desiredCount) in desiredByRole)
        {
            var existing = roleCapacities.FirstOrDefault(capacity => capacity.Role == role);
            if (existing is null)
            {
                roleCapacities.Add(new ActivityRoleCapacity(Id, role, desiredCount));
            }
            else
            {
                existing.Resize(desiredCount);
            }
        }
    }
}
