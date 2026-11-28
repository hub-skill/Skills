"""O que a movimentação envia ao Oracle, conferido com um pool falso (roda sem banco)."""

from collections.abc import AsyncIterator, Iterator
from contextlib import asynccontextmanager, contextmanager
from datetime import UTC, datetime, timedelta, timezone

from app.movimentacao.oracle import MovimentacaoOracle
from app.movimentacao.registros import RegistroErro, RegistroMovimentacao

_BRASILIA = datetime(2026, 1, 2, 9, 30, 0, 123456, tzinfo=timezone(timedelta(hours=-3)))
_ERRO = RegistroErro("r1", "POST", "/x", 422, "entrada_invalida", "Dados inválidos.", None, 1, "teste")


class CursorFalso:
    def __init__(self) -> None:
        self.comandos: list[tuple[str, dict[str, object]]] = []

    def setinputsizes(self, **tipos: object) -> None:
        assert set(tipos) == {"requisicao_em", "resposta_em"}

    async def execute(self, sql: str, parametros: dict[str, object]) -> None:
        self.comandos.append((sql, parametros))


class ConexaoFalsa:
    def __init__(self) -> None:
        self.cursor_falso = CursorFalso()
        self.call_timeout = 0
        self.commits = 0
        self.clobs: list[str] = []

    @contextmanager
    def cursor(self) -> Iterator[CursorFalso]:
        yield self.cursor_falso

    async def createlob(self, tipo: object, texto: str) -> str:
        self.clobs.append(texto)
        return texto

    async def commit(self) -> None:
        self.commits += 1


class PoolFalso:
    def __init__(self) -> None:
        self.conexao = ConexaoFalsa()

    @asynccontextmanager
    async def acquire(self) -> AsyncIterator[ConexaoFalsa]:
        yield self.conexao


async def test_grava_movimentacao_e_erro_com_um_commit_e_instante_em_utc() -> None:
    pool = PoolFalso()
    com_erro = RegistroMovimentacao(
        "A", "POST", "/x", "{}", _BRASILIA, 422, None, _BRASILIA, "ER", "ER", _ERRO
    )

    await MovimentacaoOracle(pool, call_timeout_ms=1234).gravar([com_erro])  # type: ignore[arg-type]

    comandos = pool.conexao.cursor_falso.comandos
    assert [sql.split()[2] for sql, _ in comandos] == ["movimentacao", "log_erros"]
    assert comandos[0][1]["requisicao_em"] == datetime(2026, 1, 2, 12, 30, 0, 123456)
    assert comandos[0][1]["resposta_conteudo"] is None  # sem conteúdo, não cria CLOB
    assert pool.conexao.clobs == ["{}"]
    assert pool.conexao.commits == 1 and pool.conexao.call_timeout == 1234


async def test_sem_erro_grava_so_a_movimentacao() -> None:
    pool = PoolFalso()
    agora = datetime.now(UTC)
    registro = RegistroMovimentacao("B", "POST", "/x", None, agora, 200, "{}", agora, "OK", "OK", None)

    await MovimentacaoOracle(pool).gravar([registro])  # type: ignore[arg-type]

    assert len(pool.conexao.cursor_falso.comandos) == 1
