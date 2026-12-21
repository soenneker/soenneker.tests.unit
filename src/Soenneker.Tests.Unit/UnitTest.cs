using Bogus;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Extensions.Logging;
using Soenneker.Atomics.ValueBools;
using Soenneker.Serilog.Sinks.TUnit;
using Soenneker.Tests.Logging;
using Soenneker.Utils.AutoBogus;
using System;
using System.Threading;
using System.Threading.Tasks;
using Serilog.Core;
using Soenneker.Extensions.ValueTask;
using TUnit.Core.Interfaces;

namespace Soenneker.Tests.Unit;

/// <summary>
/// Provides TUnit tests with fake-data generators and per-test logging, without creating a dependency-injection container.
/// </summary>
/// <inheritdoc cref="IAsyncInitializer" />
public abstract class UnitTest : LoggingTest, IAsyncInitializer, IAsyncDisposable
{
    private Faker? _faker;
    private readonly Lock? _loggingGate;
    private readonly Lazy<AutoFaker> _autoFaker;

    private ILoggerFactory? _standaloneFactory;
    private SerilogLoggerProvider? _provider;
    private TUnitTestContextSink? _sink;
    private Logger? _serilogLogger;

    private ValueAtomicBool _disposed;

    /// <summary>
    /// Gets the lazily created Bogus generator.
    /// </summary>
    public Faker Faker => Volatile.Read(ref _faker) ?? LazyInitializer.EnsureInitialized(ref _faker, () => _autoFaker.Value.Faker);

    /// <summary>
    /// Gets the lazily created object-graph generator.
    /// </summary>
    public AutoFaker AutoFaker => _autoFaker.Value;

    /// <summary>
    /// Initializes faker and AutoFaker, and optionally creates a private Serilog-backed logger for the test.
    /// </summary>
    /// <param name="autoFaker"></param>
    /// <param name="enableLogging">Whether to enable logging to the current TUnit test context.</param>
    protected UnitTest(AutoFaker? autoFaker = null, bool enableLogging = true)
    {
        _autoFaker = autoFaker is null ? new Lazy<AutoFaker>(static () => new AutoFaker()) : new Lazy<AutoFaker>(autoFaker);

        if (enableLogging)
        {
            _loggingGate = new Lock();
            LazyLogger = new Lazy<ILogger<LoggingTest>>(CreateLogger);
        }
    }

    private ILogger<LoggingTest> CreateLogger()
    {
        lock (_loggingGate!)
        {
            ObjectDisposedException.ThrowIf(_disposed.Value, this);
            _sink = new TUnitTestContextSink();
            _serilogLogger = new LoggerConfiguration().MinimumLevel.Verbose().WriteTo.Sink(_sink).Enrich.FromLogContext().CreateLogger();
            _provider = new SerilogLoggerProvider(_serilogLogger, dispose: false);
            _standaloneFactory = new LoggerFactory([_provider], new LoggerFilterOptions { MinLevel = LogLevel.Information });
            return _standaloneFactory.CreateLogger<LoggingTest>();
        }
    }

    public virtual Task InitializeAsync()
    {
        return Task.CompletedTask;
    }

    public virtual async ValueTask DisposeAsync()
    {
        if (_loggingGate is null || !_disposed.TrySetTrue())
            return;

        lock (_loggingGate)
            _standaloneFactory?.Dispose();

        if (_provider is not null)
            await _provider.DisposeAsync().NoSync();

        if (_serilogLogger is not null)
            await _serilogLogger.DisposeAsync().NoSync();

        if (_sink is not null)
            await _sink.DisposeAsync().NoSync();
    }
}
