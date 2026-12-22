# Ficha BANCO-T-01: armário com F e T por peça (fresa)

Tamanho: G · Modelo: Opus no plano + Sonnet na execução
Base: origin/dev em 6f1608b · Ramo: ajuste-BANCO-T-01
Objetivo: a ferramenta passa a ser identificada pelo número F do armário; o T é só a posição no magazine, definida em cada peça.
Aprovada pelo Igor em 22/12 (ficha e plano).

Decisões: o CAM sugere o próximo T livre; o Code pergunta no Setup quando o programa não traz a lista de ferramentas; fresa primeiro (Assist depois).

Fatias: S1 Core · S2 tela do CAM · S3 Code no .exe (imagem aprovada antes) · S4 armário de exemplo.

Testes autorizados a mudar: ToolBankPickTests, Banco01Tests, CamHandoffBankTests, ToolBankTests, ToolBankB1Tests, AdaptiveScreenTests,
CamHandoffCodeTests, arquivos da peça F1 e uma linha de F1EditTests. Os 8 G-codes de referência não mudam.

## Como trabalhar
- Durante a fatia: compilar só o projeto mexido e rodar só a classe de teste da área. No portão de cada fatia, a suíte do Core uma vez e o teste mestre.
- Teste existente só muda se estiver listado; a Volta lista cada um.
- Um commit por fatia; parar em commit limpo; PR em rascunho para o dev; sem merge, tag ou workflow à mão.
- Tela mínima 1280×720; peça-teste F1 no fim.
- Volta em docs/tarefas/BANCO-T-01-volta.md.
