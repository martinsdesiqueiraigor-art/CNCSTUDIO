# Auditoria de engenharia do ecossistema Casillas CAM, Code e Assist

> **Foto de 27/12/2026.** Parte dos defeitos citados aqui já foi corrigida: ver a [situação de cada um](CAM/11-diagnostico-tecnico.md#situação-dos-achados-em-28122026). A arquitetura atual está em [ARQUITETURA](../ARQUITETURA.md).

Commit auditado: `0d5765bc2a7029abbd5e5f2f879e09a4400dcc3f` (CNCSTUDIO, ramo `dev`, com o PR 386) · Auditoria de 27/12/2026

**Comece pelo [RELATORIO-FINAL](RELATORIO-FINAL.md).** A primeira página é em linguagem simples.

| Pasta | Conteúdo |
|---|---|
| [CAM](CAM/README.md) | Estratégias, geometria, estoque, gráfico, bibliotecas, testes, diagnóstico e arquitetura-alvo |
| [CODE](CODE/README.md) | Interpretador de G-code e simulação |
| [ASSIST](ASSIST/README.md) | Reconhecimento da peça e planejamento |
| [INTEGRATION](INTEGRATION/README.md) | Como os três trocam dados |
| [provas](provas/) | Código das provas rodadas |
| [PROGRESSO](PROGRESSO.md) | Etapas e o que falta |

## Como ler

- Cada conclusão cita arquivo e linha **desse commit**. Em outro commit as linhas mudam.
- **Validada** quer dizer: um teste automático passou, ou uma simulação foi rodada, nesta auditoria. **Nada foi validado em máquina real.**
- Todo achado tem um código (A1, B1, C1, D1...). A lista completa está em [CAM/11](CAM/11-diagnostico-tecnico.md).
- As provas usam o Core compilado. Para rodar, troque `CAMINHO_DA_COPIA_COMPILADA` no `.csproj` pela sua cópia.
- O código do CNCSTUDIO não foi alterado: esta pasta só acrescenta documentos.
