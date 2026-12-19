# Ficha DESK-NOVO-01: Code desktop igual ao Code web (ficha mestra)
Tamanho: plano (sem código) · Modelo: Opus no plano + Sonnet na execução de cada ficha filha
Base: origin/dev em 203f208 · Ramo: claude/project-thread-4nea30 (só documento) · Pasta: C:\Projetos\_worktrees\DESK-NOVO-01
Objetivo: levar o Casillas Code desktop (.exe, offline) à interface e aos recursos do Code web, pelas 16 telas aprovadas.
Ler: @docs/transicao/decisoes.md, imagens em project files `desk-telas-02/` (01 a 16) e `setup-desk-01/referencia-v2-*.png`
Pode mexer: só `docs/tarefas/` (esta ficha e as filhas)
Não pode mexer: código; cada ficha filha tem o seu escopo e o seu OK
Testes autorizados a mudar: nenhum
Pronto quando (o Igor):
1. Aprovar a ordem e as dependências abaixo.
2. Aprovar a DESK-TEMA-01 (1ª) e a SETUP-DESK-01 (2ª).
3. As outras fichas filhas são escritas uma de cada vez, só depois da anterior entrar no `dev`.
Decisões já tomadas (Igor, 19/12):
- Azul-escuro como o web; abas grandes no alto (Arquivo, Editar, Dividida, Simular, Config., Máquina); módulos ficam na coluna da esquerda (sem menu "Módulos"); ajuda de ciclos em gaveta à direita; editor sempre visível; Setup divide a tela com o editor.
- O desktop tem de funcionar sem internet. Nada de casca WebView: porta peça por peça, em Avalonia, reaproveitando o Core.
- As 16 imagens de `desk-telas-02/` são a referência de tela de cada ficha filha (regra "tela começa por imagem aprovada" já cumprida).

## O que já existe e muda o tamanho do trabalho (conferido no código, dev 203f208)
- **Simulação, avisos, setup e cabeçalho já são do Core.** `SetupBinding`, `MachiningSetup`, `SetupJson`, `ProgramSetupHeader.Write/Detect`, `InsertIso`, `LatheToolShape` servem web e desktop. A porta é de tela, não de lógica.
- **Vários painéis do web já são Avalonia em C#** (o web é Avalonia.Browser, não HTML): `CyclePanel.cs` (685 linhas), `CycleDrawing.cs`, `StatsPanel.cs`, `ComparePanel.cs`, `MainView.SimBar.cs`, `MainView.SimLoop.cs`. Dá para reaproveitar quase inteiros.
- **Em HTML/JS no web (precisam ser refeitos em C#):** Setup (`setup-ui.js`, 333 linhas), desenho das ferramentas (`tool-drawing.js`, 479), DNC (`dnc.js`, usa Web Serial), conta (`account.js`, protegido).
- **Compensação G41/G42:** a simulação do Core já desloca a trajetória (`PathPostProcessing.ApplyCompensation`), mas só quando a ferramenta tem diâmetro; sem diâmetro avisa e mostra a trajetória programada. Nenhuma ficha promete compensação sem diâmetro.
- **"T1–T5 com Ø10" no .exe:** vem de `MachineSettingsDialog.axaml.cs:102` (ferramenta sem dado nasce Ø10 na fresa). Corrigido na SETUP-DESK-01 (campo vazio = ausente).
- **Fonte:** o App já registra Inter (`Avalonia.Fonts.Inter`); o editor usa Cascadia Mono/Consolas. Não entra fonte nova.
- **Arquivo protegido no caminho:** `PlatformModules.cs` (lista dos módulos da coluna). O tema mexe só no estilo (`ModuleRailStyle.cs`); se precisar do `PlatformModules.cs`, parar e pedir liberação.

## Decisão técnica proposta (vale para todas as filhas)
Painéis do web feitos em Avalonia entram no App **por link de arquivo** no `.csproj` (`<Compile Include="..\CncStudio.Web\X.cs" Link=...>`), com o que for só do navegador atrás de uma interface pequena. É reversível e evita duas cópias. Se um painel depender demais do `MainView` do web, copiar e marcar a origem no comentário. Um projeto comum (`CncStudio.Ui`) fica para depois, se o link ficar pesado.

## Ordem proposta e dependências
| # | Ficha | O quê | Tam. | Depende de | Telas |
|---|---|---|---|---|---|
| 1 | DESK-TEMA-01 | Cores azul-escuro, topo com abas grandes, coluna de módulos, barra do editor, rodapé, estilos de botão/campo/diálogo | M | — | 01, 02, 03 (moldura) |
| 2 | SETUP-DESK-01 | Setup de Usinagem dividindo a tela com o editor (Bruto, Fixação, Posição, Ferramentas, Conferência, desenho da ferramenta, listas ISO, gravar no programa) | G | 1 | 14, 15, 16 |
| 3 | DESK-SIM-01 | Barra da simulação por tempo (marcas por ferramenta, velocidade), linha do editor → posição da simulação, painel Posição/Falta | M | 1 | 01, 02, 03 |
| 4 | DESK-CICLOS-01 | Gaveta de ajuda de ciclos à direita (440 px), reaproveitando `CyclePanel` | M | 1 | 04 |
| 5 | DESK-INICIO-01 | Início do Code e Exemplos (F1, T1, peças de teste embutidas) | P | 1 | 05, 07 |
| 6 | DESK-DNC-01 | Aba Máquina: enviar/receber pela serial (RS-232) no Windows | G | 1 | 06 |
| 7 | DESK-ESTAT-01 | Estatísticas (tempo por ferramenta) e Comparar no estilo novo | P | 1, 3 | 08, 09 |
| 8 | DESK-CONFIG-01 | Configurações e perfis de máquina (tela 10: só campos que o Core já usa; limites de curso e zeros só se a simulação usar) | M | 1, 2 | 10 |
| 9 | DESK-CONTA-01 | Tela de conta/licença no estilo novo (só aparência) | G (licença) | 1 | 11 |
| 10 | DESK-DIALOGOS-01 | Buscar/Trocar/Renumerar, Ir para linha, Confirmar, Aviso de erro | P | 1 | 12, 13 |

Por que esta ordem: o tema é a base de todas as telas (fazer depois obrigaria a refazer cada uma). O Setup é o que mais falta no .exe e o Igor pediu primeiro. A simulação por tempo vem antes de Estatísticas porque a barra usa os mesmos tempos por ferramenta. DNC e Conta são G (porta serial no Windows; licença) e ficam no fim.

Fichas 3 a 10 dependem só da 1: depois do tema, a ordem pode mudar se o Igor preferir.

## Cuidados que valem para as filhas
- **MCS 500:** campos e modelos de ciclo usam o formato real (`:CYC CALL 24 DLONG` com parâmetros nomeados, `LBS SET 1` … `LBS SET 0`, `POS L X A … Z A … F0`), como o `McsTranslator`. Nunca o estilo Heidenhain dos protótipos do celular (`CYC DEF`, `BEGIN PGM`). Só oferecer ciclos MCS que o tradutor já entende (22 reto, 23, 24, 33).
- **Compensação:** só mostrar trajetória compensada quando a ferramenta tem diâmetro (Setup ou cabeçalho); senão o aviso atual do Core.
- **Consultor IA:** só online. Não entra nesta série; se entrar depois, o botão diz "precisa de internet" offline e nada mais muda.
- **Offline:** nenhuma ficha pode depender de internet, fora conta/licença (já com 7 dias offline).
- **Licença:** telas novas respeitam o `LicenseGate` atual (somente leitura quando vencida).
- **1280×720:** toda tela conferida nesse tamanho, foto headless na Volta.
- **Peças-teste:** F1 e T1 no fim de cada ficha (Code); o que não der no Linux (3D, serial, .exe) vai na lista de pendências do Igor.

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/<ID>-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
