using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using CodigoActivo.Application.Common.Validation;
using CodigoActivo.Application.News.Commands;
using CodigoActivo.Domain.Files;
using CodigoActivo.Domain.News;

namespace CodigoActivo.API.News.Contracts;

/// <summary>
/// Contains the client-supplied data used to create a news item.
/// </summary>
/// <param name="Title">Headline.</param>
/// <param name="Subtitle">Line shown below the headline.</param>
/// <param name="Description">Body as rich text JSON within the rich text allowlist.</param>
/// <param name="ThumbnailId">Identifier of the uploaded thumbnail file, which must exist.</param>
public record CreateNewsItemRequest(
    [Required] [MaxLength(200)] string Title,
    [Required] [MaxLength(300)] string Subtitle,
    [MaxLength(RichTextAllowlist.MaxJsonLength)] string Description,
    [property: JsonRequired] Guid ThumbnailId
)
{
    /// <summary>
    /// Builds the command that creates the news item.
    /// </summary>
    /// <returns>The command.</returns>
    public CreateNewsItemCommand ToCommand()
    {
        return new CreateNewsItemCommand(
            Title,
            Subtitle,
            Description,
            StoredFileId.From(ThumbnailId)
        );
    }
}

/// <summary>
/// Contains the client-supplied data that replaces every editable field of a news item.
/// </summary>
/// <param name="Title">Headline.</param>
/// <param name="Subtitle">Line shown below the headline.</param>
/// <param name="Description">Body as rich text JSON within the rich text allowlist.</param>
/// <param name="ThumbnailId">Identifier of the uploaded thumbnail file, which must exist.</param>
public record UpdateNewsItemRequest(
    [Required] [MaxLength(200)] string Title,
    [Required] [MaxLength(300)] string Subtitle,
    [MaxLength(RichTextAllowlist.MaxJsonLength)] string Description,
    [property: JsonRequired] Guid ThumbnailId
)
{
    /// <summary>
    /// Builds the command that updates the news item.
    /// </summary>
    /// <param name="newsItemId">Identifier of the news item.</param>
    /// <returns>The command.</returns>
    public UpdateNewsItemCommand ToCommand(NewsItemId newsItemId)
    {
        return new UpdateNewsItemCommand(
            newsItemId,
            Title,
            Subtitle,
            Description,
            StoredFileId.From(ThumbnailId)
        );
    }
}
