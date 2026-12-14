<!-- claude-projects-attribution: {"github_login":"martinsdesiqueiraigor-art"} -->
_Requested by **Igor** · [project thread](https://claude.ai/code/project/chan_015zcza3P5EPPu55GwH1uoyo?thread=cmsg_015zcza3P5EPPu55GwH1uoyoSCXQ1ut21FwnK4prdVZM2z)_

## DNC-01: relatório
**Feito:** aba nova **⇄ Máquina** no Code web para enviar o programa aberto à máquina e receber programas dela pela RS-232, com adaptador USB-RS232 (Chrome/Edge no PC, Chrome do Android 148+). Ficha e imagem aprovadas pelo Igor em 13/12. Só a web; o desktop .exe não mudou.
- **S1 · Core** (`src/CncStudio.Core/Dnc/`): `DncProfile` (campos vazios travam; velocidade só das aceitas pela porta), `DncProfileJson` (lista com versão, `cc.dnc.perfis`), `DncText.Prepare` (nulos antes/depois, `%` só se o programa não tiver, cabeçalho Siemens `%_N_NOME_MPF` + `;$PATH` pelo nome do arquivo, fim de linha LF/CR LF/CR, trava caractere fora do ASCII com a linha), `DncText.Extract` (tira nulos, DEL, DC1–DC4, bit de paridade em 7 bits; guarda do 1º `%` ao que fecha) e `ReceiveComplete`.
- **S2 · Porta** (`wwwroot/dnc.js`): Web Serial; XON/XOFF feito no código (a Web Serial só tem nenhum ou RTS/CTS); envio em blocos do tamanho do perfil, no ritmo da velocidade da porta (no máximo um bloco na fila do adaptador, para parar logo depois do XOFF); aviso de pausa longa; Parar; receber até o 2º `%` ou N s de silêncio; **Testar cabo** com jumper 2–3.
- **S3 · Tela**: aba Máquina no PC (à direita do código, a linha que está saindo fica marcada no editor) e no celular (tela inteira; deitado também na coluna da esquerda). Porta, perfil (resumo, ou campos para preencher em amarelo com a dica "conferir no manual"), Como vai sair, progresso "Linha N de M", Enviar/Parar, Receber (abre no editor; pergunta antes se o programa aberto tem mudanças) e registro das 5 últimas transmissões. Navegador sem porta serial: só o aviso. O editor fica só leitura enquanto envia.

**Arquivos:** `src/CncStudio.Core/Dnc/DncProfile.cs`, `DncProfileJson.cs`, `DncText.cs`; `src/CncStudio.Web/MainView.Dnc.cs` (novo), `MainView.axaml`, `MainView.axaml.cs`, `wwwroot/dnc.js` (novo); testes em `tests/CncStudio.Core.Tests/Dnc/`; fichas DNC-01 e DNC-CAIXA-01 e este relatório em `docs/tarefas/`.

**Testes:**
- Aprovados: `DncTests` (24 novos, xUnit) e `dnc-porta.test.mjs` (7, porta falsa: envio, XOFF/XON com aviso de pausa longa, Parar, receber por `%` e por silêncio, Testar cabo). Suíte do Core uma vez na S1: 2661 aprovados, 2 pulados.
- Teste mestre (8 G-codes): verde (dentro da suíte; o Core só ganhou a pasta Dnc).
- Testes alterados: nenhum.
- `dnc-porta.test.mjs` não entra no CI (o CI só roda dotnet): rodar com `node --test tests/CncStudio.Core.Tests/Dnc/dnc-porta.test.mjs`.
- Tela conferida por fotos no Chromium da nuvem com porta simulada (1280×720 e 412×860), em project files `dnc-01/fotos/`.

**Não deu para conferir (só o Igor):** adaptador de verdade, Android, e cada comando (MCS, Fanuc, Siemens) recebendo e mandando. O ritmo do envio e o XOFF foram testados só com porta falsa.

**Decisões pendentes (Igor):**
- O programa real do MCS (foto de 10/12) tem `FURAÇÃO` no nome do ciclo: hoje o Core **trava** caractere com acento e aponta a linha. Como o MCS manda isso pela porta? (Se a máquina aceita, o perfil ganha uma opção.)
- Enviar exige conta? Hoje está livre (como abrir e editar).
- Gotejamento (programa maior que a memória do comando) ficou fora.

**Como validar (prévia do dev):**
1. Abrir o Code no Chrome do PC com o adaptador ligado; aba **Máquina** › Escolher porta.
2. Perfil › Novo perfil "Torno MCS"; preencher os campos amarelos com o que o parâmetro da máquina mostra (ou o CIMCO).
3. Com um fio entre os pinos 2 e 3 do adaptador: **Testar cabo** diz "Cabo OK".
4. Ligado na máquina: abrir um programa curto, conferir "Como vai sair", **Enviar**; ver chegar no comando. Testar **Parar** no meio.
5. **Receber programa** e mandar do comando: o programa abre no editor.
6. No iPhone: aba Máquina mostra só o aviso.
