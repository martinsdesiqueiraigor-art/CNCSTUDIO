## CODE-BEDAME-RAIO-01: relatório
**Feito:** ficha `docs/tarefas/CODE-BEDAME-RAIO-01.md` (G), aprovada pelo Igor em 14/12 junto com a imagem `code-bedame-raio-01/referencia-campo-raio.png`. Bedame com raio no canto (ex.: L3 R1,5 = bedame esférico).
- **S1 forma:** `LatheToolShape` desenha o inserto do bedame (externo, interno e de face) com os dois cantos da frente arredondados (`RoundedFront`). Raio 0 = canto vivo, como antes. Validação do setup: raio de 0 até metade da largura.
- **S2 simulação:** com raio, o bedame corta pelo contorno do inserto (mesma varredura do CODE-TORNO-01) e não pelo retângulo; o fundo do canal sai redondo. `TurningStock.CutInsert` recebe o lado (externo/interno) explícito, para um G00 longo não ser lido como corte interno.
- **S3 cabeçalho e banco:** `(FERRAMENTA T3 BEDAME-EXTERNO R1.5 L3 ...)` lido e escrito; o raio do banco (`NoseRadius`) chega ao setup do bedame; banco recusa raio maior que metade da largura.
- **S4 web:** campo "Raio do canto (mm)" no cadastro do bedame (vazio = canto vivo), rótulo "L3 R1,5" e desenho 2D com o canto redondo e legenda.
- **S5 exemplo:** `samples/torno/BEDAME_RAIO.nc` (canal R1,5, canal largo e perfil R5), embutido no Code web em Exemplos.
**Testes:**
- Aprovados: suíte do Core inteira, 2705 (2 pulados de sempre). Teste mestre (8 G-codes) verde, nenhum G-code mudou.
- Novos: `CodeBedameRaio01Tests` (forma, validação, cabeçalho, banco, simulação do canal redondo, exemplo sem rápido no material).
- Testes alterados: nenhum.
- Não executados: `Step.Tests` (STEP não mudou).
**Limitações e pendências:**
- Bedame de face com raio: só forma e desenho; a simulação do canal de face continua retangular (anel).
- O cabeçalho escreve `R1.5 L3` (R antes de L), na ordem dos outros campos.
- CAM: canal e sangria não mudaram (fora do escopo da ficha); compensar o raio do bedame no CAM fica para ficha própria.
- .exe do Windows usa o mesmo Core: conferir o 3D do bedame com raio quando o Igor voltar ao PC.
- Foto headless: `code-bedame-raio-01/simulacao-exemplo.png`.
**Como validar:** prévia do PR, Code web → Exemplos → BEDAME_RAIO.nc → Simular → 3D.
1. O canal em Z−15 sai com fundo redondo, o canal largo com os cantos redondos e o perfil R5 sem degrau.
2. Setup → T3: campo "Raio do canto" com 1,5, desenho com ponta redonda e legenda "L 3 · R 1,5".
3. Apagar o raio: o bedame volta ao canto vivo.
