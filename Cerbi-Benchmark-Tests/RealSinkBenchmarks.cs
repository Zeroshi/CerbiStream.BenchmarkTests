using BenchmarkDotNet.Attributes;
using CerbiStream.Configuration;
using CerbiStream.Logging.Configuration;
using log4net;
using log4net.Appender;
using log4net.Core;
using log4net.Layout;
using log4net.Repository.Hierarchy;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NLog;
using NLog.Config;
using NLog.Extensions.Logging;
using NLog.Targets;
using NLog.Targets.Wrappers;
using Serilog;
using System.Reflection;
using ILogger = Microsoft.Extensions.Logging.ILogger;
using ILoggerFactory = Microsoft.Extensions.Logging.ILoggerFactory;
using LogLevel = Microsoft.Extensions.Logging.LogLevel;

namespace CerbiBenchmark;

/// <summary>
/// Trustworthy logger comparison: every logger keeps its real provider and writes to a real sink.
/// Console sinks are redirected to TextWriter.Null (or a counting writer in verify mode) so terminal
/// I/O does not dominate. File sinks write under a temp directory. Async variants use each library's
/// own async wrapper where one exists.
/// </summary>
[MemoryDiagnoser]
[SimpleJob(warmupCount: 3, iterationCount: 10)]
[MinColumn, MaxColumn, MeanColumn, MedianColumn]
[GroupBenchmarksBy(BenchmarkDotNet.Configs.BenchmarkLogicalGroupRule.ByCategory)]
[CategoriesColumn]
public class RealSinkBenchmarks
{
    public static string FileDir { get; } = Path.Combine(Path.GetTempPath(), "cerbi-bench-files");

    // Structured template shared by every comparable scenario (2 scalar props, no PII).
    const string Tpl = "Order {OrderId} processed in {Ms} ms";
    const string PiiTpl = "Order {OrderId} user {ssn} pw {password}";

    int _i;

    ILogger _melConsole = null!;
    ILogger _serilogConsole = null!, _serilogAsyncConsole = null!;
    ILogger _nlogConsole = null!, _nlogAsyncConsole = null!;
    ILogger _log4netConsole = null!, _log4netAsyncConsole = null!;

    ILogger _cerbiPlain = null!, _cerbiLean = null!, _cerbiProduction = null!, _cerbiAsyncConsole = null!;

    ILogger _serilogFile = null!, _serilogAsyncFile = null!;
    ILogger _nlogFile = null!, _nlogAsyncFile = null!;
    ILogger _log4netFile = null!, _log4netAsyncFile = null!;
    ILogger _cerbiFile = null!;

    ILogger _govOverSerilogFile = null!, _govOverMelConsole = null!;

    readonly List<IDisposable> _disposables = new();
    readonly List<BufferingForwardingAppender> _log4netBuffering = new();
    TextWriter? _origOut;
    log4net.Repository.ILoggerRepository? _log4netRepo;

    static ILogger FromServices(Action<IServiceCollection> cfg, List<IDisposable> keep)
    {
        var services = new ServiceCollection();
        cfg(services);
        var provider = services.BuildServiceProvider();
        keep.Add(provider);
        return provider.GetRequiredService<ILoggerFactory>().CreateLogger("Bench");
    }

    [GlobalSetup]
    public void Setup()
    {
        Directory.CreateDirectory(FileDir);
        foreach (var f in Directory.EnumerateFiles(FileDir))
        {
            try { File.Delete(f); } catch { /* best-effort clean */ }
        }

        _origOut = Console.Out;
        Console.SetOut(Verify.Enabled ? Verify.Counter : TextWriter.Null);

        var gov = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "governance.json"));

        // ---- Console (null writer) ----
        _melConsole = FromServices(s => s.AddLogging(b =>
        {
            b.ClearProviders();
            b.AddConsole();
        }), _disposables);

        _serilogConsole = FromServices(s => s.AddLogging(b =>
        {
            b.ClearProviders();
            b.AddSerilog(new LoggerConfiguration().WriteTo.Console().CreateLogger(), dispose: true);
        }), _disposables);

        _serilogAsyncConsole = FromServices(s => s.AddLogging(b =>
        {
            b.ClearProviders();
            b.AddSerilog(new LoggerConfiguration().WriteTo.Async(a => a.Console()).CreateLogger(), dispose: true);
        }), _disposables);

        ConfigureNLog();
        _nlogConsole = NLogCat("console.Bench");
        _nlogAsyncConsole = NLogCat("consoleAsync.Bench");
        _nlogFile = NLogCat("file.Bench");
        _nlogAsyncFile = NLogCat("fileAsync.Bench");

        ConfigureLog4Net();
        _log4netConsole = new Log4NetAdapter(log4net.LogManager.GetLogger(_log4netRepo!.Name, "console.Bench"));
        _log4netAsyncConsole = new Log4NetAdapter(log4net.LogManager.GetLogger(_log4netRepo.Name, "consoleAsync.Bench"));
        _log4netFile = new Log4NetAdapter(log4net.LogManager.GetLogger(_log4netRepo.Name, "file.Bench"));
        _log4netAsyncFile = new Log4NetAdapter(log4net.LogManager.GetLogger(_log4netRepo.Name, "fileAsync.Bench"));

        // CerbiStream native: plain (dev-minimal), lean (EnableMinimalMode), production-shaped
        // (ForProduction with console kept on and queue disabled so we measure the logging path,
        // not RabbitMQ I/O).
        _cerbiPlain = FromServices(s => s.AddLogging(b =>
        {
            b.ClearProviders();
            b.AddCerbiStream(o => o.EnableDevModeMinimal());
        }), _disposables);

        _cerbiLean = FromServices(s => s.AddLogging(b =>
        {
            b.ClearProviders();
            b.AddCerbiStream(o => o
                .EnableMinimalMode()
                .WithConsoleOutput(true)
                .WithDisableQueue(true));
        }), _disposables);

        // Production-shaped CerbiStream path: production preset, console forced on, queue off.
        // Governance overhead is measured separately via AddCerbiGovernanceRuntime (scenario 3),
        // so checks stay off here — otherwise missing required fields can drop every event.
        _cerbiProduction = FromServices(s => s.AddLogging(b =>
        {
            b.ClearProviders();
            b.AddCerbiStream(o => o
                .EnableProductionMode()
                .WithConsoleOutput(true)
                .WithDisableQueue(true)
                .WithGovernanceChecks(false)
                .WithTelemetryLogging(false));
        }), _disposables);

        _cerbiAsyncConsole = FromServices(s => s.AddLogging(b =>
        {
            b.ClearProviders();
            b.AddCerbiStream(o => o.EnableDevModeMinimal().WithAsyncConsoleOutput(true));
        }), _disposables);

        _cerbiFile = FromServices(s => s.AddLogging(b =>
        {
            b.ClearProviders();
            b.AddCerbiStream(o => o
                .EnableDevModeMinimal()
                .WithConsoleOutput(false)
                .WithDisableQueue(true)
                .WithFileFallback(
                    Path.Combine(FileDir, "cerbi_fallback.log"),
                    Path.Combine(FileDir, "cerbi.log")));
        }), _disposables);

        // ---- File sinks ----
        _serilogFile = FromServices(s => s.AddLogging(b =>
        {
            b.ClearProviders();
            b.AddSerilog(new LoggerConfiguration()
                .WriteTo.File(Path.Combine(FileDir, "serilog.log"))
                .CreateLogger(), dispose: true);
        }), _disposables);

        _serilogAsyncFile = FromServices(s => s.AddLogging(b =>
        {
            b.ClearProviders();
            b.AddSerilog(new LoggerConfiguration()
                .WriteTo.Async(a => a.File(Path.Combine(FileDir, "serilog_async.log")))
                .CreateLogger(), dispose: true);
        }), _disposables);

        // ---- Governance runtime wrapping the same inner pipelines ----
        var innerFile = LoggerFactory.Create(b =>
            b.AddSerilog(new LoggerConfiguration()
                .WriteTo.File(Path.Combine(FileDir, "gov_serilog.log"))
                .CreateLogger(), dispose: true));
        _disposables.Add(innerFile);
        _govOverSerilogFile = FromServices(s => s.AddLogging(b =>
        {
            b.ClearProviders();
            b.AddCerbiGovernanceRuntime(innerFile, profileName: "default", configPath: gov);
        }), _disposables);

        var innerCons = LoggerFactory.Create(b => b.AddConsole());
        _disposables.Add(innerCons);
        _govOverMelConsole = FromServices(s => s.AddLogging(b =>
        {
            b.ClearProviders();
            b.AddCerbiGovernanceRuntime(innerCons, profileName: "default", configPath: gov);
        }), _disposables);
    }

    void ConfigureNLog()
    {
        var cfg = new LoggingConfiguration();
        var layout = "${longdate}|${level}|${message}";

        var console = new ConsoleTarget("c") { Layout = layout };
        var consoleAsync = new AsyncTargetWrapper("cAsync", console)
        {
            QueueLimit = 10000,
            OverflowAction = AsyncTargetWrapperOverflowAction.Grow
        };

        var file = new FileTarget("f")
        {
            FileName = Path.Combine(FileDir, "nlog.log"),
            Layout = layout,
            KeepFileOpen = true
        };
        var fileAsyncInner = new FileTarget("fInner")
        {
            FileName = Path.Combine(FileDir, "nlog_async.log"),
            Layout = layout,
            KeepFileOpen = true
        };
        var fileAsync = new AsyncTargetWrapper("fAsync", fileAsyncInner)
        {
            QueueLimit = 10000,
            OverflowAction = AsyncTargetWrapperOverflowAction.Grow
        };

        cfg.AddRule(NLog.LogLevel.Info, NLog.LogLevel.Fatal, console, "console.*");
        cfg.AddRule(NLog.LogLevel.Info, NLog.LogLevel.Fatal, consoleAsync, "consoleAsync.*");
        cfg.AddRule(NLog.LogLevel.Info, NLog.LogLevel.Fatal, file, "file.*");
        cfg.AddRule(NLog.LogLevel.Info, NLog.LogLevel.Fatal, fileAsync, "fileAsync.*");
        NLog.LogManager.Configuration = cfg;
    }

    void ConfigureLog4Net()
    {
        _log4netRepo = log4net.LogManager.CreateRepository(Guid.NewGuid().ToString());
        var hierarchy = (Hierarchy)_log4netRepo;

        var layout = new PatternLayout("%date [%thread] %-5level %logger - %message%newline");
        layout.ActivateOptions();

        var console = new ConsoleAppender { Layout = layout };
        console.ActivateOptions();

        var consoleAsync = new BufferingForwardingAppender
        {
            BufferSize = 64,
            Lossy = false
        };
        consoleAsync.AddAppender(console);
        consoleAsync.ActivateOptions();
        _log4netBuffering.Add(consoleAsync);

        var file = new RollingFileAppender
        {
            File = Path.Combine(FileDir, "log4net.log"),
            AppendToFile = true,
            StaticLogFileName = true,
            Layout = layout
        };
        file.ActivateOptions();

        var fileInner = new RollingFileAppender
        {
            File = Path.Combine(FileDir, "log4net_async.log"),
            AppendToFile = true,
            StaticLogFileName = true,
            Layout = layout
        };
        fileInner.ActivateOptions();
        var fileAsync = new BufferingForwardingAppender
        {
            BufferSize = 64,
            Lossy = false
        };
        fileAsync.AddAppender(fileInner);
        fileAsync.ActivateOptions();
        _log4netBuffering.Add(fileAsync);

        void Wire(string name, IAppender appender)
        {
            var logger = (log4net.Repository.Hierarchy.Logger)hierarchy.GetLogger(name);
            logger.AddAppender(appender);
            logger.Level = log4net.Core.Level.Info;
            logger.Additivity = false;
        }

        // Separate appenders so sync/async console do not share state incorrectly.
        var console2 = new ConsoleAppender { Layout = layout };
        console2.ActivateOptions();

        Wire("console.Bench", console2);
        Wire("consoleAsync.Bench", consoleAsync);
        Wire("file.Bench", file);
        Wire("fileAsync.Bench", fileAsync);
        hierarchy.Configured = true;
    }

    static ILogger NLogCat(string cat) =>
        LoggerFactory.Create(b => b.AddNLog()).CreateLogger(cat);

    [GlobalCleanup]
    public void Cleanup()
    {
        if (_origOut is not null)
            Console.SetOut(_origOut);

        if (Verify.Enabled)
            return;

        foreach (var d in _disposables)
        {
            try { d.Dispose(); } catch { /* ignore */ }
        }

        foreach (var buf in _log4netBuffering)
        {
            try { buf.Flush(); } catch { /* ignore */ }
        }

        try { NLog.LogManager.Shutdown(); } catch { /* ignore */ }

        try
        {
            if (Directory.Exists(FileDir))
                Directory.Delete(FileDir, recursive: true);
        }
        catch { /* ignore */ }
    }

    // ---- Scenario 1: console-style sink, null writer ----
    [Benchmark(Baseline = true), BenchmarkCategory("1-Console")]
    public void S1_MEL_Console() => _melConsole.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("1-Console")]
    public void S1_Serilog_Console() => _serilogConsole.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("1-Console")]
    public void S1_Serilog_AsyncConsole() => _serilogAsyncConsole.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("1-Console")]
    public void S1_NLog_Console() => _nlogConsole.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("1-Console")]
    public void S1_NLog_AsyncConsole() => _nlogAsyncConsole.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("1-Console")]
    public void S1_Log4Net_Console() => _log4netConsole.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("1-Console")]
    public void S1_Log4Net_AsyncConsole() => _log4netAsyncConsole.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("1-Console")]
    public void S1_CerbiStream_Plain() => _cerbiPlain.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("1-Console")]
    public void S1_CerbiStream_Lean() => _cerbiLean.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("1-Console")]
    public void S1_CerbiStream_Production() => _cerbiProduction.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("1-Console")]
    public void S1_CerbiStream_AsyncConsole() => _cerbiAsyncConsole.LogInformation(Tpl, ++_i, 12);

    // ---- Scenario 2: real file sink on disk ----
    [Benchmark, BenchmarkCategory("2-File")]
    public void S2_Serilog_File() => _serilogFile.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("2-File")]
    public void S2_Serilog_AsyncFile() => _serilogAsyncFile.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("2-File")]
    public void S2_NLog_File() => _nlogFile.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("2-File")]
    public void S2_NLog_AsyncFile() => _nlogAsyncFile.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("2-File")]
    public void S2_Log4Net_File() => _log4netFile.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("2-File")]
    public void S2_Log4Net_AsyncFile() => _log4netAsyncFile.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("2-File")]
    public void S2_CerbiStream_FileFallback() => _cerbiFile.LogInformation(Tpl, ++_i, 12);

    // ---- Scenario 3: Cerbi governance runtime in front of Serilog / MEL ----
    [Benchmark, BenchmarkCategory("3-Governance")]
    public void S3_SerilogFile_NoGovernance() => _serilogFile.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("3-Governance")]
    public void S3_CerbiGov_SerilogFile_NoViolation() => _govOverSerilogFile.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("3-Governance")]
    public void S3_CerbiGov_SerilogFile_PiiRedacted() =>
        _govOverSerilogFile.LogInformation(PiiTpl, ++_i, "123-45-6789", "hunter2");

    [Benchmark, BenchmarkCategory("3-Governance")]
    public void S3_MELConsole_NoGovernance() => _melConsole.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("3-Governance")]
    public void S3_CerbiGov_MELConsole_NoViolation() => _govOverMelConsole.LogInformation(Tpl, ++_i, 12);

    [Benchmark, BenchmarkCategory("3-Governance")]
    public void S3_CerbiGov_MELConsole_PiiRedacted() =>
        _govOverMelConsole.LogInformation(PiiTpl, ++_i, "123-45-6789", "hunter2");
}

/// <summary>
/// Minimal MEL adapter over a native log4net logger so every library is exercised through
/// <see cref="ILogger.LogInformation(string, object[])"/>.
/// </summary>
sealed class Log4NetAdapter : ILogger
{
    readonly log4net.ILog _log;

    public Log4NetAdapter(log4net.ILog log) => _log = log;

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel) => _log.IsInfoEnabled;

    public void Log<TState>(
        LogLevel logLevel,
        EventId eventId,
        TState state,
        Exception? exception,
        Func<TState, Exception?, string> formatter)
    {
        if (IsEnabled(logLevel))
            _log.Info(formatter(state, exception));
    }
}

public static class Verify
{
    public static bool Enabled;
    public static readonly CountingWriter Counter = new();
    public static TextWriter Orig = Console.Out;

    public static void Run()
    {
        Enabled = true;
        Orig = Console.Out;
        var bench = new RealSinkBenchmarks();
        bench.Setup();

        foreach (var method in typeof(RealSinkBenchmarks)
                     .GetMethods(BindingFlags.Instance | BindingFlags.Public)
                     .Where(m => m.GetCustomAttributes(typeof(BenchmarkAttribute), false).Length > 0)
                     .OrderBy(m => m.Name))
        {
            Counter.Reset();
            for (var i = 0; i < 200; i++)
                method.Invoke(bench, null);
            Thread.Sleep(400);
            Orig.WriteLine($"{method.Name,-48} console-lines={Counter.Lines,6} sample=[{Counter.Last}]");
        }

        Thread.Sleep(1000);
        // Flush buffered log4net appenders before inspecting files.
        foreach (var field in typeof(RealSinkBenchmarks)
                     .GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
                     .Where(f => f.FieldType == typeof(List<BufferingForwardingAppender>)))
        {
            if (field.GetValue(bench) is List<BufferingForwardingAppender> list)
            {
                foreach (var buf in list)
                {
                    try { buf.Flush(); } catch { /* ignore */ }
                }
            }
        }

        try { NLog.LogManager.Flush(TimeSpan.FromSeconds(2)); } catch { /* ignore */ }

        if (Directory.Exists(RealSinkBenchmarks.FileDir))
        {
            foreach (var f in Directory.GetFiles(RealSinkBenchmarks.FileDir))
            {
                var lines = File.ReadLines(f).Count();
                var first = File.ReadLines(f).FirstOrDefault();
                Orig.WriteLine($"{Path.GetFileName(f),-28} lines={lines,6}  first: {first}");
            }
        }

        Verify.Enabled = false; // allow Cleanup to dispose and delete temp files
        bench.Cleanup();
    }
}

public sealed class CountingWriter : TextWriter
{
    long _lines;
    string _last = "";

    public long Lines => Interlocked.Read(ref _lines);
    public string Last => _last;

    public void Reset() => Interlocked.Exchange(ref _lines, 0);

    public override System.Text.Encoding Encoding => System.Text.Encoding.UTF8;

    public override void Write(char value) { }

    public override void Write(string? value)
    {
        if (value is not null && value.Contains('\n'))
        {
            Interlocked.Increment(ref _lines);
            _last = value.TrimEnd().Replace('\n', '/');
        }
    }

    public override void WriteLine(string? value)
    {
        Interlocked.Increment(ref _lines);
        _last = value ?? "";
    }

    public override void Write(char[] buffer, int index, int count)
    {
        var s = new string(buffer, index, count);
        if (s.Contains('\n'))
        {
            Interlocked.Increment(ref _lines);
            _last = s.TrimEnd();
        }
    }
}
