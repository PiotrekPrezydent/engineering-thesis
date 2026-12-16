namespace Dara.Plugins.QrCode.Values;

// how much of a QR code may be damaged and still read: about 7, 15, 25 and 30 percent
public enum ErrorCorrection
{
    Low,
    Medium,
    Quartile,
    High
}
