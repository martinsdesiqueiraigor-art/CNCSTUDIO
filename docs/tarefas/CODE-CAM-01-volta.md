# CODE-CAM-01 — Volta (programa do CAM simula no Code com o bruto e as ferramentas do CAM, mesmo sem o pacote)

Ficha M, proposta aprovada pelo Igor (28/11, 18:57); fatia a autorizada (19:02). Referência: Fusion e Mastercam escrevem a lista de ferramentas no cabeçalho do programa.

## Fatia a: Core e leitura no Code (`5c624f7`)
- **Cabeçalho do programa (fresa):** o BRUTO ganha a posição no referencial do programa (`(BRUTO 65 X 46 X 18.5 EM X-62.5 Y-3 Z-18.5)`; prisma: menor canto; redondo e tubo em pé: centro da base) e cada ferramenta ganha uma linha (`(FERRAMENTA T1 TOPO D10 RC0.5 CORTE30)`). Tipo, raio de canto, ângulo e comprimento de corte vêm do banco quando o T está nele sem conflito (a mesma regra do pacote); sem o banco, só T e Ø. Nenhum movimento muda.
- **Torno:** linha da ferramenta com tipo e raio da ponta do banco; sem o banco a linha teria só o T e não sai (programa igual ao de antes). O BRUTO do torno fica como estava (face em Z0).
- **`CamHandoffProgram` (novo):** escreve as linhas e monta um pacote do CAM a partir dos comentários de um programa do CAM (assinatura "GERADO PELO CASILLAS CAM"), com o hash do próprio texto.
- **Code desktop:** programa sem `.casillas-cam` ao lado (aberto sozinho, colado numa aba nova ou editado) usa esse pacote: bruto do CAM no setup vazio, Ø e perfil do CAM, aviso quando o banco tem outro Ø ("vale o do CAM"). Pacote do arquivo ao lado continua com prioridade.
- **Web e Code sem pacote:** `ProgramStock.Read` usa a posição do "EM" em vez de adivinhar pela trajetória (o `BRUTO D150 X 20` com zero no centro saía com o centro em X75 Y75).
- CAM passa o banco ativo ao gerar (fresa e torno), para as linhas levarem o tipo.

## Testes
- Novo `CodeCam01Tests` (5): cabeçalho com bruto e ferramentas (banco e sem banco); programa sozinho vira pacote com bruto, Ø, tipo e aviso de banco diferente; bruto com posição não é adivinhado (redondo e tubo); programa de fora do CAM não vira pacote (Siemens lido); torno com tipo e raio da ponta.
- **8 G-codes de referência:** os 7 de fresa ganham só as linhas `FERRAMENTA` e o `EM` no BRUTO (autorizado na ficha); `torno-eixo.nc` intacto.
- **Testes alterados (autorizados na ficha, comparam o cabeçalho):** `StockLine.Without` (ajudante) também tira as linhas `FERRAMENTA`; `CamStockStartTests.Programa_do_calculo_fora_da_tela_igual_ao_gerar` passa o banco também no cálculo fora da tela (a tela passa).
- Core **2293 verdes**. App compila sem avisos.
- Visto no Xvfb: `fresa-zero-g55-canto.nc` aberto sozinho no Code mostra "T1 Ø10 · do CAM" com banco T1 Ø20 (aviso amarelo "vale o do CAM") e o bruto no lugar do zero G55 no canto.

## Fatia b: "Salvar programa" no CAM (este commit), imagem `CAM-Salvar-Programa` aprovada (28/11, 19:20)
- Botão "Salvar programa…" ao lado do Copiar na aba Código NC, na fresa e no torno; travado junto com o Copiar (incompleta, erro, bruto calculando, programa desatualizado).
- Janela do sistema com o nome do trabalho e a extensão do controle (`.nc` Fanuc, `.mpf` Siemens), na última pasta usada (`AppSettings.CamProgramFolder`).
- Grava o programa e, ao lado, o `.casillas-cam` (o mesmo pacote do "Enviar ao Code", com o banco ativo). O console mostra Info "Programa salvo: … e, ao lado, ….casillas-cam". Falha de gravação: aviso na barra de status.
- Diferença da imagem: a confirmação vai como Info no console (não como faixa verde na aba).
- Só App; Core sem mudança nesta fatia. Botão visto no Xvfb; a janela de salvar não foi aberta aqui.

## O que o Igor confere no .exe
1. CAM → Código NC → "Salvar programa…": grava o `.nc` e o `.casillas-cam` na pasta escolhida; abrir o `.nc` no Code.
2. CAM: gerar o BOLTED_FLANGE, Copiar, Code → Novo → colar: bruto Ø120 no lugar e T com o Ø e tipo do CAM ("do CAM").
3. Abrir um .nc do CAM sem o `.casillas-cam` ao lado: o mesmo.
4. T no banco com outro Ø: aviso amarelo, vale o do programa.

## Limites
- Ferramenta fora do banco sai só com o Ø (tipo ausente: simula como topo reto, como antes).
- Cilindro deitado e STEP continuam sem comentário de bruto (só no pacote).
- Nada em máquina.
