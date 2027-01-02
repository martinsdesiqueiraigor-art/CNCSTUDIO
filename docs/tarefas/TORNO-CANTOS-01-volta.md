## TORNO-CANTOS-01: relatório
Raio e chanfro no desbaste do torno e painel em rpm e mm/rot, em 02/01/2027. Sem ficha: pedido e escopo aprovados pelo Igor na conversa ("Só painel e cantos no desbaste").

**Base:** `dev` em e980ea3.

**Feito:**
1. **Cantos (N26).** `,R` e `,C` do Fanuc e `RND=` e `CHR=` do Siemens entram na leitura do perfil, antes de o ciclo calcular os passes. Valem no desbaste de G71, G72, G73 e CYCLE95, e no acabamento do CYCLE95, onde também sumiam. O G70 continua igual.
2. **Painel (N27).** No torno, S é a rotação no diâmetro em que a ferramenta está, com o limite do G50 ou LIMS. No G96, a velocidade de corte vai numa linha própria. O avanço por rotação aparece como foi programado, em mm/rot; com G98 ou G94, em mm/min. Vale na web, no painel do `.exe` e na barra de baixo do `.exe`. Na fresa nada muda.

**Arquivos:** `MachineExecutor.cs`, `MachineExecutor.Lathe.cs`, `MachineModal.cs`, `ControlPanel.cs`, `control-panel.js`, `ControlPanelOverlay.cs`, `GraphicsPanel.axaml.cs`, testes e documentos.

**Testes:**
- Novos: `TornoCantos01Tests` (16) e `TornoPainel01Tests` (8).
- Aprovados: área do torno, painel e cantos, 542, com os novos.
- Reprovados: nenhum.
- Não executados: suíte completa do Core e conferência na tela, dispensadas pelo Igor em 02/01.
- Teste mestre (8 G-codes): não rodado, dispensado pelo Igor em 02/01.
- Testes alterados: nenhum. G-codes de referência: nenhum mudou.
- App compilado no Linux. Web: só a sintaxe do `control-panel.js` foi conferida, sem publicar nem abrir no navegador.

**Limitações e pendências:**
- `CHF=`, `RNDM=`, `FRC=` e `FRCM=` do Siemens continuam ignorados com aviso (N28), por escolha do Igor.
- As estatísticas e a folha de setup continuam com o avanço em mm/min no torno.

**Como validar:**
1. Abrir um programa de torno com G71, G70 e `G1 X40. ,R1.0` no perfil.
2. Simular até o fim do desbaste, antes do G70: o canto já aparece com raio.
3. Com G96 e G99, conferir no painel a rotação em rpm, que muda com o diâmetro, e o avanço em mm/rot.
4. Trocar `,R1.0` por `,C1.0`: aparece o chanfro.
