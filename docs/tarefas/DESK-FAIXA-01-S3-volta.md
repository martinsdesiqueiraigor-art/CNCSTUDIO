## DESK-FAIXA-01 (S3 e exportar/importar): relatório

> Este PR vem depois do PR 333 e inclui os commits dele. Mesclar o 333 primeiro; aqui sobram só os 2 commits abaixo.

**Feito:**
- **S3 Layout lembrado** (`bead036`): o `config.json` ganhou campos novos e opcionais (ausente = como antes): tamanho, posição e maximizado da janela; parte da largura do editor na Dividida e na Simular (0,15 a 0,85; guardada ao trocar de aba e ao fechar); 2D/3D e vista do gráfico; lista de erros aberta. Se a posição guardada cair fora de todas as telas (monitor desligado), a janela abre no centro.
- **Exportar e importar** (Config. › Levar para outro PC): arquivo `.json` no formato `casillas-code-config` versão 1, sem internet. Ele leva máquina, limites, G00, rotação do G96, números sem ponto, tema, CMYK, fonte, Explicar, fundo colorido e velocidade do play. Não leva conta, licença, recentes nem ferramentas. Ao importar, aparece a lista "de → para" e o pedido de confirmação. Arquivo de outro programa, JSON inválido ou versão mais nova dá aviso e não muda nada. Valor inválido dentro do arquivo é ignorado.

**Arquivos:** `src/CncStudio.App/` `Settings/AppSettings.cs`, `Settings/ConfigPage.cs`, `MainWindow.Layout.cs` (novo), `MainWindow.ConfigFile.cs` (novo), `MainWindow.Config.cs`, `MainWindow.Ribbon.cs`, `MainWindow.axaml.cs`. Core: `Preferences/PortableSettings.cs` (novo). Teste novo: `tests/CncStudio.Core.Tests/DeskFaixa01S3Tests.cs`.

**Testes:**
- Aprovados: suíte do Core uma vez, 2.890 aprovados e 2 pulados, com os 7 novos de `DeskFaixa01S3Tests`: ida e volta igual, campo faltando fica como está, 4 arquivos recusados e valores inválidos ignorados.
- Reprovados: nenhum.
- Teste mestre (8 G-codes): verde (dentro da suíte).
- Testes alterados: nenhum.

**Conferido sem tela (F1, 1280×720):**
- Ao fechar, o `config.json` recebeu janela 1280×720, editor 0,40 na Dividida e 0,25 na Simular, gráfico 2D/Iso e lista fechada.
- Mudei no arquivo para editor 0,45 na Simular, lista aberta e vista Topo. Ao reabrir, veio a Simular com o editor mais largo, a lista aberta e o Topo marcado.
- O cartão "Levar para outro PC" aparece na página Config. (foto em project files `desk-faixa-01/fotos-s3/`).

**Limitações e pendências:**
- Não deu para conferir no Linux: as janelas de salvar e abrir arquivo (não abrem sem tela), a confirmação de importar com clique de verdade, posição com dois monitores e maximizado no Windows.
- O "Exportar" leva o que está salvo. Campos mudados na página e ainda não salvos não vão.

**Como validar (no .exe):**
1. Arrastar a divisória do editor na Dividida e na Simular, maximizar ou mover a janela, escolher 3D ou Topo, abrir a lista de erros. Fechar e abrir: volta tudo igual.
2. Apagar `%APPDATA%\CncStudio\config.json`: abre como antes (1280×800, Dividida).
3. Config. › Exportar. Mudar o G00 e a fonte, Salvar. Config. › Importar o arquivo: a lista mostra G00 e fonte voltando. Importar: os valores voltam.
4. Importar um arquivo `.json` qualquer (de outro programa): aviso e nada muda.
