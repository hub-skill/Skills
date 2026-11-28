import os
from collections.abc import AsyncIterator

import pytest
import pytest_asyncio
from httpx import ASGITransport, AsyncClient

from app.main import app
from tests.contrato import afirmar_problema

URL = "/api/v1/transformar"
CABECALHOS = {"X-API-Key": os.environ["API_KEY"]}


@pytest_asyncio.fixture
async def cliente() -> AsyncIterator[AsyncClient]:
    async with AsyncClient(transport=ASGITransport(app=app), base_url="http://test") as cliente_http:
        yield cliente_http


async def test_transforma_texto_e_remove_espacos(cliente: AsyncClient) -> None:
    resposta = await cliente.post(URL, json={"texto": "  ola  "}, headers=CABECALHOS)
    assert resposta.status_code == 200
    assert resposta.json() == {"resultado": "OLA"}


async def test_aceita_unicode_e_tamanho_maximo(cliente: AsyncClient) -> None:
    resposta = await cliente.post(URL, json={"texto": "ç" * 10_000}, headers=CABECALHOS)
    assert resposta.status_code == 200
    assert resposta.json()["resultado"] == "Ç" * 10_000


async def test_rejeita_sem_chave(cliente: AsyncClient) -> None:
    resposta = await cliente.post(URL, json={"texto": "ola"})
    afirmar_problema(resposta, 401, "http_401")


async def test_rejeita_chave_errada(cliente: AsyncClient) -> None:
    resposta = await cliente.post(URL, json={"texto": "ola"}, headers={"X-API-Key": "errada"})
    afirmar_problema(resposta, 401, "http_401")


async def test_apara_espacos_antes_de_medir_o_tamanho(cliente: AsyncClient) -> None:
    resposta = await cliente.post(URL, json={"texto": "a" * 9_999 + "    "}, headers=CABECALHOS)
    assert resposta.status_code == 200


async def test_corpo_que_nao_e_json_responde_422(cliente: AsyncClient) -> None:
    cabecalhos = {**CABECALHOS, "Content-Type": "text/plain"}
    resposta = await cliente.post(URL, content=b'{"texto": "ola"}', headers=cabecalhos)
    afirmar_problema(resposta, 422, "entrada_invalida")


@pytest.mark.parametrize(
    "texto",
    ["", "   ", "a" * 10_001, "ola\x00mundo", "ola\x07", "ola\x1f", "\x1cola"],
    ids=["vazio", "so_espacos", "acima_do_maximo", "byte_nulo", "controle", "ctrl_no_fim", "ctrl_no_inicio"],
)
async def test_rejeita_entrada_invalida(cliente: AsyncClient, texto: str) -> None:
    resposta = await cliente.post(URL, json={"texto": texto}, headers=CABECALHOS)
    afirmar_problema(resposta, 422, "entrada_invalida")


async def test_nao_ecoa_entrada_maliciosa_no_erro(cliente: AsyncClient) -> None:
    payload = "'; DROP TABLE usuarios; --\x00"
    resposta = await cliente.post(URL, json={"texto": payload}, headers=CABECALHOS)
    assert resposta.status_code == 422
    assert payload not in resposta.text
