<!-- claude-projects-attribution: {"github_login":"martinsdesiqueiraigor-art"} -->
_Requested by **Igor** · [project thread](https://claude.ai/code/project/chan_015zcza3P5EPPu55GwH1uoyo?thread=cmsg_015zcza3P5EPPu55GwH1uoyoBVakjHy9zBSVqVniMRxTNf)_

## STEP-PONTE-01: relatório
Teste de uma ponte nossa em C++ que lê as faces exatas do STEP com o OpenCASCADE já embutido. **Nenhuma tela ou operação do Casillas usa a ponte.** Ficha: `docs/tarefas/STEP-PRECISAO-01.md` (PR 2), aprovada pelo Igor em 27/12 no cartão ("Aprovar os dois PRs"), já com o workflow novo. Base: `dev` em 25a7538.

**Resultado: os seis itens passaram no Windows, na máquina do GitHub** ([execução](https://github.com/martinsdesiqueiraigor-art/CNCSTUDIO/actions/runs/52211283357)). Falta o PC do Igor.

| Critério da ficha | Windows |
|---|---|
| 1. F1 com 73 faces nos tipos certos, raio e posição a até 0,0001 mm | passou: 36 planos, 29 cilindros, 5 cones, 1 esfera e 2 toros |
| 2. Os 10 furos batem com os do CAM | passou, diâmetro e centro |
| 3. Todo triângulo sabe a sua face | passou |
| 4. STEP cortado, vazio ou falso dá erro em português; face perdida avisa | passou |
| 5. Até 1 MB e nenhuma DLL nova de terceiros | passou: 43 KB; usa só DLLs do OpenCASCADE e do Visual C++ que já vão no pacote |
| 6. F1 em até 0,5 s | passou: 103 ms (706 ms contando a primeira carga do OpenCASCADE) |

**Feito, por fatia:**
1. **Ponte e leitura.** `src/CncStudio.Step.Native` (C++), `StepFaceReader` em `CncStudio.Step` e 6 testes novos. Sem a DLL, o Casillas funciona como hoje e esses testes são ignorados.
2. **Compilação.** `.github/workflows/ponte-step.yml` roda só em push deste ramo. O pacote do conda-forge tem versão e hash fixos. `ci.yml` e `previa.yml` não mudaram.
3. **Teste no PC.** `ponte-teste.exe`, separado do Casillas.

**Testes:** `CncStudio.Step.Tests` com 15 aprovados e nenhum ignorado, no Windows e no Linux. Nenhum teste existente mudou; só o `.csproj` desse projeto ganhou a ponte opcional. O Core não mudou, então a suíte dele fica com a Prévia.

**Testar no PC do Igor (2 minutos):**
1. Abrir a [execução](https://github.com/martinsdesiqueiraigor-art/CNCSTUDIO/actions/runs/52211283357) e baixar `ponte-teste` em Artifacts (50 MB, expira em 03/01).
2. Extrair e abrir `ponte-teste.exe` com dois cliques. Tem que terminar em "TUDO CERTO".
3. Arrastar um STEP real para cima do `.exe`: ele lista as faces.

**Não deu para conferir:**
- O `.exe` no PC do Igor.
- STEP de cliente. Só a F1 e arquivos estragados de propósito foram lidos.
- A ponte foi compilada com um Visual C++ mais novo (14.52) do que as DLLs de apoio do pacote (14.38). Funcionou na máquina do GitHub, mas ela tem o Visual C++ instalado. É o motivo principal de testar no PC. Se a ponte for para o produto, fixar essa versão.

**Licença, sem conclusão jurídica:** passa a haver código nosso ligado direto ao OpenCASCADE (LGPL 2.1 com exceção). Antes de levar ao produto: citar a ponte no aviso de terceiros e confirmar com o advogado se a condição de 05/11 a cobre. A origem do pacote OcctNet continua em aberto.

**Para decidir:** se este PR entra no `dev` como base do passo 3 ou fecha sem merge, já que era um teste. O workflow só roda neste ramo, então entrar no `dev` não o ativa lá.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01B7m9DxSoCq8tf7WsUzxzCj
