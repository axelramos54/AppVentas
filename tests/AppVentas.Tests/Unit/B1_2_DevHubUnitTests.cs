using AppVentas.Web.Infrastructure.DevChecks;
using Microsoft.Extensions.Logging.Abstractions;

namespace AppVentas.Tests.Unit;

// F1/B1.2 · Catálogo de bloques y ejecutor de checks, sin BD ni servidor.
public class B1_2_DevHubUnitTests
{
    private sealed class FakeCheck(string block, string name, Func<CancellationToken, Task<DevCheckResult>> run) : IDevCheck
    {
        public string Block => block;
        public string Name => name;
        public string Description => "Prueba";
        public Task<DevCheckResult> RunAsync(CancellationToken ct) => run(ct);
    }

    private static DevCheckRunner Runner(params IDevCheck[] checks) =>
        new(checks, new DevCheckResultStore(), NullLogger<DevCheckRunner>.Instance, TimeSpan.FromMilliseconds(200));

    [Fact]
    public void Phases_Catalogo_TieneIdsDeBloqueUnicosYFasesF0aF8()
    {
        var ids = DevCatalog.Phases.SelectMany(p => p.Blocks).Select(b => b.Id).ToList();

        Assert.Equal(ids.Count, ids.Distinct().Count());
        Assert.Equal(["F0", "F1", "F2", "F3", "F4", "F5", "F6", "F7", "F8"], DevCatalog.Phases.Select(p => p.Id));
    }

    [Fact]
    public void DiscoverCheckTypes_TodosLosChecks_PertenecenABloquesDelCatalogo()
    {
        var types = DevServiceCollectionExtensions.DiscoverCheckTypes(typeof(IDevCheck).Assembly);

        Assert.NotEmpty(types);
        foreach (var type in types)
        {
            // Block es constante por clase: se lee sin dependencias creando la instancia sin constructor.
            var check = (IDevCheck)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(type);
            Assert.True(DevCatalog.ContainsBlock(check.Block), $"{type.Name} usa el bloque inexistente '{check.Block}'.");
        }
    }

    [Fact]
    public async Task RunAsync_CheckQueLanza_DevuelveFailSinPropagar()
    {
        var runner = Runner(new FakeCheck("B1.2", "Lanza", _ => throw new InvalidOperationException("boom")));

        var run = Assert.Single(await runner.RunAsync(null, null, CancellationToken.None));

        Assert.Equal(DevCheckStatus.Fail, run.Result.Status);
        Assert.Contains("boom", run.Result.Message);
    }

    [Fact]
    public async Task RunAsync_CheckQueExcedeElTiempo_DevuelveFailPorTiempo()
    {
        var runner = Runner(new FakeCheck("B1.2", "Lento", async ct =>
        {
            await Task.Delay(TimeSpan.FromSeconds(30), ct);
            return DevCheckResult.Ok("nunca", TimeSpan.Zero);
        }));

        var run = Assert.Single(await runner.RunAsync(null, null, CancellationToken.None));

        Assert.Equal(DevCheckStatus.Fail, run.Result.Status);
        Assert.Contains("tiempo", run.Result.Message);
    }

    [Fact]
    public async Task RunAsync_FiltroPorBloqueYCheck_EjecutaSoloLoIndicado()
    {
        var ok = Task.FromResult(DevCheckResult.Ok("ok", TimeSpan.Zero));
        var a = new FakeCheck("B1.1", "A", _ => ok);
        var b = new FakeCheck("B1.2", "B", _ => ok);
        var runner = Runner(a, b);

        var byBlock = await runner.RunAsync("b1.2", null, CancellationToken.None);
        var byCheck = await runner.RunAsync("B1.1", DevCheckRunner.IdOf(a), CancellationToken.None);

        Assert.Equal("B", Assert.Single(byBlock).Name);
        Assert.Equal("A", Assert.Single(byCheck).Name);
    }
}

// Corrección B1.2 (opción A, en B1.3) · El check del endpoint JSON se llama por la dirección HTTP de la app.
public class B1_2_DevApiEndpointAddressTests
{
    [Theory]
    [InlineData(new[] { "https://localhost:7135", "http://localhost:5193" }, "http://localhost:5193")]
    [InlineData(new[] { "http://localhost:5193/" }, "http://localhost:5193")]
    [InlineData(new[] { "http://+:80" }, "http://localhost:80")]
    [InlineData(new[] { "http://*:5000" }, "http://localhost:5000")]
    [InlineData(new[] { "http://0.0.0.0:5000" }, "http://localhost:5000")]
    [InlineData(new[] { "http://[::]:5000" }, "http://localhost:5000")]
    [InlineData(new[] { "http://127.0.0.1:5193" }, "http://127.0.0.1:5193")]
    [InlineData(new[] { "https://localhost:7135" }, null)]
    [InlineData(new string[0], null)]
    public void FindHttpAddress_DevuelveLaPrimeraDireccionHttp(string[] addresses, string? expected)
    {
        Assert.Equal(expected, DevApiEndpointCheck.FindHttpAddress(addresses));
    }
}
