<!-- claude-projects-attribution: {"github_login":"martinsdesiqueiraigor-art"} -->
_Requested by **Igor** · [project thread](https://claude.ai/code/project/chan_015zcza3P5EPPu55GwH1uoyo?thread=cmsg_015zcza3P5EPPu55GwH1uoyoGsmsf4HWUiiceSGc9jX3c1)_

## CAM-DESBASTE-ENTRADAS-01: relatório
Desbaste 3D com descida máxima por camada digitada e entrada em rampa, hélice ou a prumo. Ficha e imagens aprovadas pelo Igor em 27/12 ("Aprovar com as sugestões A, B e C"). Base: `dev` em ed2fde6. Ramo: `ajuste-CAM-DESBASTE-ENTRADAS-01`.

**Feito, por fatia:**
1. **Camadas.** "Passe em Z" saiu de Alturas e virou "Descida máx. por camada" na Estratégia, com as camadas reais embaixo ("De Z2 a Z-10: 5 camadas de 2,4 mm"), atualizadas enquanto se digita.
2. **Entradas no Core.** Rampa, Hélice e A prumo, em Linhas em X e em Voltas. Onde a hélice não cabe, entra em rampa com o mesmo ângulo e avisa. Com lado aberto, entra por fora do bruto. Com rampa ou hélice, as Linhas em X passam de uma para outra sem subir. A prumo mantém o percurso de antes.
3. **Tela.** Lista Entrada, Diâmetro da hélice e Ângulo da rampa. Campo vazio trava o Gerar, e "Ir ao campo" leva até ele.
4. **Sugestões A, B e C.** A: op. 7 e 10 da F1 trocadas. B: aviso Conferir "O desbaste não alcançou X por falta de espaço, até Y mm de altura". C: "Limite de descida a prumo" por operação, no desbaste e no acabamento 3D. Até o limite não pede conferência; acima, sugere outro desbaste antes; vazio, avisa sempre.
5. **Conferência na F1.** Tabelas e fotos abaixo.

**Op. 7 antiga da F1 (T1 Ø16, peça inteira, camada de 2,5), só para comparar as entradas, no simulador:**

| Percurso e entrada | Tempo | Descidas |
|---|---|---|
| Linhas em X, a prumo (como era) | 220 s | 160 |
| Linhas em X, rampa | 91 s | 21, sendo 5 curtas a prumo, avisadas |
| Linhas em X, hélice | 100 s | 21, nenhuma a prumo |
| Voltas, rampa ou hélice | 88 s | 10 |

Em todas: nenhum G00 no material e nenhum corte além da peça.

**F1 nova (sugestão A):** op. 7 = T2 Ø6 em voltas, rampa de 3°, dentro do Ø40; op. 10 = Nível Z de 0,5 mm.

| | Antes | Agora |
|---|---|---|
| Op. 7 | 220 s | 44 s |
| Op. 10 | 52 s | 75 s |
| Descida a prumo da op. 10 | 8,2 mm em material cheio | nenhuma |
| Sobra na calota no fim | 552 mm³ | 158 mm³ |

A Ø6 não alcança o fundo ao lado da calota: das 5 camadas, 3 têm corte. O aviso novo mostra isso (1,9 cm³, até 4,8 mm) e a op. 10 tira esse material.

**Testes:**
- Suíte do Core inteira: 3747 aprovados, nenhum reprovado, 2 ignorados. Teste mestre (8 G-codes) verde, sem mudança neles. Depois dela só mudou tela.
- App e Web compilam.
- `tests/CncStudio.App.Tests` (fora do CI): 2 aprovados e 8 reprovados, os mesmos 8 já registrados na Volta do CONFERIDOR-01. Seis precisam do Windows e dois são do `AssistEstrategia01ViewTests`. A fatia 3 tinha quebrado um dos seis por outro motivo; foi corrigido no App, sem mexer no teste.
- Novo: `CamDesbasteEntradas01Tests` (camadas, entradas nos dois percursos, hélice que não cabe, trecho curto, lado aberto, campo vazio, salvar e abrir, Fanuc e Siemens, alcance e limite).

**Testes antigos alterados:**

| Teste | Por quê | Autorização |
|---|---|---|
| `CamDesbasteVoltas01Tests`, `Cam3D01Tests`, `CamLimite3D01Tests` | formato antigo: a entrada agora é obrigatória | ficha |
| `F1Part` | valores novos das op. 7 e 10 | ficha |
| `Avisos01Tests` | G28 na F1: 9 para 7 | ficha |
| `Conferidor01CodeTests`, `Conferidor01ProgramTests` | a F1 não tem mais descida a prumo; o caso com descida usa varredura na op. 10 | ficha |
| `F1EditTests` | operações com a T2: 3 para 4 | ficha |
| `CamOk01Tests`, `CamGeom01Tests` | a op. 7 da F1 já nasce com limite | ficha |
| `CamResto3D01Tests`, `CamSobra01Tests` | sobra da F1: 552 para 158 mm³ | ficha |
| `CamAvisos01Tests` (F1) | avisos e lembretes novos da F1 | ficha |
| `CamAvisos01Tests` (F2) | a op. 2 passou a ter o aviso de alcance | Igor, 27/12: "Pode mudar esse teste" |

No `CamSobra01Tests`, a faixa de cerca de 100 mm³ na borda do ressalto é da grade de alturas (uma célula de largura). O teste antigo atribuía isso à op. 7.

**Peças de teste trocadas:** `F1.casillas-job`, `F1.nc`, `F1-unico.casillas-job` e `F1-unico.nc` (o `F1.nc` também é o exemplo dentro do App e da Web). Na F2, só a entrada "a prumo", igual ao percurso de antes. `docs/testes/F1-roteiro.md` acompanha a F1 nova.

**Arquivos além da lista da ficha:** `LoopPath.Entry.cs`, `CamLeftover.cs`, `CamLeftover.Reach.cs`, `CamWarnings.Simulated.cs`, `JobView.Draft.cs` e `JobView.Validar.cs`.

**Conferido na tela (Linux, 1280×720, F1):** campos na ordem da imagem aprovada, camadas mudando ao digitar, hélice no 3D, hélice que corta menos que o mínimo recusada, trabalho sem entrada travado, "Ir ao campo" abrindo a aba e focando a lista.

**Limitações e pendências:**
- Não testado: `.exe` do Windows, máquina real e STEP. A Web só foi compilada, não aberta.
- Trabalho salvo com Desbaste 3D sem entrada abre Incompleto: é só escolher a Entrada. Sem isso, "Usinar resto" depois dele também fica parado, porque depende do bruto.
- O texto das camadas conta do topo ao fundo digitados; camada sem espaço para a fresa não corta.
- Desbaste adaptativo 3D fica para ficha própria.

**Como validar no `.exe`:**
1. Abrir `tests/pecas-teste/F1/F1.casillas-job`, op. 7, Estratégia. Aparece "5 camadas de 2,4 mm". Digitar 1: "12 camadas de 1 mm".
2. Entrada Hélice, diâmetro 7, OK. A hélice aparece verde no 3D.
3. Apagar o diâmetro e dar OK: o Gerar trava. "Ir ao campo" leva ao diâmetro.
4. Gerar e enviar ao Code: simular sem G00 no material.
5. Abrir um trabalho antigo com Desbaste 3D: pede a Entrada.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01B7m9DzMRJmVh69ZWHTKYkC
