using System.Collections.Concurrent;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Dara.BuildingBlocks.Infrastructure.Configuration.Logging;

public class ModuleLoggerProvider : ILoggerProvider
{
    private readonly string _moduleName;
    private readonly ConcurrentQueue<ModuleLogEntry> _logQueue;
    private readonly Timer _timer;
    private readonly TimeSpan _interval = TimeSpan.FromSeconds(2);
    private DateTime _lastFlushTime;
    
    // one flush at a time, so the entries stay in order
    private readonly object _flushLock = new();
    // Change does nothing on a disposed timer, so the check and the change go together
    private readonly object _timerLock = new();
    private bool _isDisposed;

    public ModuleLoggerProvider(string moduleName)
    {
        _moduleName = moduleName;
        _logQueue = new ConcurrentQueue<ModuleLogEntry>();
        _lastFlushTime = DateTime.UtcNow;
        
        _timer = new Timer(_ => FlushOnTimer(), null, _interval, _interval);
    }
    
    public ILogger CreateLogger(string categoryName)
    {
        return new ModuleLogger(categoryName,  _logQueue, TriggerExceptionFlush);
    }
    
    public void Dispose()
    {
        lock (_timerLock)
        {
            _isDisposed = true;
            _timer.Dispose();
        }

        // waits for a flush that still runs, then writes what came after it
        lock (_flushLock)
            FlushLogs();
    }

    private void TriggerExceptionFlush()
    {
        lock (_timerLock)
        {
            if (!_isDisposed)
            {
                _timer.Change(TimeSpan.Zero, _interval);
                return;
            }
        }

        // an error logged while the host stops, no timer writes it any more
        lock (_flushLock)
            FlushLogs();
    }

    private void FlushOnTimer()
    {
        // the running flush takes the new entries or the next tick does
        if (!Monitor.TryEnter(_flushLock))
            return;

        try
        {
            FlushLogs();
        }
        finally
        {
            Monitor.Exit(_flushLock);
        }
    }
    
    const string TimeColor = AnsiColors.Cyan;
    const string ModuleColor = AnsiColors.Yellow;
    const string CategoryColor = AnsiColors.BrightMagenta;

    // redirected output (tests) has no console window to measure
    private static int MaxTextSize => Console.IsOutputRedirected ? 200 : (int)(Console.WindowWidth * 0.6);

    private static string InSquareBrackets(string text, string color) => $"{color}[{text}]{AnsiColors.Reset}";
    
    private void FlushLogs()
    {
        try
        {
            var sb = new StringBuilder();
            var currentLogs = new List<ModuleLogEntry>();
            
            while (_logQueue.TryDequeue(out var log))
                currentLogs.Add(log);
            
            if (currentLogs.Count == 0)
                return;
            sb.AppendLine("\n");
            sb.Append(InSquareBrackets(_moduleName,ModuleColor));
            sb.Append(" ######## ");
            sb.Append(InSquareBrackets(_lastFlushTime.ToString("HH:mm:ss.ffffff"), TimeColor));
            sb.Append(" -------- ");
            sb.Append(InSquareBrackets(DateTime.UtcNow.ToString("HH:mm:ss.ffffff"), TimeColor));
            sb.AppendLine();
            
            var groupedLogs = currentLogs.GroupBy(l => l.Category);
            foreach (var group in groupedLogs)
            {
                var contextLevel = LogLevel.None;
                var contextSecond = DateTime.MinValue;
                foreach (var log in group)
                {
                    var second = log.EntryTime.AddTicks(-(log.EntryTime.Ticks % TimeSpan.TicksPerSecond));
                    if (log.LogLevel != contextLevel || second != contextSecond)
                    {
                        contextLevel = log.LogLevel;
                        contextSecond = second;
                        sb.AppendLine();
                        sb.Append(InSquareBrackets(log.EntryTime.ToString("HH:mm:ss"), TimeColor));
                        sb.Append(" ");
                        sb.Append(InSquareBrackets(GetLogLevelText(log.LogLevel), GetLogLevelColor(log.LogLevel)));
                        sb.Append(" ");
                        sb.Append(InSquareBrackets(log.Category, CategoryColor));
                        sb.Append(" ");
                        sb.Append(InSquareBrackets(_moduleName,ModuleColor));
                        sb.AppendLine();
                    }
              
                    if (log.Message.Length > MaxTextSize)
                    {
                        sb.AppendLine();
                        AppendEntryStart(sb, log);
                        sb.Append(" ");
                        sb.Append(log.Message.Substring(0, MaxTextSize));
                        sb.AppendLine();
                        sb.Append(InSquareBrackets(new string('=',5),TimeColor));
                        sb.Append(" ");
                        sb.AppendLine(log.Message.Substring(MaxTextSize));
                        sb.AppendLine();
                    }
                    else
                    {
                        AppendEntryStart(sb, log);
                        sb.Append(" ");
                        sb.AppendLine(log.Message);
                    }

                    if (log.Exception != null)
                    {
                        sb.AppendLine(log.Exception.ToString());
                    }
                }
            }
            
            Console.Write(sb.ToString());
        }
        catch(Exception ex)
        {
            Console.WriteLine(ex);
        }
        finally
        {
            _lastFlushTime = DateTime.UtcNow;
        }
    }

    private static void AppendEntryStart(StringBuilder sb, ModuleLogEntry log)
    {
        sb.Append(InSquareBrackets(log.EntryTime.ToString(".ffff"), TimeColor));
        if (log.TraceId is not null)
        {
            sb.Append(" ");
            sb.Append(InSquareBrackets(log.TraceId, AnsiColors.Gray));
        }
    }

    string GetLogLevelColor(LogLevel logLevel)
    {
        return logLevel switch
        {
            LogLevel.Trace => AnsiColors.Gray,
            LogLevel.Debug => AnsiColors.Gray,
            LogLevel.Information => AnsiColors.Green,
            LogLevel.Warning => AnsiColors.Yellow,
            LogLevel.Error => AnsiColors.Red,
            LogLevel.Critical => AnsiColors.Magenta,
            _ => AnsiColors.White
        };
    }
    string GetLogLevelText(LogLevel logLevel)
    {
        return logLevel switch
        {
            LogLevel.Trace => "TRC",
            LogLevel.Debug => "DBG",
            LogLevel.Information => "INF", 
            LogLevel.Warning => "WRN", 
            LogLevel.Error => "ERR", 
            LogLevel.Critical => "FTL", 
            _ => "???", 
        };
    } 
}