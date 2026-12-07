using System.Text.Json;
using AppVentas.Web.Data.Repositories;
using AppVentas.Web.Infrastructure;
using AppVentas.Web.Infrastructure.DevChecks;
using AppVentas.Web.Infrastructure.Logging;
using AppVentas.Web.Models;
using AppVentas.Web.Models.Dtos;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace AppVentas.Tests.Unit;

// F1/B1.3 · Logs sin BD: archivo alternativo, loggers que nunca lanzan, limpieza de datos,
// protección A-017, cookie de analítica, manejador de excepciones y páginas de error.
public sealed class B1_3_LoggingUnitTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "AppVentas.Tests", "fallback-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    private FallbackLogWriter Writer(LogsOptions? options = null) => new(_folder, options ?? new LogsOptions());

    private static FallbackLogRecord Record(string message, DateTime? at = null) => new()
    {
        OccurredAt = at ?? DateTime.UtcNow,
        Level = "Error",
        Source = "Pruebas",
        Message = message,
        RequestId = "req-1",
        Block = "B1.3",
    };

    // ----- FallbackLogWriter -----

    [Fact]
    public void TryWrite_RegistroValido_EscribeUnaLineaJsonQueSeLee()
    {
        var writer = Writer();

        Assert.True(writer.TryWrite(Record("primero")));
        Assert.True(writer.TryWrite(Record("segundo")));

        var file = writer.FilePathFor(DateOnly.FromDateTime(DateTime.UtcNow));
        Assert.Equal(2, File.ReadAllLines(file).Length);
        var latest = writer.ReadLatest(10);
        Assert.Equal(["segundo", "primero"], latest.Select(r => r.Message));
        Assert.Equal("req-1", latest[0].RequestId);
    }

    [Fact]
    public void TryWrite_ArchivoEnSuTope_NoEscribe()
    {
        var writer = Writer(new LogsOptions { MaxFallbackFileSizeMb = 1 });
        var big = new string('x', 600_000);

        Assert.True(writer.TryWrite(Record(big)));
        Assert.False(writer.TryWrite(Record(big)));
        Assert.Single(writer.ReadLatest(10));
    }

    [Fact]
    public void TryWrite_PrimerEscritoDelDia_BorraArchivosMasViejosQueLaRetencion()
    {
        Directory.CreateDirectory(_folder);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var writer = Writer(new LogsOptions { FallbackRetentionDays = 3 });
        var old = writer.FilePathFor(today.AddDays(-3));
        var kept = writer.FilePathFor(today.AddDays(-2));
        var other = Path.Combine(_folder, "otro.log");
        File.WriteAllText(old, "");
        File.WriteAllText(kept, "");
        File.WriteAllText(other, "");

        Assert.True(writer.TryWrite(Record("hoy")));

        Assert.False(File.Exists(old));
        Assert.True(File.Exists(kept));
        Assert.True(File.Exists(other));
    }

    [Fact]
    public void ReadLatest_LineaDanada_SeIgnora()
    {
        var writer = Writer();
        writer.TryWrite(Record("bueno"));
        File.AppendAllText(writer.FilePathFor(DateOnly.FromDateTime(DateTime.UtcNow)), "{no es json" + Environment.NewLine);

        Assert.Equal("bueno", Assert.Single(writer.ReadLatest(10)).Message);
    }

    [Fact]
    public void TryWriteYReadLatest_CarpetaInvalida_NoLanzan()
    {
        var writer = new FallbackLogWriter(Path.Combine(_folder, "nul<>|:?*"), new LogsOptions());

        Assert.False(writer.TryWrite(Record("x")));
        Assert.Empty(writer.ReadLatest(10));
    }

    // ----- ErrorLogger -----

    private ErrorLogger CreateErrorLogger(FakeLogRepository repository, FallbackLogWriter? fallback = null, HttpContext? context = null) =>
        new(repository, fallback ?? Writer(), new HttpContextAccessor { HttpContext = context },
            Options.Create(new LogsOptions { MaxStackTraceLength = 200 }), NullLogger<ErrorLogger>.Instance);

    [Fact]
    public async Task LogAsync_BdDisponible_GuardaEnBdYDevuelveId()
    {
        var repository = new FakeLogRepository();

        var result = await CreateErrorLogger(repository).LogAsync(new ErrorLogEntry { Source = "S", Message = "M" });

        Assert.Equal(LogStorage.Database, result.Storage);
        Assert.Equal(1, result.Id);
        Assert.Equal("Error", Assert.Single(repository.Errors).Level);
    }

    [Fact]
    public async Task LogAsync_BdLanzaExcepcion_GuardaEnArchivoYNoLanza()
    {
        var repository = new FakeLogRepository { InsertErrorThrows = true };
        var fallback = Writer();

        var result = await CreateErrorLogger(repository, fallback).LogExceptionAsync(new InvalidOperationException("falla"), block: "B1.3");

        Assert.Equal(LogStorage.File, result.Storage);
        Assert.Null(result.Id);
        var record = Assert.Single(fallback.ReadLatest(10));
        Assert.Equal("InvalidOperationException: falla", record.Message);
        Assert.Equal("B1.3", record.Block);
        Assert.Contains("BD caída", record.DatabaseError);
    }

    [Fact]
    public async Task LogAsync_BdDevuelveErrorDeNegocio_GuardaEnArchivo()
    {
        var repository = new FakeLogRepository { InsertErrorResult = Result<long>.Failure(BusinessErrorCode.InvalidData, detail: "@Level inválido") };
        var fallback = Writer();

        var result = await CreateErrorLogger(repository, fallback).LogAsync(new ErrorLogEntry { Source = "S", Message = "M" });

        Assert.Equal(LogStorage.File, result.Storage);
        Assert.Equal("@Level inválido", Assert.Single(fallback.ReadLatest(10)).DatabaseError);
    }

    [Fact]
    public async Task LogAsync_BdYArchivoFallan_NoLanzaYDevuelveNone()
    {
        var repository = new FakeLogRepository { InsertErrorThrows = true };
        var broken = new FallbackLogWriter(Path.Combine(_folder, "nul<>|:?*"), new LogsOptions());

        var result = await CreateErrorLogger(repository, broken).LogAsync(new ErrorLogEntry { Source = "S", Message = "M" });

        Assert.Equal(LogStorage.None, result.Storage);
        Assert.False(result.Saved);
    }

    [Fact]
    public async Task LogAsync_ConPeticion_CompletaRutaSinQueryRequestIdYRecortaTextos()
    {
        var repository = new FakeLogRepository();
        var context = new DefaultHttpContext { TraceIdentifier = "trace-123" };
        context.Request.Path = "/pedido/ABC";
        context.Request.QueryString = new QueryString("?token=secreto");

        await CreateErrorLogger(repository, context: context).LogAsync(new ErrorLogEntry
        {
            Source = new string('s', 400),
            Message = new string('m', 3000),
            StackTrace = new string('t', 500),
            Block = "B1.3-demasiado-largo",
        });

        var row = Assert.Single(repository.Errors);
        Assert.Equal("/pedido/ABC", row.Path);
        Assert.Equal("trace-123", row.RequestId);
        Assert.Equal(LogSanitizer.SourceLength, row.Source.Length);
        Assert.Equal(LogSanitizer.MessageLength, row.Message.Length);
        Assert.Equal(200, row.StackTrace!.Length);
        Assert.Equal(LogSanitizer.BlockLength, row.Block!.Length);
    }

    [Fact]
    public void FromException_ConBloqueEnData_LoTomaDeLaExcepcion()
    {
        var exception = new InvalidOperationException("x") { Data = { [ErrorLogEntry.BlockDataKey] = "B2.4" } };

        var entry = ErrorLogEntry.FromException(exception);

        Assert.Equal("B2.4", entry.Block);
        Assert.Equal("InvalidOperationException: x", entry.Message);
    }

    // ----- EventLogger y AnalyticsTracker -----

    [Fact]
    public async Task EventLogger_RepositorioLanza_NoLanzaYDevuelveNone()
    {
        var logger = new EventLogger(new FakeLogRepository { InsertThrows = true }, new HttpContextAccessor(), NullLogger<EventLogger>.Instance);

        var result = await logger.LogAsync("CatalogChanged", data: new { id = 1 });

        Assert.Equal(LogStorage.None, result.Storage);
    }

    [Fact]
    public async Task AnalyticsTracker_RepositorioLanza_NoLanzaYDevuelveNone()
    {
        var tracker = new AnalyticsTracker(new FakeLogRepository { InsertThrows = true }, new HttpContextAccessor(), NullLogger<AnalyticsTracker>.Instance);

        var result = await tracker.TrackAsync(AnalyticsEventTypes.PageView);

        Assert.Equal(LogStorage.None, result.Storage);
    }

    [Fact]
    public async Task AnalyticsTracker_Web_UsaLaSesionDeLaCookieYNoGuardaIp()
    {
        var repository = new FakeLogRepository();
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("203.0.113.9");
        var tracker = new AnalyticsTracker(repository, new HttpContextAccessor { HttpContext = context }, NullLogger<AnalyticsTracker>.Instance);

        await tracker.TrackAsync(AnalyticsEventTypes.Search, new { q = "matrix" });

        var row = Assert.Single(repository.Analytics);
        Assert.True(AnalyticsSession.IsValid(row.SessionId));
        Assert.Equal("Web", row.Channel);
        Assert.DoesNotContain("203.0.113.9", JsonSerializer.Serialize(row));
    }

    [Fact]
    public void AnalyticsSession_SinCookie_CreaCookieDeSesionHttpOnly()
    {
        var context = new DefaultHttpContext();

        var id = AnalyticsSession.GetOrCreate(context);

        Assert.True(AnalyticsSession.IsValid(id));
        var header = context.Response.Headers.SetCookie.ToString();
        Assert.StartsWith($"{AnalyticsSession.CookieName}={id}", header);
        Assert.Contains("httponly", header, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", header, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("expires", header, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(id, AnalyticsSession.GetOrCreate(context));
    }

    [Theory]
    [InlineData("0123456789abcdef0123456789abcdef", true)]
    [InlineData("0123456789ABCDEF0123456789ABCDEF", false)]
    [InlineData("<script>", false)]
    [InlineData(null, false)]
    public void AnalyticsSession_CookieExistente_SoloSeReusaSiEsValida(string? cookie, bool reused)
    {
        var context = new DefaultHttpContext();
        if (cookie is not null) context.Request.Headers.Cookie = $"{AnalyticsSession.CookieName}={Uri.EscapeDataString(cookie)}";

        var id = AnalyticsSession.GetOrCreate(context);

        Assert.Equal(reused, id == cookie);
        Assert.True(AnalyticsSession.IsValid(id));
    }

    // ----- LogSanitizer -----

    [Fact]
    public void ToSafeJson_PropiedadesSensibles_SeOcultanAunqueEstenAnidadas()
    {
        var json = LogSanitizer.ToSafeJson(new
        {
            nombre = "Ana",
            password = "p1",
            datos = new { accessToken = "t1", items = new[] { new { claveEntregada = "k1", precio = 10 } } },
        })!;

        Assert.DoesNotContain("p1", json);
        Assert.DoesNotContain("t1", json);
        Assert.DoesNotContain("k1", json);
        Assert.Contains("Ana", json);
        Assert.Contains("\"precio\":10", json);
        Assert.Equal(3, json.Split(LogSanitizer.Hidden).Length - 1);
    }

    [Theory]
    [InlineData("{\"token\":\"x\",\"a\":1}", "{\"token\":\"[oculto]\",\"a\":1}")]
    [InlineData("texto libre", "{\"value\":\"texto libre\"}")]
    [InlineData(null, null)]
    public void ToSafeJson_Cadenas_SeTomanComoJsonSiSonValidas(string? input, string? expected)
    {
        Assert.Equal(expected, LogSanitizer.ToSafeJson(input));
    }

    [Theory]
    [InlineData("/ticket/A1?token=abc", "/ticket/A1")]
    [InlineData("/a#frag", "/a")]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void PathOnly_QuitaQueryYFragmento(string? path, string? expected)
    {
        Assert.Equal(expected, LogSanitizer.PathOnly(path));
    }

    [Fact]
    public void Truncate_TextoLargo_RecortaConPuntosSuspensivos()
    {
        Assert.Equal("abcd…", LogSanitizer.Truncate("abcdefgh", 5));
        Assert.Equal("abc", LogSanitizer.Truncate("abc", 5));
    }

    // ----- DevWriteGuard (A-017) -----

    [Theory]
    [InlineData(@".\SQLEXPRESS", true)]
    [InlineData(".", true)]
    [InlineData("(local)", true)]
    [InlineData(@"localhost\SQLEXPRESS", true)]
    [InlineData("tcp:127.0.0.1,1433", true)]
    [InlineData(@"(localdb)\MSSQLLocalDB", true)]
    [InlineData("db85479.public.databaseasp.net", false)]
    [InlineData("tcp:servidor.remoto.com,1433", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void IsLocalServer_DistingueServidoresLocales(string? dataSource, bool expected)
    {
        Assert.Equal(expected, DevWriteGuard.IsLocalServer(dataSource));
    }

    [Fact]
    public void IsLocalServer_NombreDeEsteEquipo_EsLocal()
    {
        Assert.True(DevWriteGuard.IsLocalServer($@"{Environment.MachineName}\SQLEXPRESS"));
    }

    // ----- Manejador de excepciones y páginas de error -----

    private static IServiceProvider Services(IErrorLogger logger) =>
        new ServiceCollection()
            .AddSingleton<IErrorLogger>(logger)
            .BuildServiceProvider();

    [Fact]
    public async Task TryHandleAsync_RutaApi_RespondeProblemDetailsConRequestId()
    {
        var repository = new FakeLogRepository();
        var context = new DefaultHttpContext { TraceIdentifier = "trace-api" };
        context.Request.Path = "/dev/api/checks";
        context.Response.Body = new MemoryStream();
        context.RequestServices = Services(CreateErrorLogger(repository, context: context));
        var handler = new AppExceptionHandler();

        var handled = await handler.TryHandleAsync(context, new InvalidOperationException("x"), CancellationToken.None);

        Assert.True(handled);
        Assert.Equal(500, context.Response.StatusCode);
        Assert.StartsWith("application/problem+json", context.Response.ContentType);
        context.Response.Body.Position = 0;
        using var json = await JsonDocument.ParseAsync(context.Response.Body);
        Assert.Equal("trace-api", json.RootElement.GetProperty("requestId").GetString());
        Assert.Equal("trace-api", Assert.Single(repository.Errors).RequestId);
    }

    [Fact]
    public async Task TryHandleAsync_PaginaHtml_RegistraYDejaQueSeMuestreLaPagina500()
    {
        var repository = new FakeLogRepository();
        var context = new DefaultHttpContext();
        context.Request.Path = "/servicios";
        context.Request.Headers.Accept = "text/html,application/json";
        context.RequestServices = Services(CreateErrorLogger(repository, context: context));
        var handler = new AppExceptionHandler();

        var handled = await handler.TryHandleAsync(context, new InvalidOperationException("x"), CancellationToken.None);

        Assert.False(handled);
        Assert.Single(repository.Errors);
        Assert.Equal(1L, context.Items[AppExceptionHandler.ErrorLogIdItemKey]);
    }

    [Fact]
    public async Task TryHandleAsync_ClienteCancelo_NoRegistra()
    {
        var repository = new FakeLogRepository();
        using var aborted = new CancellationTokenSource();
        aborted.Cancel();
        var context = new DefaultHttpContext { RequestAborted = aborted.Token };
        context.RequestServices = Services(CreateErrorLogger(repository, context: context));
        var handler = new AppExceptionHandler();

        var handled = await handler.TryHandleAsync(context, new OperationCanceledException(), CancellationToken.None);

        Assert.True(handled);
        Assert.Empty(repository.Errors);
    }

    [Theory]
    [InlineData(500, true, "Algo salió mal")]
    [InlineData(503, true, "Algo salió mal")]
    [InlineData(404, false, "No encontramos esta página")]
    [InlineData(403, false, "No tienes acceso a esta página")]
    public void ErrorViewModel_For_TituloYCodigoDeReferenciaSegunEstado(int status, bool showsRequestId, string title)
    {
        var model = ErrorViewModel.For(status, "req");

        Assert.Equal(title, model.Title);
        Assert.Equal(showsRequestId, model.ShowRequestId);
    }

    // ----- DevCheckRunner registra la excepción de un check con su bloque -----

    private sealed class ThrowingCheck : IDevCheck
    {
        public string Block => "B1.3";
        public string Name => "Lanza";
        public string Description => "";
        public Task<DevCheckResult> RunAsync(CancellationToken ct) => throw new InvalidOperationException("boom");
    }

    [Fact]
    public async Task RunAsync_CheckLanza_RegistraElErrorConElBloqueDelCheck()
    {
        var repository = new FakeLogRepository();
        var runner = new DevCheckRunner([new ThrowingCheck()], new DevCheckResultStore(), NullLogger<DevCheckRunner>.Instance,
            errorLogger: CreateErrorLogger(repository));

        var run = Assert.Single(await runner.RunAsync(null, null, CancellationToken.None));

        Assert.Equal(DevCheckStatus.Fail, run.Result.Status);
        var row = Assert.Single(repository.Errors);
        Assert.Equal("B1.3", row.Block);
        Assert.Equal("DevCheck ThrowingCheck", row.Source);
    }
}

/// <summary>Repositorio de logs en memoria para las pruebas unitarias de B1.3.</summary>
internal sealed class FakeLogRepository : ILogRepository
{
    public List<ErrorLogDto> Errors { get; } = [];
    public List<EventLogDto> Events { get; } = [];
    public List<AnalyticsEventDto> Analytics { get; } = [];

    public bool InsertErrorThrows { get; init; }
    public bool InsertThrows { get; init; }
    public Result<long>? InsertErrorResult { get; init; }

    public Task<Result<long>> InsertErrorAsync(ErrorLogDto error, CancellationToken ct)
    {
        if (InsertErrorThrows) throw new InvalidOperationException("BD caída");
        if (InsertErrorResult is not null) return Task.FromResult(InsertErrorResult);
        Errors.Add(error);
        return Task.FromResult(Result<long>.Success(Errors.Count));
    }

    public Task<Result<long>> InsertEventAsync(EventLogDto evt, CancellationToken ct)
    {
        if (InsertThrows) throw new InvalidOperationException("BD caída");
        Events.Add(evt);
        return Task.FromResult(Result<long>.Success(Events.Count));
    }

    public Task<Result<long>> InsertAnalyticsEventAsync(AnalyticsEventDto evt, CancellationToken ct)
    {
        if (InsertThrows) throw new InvalidOperationException("BD caída");
        Analytics.Add(evt);
        return Task.FromResult(Result<long>.Success(Analytics.Count));
    }

    public Task<Result<IReadOnlyList<ErrorLogDto>>> GetLatestErrorsAsync(ErrorLogFilter filter, CancellationToken ct) =>
        Task.FromResult(Result<IReadOnlyList<ErrorLogDto>>.Success(Errors));

    public Task<Result<ErrorLogDto?>> GetErrorByIdAsync(long id, CancellationToken ct) =>
        Task.FromResult(Result<ErrorLogDto?>.Success(id >= 1 && id <= Errors.Count ? Errors[(int)id - 1] : null));

    public Task<Result<IReadOnlyList<EventLogDto>>> GetLatestEventsAsync(int top, string? eventType, CancellationToken ct) =>
        Task.FromResult(Result<IReadOnlyList<EventLogDto>>.Success(Events));

    public Task<Result<IReadOnlyList<AnalyticsEventDto>>> GetLatestAnalyticsEventsAsync(int top, string? eventType, string? channel, CancellationToken ct) =>
        Task.FromResult(Result<IReadOnlyList<AnalyticsEventDto>>.Success(Analytics));

    public Task<Result<DevRowsDeletedDto?>> DeleteDevRowsAsync(CancellationToken ct) =>
        Task.FromResult(Result<DevRowsDeletedDto?>.Success(new DevRowsDeletedDto()));
}
