using System.Buffers.Binary;
using System.Text.Json;

namespace Dara.Clients.Sdk.Plugins.Execution.Isolated.Protocol;

// the frames of the pipe between the app and the process of a plugin: 4 bytes of length (little-endian) and the message as
// json in utf-8, at most 1 MiB. Writers take turns, one reader reads
internal sealed class PipeFraming
{
    public const int MaxLength = 1024 * 1024;

    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    private readonly Stream _stream;
    private readonly SemaphoreSlim _write = new(1, 1);

    public PipeFraming(Stream stream)
    {
        _stream = stream;
    }

    public async Task WriteAsync(PipeMessage message, CancellationToken cancellationToken)
    {
        var body = JsonSerializer.SerializeToUtf8Bytes<PipeMessage>(message, Options);
        if (body.Length > MaxLength)
            throw new InvalidDataException($"a message of {body.Length} bytes is longer than {MaxLength}");

        var frame = new byte[sizeof(int) + body.Length];
        BinaryPrimitives.WriteInt32LittleEndian(frame, body.Length);
        body.CopyTo(frame, sizeof(int));

        await _write.WaitAsync(cancellationToken);
        try
        {
            await _stream.WriteAsync(frame, cancellationToken);
            await _stream.FlushAsync(cancellationToken);
        }
        finally
        {
            _write.Release();
        }
    }

    // null at the end of the stream
    public async Task<PipeMessage?> ReadAsync(CancellationToken cancellationToken)
    {
        var header = new byte[sizeof(int)];
        var read = await _stream.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, cancellationToken);
        if (read == 0)
            return null;
        if (read < header.Length)
            throw new EndOfStreamException("the pipe ended inside a message");

        var length = BinaryPrimitives.ReadInt32LittleEndian(header);
        if (length is <= 0 or > MaxLength)
            throw new InvalidDataException($"a message of {length} bytes is not allowed");

        var body = new byte[length];
        await _stream.ReadExactlyAsync(body, cancellationToken);
        return JsonSerializer.Deserialize<PipeMessage>(body, Options) ?? throw new InvalidDataException("an empty message");
    }
}
