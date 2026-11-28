using System.Data;
using System.Data.Common;
using System.Text.RegularExpressions;

namespace ProjetoApi.Movimentacao;

/// <summary>
/// Movimentação no PostgreSQL: o usuário da aplicação só tem INSERT em movimentacao e log_erros (nada de leitura, alteração
/// ou exclusão). Cada lote é uma transação: a movimentação e, quando houver, o seu erro. A sessão da API é somente leitura
/// (default_transaction_read_only): só as transações daqui pedem escrita.
/// Recebe um <see cref="DbDataSource"/> (o NpgsqlDataSource é um) para os testes usarem um dublê, sem banco.
/// </summary>
public sealed partial class MovimentacaoPostgres : IRepositorioDeMovimentacao
{
    private readonly DbDataSource _fonte;
    private readonly string _sqlMovimentacao;
    private readonly string _sqlErro;

    public MovimentacaoPostgres(DbDataSource fonte, string esquema)
    {
        ArgumentNullException.ThrowIfNull(fonte);
        ValidarEsquema(esquema);
        _fonte = fonte;
        _sqlMovimentacao =
            $"insert into {esquema}.movimentacao (requisicao_id, metodo, rota, requisicao_conteudo, requisicao_em,"
            + " situacao_requisicao, status_http, resposta_conteudo, resposta_em, situacao_resposta)"
            + " values ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10)";
        _sqlErro =
            $"insert into {esquema}.log_erros (requisicao_id, request_id, metodo, rota, status, codigo, titulo, tipo_excecao,"
            + " duracao_ms, ambiente) values ($1, $2, $3, $4, $5, $6, $7, $8, $9, $10)";
    }

    /// <summary>O nome do schema vem da configuração e entra no SQL: só identificador simples.</summary>
    internal static void ValidarEsquema(string esquema)
    {
        ArgumentNullException.ThrowIfNull(esquema);
        if (!IdentificadorSimples().IsMatch(esquema))
        {
            throw new ArgumentException("Esquema inválido.", nameof(esquema));
        }
    }

    public async Task GravarAsync(IReadOnlyList<RegistroDeMovimentacao> registros, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(registros);
        if (registros.Count == 0)
        {
            return;
        }

        await using var conexao = await _fonte.OpenConnectionAsync(cancellationToken).ConfigureAwait(false);
        await using var transacao = await conexao.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
        await using (var leituraEscrita = conexao.CreateCommand())
        {
            leituraEscrita.Transaction = transacao;
            leituraEscrita.CommandText = "set transaction read write";
            await leituraEscrita.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        await using var lote = conexao.CreateBatch();
        lote.Transaction = transacao;
        foreach (var r in registros)
        {
            Acrescentar(lote, _sqlMovimentacao,
                (DbType.String, r.RequisicaoId),
                (DbType.String, r.Metodo),
                (DbType.String, r.Rota),
                (DbType.String, r.RequisicaoConteudo),
                (DbType.DateTimeOffset, r.RequisicaoEm.ToUniversalTime()),
                (DbType.String, r.SituacaoRequisicao),
                (DbType.Int16, (short)r.StatusHttp),
                (DbType.String, r.RespostaConteudo),
                (DbType.DateTimeOffset, r.RespostaEm.ToUniversalTime()),
                (DbType.String, r.SituacaoResposta));

            if (r.Erro is { } e)
            {
                Acrescentar(lote, _sqlErro,
                    (DbType.String, r.RequisicaoId),
                    (DbType.String, e.RequestId),
                    (DbType.String, e.Metodo),
                    (DbType.String, e.Rota),
                    (DbType.Int16, (short)e.Status),
                    (DbType.String, e.Codigo),
                    (DbType.String, e.Titulo),
                    (DbType.String, e.TipoExcecao),
                    (DbType.Int32, e.DuracaoMs),
                    (DbType.String, e.Ambiente));
            }
        }

        await lote.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        await transacao.CommitAsync(cancellationToken).ConfigureAwait(false);
    }

    private static void Acrescentar(DbBatch lote, string sql, params (DbType Tipo, object? Valor)[] valores)
    {
        var comando = lote.CreateBatchCommand();
        comando.CommandText = sql;
        foreach (var (tipo, valor) in valores)
        {
            var parametro = comando.CreateParameter();
            parametro.DbType = tipo;
            parametro.Value = valor ?? DBNull.Value;
            comando.Parameters.Add(parametro);
        }

        lote.BatchCommands.Add(comando);
    }

    [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_]*$")]
    private static partial Regex IdentificadorSimples();
}
