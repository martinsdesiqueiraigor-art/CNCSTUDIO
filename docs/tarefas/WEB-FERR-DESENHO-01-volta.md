<!-- claude-projects-attribution: {"github_login":"martinsdesiqueiraigor-art"} -->
_Requested by **Igor** · [project thread](https://claude.ai/code/project/chan_015zcza3P5EPPu55GwH1uoyo?thread=cmsg_015zcza3P5EPPu55GwH1uoyoKK1zzQLZ2bzTbQj1pkvKtw)_

## WEB-FERR-DESENHO-01: relatório
**Feito:**
- S1 cadastro (`tool-drawing.js` novo, ligado em `tools-ui.js`):
  - Fresa: corte + porca ER + flange e cone BT40 com as mesmas proporções do 3D (SceneMeshes.BtHolder). Ponta por tipo (topo, esférica, toroidal com o raio, broca com o ângulo, macho com filete, cabeçote de facear com pastilhas).
  - Cotas fora do desenho: Ø de corte, Lc, Ø e Lp do porta-ferramenta. Medida vazia sai com "?" e contorno tracejado (nada suposto).
  - Torno, vista de cima: desbaste com pastilha 80°, grampo e parafuso; rosca com pastilha 60° na ponta do cabo (referência torno v2, escolhida pelo Igor); bedame dentro do canal; internas na barra Ø16 com a parede do furo. Ponta marcada, raio ou largura na legenda.
  - Faixa "Geometria OK" ou o erro ao vivo (as mesmas regras do Salvar, mais número T repetido), com o campo errado em vermelho.
- S2 3D (`StockDimensions.cs` novo, `scene3d.js`, `Scene3DView.cs`, `MainView.Sim3D.cs`): cotas do bruto X × Y × Z na fresa e Ø × comprimento no torno. Só com bruto conhecido (setup ou comentário BRUTO). Sem cota: bruto automático, bruto redondo na fresa, sextavado e eixo rotativo. Botão "Cotas" no canto do 3D esconde e mostra (guardado no navegador).

**Arquivos:** src/CncStudio.Web/wwwroot/tool-drawing.js, src/CncStudio.Web/wwwroot/tools-ui.js, src/CncStudio.Web/wwwroot/scene3d.js, src/CncStudio.Web/StockDimensions.cs, src/CncStudio.Web/Scene3DView.cs, src/CncStudio.Web/MainView.Sim3D.cs, docs/tarefas/WEB-FERR-DESENHO-01.md

**Testes:**
- Aprovados: build da web (0 erros; os 5 avisos já existiam no dev).
- Reprovados: nenhum
- Não executados: suíte do Core (o Core não mudou; fica com a Prévia).
- Teste mestre (8 G-codes): não rodado (o Core não mudou).
- Testes alterados: nenhum. Sem teste novo: a mudança é só da web (fora da .sln) e de tela.

**Conferido na nuvem:** web publicada e aberta no Chromium 1280×720, sem conta. T1: Ø50 e Comprimento 90 no 3D. F1: X 124, Y 94, Z 42. Cadastro: toroidal R7 em Ø10 mostra o erro e marca o campo; rosca externa no desenho aprovado. Fotos em /mnt/project-files/web-ferr-desenho-01/ (fora do repositório).

**Limitações e pendências:**
- Erro achado e corrigido no caminho: o build da web corta a reflexão do System.Text.Json (JsonArray com double derrubava o .NET no navegador); o JSON das cotas é escrito à mão.
- Pastilha pelo código ISO (C, D, V, T...) fica para a WEB-FERR-ISO-01 (G: campo novo no setup e no 3D do Core). O T1 usa DCMT (55°) e VCMT (35°), hoje desenhadas como 80°.
- Balanço não aparece no cadastro: a web não guarda essa medida.
- Não conferi o celular real nem o 3D com a simulação andando (pede conta).

**Como validar:**
1. Prévia, Code, abrir tests/pecas-teste/T1/T1.nc, 3D: Ø50 e Comprimento 90 no bruto; botão "Cotas" esconde e mostra.
2. Abrir F1.nc, 3D: X 124, Y 94 e Z 42.
3. Setup, 04 · Ferramenta: cada tipo mostra o desenho novo; digitar raio de canto maior que metade do Ø mostra o erro em vermelho no desenho e no campo.
4. Ferramentas de torno: rosca como na referência v2; bedame dentro do canal.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01B7m9DvWZcbFm5MLptMufbF
