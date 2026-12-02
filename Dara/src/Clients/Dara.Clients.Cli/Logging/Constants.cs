using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Dara.Clients.Cli.Logging;

public static class AnsiColors
{
    public const string Black = "\x1b[30m";
    public const string Red = "\x1b[31m";
    public const string Green = "\x1b[32m";
    public const string Yellow = "\x1b[33m";
    public const string Blue = "\x1b[34m";
    public const string Magenta = "\x1b[35m";
    public const string Cyan = "\x1b[36m";
    public const string White = "\x1b[37m";
    
    public const string Gray = "\x1b[90m";
    public const string BrightRed = "\x1b[91m";
    public const string BrightGreen = "\x1b[92m";
    public const string BrightYellow = "\x1b[93m";
    public const string BrightBlue = "\x1b[94m";
    public const string BrightMagenta = "\x1b[95m";
    public const string BrightCyan = "\x1b[96m";
    public const string BrightWhite = "\x1b[97m";
    
    public const string Bold = "\x1b[1m";
    public const string Underline = "\x1b[4m";
    public const string Reset = "\x1b[0m";
}

public static class SharedLogsIdsRanges
{
    public const int DotnetStart = int.MinValue;
    public const int DotnetEnd = 10000;
    
    public const int SharedStart = 1000000;
    public const int SharedEnd = 1009999;
}
