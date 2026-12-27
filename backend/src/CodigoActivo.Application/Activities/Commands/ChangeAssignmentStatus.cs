using CodigoActivo.Domain.Activities;
using CodigoActivo.Domain.Users;

namespace CodigoActivo.Application.Activities.Commands;

/// <summary>
/// Carries the input required to change the status of a person signed up to an activity.
/// </summary>
/// <param name="ActivityId">Identifier of the activity.</param>
/// <param name="UserId">Identifier of the person.</param>
/// <param name="ReviewedRole">Role of the signup the decision is about.</param>
/// <param name="Status">New status.</param>
public sealed record ChangeAssignmentStatusCommand(
    ActivityId ActivityId,
    UserId UserId,
    ActivityRole ReviewedRole,
    AssignmentStatus Status
) : ICommand<Result>, IRoutineCommand;

/// <summary>
/// Executes the command to change the status of a person signed up to an activity. When the status
/// changes to confirmed or denied, the person, or their guardian, is emailed the decision once the
/// change is committed.
/// </summary>
/// <param name="activities">Repository used to persist and retrieve activities.</param>
public sealed class ChangeAssignmentStatusCommandHandler(IActivityRepository activities)
    : ICommandHandler<ChangeAssignmentStatusCommand, Result>
{
    /// <summary>
    /// Handles the request to change the status of a person signed up to an activity.
    /// </summary>
    /// <param name="command">Command containing the operation input.</param>
    /// <param name="ct">Cancellation token used to stop the asynchronous operation.</param>
    /// <returns>
    /// A task whose result reports success,
    /// <see cref="DomainErrorCode.ActivityAssignmentNotFound"/> when the activity or the signup is
    /// missing, or <see cref="DomainErrorCode.ActivityAssignmentRoleChanged"/> when the signup no
    /// longer has the reviewed role.
    /// </returns>
    public async Task<Result> HandleAsync(
        ChangeAssignmentStatusCommand command,
        CancellationToken ct = default
    )
    {
        ArgumentNullException.ThrowIfNull(command);

        var activity = await activities.GetByIdAsync(command.ActivityId, ct);
        if (activity is null)
        {
            return Error.NotFound(DomainErrorCode.ActivityAssignmentNotFound);
        }

        return activity.ChangeAssignmentStatus(
            command.UserId,
            command.ReviewedRole,
            command.Status
        );
    }
}
