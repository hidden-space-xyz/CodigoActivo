namespace CodigoActivo.UnitTests.TestSupport;

internal static class SmtpWriterExtensions
{
    public static Task ReplyAsync(this StreamWriter writer, string reply, CancellationToken ct)
    {
        return writer.WriteLineAsync(reply.AsMemory(), ct);
    }
}
