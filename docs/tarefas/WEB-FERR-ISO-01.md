# Ficha WEB-FERR-ISO-01: pastilha de torno desenhada pelo código ISO e pelo suporte
Tamanho: G (formato do setup e desenho do Core usado pela web e pelo desktop) · Modelo: Opus
Base: origin/dev em 8bc8c00 · Ramo: claude/project-thread-derpbb (sessão na nuvem) · Pasta: nuvem
Objetivo: a ferramenta de torneamento (externa e interna) aparece com a pastilha do código ISO (C 80°, D 55°, K 55°, V 35°, S 90°, T 60°, W trigonal 80°, R redonda), no tamanho do código e virada pelo estilo do suporte (ex.: SDJCR = 93°), no cadastro da web, no 3D e no 2D do desktop.
Ler: @src/CncStudio.Core/Scene/LatheToolShape.cs, @src/CncStudio.Core/Setup/MachiningSetup.cs, @src/CncStudio.Core/Setup/SetupBinding.cs
Pode mexer: src/CncStudio.Core/Scene/LatheToolShape.cs, src/CncStudio.Core/Scene/InsertIso.cs (novo), src/CncStudio.Core/Setup/MachiningSetup.cs (SetupTool), src/CncStudio.Core/Setup/SetupBinding.cs (ProgramFirst), src/CncStudio.Core/Cam/ToolBankLookup.cs (LatheSetupTools), src/CncStudio.Web/wwwroot/tools-ui.js, src/CncStudio.Web/wwwroot/tool-drawing.js, src/CncStudio.Web/wwwroot/setup-ui.js e src/CncStudio.Web/MainView.Setup.cs (códigos do programa no cadastro; acrescentado na S3), testes novos
Não pode mexer: G-code, pós, remoção de material (CutOf e o raio usado na simulação ficam como estão), rosca e bedame, arquivos protegidos
Testes autorizados a mudar: nenhum (só testes novos)
Pronto quando (o Igor na web e no .exe):
1. Cadastro do torno (desbaste externo e barra interna): campos opcionais "Código ISO da pastilha" (ex.: DCMT11T308) e "Código do suporte" (ex.: SDJCR2525M11); o desenho troca na hora. Código que não é de pastilha de torneamento: aviso no campo, desenho de antes.
2. T1.nc sem setup salvo: T1 (DCMT 55°) e T2 (VCMT 35°) já aparecem com a pastilha certa, lidas do cabeçalho do programa (FERRAMENTA ... SUP ...). O que o setup tem manda sobre o programa.
3. 3D da web e 2D/3D do desktop com a mesma pastilha e a mesma posição.
4. Setup antigo (sem os campos) abre igual e desenha como hoje (pastilha 80°); os 8 G-codes de referência e a simulação do T1 não mudam.
Decisões já tomadas: nada suposto: sem código ISO fica o desenho de hoje; sem código do suporte, a pastilha fica com a bissetriz a 45° (como o 3D já faz) e a legenda diz "suporte não informado". O raio do código ISO só aparece no desenho; a simulação continua usando o "Raio da ponta" do cadastro.

## Fatias
- S1 Core: `SetupTool.IsoCode` e `SetupTool.HolderCode` (texto opcional, até 40 caracteres, ausente = não gravado); `InsertIso` lê forma, ângulo, aresta e raio do código e κ do estilo do suporte; `LatheToolShape.Of` usa a pastilha e posiciona a cabeça do suporte atrás dela. Testes: leitura dos códigos (formas, inválidos), JSON com e sem os campos (arquivo antigo igual), ângulo e tamanho da pastilha no desenho, 8 G-codes.
- S2 Programa e banco: `ProgramFirst` completa IsoCode/HolderCode de cada T pelo cabeçalho do programa quando o setup não tem; `LatheSetupTools` passa os códigos do banco do desktop. Testes: T1.nc sem setup, setup com código próprio manda.
- S3 Web: os dois campos no cadastro (só desbaste externo e barra interna), desenho igual ao do Core (tool-drawing.js), aviso de código inválido.

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/<ID>-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
