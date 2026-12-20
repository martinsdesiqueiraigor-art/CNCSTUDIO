# DESK-FIX-TORNO-01: Volta (achados do teste do .exe, build 612)

**1. Estatísticas do torno (corrigido):** o merge 71adb95 manteve o painel do ESTAT-01 e perdeu Operação e Código da DESK-CODE-01, e o nome vinha de `ToolBankLookup.Tools` (junta os bancos de fresa e torno) com Ø de fresa como padrão. Agora: `NameOf` usa o banco do tipo do programa (fresa ou torno); no torno o nome é a descrição do cadastro (Setup/banco do torno), senão o nome do banco, senão "sem cadastro" (nunca um Ø de fresa); a operação e o código de cada T voltam como segunda linha da célula (mesma fonte do web, `SetupSheetBuilder`). O texto de Copiar usa o mesmo nome.

**2. POSIÇÃO x rodapé (só diagnóstico, nada mudado):** os dois leem o mesmo quadro, mas o painel (`ControlPanel.At`) mostra a posição em coordenadas do programa (`now - modal.Offset`, zero de peça tirado) e o rodapé mostra `frame.ToolPosition` (cena, com o zero de peça aplicado). Só coincidem com os zeros G54–G59 em 0. O comentário em `GraphicsPanel.UpdateCommandPanel` ("a posição é a mesma que o X/Z de baixo mostra") vale só nesse caso. Decisão pendente do Igor: os dois em coordenada do programa (recomendado, é o que o comando mostra), ou o painel em máquina.

**3. G00 no material, linha 26 (não verificado):** o PROGRAMAT1.nc não está no repositório nem nos arquivos do projeto; sem ele não dá para comparar com o Validar/CAM e o web. Precisa do arquivo (ou das linhas 20 a 30 e do BRUTO/zero do cabeçalho).

**Conferido:** build do App sem erro. **Não conferido:** foto (headless) e .exe. Testes: nenhum alterado ou novo (só tela).
