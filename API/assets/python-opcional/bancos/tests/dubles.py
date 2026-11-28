"""Dublês de banco para os testes rodarem sem servidor: registram o SQL enviado em vez de executá-lo.

Uso: ``monkeypatch.setattr(app.state, "pool", PoolFalso(), raising=False)``.
"""

from collections.abc import AsyncIterator
from contextlib import asynccontextmanager


class ConexaoFalsa:
    def __init__(self) -> None:
        self.comandos: list[tuple[str, object]] = []

    async def execute(self, sql: str, parametros: object = None) -> None:
        self.comandos.append((sql, parametros))

    async def executemany(self, sql: str, linhas: list[object]) -> None:
        self.comandos.append((sql, list(linhas)))

    @asynccontextmanager
    async def transaction(self) -> AsyncIterator[None]:
        yield

    @asynccontextmanager
    async def cursor(self) -> AsyncIterator["ConexaoFalsa"]:
        yield self


class PoolFalso:
    """Imita o AsyncConnectionPool do psycopg_pool: uma conexão só."""

    def __init__(self) -> None:
        self.conexao = ConexaoFalsa()

    @asynccontextmanager
    async def connection(self) -> AsyncIterator[ConexaoFalsa]:
        yield self.conexao
