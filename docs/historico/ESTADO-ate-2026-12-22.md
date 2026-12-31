# Estado até 22/12/2026

> Histórico. O estado de agora está no [PLANO-MESTRE](../PLANO-MESTRE.md).

Atualizado em 22/12/2026. Este texto descreve o `dev` até o PR 356 (`c3e42fb`). O que já está publicado é o que entrou na `main`: conferir no GitHub.
**Versão:** 1.3.0; o número da compilação está na [última Release](https://github.com/martinsdesiqueiraigor-art/CNCSTUDIO/releases/latest). O `dev` entra na `main` por PR, com ordem do Igor. O merge na `main` publica a web e o instalador na hora.

## Por produto
O estado completo, os limites e o que falta conferir estão no arquivo de cada um.

| Produto | Em uma linha |
|---|---|
| [Code web](../produtos/code-web.md) | no ar, igual no celular e no PC; Fanuc, Siemens e MCS |
| [Code desktop](../produtos/code-desktop.md) | alcançou a web na 1.3.0; conferência no Windows pendente |
| [DNC](../produtos/dnc.md) | web e desktop prontos; falta a máquina real. Aparelho com firmware base, sem teste na placa |
| [CAM](../produtos/cam.md) | fresa e torno com Validar, ferramentas só do armário e folha de setup |
| [Assist](../produtos/assist.md) | plano de fresa (DXF e STEP) e de torno, orçamento de fresa; dados em rascunho |
| [Macro](../produtos/macro.md) | 9 geradores de fresa, Fanuc e Siemens |
| [Otimizador](../produtos/otimizador.md) | só para simulador |
| [Academy](../produtos/academy.md) | módulos 1 e 2 no ar, 3 escrito; tudo rascunho |
| [Loja](../produtos/loja.md) | catálogo em teste |
| [Biblioteca](../produtos/biblioteca.md) | em breve |
| [Calculadoras](../produtos/calculadoras.md) | repositório próprio |

## Entrou em 22/12 (PRs 338 a 356)
- **CAM:** F do armário e T por peça, só gera com ferramenta do banco (fresa e torno); Validar e porta-ferramenta na fresa; aba Vínculos no torno; folha de setup; volta na parede do desbaste adaptativo; Siemens com `D1`.
- **Assist:** ferramentas do armário, plano pela peça STEP, furo passante, conferência da morsa, orçamento pelo Trabalho do CAM e plano do torno.
- **Macro:** os 9 geradores também em Siemens.
- **DNC:** firmware base do aparelho e "Exportar para a caixa"; menu do perfil corrigido na web.
- **Code desktop:** Ciclos também na tela Editar; diâmetro da fresa pelo programa, não pelo banco.

## Entrou de 02/12 a 21/12 (PRs 248 a 335)
- **Code web:** cores por ferramenta, ferramentas desenhadas e por código ISO, barra do Editar, ciclos do torno, MCS, DNC, celular e PC iguais, simulação por tempo de máquina, marcas de erro.
- **Code desktop:** visual novo, Setup ao lado do programa, ciclos, Início, DNC, estatísticas, 3D melhor, faixa por aba, Ajuda, Config., conta e licença, registro de erros, instalador na Release.
- **CAM torno:** bedame de face, castanha e folga, Validar, Sequência, perfil por 3D, resto e alcance.
- **Simulador do torno:** corte pela forma da pastilha, suporte, aresta de trás, rosca de 60°, raio no bedame.

## Limites que valem para tudo
- Nada do CAM rodou em máquina real. Simular e rodar a primeira vez no ar.
- Colisão e fixação não são garantidas.
- Tela mínima 1280×720.
- `CncStudio.Step.Tests` fica fora da solução e do CI: rodar à mão quando mexer em `src/CncStudio.Step`.

## Pendente com o Igor
- Conferir no Windows: lista em [code-desktop.md](../produtos/code-desktop.md) e roteiros em `docs/testes/`.
- Testar o DNC com cabo e máquina.
- Montar e testar a caixa DNC na bancada.
- Dizer o modelo do comando Siemens, para conferir os ciclos no manual.
- Aprovar a próxima ficha do CAM (proposta: TORNO-BEDAME-RAIO-CAM-01).
- Itens "a confirmar" das licenças de terceiros: `docs/transicao/LIC-01-licencas.md`.

## Ponteiros
- Decisões: `docs/transicao/decisoes.md`. Fichas e relatórios: `docs/tarefas/` (modelo `_MODELO.md`).
- Peças de teste: `tests/pecas-teste/F1` e `T1`.
- Notas das versões: `docs/versoes/` até a 1.2.0; da 1.3.0 em diante, `docs/novidades-desktop.md`.
- Estados antigos: `docs/historico/`.
- Testes: vale o resultado do CI.
