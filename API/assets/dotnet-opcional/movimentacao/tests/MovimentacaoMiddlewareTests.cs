using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using ProjetoApi.Configuration;
using ProjetoApi.Movimentacao;
using Xunit;

namespace ProjetoApi.IntegrationTests;

/// <summary>Corpo sem tamanho declarado que estoura o limite do servidor durante a leitura.</summary>
public sealed class MovimentacaoMiddlewareTests
{
    private sealed class CorpoQueEstoura : MemoryStream
    {
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            throw new BadHttpRequestException("acima do limite", StatusCodes.Status413PayloadTooLarge);
    }

    [Fact]
    public async Task Corpo_que_estoura_na_leitura_fica_registrado_sem_conteudo()
    {
        const string chave = "chave-de-teste-com-pelo-menos-32-caracteres";
        var fila = new FilaDeMovimentacao(NullLogger<FilaDeMovimentacao>.Instance);
        var destino = new MovimentacaoFalsa();
        var middleware = new MovimentacaoMiddleware(
            contexto => Task.CompletedTask, fila, new MovimentacaoOpcoes(1024), new ApiSettings { ApiKey = chave });
        using var corpo = new CorpoQueEstoura();
        var contexto = new DefaultHttpContext();
        contexto.Request.Headers["X-API-Key"] = chave;
        contexto.Request.Method = "POST";
        contexto.Request.Path = "/x";
        contexto.Request.Body = corpo;

        await middleware.InvokeAsync(contexto);
        using var gravador = new GravadorDeMovimentacao(fila, destino, NullLogger<GravadorDeMovimentacao>.Instance);
        await gravador.StopAsync(CancellationToken.None);

        Assert.Equal("(corpo acima do limite: não gravado)", Assert.Single(destino.Registros).RequisicaoConteudo);
    }
}
