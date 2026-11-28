using Microsoft.Extensions.Logging.Abstractions;
using ProjetoApi.Movimentacao;
using ProjetoApi.Testes;
using Xunit;

namespace ProjetoApi.UnitTests;

/// <summary>O SQL enviado ao PostgreSQL e a fila em segundo plano, com banco falso.</summary>
public sealed class MovimentacaoGravacaoTests
{
    private static readonly RegistroDeErro Erro =
        new("r1", "POST", "/x", 422, "entrada_invalida", "Dados inválidos.", null, 1, "Teste");

    private static RegistroDeMovimentacao Registro(string id, RegistroDeErro? erro = null) =>
        new(id, "POST", "/x", null, DateTimeOffset.UtcNow, 200, "{}", DateTimeOffset.UtcNow, "OK", "OK", erro);

    private static FilaDeMovimentacao Fila(int capacidade = FilaDeMovimentacao.Capacidade) =>
        new(NullLogger<FilaDeMovimentacao>.Instance, capacidade);

    private sealed class Destino(bool falhar = false) : IRepositorioDeMovimentacao
    {
        public List<int> Lotes { get; } = [];

        public Task GravarAsync(IReadOnlyList<RegistroDeMovimentacao> registros, CancellationToken cancellationToken)
        {
            if (falhar)
            {
                throw new InvalidOperationException("banco fora");
            }

            Lotes.Add(registros.Count);
            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task Postgres_grava_movimentacao_e_erro_numa_transacao()
    {
        await using var fonte = new FonteFalsa();

        await new MovimentacaoPostgres(fonte, "app").GravarAsync([Registro("A"), Registro("B", Erro)], CancellationToken.None);

        Assert.Equal("set transaction read write", fonte.Comandos[0].Sql);
        Assert.Equal(
            ["app.movimentacao", "app.movimentacao", "app.log_erros"],
            fonte.Comandos.Skip(1).Select(c => c.Sql.Split(' ')[2]));
        Assert.Equal(DBNull.Value, fonte.Comandos[1].Valores[3]); // sem conteúdo = nulo no banco
        Assert.Equal("B", fonte.Comandos[3].Valores[0]);
        Assert.Equal(1, fonte.Commits);
    }

    [Fact]
    public void Fila_cheia_descarta_sem_bloquear()
    {
        var fila = Fila(capacidade: 1);

        fila.Registrar(Registro("A"));
        fila.Registrar(Registro("B"));

        Assert.Equal(1, fila.Descartados);
    }

    [Fact]
    public async Task Parar_grava_o_que_ficou_na_fila_em_lotes()
    {
        var fila = Fila();
        var destino = new Destino();
        for (var i = 0; i < 150; i++)
        {
            fila.Registrar(Registro($"{i}"));
        }

        using var gravador = new GravadorDeMovimentacao(fila, destino, NullLogger<GravadorDeMovimentacao>.Instance);
        await gravador.StopAsync(CancellationToken.None);

        Assert.Equal([100, 50], destino.Lotes);
    }

    [Fact]
    public async Task Falha_do_banco_perde_o_lote_sem_derrubar_o_gravador()
    {
        var fila = Fila();
        using var gravador = new GravadorDeMovimentacao(fila, new Destino(falhar: true), NullLogger<GravadorDeMovimentacao>.Instance);
        await gravador.StartAsync(CancellationToken.None);

        fila.Registrar(Registro("A"));
        using var prazo = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (gravador.Perdidos == 0)
        {
            await Task.Delay(10, prazo.Token);
        }

        await gravador.StopAsync(CancellationToken.None);
        Assert.Equal(1, gravador.Perdidos);
    }
}
