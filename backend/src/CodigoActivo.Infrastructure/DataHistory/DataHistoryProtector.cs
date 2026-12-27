using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.DataProtection;

namespace CodigoActivo.Infrastructure.DataHistory;

/// <summary>
/// Encrypts and decrypts the records of the data history with Data Protection, so a copy of the
/// database alone reveals nothing of them. Each record is bound to the identifier of its entry: a
/// payload moved to another entry no longer decrypts.
/// </summary>
public sealed class DataHistoryProtector
{
    /// <summary>
    /// Purpose the records are protected for, followed by <see cref="EntryPurpose"/>.
    /// </summary>
    public const string Purpose = "CodigoActivo.DataHistory.v1";

    private static readonly JsonSerializerOptions SerializerOptions = new(
        JsonSerializerDefaults.Web
    )
    {
        Converters = { new JsonStringEnumConverter() },
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly IDataProtector protector;

    /// <summary>
    /// Initializes the protector for the data history purpose.
    /// </summary>
    /// <param name="provider">Data protection provider configured by the host.</param>
    public DataHistoryProtector(IDataProtectionProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        protector = provider.CreateProtector(Purpose);
    }

    /// <summary>
    /// Encrypts the record of an entry.
    /// </summary>
    /// <param name="entryId">Identifier of the entry that stores it.</param>
    /// <param name="record">Record to encrypt.</param>
    /// <returns>The payload to store.</returns>
    public byte[] Protect(Guid entryId, DataHistoryRecord record)
    {
        return ForEntry(entryId)
            .Protect(JsonSerializer.SerializeToUtf8Bytes(record, SerializerOptions));
    }

    /// <summary>
    /// Decrypts the record of an entry.
    /// </summary>
    /// <param name="entryId">Identifier of the entry that stores it.</param>
    /// <param name="payload">Stored payload.</param>
    /// <returns>The record; its values come back as JSON elements.</returns>
    /// <exception cref="System.Security.Cryptography.CryptographicException">
    /// The payload was altered, belongs to another entry or <c>DATA_PROTECTION_KEY</c> changed.
    /// </exception>
    /// <exception cref="JsonException">
    /// The decrypted record is not valid JSON or is empty.
    /// </exception>
    public DataHistoryRecord Unprotect(Guid entryId, byte[] payload)
    {
        return JsonSerializer.Deserialize<DataHistoryRecord>(
            ForEntry(entryId).Unprotect(payload),
            SerializerOptions
        ) ?? throw new JsonException("The data history record is empty.");
    }

    /// <summary>
    /// Names the purpose that binds a record to its entry.
    /// </summary>
    /// <param name="entryId">Identifier of the entry that stores the record.</param>
    /// <returns>The purpose.</returns>
    public static string EntryPurpose(Guid entryId)
    {
        return entryId.ToString("N");
    }

    private IDataProtector ForEntry(Guid entryId)
    {
        return protector.CreateProtector(EntryPurpose(entryId));
    }
}
