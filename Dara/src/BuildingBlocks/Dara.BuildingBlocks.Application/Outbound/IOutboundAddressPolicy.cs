namespace Dara.BuildingBlocks.Application.Outbound;

// which addresses given by an account the server may talk to. It judges only what the address itself says (an ip, localhost)
// and asks no dns, so the answer tells nothing about the network of the server; every connection is checked again when it is made
public interface IOutboundAddressPolicy
{
    // false for an address that needs an entry of the operator and has none
    bool MayBeSaved(Uri address);

    // OutboundAddressRefusedException for the same address
    void EnsureMayBeSaved(Uri address);
}
