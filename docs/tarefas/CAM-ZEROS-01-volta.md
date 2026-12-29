## CAM-ZEROS-01: relatório
Vários zeros no 4º eixo, primeira parte do passo 2 do [plano mestre](https://github.com/martinsdesiqueiraigor-art/CNCSTUDIO/blob/dev/docs/PLANO-MESTRE.md). Sem ficha: o Igor aprovou o desenho (`docs/mockups/ZEROS.png` e `ZEROSb.png`) e deu a ordem na conversa, em 29/12/2026. Base: `dev` em 1e48597.

**Feito:**
1. **Escolha no cartão Lado 1:** "Um zero só" (como antes, mesmo programa) ou "Um G5x por lado". Voltar para um zero só guarda os lados.
2. **Lado:** G5x, giro e um dos 9 pontos da face, com Z0 sempre na face da peça pronta. Lado novo nasce vazio; "Usar G55, o próximo livre" é um botão.
3. **Conta do zero de cada lado** a partir do G54, na tela, na folha de setup e no cabeçalho do programa. O programa não grava zeros na máquina.
4. **Programa:** Z ao limite, giro, `G55`, posição. No fim volta ao `G54`. Trocar de G5x sempre passa pelo limite do Z.
5. **Code:** o programa leva `(ZERO G55: G54 + X0 Y0 Z15)` e o simulador usa essa linha no lugar da tabela dele. Vale também para arquivo aberto do disco. O centro do giro continua medido do G54.
6. **Travas:** mesmo G5x ou mesmo giro em dois lados, campo vazio, operação com giro sem lado (com "Criar lado"), 3+2. Salvar continua livre. Limite: 6 lados no Fanuc e 4 no Siemens.
7. **Aviso** quando o zero ou o centro muda: "o G55 passou de Y0 Z15 para Y0,2 Z14,8. Troque na máquina."
8. **Tela:** lados na árvore, operações com o título do lado, vista pela ponta, face e setas do lado no 3D, rodapé "1 programa, G54 e G55".
9. **Arquivo do trabalho:** versão 12 quando há lados. O Casillas do lote B2 (11) recusa o arquivo, em vez de abrir sem os lados. Os outros trabalhos saem na mesma versão de antes.

**Diferenças para o desenho aprovado:**
- Com o centro em Z-25,2 o G55 muda também em Y (0,2). A imagem mostrava só o Z.
- No 3D a face do lado aparece contornada, não preenchida.
- O programa usa `G91 G28 Z0` (Fanuc) ou `G0 G53 Z0` (Siemens) no lugar do comentário "Z no limite", e o G55 sai em linha própria.
- O rodapé só fica verde se não houver mais nada para conferir, como já era.

**Testes:**
- Novos: `ZerosPorLadoTests` (14 casos no Core) e `ZerosPorLadoViewTests` (2 na janela real do Windows). O corte na máquina e na peça é o mesmo com um zero só e com um G5x por lado, em Fanuc, Siemens e perfil invertido.
- Suíte do Core inteira: 3.876 aprovados, 0 reprovados, 2 ignorados (já eram). Rodada de novo com a versão 12 do arquivo. Os 8 G-codes de referência, a F1 e a T1 não mudaram.
- Os 3 testes de tela do lote B2 continuam passando. O resto dos testes de tela não foi rodado aqui.
- Testes antigos alterados, com autorização do Igor em 29/12/2026: `CamJobTests`, `CamJobProgramTests`, `CamJobZeroTests` e `CamJobStockShapeTests`. Só o número da versão que o programa ainda não conhece, de 12 para 13.

**Teste no `.exe`, do CAM até o Code (29/12/2026, commit a8cdaa5):**
- Cubo com G54 e G55: a trava segura sem o lado, o lado nasce vazio, G55 = G54 + X0 Y0 Z15. No Code, 0 erros e só o aviso de sempre do eixo A; bolsão e 2 furos na face certa.
- Um zero só: mesma peça, mesmo percurso (2005,8 mm) e mesmo tempo.
- Salvar e reabrir mantém os lados. Centro em Z-25,2: pede confirmação e avisa Y0,2 Z14,8.
- Siemens e perfil invertido (o programa sai com `A90.`): 0 erros. Barra com zero no centro do giro: 0 erros.
- Tela em 1280×720.
- **Defeito achado e corrigido:** com o centro digitado e ainda por confirmar, a tabela seguia com o valor do centro antigo (gerar já ficava travado). Agora mostra "–" até confirmar. Tem teste, que falhava antes; a correção não foi vista de novo no `.exe`.
- **Achado fora desta tarefa, não corrigido:** um `.casillas-job` passado na abertura do programa cai no Code como texto (1.410 erros), em vez de abrir no CAM. Este ramo não mexe na abertura de arquivos.

**Limitações e pendências:**
- Nada rodou em máquina.
- Placa, castanhas, contraponto e dispositivo: não conferidos.
- Face inclinada (45°, por exemplo): o Z0 usa a distância digitada nas operações; distâncias diferentes no mesmo lado travam.
- O aviso de "passou de… para…" vale enquanto o trabalho está aberto; ao reabrir, a tabela mostra só o valor atual.
- Quem zerar a face na máquina com valor diferente do calculado: o simulador mostra o calculado.
- M00 na morsa e duas morsas são as próximas etapas.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
