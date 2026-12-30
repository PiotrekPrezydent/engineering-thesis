using System.Buffers.Binary;
using Dara.Clients.Sdk.Plugins.Execution.Isolated.Protocol;

namespace Dara.Clients.Sdk.UnitTests.Plugins;

public class PipeFramingTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task MessagesComeWholeAndInOrder()
    {
        using var stream = new MemoryStream();
        var pipe = new PipeFraming(stream);
        PipeMessage[] sent =
        [
            new InvokeMessage(Guid.NewGuid(), "lamp", """{"room":"zażółć"}"""),
            new CancelMessage(Guid.NewGuid()),
            new InvokeResultMessage(Guid.NewGuid(), false, null, "no lamp"),
            new ShutdownMessage()
        ];

        foreach (var message in sent)
            await pipe.WriteAsync(message, Token);
        stream.Position = 0;

        foreach (var message in sent)
            Assert.Equal(message, await pipe.ReadAsync(Token));
        Assert.Null(await pipe.ReadAsync(Token));
    }

    [Fact]
    public async Task MessageOverTheLimitIsRefusedAndNothingOfItIsWritten()
    {
        using var stream = new MemoryStream();
        var tooLong = new InvokeMessage(Guid.NewGuid(), "note", new string('a', PipeFraming.MaxLength));

        await Assert.ThrowsAsync<InvalidDataException>(() => new PipeFraming(stream).WriteAsync(tooLong, Token));

        Assert.Equal(0, stream.Length);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(20)]
    public async Task PipeThatEndsInsideAMessageIsAnError(int bytesThatCame)
    {
        using var stream = new MemoryStream();
        await new PipeFraming(stream).WriteAsync(new CancelMessage(Guid.NewGuid()), Token);
        using var cut = new MemoryStream(stream.ToArray()[..bytesThatCame]);

        await Assert.ThrowsAsync<EndOfStreamException>(() => new PipeFraming(cut).ReadAsync(Token));
    }

    // a length out of the limits is refused before memory is taken for the message
    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    [InlineData(PipeFraming.MaxLength + 1)]
    public async Task LengthOutOfTheLimitsIsRefused(int length)
    {
        var header = new byte[sizeof(int)];
        BinaryPrimitives.WriteInt32LittleEndian(header, length);
        using var stream = new MemoryStream(header);

        await Assert.ThrowsAsync<InvalidDataException>(() => new PipeFraming(stream).ReadAsync(Token));
    }
}
