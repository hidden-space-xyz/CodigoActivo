using System.Buffers.Binary;

namespace CodigoActivo.Infrastructure.Files;

/// <summary>
/// Looks at the compressed metadata of a PNG before a decoder does: libpng inflates and keeps every
/// such chunk while it reads the header, so a file under 1 MB could take over a gigabyte before
/// its dimensions are known.
/// </summary>
internal static class PngMetadata
{
    private const int MaxCompressedChunks = 8;
    private const int ChunkOverhead = 12;

    private static ReadOnlySpan<byte> Signature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>
    /// Tells whether a file is a PNG with more compressed metadata than any image editor writes.
    /// </summary>
    /// <param name="file">Bytes of the file, of any format.</param>
    /// <returns><see langword="true"/> when the file must not reach the decoder.</returns>
    public static bool IsExcessive(ReadOnlySpan<byte> file)
    {
        if (!file.StartsWith(Signature))
        {
            return false;
        }

        var compressed = 0;
        var rest = file[Signature.Length..];
        while (rest.Length >= ChunkOverhead)
        {
            var type = rest.Slice(4, 4);
            if (
                type.SequenceEqual("zTXt"u8)
                || type.SequenceEqual("iTXt"u8)
                || type.SequenceEqual("iCCP"u8)
            )
            {
                compressed++;
            }

            var length = (long)BinaryPrimitives.ReadUInt32BigEndian(rest) + ChunkOverhead;
            if (compressed > MaxCompressedChunks || length >= rest.Length)
            {
                break;
            }

            rest = rest[(int)length..];
        }

        return compressed > MaxCompressedChunks;
    }
}
