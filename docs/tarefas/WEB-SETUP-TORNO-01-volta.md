## WEB-SETUP-TORNO-01: relatório
**Feito:**
- Montagem ilustrativa do torno: barra deitada no eixo Z com linha de centro, placa (corpo atrás e castanhas) à esquerda, face e Z0 (laranja) à direita, eixos Z para a direita e X para cima. Tubo mostra o furo tracejado; sextavado, as arestas.
- Referência dimensional do torno: a lateral fica deitada, com a cota D do comprimento embaixo.
- Placa de três castanhas no torno: campo opcional "Comprimento preso na placa (mm)" (GripLength, que o setup já tinha desde o DESK-01). Vazio não é gravado (nada suposto). Ao salvar: maior que zero e menor que o comprimento da barra. O desenho mostra "preso" e "balanço".

**Arquivos:** src/CncStudio.Web/wwwroot/setup-ui.js, tests/CncStudio.Core.Tests/WebSetupTorno01Tests.cs, docs/tarefas/WEB-SETUP-TORNO-01.md

**Testes:**
- Aprovados: filtro WebSetupTorno01 + Web01Setup + SetupModel, 53.
- Reprovados: nenhum
- Não executados: suíte do Core inteira (o Core não mudou desde a SIM-COR-01, que passou 2.406; fica com a Prévia).
- Teste mestre (8 G-codes): não rodado (o Core não mudou).
- Testes alterados: nenhum. Novos (2): comprimento preso vindo da web entra no setup e volta igual; sem comprimento preso o campo não é gravado.

**Conferido na nuvem:** web publicada e aberta no Chromium (1280×720 e 412×860), T1, sem fixação e com placa, preso 25 mm. Fotos em /mnt/project-files/testes-nuvem/web-setup-torno-01/ (fora do repositório).

**Limitações e pendências:**
- Não conferi o 3D com o comprimento preso na web (a simulação pede conta); a cena já usa o GripLength desde o DESK-01.
- A barra quadrada/retangular no torno é desenhada pela maior medida.

**Como validar:**
1. Prévia, Code, abrir tests/pecas-teste/T1/T1.nc, botão de setup.
2. A montagem mostra a barra deitada com Z0 na face.
3. Escolher "Placa de três castanhas" e informar 25 em "Comprimento preso na placa": aparecem preso 25 e balanço 65.
4. Salvar, reabrir o setup: o 25 continua; apagar o campo e salvar: volta a estimar.
5. No celular em pé, o desenho e os campos cabem na tela.
