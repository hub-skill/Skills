"""O SQL que a movimentação envia ao PostgreSQL, conferido com um pool falso (roda sem banco)."""

from datetime import UTC, datetime

from app.movimentacao.postgres import MovimentacaoPostgres
from app.movimentacao.registros import RegistroErro, RegistroMovimentacao
from tests.dubles import PoolFalso

_AGORA = datetime.now(UTC)
_ERRO = RegistroErro("r1", "POST", "/x", 422, "entrada_invalida", "Dados inválidos.", None, 1, "teste")


def _registro(identificador: str, erro: RegistroErro | None = None) -> RegistroMovimentacao:
    return RegistroMovimentacao(
        identificador, "POST", "/x", "{}", _AGORA, 200, "{}", _AGORA, "OK", "OK", erro
    )


async def test_grava_a_movimentacao_e_o_erro_na_mesma_transacao() -> None:
    pool = PoolFalso()

    await MovimentacaoPostgres(pool, "app").gravar([_registro("A"), _registro("B", _ERRO)])  # type: ignore[arg-type]

    comandos = pool.conexao.comandos
    assert comandos[0][0] == "set transaction read write"
    assert comandos[1][0].startswith("insert into app.movimentacao")
    assert [linha[0] for linha in comandos[1][1]] == ["A", "B"]  # type: ignore[index]
    assert comandos[2][0].startswith("insert into app.log_erros")
    assert [linha[0] for linha in comandos[2][1]] == ["B"]  # type: ignore[index]


async def test_sem_erro_nao_grava_no_log_de_erros() -> None:
    pool = PoolFalso()

    await MovimentacaoPostgres(pool, "app").gravar([_registro("A")])  # type: ignore[arg-type]

    assert not any("log_erros" in sql for sql, _ in pool.conexao.comandos)
