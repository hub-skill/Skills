using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using ProjetoApi.Bancos;
using Xunit;
using static ProjetoApi.IntegrationTests.ContratoDeErro;

namespace ProjetoApi.IntegrationTests;

/// <summary>Falha de banco na rota: 503 ou 504 no formato padrão. ADAPTE a rota e o corpo.</summary>
public sealed class BancoNaApiTests
{
    private const string Url = "/api/v1/transformar";

    [Fact]
    public void Program_registra_o_DbDataSource_de_verdade()
    {
        // As fábricas dos outros testes trocam o banco por um falso, e isso esconderia um registro esquecido no
        // Program.cs (o /health/ready responderia 503 para sempre). Aqui a fábrica não troca nada nem conecta.
        using var fabrica = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(b => b.UseSetting("Api:ApiKey", ApiFactory.ChaveDeTeste));

        Assert.NotNull(fabrica.Services.GetService<DbDataSource>());
    }

    [Theory]
    [InlineData(false, HttpStatusCode.ServiceUnavailable, "banco_indisponivel")]
    [InlineData(true, HttpStatusCode.GatewayTimeout, "banco_timeout")]
    public async Task Falha_do_banco_vira_503_ou_504(bool expirou, HttpStatusCode status, string codigo)
    {
        Exception falha = expirou ? new BancoExpirouException() : new BancoIndisponivelException();
        using var fabrica = new ApiFactoryConfiguravel(new Dictionary<string, string>(), new ServicoFalso(lancar: falha));
        var cliente = fabrica.CreateClient();
        cliente.DefaultRequestHeaders.Add("X-API-Key", ApiFactory.ChaveDeTeste);

        var resposta = await cliente.PostAsJsonAsync(Url, new { texto = "ola" });

        await AfirmarProblema(resposta, status, codigo);
    }
}
