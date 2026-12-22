# Estado atual

Atualizado em 22/12/2026. `dev` em `f135eda` (PR 334) e `main` em `305dfea` (PR 335, publicada em 21/12) têm o mesmo conteúdo.
**Versão:** 1.3.0 (Release `code-v1.3.0.534`). O `dev` entra na `main` por PR, com ordem do Igor. O merge na `main` publica a web e o instalador na hora.

## Por produto
O estado completo, os limites e o que falta conferir estão no arquivo de cada um.

| Produto | Em uma linha |
|---|---|
| [Code web](produtos/code-web.md) | no ar, igual no celular e no PC; Fanuc, Siemens e MCS |
| [Code desktop](produtos/code-desktop.md) | alcançou a web na 1.3.0; conferência no Windows pendente |
| [DNC](produtos/dnc.md) | web e desktop prontos; falta a máquina real |
| [CAM](produtos/cam.md) | trilha do torno terminada; próxima ficha a escolher |
| [Assist](produtos/assist.md) | plano 2D e orçamento de fresa; dados em rascunho |
| [Macro](produtos/macro.md) | 9 geradores de fresa, Fanuc |
| [Otimizador](produtos/otimizador.md) | só para simulador |
| [Academy](produtos/academy.md) | módulos 1 e 2 no ar, 3 escrito; tudo rascunho |
| [Loja](produtos/loja.md) | catálogo em teste |
| [Biblioteca](produtos/biblioteca.md) | em breve |
| [Calculadoras](produtos/calculadoras.md) | repositório próprio |

## Entrou desde o último estado (02/12, PR 247)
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
- Conferir no Windows: lista em [code-desktop.md](produtos/code-desktop.md) e roteiros em `docs/testes/`.
- Testar o DNC com cabo e máquina.
- Escolher a próxima ficha do CAM.
- Itens "a confirmar" das licenças de terceiros: `docs/transicao/LIC-01-licencas.md`.
- Definir a licença do repositório.

## Ponteiros
- Decisões: `docs/transicao/decisoes.md`. Fichas e relatórios: `docs/tarefas/` (modelo `_MODELO.md`).
- Peças de teste: `tests/pecas-teste/F1` e `T1`.
- Notas das versões: `docs/versoes/` até a 1.2.0; da 1.3.0 em diante, `docs/novidades-desktop.md`.
- Estados antigos: `docs/historico/`.
- Testes: vale o resultado do CI.
