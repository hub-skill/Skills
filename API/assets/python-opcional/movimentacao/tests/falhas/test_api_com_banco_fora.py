"""A API de ponta a ponta com o banco fora: sobe, o /health/ready responde 503, a rota continua atendendo
e desliga sem travar. Cobre o lifespan do main.py. ADAPTE a rota, o corpo e os nomes da configuração.
"""

import os

from httpx import ASGITransport, AsyncClient

from app.core.config import get_settings
from app.main import app

URL = "/api/v1/transformar"
CORPO_VALIDO = {"texto": "ola"}
CABECALHOS = {"X-API-Key": os.environ["API_KEY"]}


async def test_api_sobe_atende_e_desliga_com_o_banco_fora(monkeypatch) -> None:  # type: ignore[no-untyped-def]
    monkeypatch.setattr(get_settings(), "pg_port", 1)  # porta sem servidor

    async with (
        app.router.lifespan_context(app),
        AsyncClient(transport=ASGITransport(app=app), base_url="http://test") as cliente,
    ):
        pronto = await cliente.get("/health/ready")
        resposta = await cliente.post(URL, json=CORPO_VALIDO, headers=CABECALHOS)

    assert pronto.status_code == 503 and pronto.json() == {"status": "banco_indisponivel"}
    assert resposta.status_code == 200 and "x-requisicao" in resposta.headers
    del app.state.movimentacao, app.state.pool
