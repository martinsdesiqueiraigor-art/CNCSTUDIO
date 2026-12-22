## ASSIST-ORCAR-01: relatório

**Feito:**
- S1: o tempo e as trocas saem do programa que o CAM gerou no Trabalho fresa, com o mesmo analisador e o mesmo rápido do Code. Se o Trabalho não gera, volta o motivo, com os mesmos bloqueios da barra do CAM. Qualquer mudança no G-code gerado deixa o orçamento desatualizado.
- S2: escolha da origem no topo da etapa Orçar, motivo quando não dá para calcular e aviso com as partes que o plano aplicado deixou fora. Depois que o usuário escolhe ou calcula, a origem não troca sozinha. Imagem aprovada pelo Igor em 22/12.
- S3: F1 em STEP pelo App sem tela, com `F1.nc` aberto no Code: pelo Trabalho, 3 min 23 s e 5 trocas; pelo Code, 12 min 53 s e 7. Reduzir o avanço da operação 1 riscou o resultado com "mudou o Trabalho fresa". Sem bruto, programa nº, G5x e zero, não calcula e lista cada um.

**Corrigido junto:** "Copiar proposta" e "Salvar proposta" ficavam desligados logo depois de calcular, até mexer em algum campo.

**Testes:**
- Suíte completa do Core, em três partes: 3.003 aprovados, 2 ignorados, com o teste mestre (8 G-codes intactos). Build do App.
- Novos: `QuoteProgramTests`.
- Alterados: nenhum.

**Limitações e pendências:**
- Não testado no .exe do Windows.
- O tempo não conta a aceleração da máquina; a troca de ferramenta e a folga são os campos digitados.
- A lista das partes fora é a do último plano aplicado. O que for acrescentado depois no CAM entra no tempo, mas continua na lista; a tela avisa.
- No furo e no rebaixo sem ferramenta, a lista mostra o nome que o plano deu: o rebaixo Ø40 da F1 aparece como "Bolsão 2 (40 × 40)".

**Como validar:**
1. Abrir `F1.nc` no Code e, em CAM › Fresa, `F1.step` como peça, com o banco "F1 aluminio".
2. No Assist, sugerir, revisar e aplicar o plano. Ir em Orçar e escolher "Trabalho fresa do CAM": a tela lista o que falta no CAM.
3. Preencher bruto, programa nº, G5x e zero no CAM, voltar e calcular: 3min 23s e 5 trocas.
4. Trocar para "Programa aberto no Code": 12min 53s e 7 trocas.
5. Mudar uma operação no CAM e voltar: o resultado aparece riscado.
