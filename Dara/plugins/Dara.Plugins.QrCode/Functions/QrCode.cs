using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Dara.Plugins.QrCode.Configuration;
using Dara.Plugins.QrCode.Encoding;
using Dara.Plugins.QrCode.Guards;
using Dara.Plugins.QrCode.Rendering;
using Dara.Plugins.QrCode.Values;

namespace Dara.Plugins.QrCode.Functions;

// sample plugin: QR codes drawn in the console of the plugin process, to scan from the screen of a room with a phone, and
// saved as SVG in the one working folder of the device, by default the one of the Files plugin, so the file with the Wi-Fi
// password is never in it. The encoder is an own one because a plugin takes no libraries. The code of the guest Wi-Fi
// comes from a file only the owner of the device writes, so the name and the password of the network never pass the
// server or the model, and no result or line of the window shows them
public class QrCode
{
    private const string FileNamePattern = @"^[\w\- ]+\.svg$";
    private const string WifiFileName = "guest-wifi.txt";
    private const int MaxWifiFileBytes = 1024;
    private const string WifiMissing = "the guest Wi-Fi is not set up on this device";
    private const string WifiInvalid = "the guest Wi-Fi of this device is not set up correctly";
    private const string WifiShown = "the QR code of the guest Wi-Fi is shown on this screen";

    public string ShowQrCode(
        [StringLength(270, MinimumLength = 1)] string text,
        ErrorCorrection errorCorrection = ErrorCorrection.Medium,
        bool useBlockCharacters = true,
        bool invertColors = false)
    {
        var code = Encode(text, errorCorrection);
        Console.WriteLine(ConsoleQr.Render(code.Matrix, useBlockCharacters, invertColors));
        return $"QR code shown, {Describe(code)}";
    }

    public string SaveQrCodeSvg(
        [StringLength(270, MinimumLength = 1)] string text,
        [RegularExpression(FileNamePattern)] string fileName,
        string outputFolder = "")
    {
        if (!Regex.IsMatch(fileName, FileNamePattern))
            throw new ArgumentException($"{fileName} is not a file name like code.svg", nameof(fileName));

        var folder = new SandboxFolder(PluginDataFolder.Resolve(outputFolder, "Files"));
        var path = folder.ResolveFile(fileName);
        var code = Encode(text, ErrorCorrection.Medium);
        var replaced = File.Exists(path);
        FileOperationException.Guard(fileName, () => File.WriteAllText(path, SvgQr.Render(code.Matrix), new System.Text.UTF8Encoding(false)));
        var result = $"{(replaced ? "replaced" : "saved")} {fileName}, {Describe(code)}";
        Console.WriteLine(result);
        return result;
    }

    public string ShowWifiQrCode(bool useBlockCharacters = true, bool invertColors = false)
    {
        EncodedQr code;
        try
        {
            var payload = WifiPayload(WifiFile());
            if (payload is null)
            {
                Console.WriteLine(WifiMissing);
                return WifiMissing;
            }

            code = QrEncoder.Encode(System.Text.Encoding.UTF8.GetBytes(payload), ErrorCorrection.Medium);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
        {
            Console.WriteLine(WifiInvalid);
            return WifiInvalid;
        }

        Console.WriteLine("scan to join the guest Wi-Fi");
        Console.WriteLine(ConsoleQr.Render(code.Matrix, useBlockCharacters, invertColors));
        return WifiShown;
    }

    private static EncodedQr Encode(string text, ErrorCorrection errorCorrection)
    {
        if (text.Length == 0)
            throw new ArgumentException("the text is empty", nameof(text));

        if (!Enum.IsDefined(errorCorrection))
            throw new ArgumentOutOfRangeException(nameof(errorCorrection), "unknown level of error correction");

        var bytes = System.Text.Encoding.UTF8.GetBytes(text);
        if (bytes.Length > QrEncoder.MaxBytes)
            throw new ArgumentException($"the text is {bytes.Length} bytes in UTF-8, a QR code here holds at most {QrEncoder.MaxBytes}", nameof(text));

        return QrEncoder.Encode(bytes, errorCorrection);
    }

    private static string Describe(EncodedQr code)
    {
        return $"version {code.Version} ({code.Matrix.Size}x{code.Matrix.Size} modules), error correction {code.Level}";
    }

    // the file the owner writes in the data folder of the plugin on this device
    private static string WifiFile()
    {
        return Path.Combine(PluginDataFolder.Resolve("", "QrCode"), WifiFileName);
    }

    // the text of a Wi-Fi code: the name of the network in line 1, the password in line 2 (none is an open network);
    // null when there is no file
    private static string? WifiPayload(string file)
    {
        var info = new FileInfo(file);
        if (!info.Exists)
            return null;

        if (info.Length > MaxWifiFileBytes)
            throw new InvalidDataException();

        var lines = File.ReadAllLines(file);
        var ssid = lines.Length > 0 ? lines[0] : "";
        var password = lines.Length > 1 ? lines[1] : "";
        if (ssid.Trim().Length == 0)
            throw new InvalidDataException();

        return password.Length == 0
            ? $"WIFI:T:nopass;S:{Escape(ssid)};;"
            : $"WIFI:T:WPA;S:{Escape(ssid)};P:{Escape(password)};;";
    }

    // the marks with a meaning in a Wi-Fi code get a backslash
    private static string Escape(string value)
    {
        return Regex.Replace(value, @"([\\;,"":])", @"\$1");
    }
}
