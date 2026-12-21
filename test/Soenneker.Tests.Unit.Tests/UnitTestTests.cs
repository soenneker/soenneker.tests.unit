using Microsoft.Extensions.Logging;
using System;
using System.Threading.Tasks;

namespace Soenneker.Tests.Unit.Tests;

public class UnitTestTests : UnitTest
{
    [Test]
    public async Task Logger_preserves_default_levels()
    {
        await Assert.That(Logger.IsEnabled(LogLevel.Debug)).IsFalse();
        await Assert.That(Logger.IsEnabled(LogLevel.Information)).IsTrue();
    }

    [Test]
    public async Task Concurrent_first_access_shares_logger_and_faker()
    {
        var results = new Task<(object Logger, object Faker)>[8];
        for (int i = 0; i < results.Length; i++)
            results[i] = Task.Run<(object, object)>(() => (Logger, Faker));

        foreach (var result in await Task.WhenAll(results))
        {
            await Assert.That(ReferenceEquals(result.Logger, Logger)).IsTrue();
            await Assert.That(ReferenceEquals(result.Faker, AutoFaker.Faker)).IsTrue();
        }
    }

    [Test]
    public async Task Disposed_test_cannot_create_a_logger()
    {
        await DisposeAsync();
        await DisposeAsync();
        await Assert.That(() => { _ = Logger; }).Throws<ObjectDisposedException>();
    }
}
