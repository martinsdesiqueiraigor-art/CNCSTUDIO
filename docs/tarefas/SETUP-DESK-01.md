# Ficha SETUP-DESK-01: Setup de Usinagem no Code desktop, ao lado do editor
Tamanho: G (várias telas, desenho de ferramenta novo em C#, grava texto no programa) · Modelo: Opus no plano + Sonnet na execução
Base: origin/dev em 203f208 (depois da DESK-TEMA-01 no `dev`) · Ramo: ajuste-SETUP-DESK-01 · Pasta: C:\Projetos\_worktrees\SETUP-DESK-01
Objetivo: o .exe ganha o Setup de Usinagem do web (bruto com cotas, fixação, posição, ferramentas com desenho e listas ISO, conferência, gravar no programa), dividindo a tela com o editor como nas imagens 14, 15 e 16.
Ler: @src/CncStudio.Web/wwwroot/setup-ui.js, @src/CncStudio.Web/wwwroot/tool-drawing.js, @src/CncStudio.Web/MainView.Setup.cs; imagens `desk-telas-02/14`, `15`, `16` e `setup-desk-01/referencia-v2-*.png`
Pode mexer: `src/CncStudio.App/` (pasta nova `Setup/`, `MainWindow.axaml(.cs)` para abrir/fechar o painel, `Dialogs/StockDialog*` só para ser substituído, `Dialogs/MachineSettingsDialog.axaml.cs` só o Ø10 sem dado), `src/CncStudio.Core/Scene/` (só código novo do desenho 2D da ferramenta), `tests/CncStudio.Core.Tests/` (testes novos), `tools/CncStudio.Screenshots/`
Não pode mexer: modelo do setup (`MachiningSetup`, `SetupJson`, migração) e formato do `config.json`; `ProgramSetupHeader` (só usar); `SetupBinding`; web; `PlatformModules.cs`; conta/licença
Testes autorizados a mudar: nenhum (se algum quebrar, parar e perguntar)
Pronto quando (o Igor no .exe):
1. Com F1 e T1 abertos, o botão Setup troca o gráfico pelo Setup; o editor continua à esquerda, com as linhas que o setup lê (BRUTO, G54, FERRAMENTA) destacadas e marcadas "→ bruto / zero / T1"; clicar numa dessas linhas abre o passo certo.
2. Passos no alto (01 Bruto, 02 Fixação, 03 Posição, 04 Ferramentas) com ✓ ou pendência; desenho com cotas no meio (cota do programa com cadeado, cota editável em laranja); campos à direita; faixa Conferência; Cancelar / Salvar / Salvar e simular.
3. Ferramentas: lista os T do programa; torno com listas ISO (pastilha e suporte) e desenho ao vivo da ferramenta; fresa com tipo, Ø, raio, comprimento e porta-ferramenta; campo vazio fica vazio.
4. "Escrever bruto e ferramentas no programa" grava o mesmo cabeçalho do web, numa ação só do Desfazer.
5. Salvar e simular: a simulação usa o bruto, a fixação e as ferramentas do setup, igual ao web para F1 e T1 (mesmos avisos, mesmo tempo).
6. Tudo cabe em 1280×720 (editor 400 px, setup no resto).
Decisões já tomadas: Igor aprovou as imagens v2 (19/12): Setup divide a tela com o editor, passos como abas no alto, faixa Conferência. "Do programa" manda quando há BRUTO no programa; "Outro bruto" não muda o programa (regra já do Core, `SetupBinding.ProgramFirst`).

## Contexto (conferido no código)
- O Core já tem tudo que decide: `MachiningSetup` (bruto, fixações, ferramentas, rosca), `SetupJson`, `SetupBinding` (bruto efetivo, diâmetros), `ProgramSetupHeader.Detect/Write/StockNote/ToolNote`, `InsertIso` (pastilha, `BoringBarDiameter`), `LatheToolShape`.
- O desktop já guarda o setup por programa em `AppSettings.Setups` (JSON do Core) e a simulação já o usa (`MainWindow.SimSetup`). Hoje só edita bruto (`StockDialog`) e ferramentas pelo banco; não tem fixação, posição, desenho, listas ISO nem gravação do cabeçalho.
- No web o Setup é HTML (`setup-ui.js` 333 linhas, `tools-ui.js` 246, `tool-drawing.js` 479): nada disso roda no Avalonia. A tela é refeita em C#; a lógica que ainda está só no JS (`checkTool`, `parseHolderCode`, desenho da pastilha/suporte) vai para o Core em C#, com teste, para não ficar duplicada sem teste.
- Achado (conferido): o "T1–T5 com Ø10" do .exe vem do App, não do Core: `MachineSettingsDialog.axaml.cs:102` cria a ferramenta sem dado com `Diameter = _lathe ? 0 : 10`. Fere "nada suposto". Na S4 a ferramenta sem diâmetro fica com o campo vazio (ausente) e a simulação segue a regra atual do Core (sem diâmetro, não compensa e avisa). O "Diâmetro padrão" das configurações é escolha do usuário e fica como está.

## Fatias
**S0 Leitura e plano (sem código).** Mapear campo a campo `setup-ui.js` e `tools-ui.js` → controles Avalonia; listar o que do JS vai para o Core. Mostrar o plano ao Igor (G = Plan Mode).
**S1 Desenho da ferramenta no Core.** `Scene/ToolProfile2D` (nome provisório): contorno 2D da ferramenta de fresa (topo, raio, esférica, broca, fresa-V) e de torno (pastilha pelo ISO, suporte pelo código, bedame, bedame de face, rosca SER/SNR), com o mesmo resultado do `tool-drawing.js`. Porta também `checkTool` e `parseHolderCode`. Testes novos: um por tipo, comparando pontos-chave com o JS (valores tirados do web).
**S2 Painel e Bruto.** Pasta `App/Setup/`: `SetupPanel` no lugar do gráfico (o gráfico volta ao fechar), abas dos passos, rodapé com botões. Passo Bruto: "Do programa" / "Outro bruto", tipos (fresa: prisma, redondo, tubo; torno: redonda, tubo, quadrada, sextavada), desenho com cotas e cadeado (vista de frente no torno, topo/frente na fresa), campos à direita. Substitui o `StockDialog`.
**S3 Fixação e Posição.** Fixação: morsa, grampo, dispositivo, sem fixação (fresa); placa de 3 castanhas, preso, folga, ponta (torno), com o desenho. Posição: zero do programa (G54 lido), Z da face no torno.
**S4 Ferramentas.** Lista dos T do programa (`ProgramSetupHeader.Detect`), "Minhas ferramentas" do banco ativo, editor da ferramenta com desenho ao vivo (S1), listas ISO da pastilha e do suporte, porta-ferramenta com os últimos valores (como o web). Campo vazio = ausente.
**S5 Conferência, editor ligado e gravar.** Faixa Conferência (barra cabe na placa, corte longe da castanha, ferramentas com geometria OK, vindas do Core). Destaque e etiqueta "→ bruto/zero/Tn" nas linhas do editor; clique na linha abre o passo. "Escrever no programa" com `ProgramSetupHeader.Write`, uma ação de Desfazer. Salvar e simular.
**S6 Peças e fotos.** F1 e T1: setup aberto, salvo, simulado; mesmos avisos e tempo do web. Fotos headless 1280×720 dos 4 passos em fresa e torno, comparadas com 14/15/16.

## Testes
- S1: testes novos do desenho (por tipo de ferramenta) e do `parseHolderCode`/`checkTool` em C#.
- S5: teste novo de ida e volta: setup → `ProgramSetupHeader.Write` → `Detect` → mesmo setup, para F1 e T1 (se já não existir em `SetupPrograma01Tests`).
- Portão de cada fatia: suíte do Core uma vez + `CamJobGoldenTests`. Fatias só de tela: compilar App e fotos.

## Riscos
- Desenho da ferramenta diferente do web (dois códigos). Mitigação: S1 no Core com valores do JS nos testes; numa ficha futura o web pode passar a usar o do Core.
- Painel no lugar do gráfico: a simulação em andamento precisa parar e voltar ao mesmo ponto ao fechar.
- Cotas editáveis no desenho (clicar e digitar) são o trecho mais trabalhoso no Avalonia; se não fechar, a S2 entrega cota só nos campos à direita e a edição no desenho vira fatia própria (avisar na Volta).
- Gravar no programa muda o texto do cliente: só com o botão, sempre com Desfazer, e o cabeçalho é o mesmo do web (já testado).
- 3D do setup ("Cotas | 3D") depende do OpenGL do Windows: no Linux só a vista de cotas é conferida; 3D fica na lista do .exe.

## Não entra
folha de setup nova; DNC; ajuda de ciclos; compensação nova (a simulação já compensa G41/G42 quando a ferramenta tem diâmetro).

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/<ID>-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
