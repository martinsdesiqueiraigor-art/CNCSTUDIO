<!-- claude-projects-attribution: {"github_login":"martinsdesiqueiraigor-art"} -->
_Requested by **Igor** · [project thread](https://claude.ai/code/project/chan_015zcza3P5EPPu55GwH1uoyo?thread=cmsg_015zcza3P5EPPu55GwH1uoyoKK1zzQLZ2bzTbQj1pkvKtw)_

## WEB-FERR-ISO-02: relatório
**Feito:**
- S1 Core: `InsertIso.Parse` aceita o código curto das listas ("D11" = forma + tamanho; espessura típica do tamanho, só para o desenho) e `HolderApproach` aceita o ângulo do suporte ("93", "107.5", de 30° a 120°). Código completo continua igual.
- S2 Web: no cadastro do torno (desbaste externo e barra interna), listas "Forma da pastilha", "Tamanho (aresta)", "Raio da ponta (mm)" e "Ângulo do suporte". Vazio mostra o que vem do programa ("do programa: D 11 mm", "do programa: 93° (SDJCR2525M11)"). O código completo fica em "Código completo (avançado)" (abre sozinho quando a ferramenta já tem código completo). Legenda: "Pastilha V 11 mm rômbica 35° · suporte κ 93°".

**Arquivos:** src/CncStudio.Core/Scene/InsertIso.cs, src/CncStudio.Web/wwwroot/tools-ui.js, src/CncStudio.Web/wwwroot/tool-drawing.js, tests/CncStudio.Core.Tests/WebFerrIso02Tests.cs (novo), docs/tarefas/WEB-FERR-ISO-02.md

**Testes:**
- Aprovados: suíte do Core 2.462 aprovados, 2 ignorados (já eram); inclui `WebFerrIso02Tests` (17 novos) e o teste mestre.
- Reprovados: nenhum
- Não executados: suíte completa da .sln (fica com a Prévia).
- Teste mestre (8 G-codes): verde (dentro da suíte do Core).
- Testes alterados: nenhum.

**Conferido na nuvem:** cadastro no Chromium (444 px): T1 sem nada mostra o programa nas listas e o desenho DCMT; escolhendo V, 0,4 e 93° o desenho troca e Salvar valida; T2 com código completo abre as listas em V 16 mm e 93° (SVJCR). Fotos em /mnt/project-files/web-ferr-iso-02/.

**Limitações e pendências:**
- Ao trocar a forma, o tamanho vai para um tamanho comum da forma nova (aparece na lista; dá para trocar).
- Não conferi no celular real nem o 3D com a simulação andando (pede conta).

**Como validar:**
1. Na prévia, abrir tests/pecas-teste/T1/T1.nc e ir em Setup > ferramentas, T1.
2. As listas dizem "do programa: D 11 mm" e "do programa: 93°".
3. Escolher Forma V, Raio 0,4 e Ângulo 93°: o desenho mostra a pastilha 35°.
4. Salvar e abrir o 3D: a T1 aparece com a pastilha 35°.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01B7m9DvWZcbFm5MLptMufbF
