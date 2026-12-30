namespace Dara.BuildingBlocks.Application.Outbound;

// an address of a private network or of the server itself that the operator did not allow; the http host answers 400
public class OutboundAddressRefusedException : Exception
{
    public OutboundAddressRefusedException()
        : base("The address belongs to a private network, only the operator of the server can allow it")
    {
    }
}
