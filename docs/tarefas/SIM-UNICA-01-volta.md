<!-- claude-projects-attribution: {"github_login":"martinsdesiqueiraigor-art"} -->
_Requested by **Igor** · [project thread](https://claude.ai/code/project/chan_015zcza3P5EPPu55GwH1uoyo?thread=cmsg_015zcza3P5EPPu55GwH1uoyo8NJaZUWGBB4HPgpKtcgr9i)_

## SIM-UNICA-01: relatório
Code e CAM do Windows montam a simulação pelo mesmo código e acusam G00 no material também com a peça girada. Ficha: `docs/tarefas/SIM-UNICA-01.md`. Base: `dev` em 25a7538. Ramo: `claude/project-thread-otip19` (a sessão na nuvem só grava nele; a ficha dizia `ajuste-SIM-UNICA-01`).

**Feito, por fatia:**
1. **Uma montagem só.** Tela do Code, conferência, alta definição, torno e Validar do CAM usam `SimulationFactory.Create`. A cópia do desktop saiu. No Validar, cada ferramenta passa a ter a forma dela (antes, tudo cortava como fresa de topo).
2. **Centro do 4º eixo no programa.** O CAM do Windows escreve a linha `4O EIXO`, uma por eixo (A, B e C). O Core escolhe o centro num lugar só: programa, depois perfil, depois suposto. Programa e perfil diferentes geram aviso com os dois valores.
3. **G00 com a peça girada.** O simulador de voxels acusa o movimento, o giro parado e a primeira descida, também em bruto redondo deitado. Voltar e avançar mantém os mesmos avisos.
4. **Conferência.** No CAM, a batida é grave e trava o Gerar. No Code, entra em Erros. O CAM não dá mais ✓ sem ter simulado o giro.
5. **Comparação Code × CAM.** Mesmas linhas de G00 e mesmo material em F1, F1-unico, F1-lateral, 3+2 e texto no cilindro, e em 3 casos errados de propósito.

**Regras que a ficha não detalhava:**
- **Centro suposto:** o que bate depois do primeiro giro é aviso ("confira o centro do 4º eixo"). O que bate antes dele continua erro, porque não depende do centro.
- **Giro depois do G28:** girar a mesa com a ferramenta numa altura que o programa não diz não é acusado. A descida seguinte é conferida.
- **Descida a prumo:** agora também é conferida em programa com 4º eixo, nas operações sem giro. Nas faces giradas fica "não conferida".

**Programas de referência que mudaram**, só com a linha `4O EIXO` a mais (nenhum movimento): `fresa-3mais2.nc` (2 linhas, A e C), `fresa-texto-cilindro.nc`, `F1-lateral.nc` e `F1-unico.nc`.

**Testes:**
- Suíte do Core inteira, em 2 partes ao mesmo tempo: 3.778 aprovados, nenhum reprovado, 2 ignorados (já eram). Inclui o teste mestre (8 G-codes).
- Novos: `SimUnica01CentroTests`, `SimUnica01GiradaTests`, `SimUnica01ConferenciaTests` e `SimUnica01CodeCamTests`.
- Teste antigo alterado: só `Conferidor01CodeTests`, no preparo (deixou de pular os programas em voxels). Está na lista da ficha. Nenhum resultado esperado mudou.
- **Alarme falso:** 153 programas de `samples/` e `tests/`. Só 4 giram a peça, e nenhum acusou. Nos que não giram, 10 acusam G00, os mesmos do relatório da CONFERIDOR-02. Refiz 6 deles no `dev` antigo e as linhas acusadas são iguais.
- Projeto Web: compila sem erro (não foi aberto).

**Tempo na nuvem, F1-unico (9.143 movimentos):** simular foi de cerca de 320 para 342 ms. A conferência do Code, que antes pulava esse programa, leva cerca de 350 ms fora da tela. Dentro do limite de 0,5 s.

**Conferido na tela (Linux, 1280×720, tela do Code; a licença foi liberada só no programa de teste):**
- F1-unico certo: 0 erros, "✓ rápido".
- F1-unico com a T7 em `Z20.`: Erros (1), linha 9081 `G0 B-90.`.
- F1-unico sem a linha `4O EIXO` e sem perfil: 0 erros, 2 avisos de G00 e "não conferidos: rápido em parte".
- F1 e T1: abrem e simulam até o fim, "✓ rápido".

**Limitações e pendências:**
- Não testado: `.exe` do Windows, desenho 3D (não aparece neste ambiente), tela do CAM (a trava do Gerar foi testada no Core), STEP, PC do Igor e máquina real.
- Continua "não conferido": mesa, fixação, porta e cabeçote contra a peça girando; corte na peça pronta em face girada; eixo no cabeçote; batida menor que a célula da simulação (cerca de 0,4 mm na F1).
- O giro simulado vai em linha reta de um ângulo ao outro. A máquina pode girar pelo outro lado.
- Com o centro suposto, o botão vermelho embaixo do desenho ainda diz "G00 no material", sem dizer que o centro é suposto. A lista e a linha PERCURSO dizem.
- Não houve revisão por outra pessoa ou outro agente.

**Como validar no `.exe`:**
1. Abrir `tests/pecas-teste/F1/F1-unico.nc` no Code sem perfil de máquina: os furos laterais aparecem cortados e não há erro de G00.
2. No bloco da T7, trocar `Z60.` por `Z20.`: sem apertar play, aparece Erro na linha `G0 B-90.`, e o clique leva até ela.
3. Ativar um perfil com o eixo B em Z-30: aparece o aviso com os dois centros.
4. Apagar a linha `4O EIXO` e ficar sem perfil: aparece "não conferidos: rápido", nunca ✓.
5. No CAM, abrir `F1-lateral.casillas-job` com o perfil do 4º eixo: o Validar confere o G00. Na op. 1, mudar a distância da face de 60 para 40: aparece grave e o Gerar trava.
6. Abrir F1 e T1: simulam como antes.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01B7m9DxUAoTf75ZY1W4iAEq
