using AppVentas.Web.Infrastructure.DevChecks;
using AppVentas.Web.Infrastructure.Logging;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace AppVentas.Tests.Unit;

// F3/B3.3 · Un check que vence su límite falla como «Se agotó el tiempo» aunque la excepción no sea OperationCanceledException
// (SqlClient lanza SqlException «Operación cancelada por el usuario»), y no se registra como error.
public class B3_3_DevCheckTimeoutTests
{
    /// <summary>Espera a que lo cancelen y entonces lanza una excepción cualquiera, como hace SqlClient.</summary>
    private sealed class SlowCheck : IDevCheck
    {
        public string Block => "B3.3";
        public string Name => "Lento";
        public string Description => "";

        public async Task<DevCheckResult> RunAsync(CancellationToken ct)
        {
            var cancelled = new TaskCompletionSource();
            await using (ct.Register(cancelled.SetResult))
            {
                await cancelled.Task;
            }

            throw new InvalidOperationException("Operación cancelada por el usuario.");
        }
    }

    [Fact]
    public async Task RunAsync_CheckQueVenceSuLimite_FallaPorTiempoSinRegistrarError()
    {
        var repository = new FakeLogRepository();
        var folder = Path.Combine(Path.GetTempPath(), "av-tests-" + Guid.NewGuid().ToString("N"));
        var errorLogger = new ErrorLogger(repository, new FallbackLogWriter(folder, new LogsOptions()), new HttpContextAccessor(),
            Options.Create(new LogsOptions()), NullLogger<ErrorLogger>.Instance);
        var runner = new DevCheckRunner([new SlowCheck()], new DevCheckResultStore(), NullLogger<DevCheckRunner>.Instance,
            TimeSpan.FromMilliseconds(100), errorLogger);

        var run = Assert.Single(await runner.RunAsync(null, null, CancellationToken.None));

        Assert.Equal(DevCheckStatus.Fail, run.Result.Status);
        Assert.Equal("Se agotó el tiempo (0.1 s).", run.Result.Message);
        Assert.Empty(repository.Errors);
        Assert.False(Directory.Exists(folder));
    }
}
