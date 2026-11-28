import re

from pydantic import BaseModel, Field, field_validator

# Caracteres de controle (exceto tab, LF e CR) e bytes nulos.
CARACTERES_DE_CONTROLE = re.compile(r"[\x00-\x08\x0b\x0c\x0e-\x1f\x7f]")
TAMANHO_MAXIMO_TEXTO = 10_000
# Espaços aparados nas pontas, os mesmos do Trim() do .NET. O str.strip() sem argumento também apagaria os
# controles U+001C a U+001F, que têm de ser recusados.
ESPACOS = "".join(c for c in map(chr, range(0x3001)) if c.isspace() and not "\x1c" <= c <= "\x1f")


class EntradaTexto(BaseModel):
    texto: str = Field(
        ...,
        min_length=1,
        max_length=TAMANHO_MAXIMO_TEXTO,
        description="Texto a ser processado",
        examples=["  exemplo de texto  "],
    )

    # "before": apara antes de medir o tamanho, como no .NET.
    @field_validator("texto", mode="before")
    @classmethod
    def aparar_pontas(cls, valor: object) -> object:
        return valor.strip(ESPACOS) if isinstance(valor, str) else valor

    @field_validator("texto")
    @classmethod
    def validar_texto(cls, valor: str) -> str:
        if CARACTERES_DE_CONTROLE.search(valor):
            raise ValueError("texto contém caracteres de controle ou bytes nulos")
        return valor


class SaidaTexto(BaseModel):
    resultado: str = Field(..., description="Texto processado", examples=["EXEMPLO"])
