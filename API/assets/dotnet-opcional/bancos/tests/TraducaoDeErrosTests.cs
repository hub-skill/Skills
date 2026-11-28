using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;
using ProjetoApi.Bancos;
using ProjetoApi.Health;
using Xunit;

namespace ProjetoApi.UnitTests;

/// <summary>Cada falha do driver vira a exceção certa. Sem banco.</summary>
public sealed class TraducaoDeErrosTests
{
    private static PostgresException ErroDoPostgres(string sqlState) => new("x", "ERROR", "ERROR", sqlState);

    [Fact]
    public async Task Postgres_sem_falha_devolve_o_resultado() =>
        Assert.Equal(7, await ErrosPostgres.TraduzirAsync(() => Task.FromResult(7)));

    [Fact]
    public async Task Postgres_consulta_cancelada_vira_expirou() =>
        await Assert.ThrowsAsync<BancoExpirouException>(
            () => ErrosPostgres.TraduzirAsync<int>(() => throw ErroDoPostgres(PostgresErrorCodes.QueryCanceled)));

    [Fact]
    public async Task Postgres_conexao_perdida_vira_indisponivel() =>
        await Assert.ThrowsAsync<BancoIndisponivelException>(
            () => ErrosPostgres.TraduzirAsync<int>(() => throw ErroDoPostgres("08006")));

    [Fact]
    public async Task Postgres_erro_de_programacao_continua_sendo_erro() =>
        await Assert.ThrowsAsync<PostgresException>(
            () => ErrosPostgres.TraduzirAsync<int>(() => throw ErroDoPostgres("42P01")));

    [Fact]
    public async Task Postgres_tempo_do_driver_vira_expirou_e_falha_de_rede_vira_indisponivel()
    {
        await Assert.ThrowsAsync<BancoExpirouException>(
            () => ErrosPostgres.TraduzirAsync<int>(() => throw new NpgsqlException("x", new TimeoutException())));
        await Assert.ThrowsAsync<BancoIndisponivelException>(
            () => ErrosPostgres.TraduzirAsync<int>(() => throw new NpgsqlException("x", new IOException())));
    }

    [Fact]
    public async Task Oracle_sem_falha_devolve_o_resultado_e_classifica_pelo_numero()
    {
        var causa = new InvalidOperationException();

        Assert.Equal(7, await ErrosOracle.TraduzirAsync(() => Task.FromResult(7)));
        Assert.IsType<BancoExpirouException>(ErrosOracle.Traducao(1013, causa));
        Assert.IsType<BancoIndisponivelException>(ErrosOracle.Traducao(12541, causa));
        Assert.Null(ErrosOracle.Traducao(942, causa));
    }

    [Theory]
    [InlineData(HealthStatus.Healthy, """{"status":"ok"}""")]
    [InlineData(HealthStatus.Unhealthy, """{"status":"indisponivel"}""")]
    public async Task Corpo_generico_de_pronto_do_template(HealthStatus status, string esperado)
    {
        var contexto = new DefaultHttpContext();
        using var corpo = new MemoryStream();
        contexto.Response.Body = corpo;
        var relatorio = new HealthReport(
            new Dictionary<string, HealthReportEntry> { ["x"] = new(status, null, TimeSpan.Zero, null, null) }, TimeSpan.Zero);

        await RespostaDeSaude.Pronto(contexto, relatorio);

        Assert.Equal(esperado, Encoding.UTF8.GetString(corpo.ToArray()));
    }
}
