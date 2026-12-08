<!-- claude-projects-attribution: {"github_login":"martinsdesiqueiraigor-art"} -->
_Requested by **Igor** · [project thread](https://claude.ai/code/project/chan_015zcza3P5EPPu55GwH1uoyo?thread=cmsg_015zcza3P5EPPu55GwH1uoyoKK1zzQLZ2bzTbQj1pkvKtw)_

## EXEMPLOS-PECAS-TESTE-01: relatório
**Feito:** pedido do Igor (08/12): "Incluir programa de teste para torno e fresa com setup no programa (bruto e ferramentas)". As peças de teste do CAM entram nos exemplos: F1 (fresa, BRUTO 124 × 94 × 42 e 6 ferramentas) e T1 (torno, BRUTO D50 × 90 e 9 ferramentas com pastilha ISO e suporte). Na web ficam em Exemplos > "Peças de teste (bruto e ferramentas no programa)"; no .exe, na pasta samples/pecas-teste. A fonte é a mesma dos testes (tests/pecas-teste), então não há cópia para ficar velha.

**Arquivos:** src/CncStudio.Web/CncStudio.Web.csproj, src/CncStudio.Web/MainView.axaml.cs, src/CncStudio.App/CncStudio.App.csproj

**Testes:**
- Aprovados: build da web e do App (0 erros).
- Reprovados: nenhum
- Não executados: suíte do Core (o Core não mudou; fica com a Prévia).
- Teste mestre (8 G-codes): não rodado (o Core não mudou).
- Testes alterados: nenhum. As duas peças já têm teste (PecasTeste).

**Conferido na nuvem:** web publicada no Chromium 1280×720, sem conta: o menu mostra o grupo novo; T1 abre com Ø50 e Comprimento 90 no 3D; F1 abre com X 124, Y 94, Z 42. Fotos em /mnt/project-files/exemplos-pecas-teste/.

**Limitações e pendências:**
- A F1 abre com "13 avisos" na web, o mesmo que já aparece ao abrir o arquivo pelo botão Abrir (não é deste PR).
- Só Fanuc (as peças do CAM são Fanuc). O instalador do .exe não foi gerado aqui.

**Como validar:**
1. Na prévia, menu ☰ > Exemplos > "Peças de teste (bruto e ferramentas no programa)".
2. Abrir "T1 TORNO BRUTO E FERRAMENTAS" e ir ao 3D: bruto Ø50 × 90; em Setup > ferramentas, T1 a T9 vêm do programa.
3. Abrir "F1 FRESA BRUTO E FERRAMENTAS": bruto 124 × 94 × 42.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01B7m9DvWZcbFm5MLptMufbF
