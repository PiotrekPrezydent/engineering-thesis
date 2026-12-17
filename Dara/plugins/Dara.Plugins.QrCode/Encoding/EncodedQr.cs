using Dara.Plugins.QrCode.Values;

namespace Dara.Plugins.QrCode.Encoding;

// a drawn code with the version and the level of error correction it got
internal sealed record EncodedQr(QrMatrix Matrix, int Version, ErrorCorrection Level);
