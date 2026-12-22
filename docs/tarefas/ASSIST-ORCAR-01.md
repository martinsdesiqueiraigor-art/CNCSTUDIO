# Ficha ASSIST-ORCAR-01: orçar com o tempo do Trabalho fresa
Tamanho: M · Base: origin/dev em b8fcb24 · Ramo: ajuste-ASSIST-ORCAR-01
Objetivo: o orçamento do Assist usa o tempo do programa que o CAM gerou, sem precisar abrir o programa no Code.
Pode mexer: `AssistView.Quote.cs`, etapa Orçar em `AssistView.cs`, ligação em `MainWindow.Modules.cs`, leitura do programa em `CamView`/`JobView`, `DataStamp.cs`, testes novos e `docs/produtos/assist.md`.
Não pode mexer: cálculo do preço, texto da proposta, gerador do CAM, formato de arquivo e configurações salvas.
Testes autorizados a mudar: nenhum. Se algum precisar mudar, parar e perguntar.

Como fica:
- Escolha no topo da etapa Orçar: "Trabalho fresa do CAM" ou "Programa aberto no Code". Abre no Trabalho quando ele tem programa gerado; senão, no Code.
- O tempo do Trabalho usa o mesmo cálculo e o mesmo rápido (configurações) do Code.
- Trabalho com erro ou campo faltando: não calcula e diz o motivo. Nunca troca de origem sozinho.
- Se o plano aplicado deixou partes fora, um aviso ao lado do resultado lista cada uma. Vale só na sessão; não é salvo no Trabalho.
- Trabalho mudou depois do cálculo: resultado riscado e proposta desligada.

Fatias:
- S1: tempo e trocas do programa gerado no Trabalho e aviso de desatualizado.
- S2: tela Orçar (origem, motivo e partes fora). Imagem aprovada antes.
- S3: F1 com o plano aplicado e outro programa aberto no Code.

Pronto quando:
1. Plano da F1 aplicado, com `F1.nc` aberto no Code: pelo Trabalho, 3 min 23 s e 5 trocas.
2. Trocando para o Code: 12 min 53 s e 7 trocas.
3. Mudar uma operação depois de calcular marca o orçamento como desatualizado, com o motivo.
4. Trabalho com erro não calcula e diz o que falta; na F1, o aviso lista o furo Ø20 e o rebaixo Ø40.

Decisões já tomadas (Igor, 22/12): CAM e Code, com escolha.

Fora desta ficha: orçar pelo Trabalho torno, material pelo bruto e aceleração da máquina.

Como trabalhar: regras do CLAUDE.md. PR em rascunho para o `dev`, sem merge, sem tag e sem workflow à mão.
