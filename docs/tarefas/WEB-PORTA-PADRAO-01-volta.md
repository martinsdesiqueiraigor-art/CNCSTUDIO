<!-- claude-projects-attribution: {"github_login":"martinsdesiqueiraigor-art"} -->
_Requested by **Igor** · [project thread](https://claude.ai/code/project/chan_015zcza3P5EPPu55GwH1uoyo?thread=cmsg_015zcza3P5EPPu55GwH1uoyoKK1zzQLZ2bzTbQj1pkvKtw)_

## WEB-PORTA-PADRAO-01: relatório
**Feito:** pedido do Igor (08/12): "Diâmetro e comprimento porta ferramentas padrão para não ter que preencher toda vez". Ferramenta nova no cadastro da web (botão Adicionar e T vindos do programa) já abre com o Ø e o comprimento do porta-ferramenta preenchidos: as últimas medidas salvas neste navegador; na 1ª vez, BT40 com pinça ER32, Ø50 × 60. O valor aparece no campo e pode ser trocado. Ferramentas já salvas não mudam.

**Arquivos:** src/CncStudio.Web/wwwroot/tools-ui.js

**Testes:**
- Aprovados: conferido no Chromium: 1ª ferramenta abre com 50 e 60; depois de salvar uma com 55 e 75, a próxima abre com 55 e 75.
- Reprovados: nenhum
- Não executados: suíte do Core (o Core não mudou).
- Teste mestre (8 G-codes): não rodado (o Core não mudou).
- Testes alterados: nenhum.

**Limitações e pendências:** o padrão fica só neste navegador (como "minhas ferramentas").

**Como validar:** na prévia, Setup > ferramentas > Adicionar > Fresa de topo: Ø e comprimento do porta-ferramenta já preenchidos; salvar com outros valores e adicionar outra: vem com os novos.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01B7m9DvWZcbFm5MLptMufbF
