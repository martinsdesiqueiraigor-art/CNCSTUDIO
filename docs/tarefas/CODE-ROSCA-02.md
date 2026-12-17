# Ficha CODE-ROSCA-02: simulação da rosca pelo perfil de 60° e avisos do suporte de rosca
Tamanho: M (só simulação e avisos; G-code e cabeçalho não mudam) · Modelo: Opus no plano + Sonnet na execução
Base: origin/dev em eae6ad3 · Ramo: ajuste-CODE-ROSCA-02 · Pasta: C:\Projetos\_worktrees\CODE-ROSCA-02
Objetivo: a rosca simulada mostrar os dentes de 60° no passo programado (hoje sai cilindro liso no Ø da raiz) e avisar quando o furo é menor que o Dmin da barra ou quando o suporte/barra de rosca encosta na peça.
Ler: @src/CncStudio.Core/Execution/MachineExecutor.Lathe.cs (AddThreadLine, G76) · @src/CncStudio.Core/Simulation/TurningSimulator.cs · @src/CncStudio.Core/Simulation/TurningStock.cs · @src/CncStudio.Core/Simulation/TurningChecks.cs · @src/CncStudio.Core/Scene/ThreadHolder.cs
Imagem de referência: arquivos do projeto `code-rosca-02/referencia-rosca-02.png` (fonte `code-rosca-02/fonte/ref.html`).
Pode mexer: `Trajectory/Move.cs` (campo novo), `Execution/MachineExecutor.Lathe.cs` (só AddThreadLine), `Simulation/TurningSimulator.cs`, `TurningStock.cs`, `TurningChecks.cs` (e `TurningCheckResult`), testes novos. Telas (web e .exe) só se o aviso novo precisar de texto próprio.
Não pode mexer: G-code do CAM, cabeçalho, desenho da ferramenta (CODE-ROSCA-01), T1.nc, os 8 G-codes de referência.
Testes autorizados a mudar: nenhum. Se um teste de perfil simulado da T1 ou de rosca mudar por causa dos dentes, parar e pedir ao Igor.

Pronto quando (o Igor no celular e depois no .exe):
1. Rosca externa e interna (G76, G92, G32, Siemens G33 e CYCLE97) com ferramenta do tipo rosca simulam dentes de 60° no passo programado, entre o Z de início e o Z final; a raiz no Ø do último passe e a crista onde o material estava. 2D e 3D (anéis; a hélice não é desenhada).
2. Ferramenta que não é de rosca fazendo rosca: corta como hoje (pela ponta).
3. Passo menor que 4 fatias da barra (barra muito longa): simula liso como hoje, sem erro.
4. Avisos (painel de avisos, web e .exe), só com o suporte conhecido (lista ou medidas digitadas); sem suporte, nenhum aviso novo:
   - "Furo Øxx menor que o Dmin yy da barra SNR…": rosca interna, Ø do furo antes do 1º passe menor que o Dmin.
   - "Suporte de rosca encosta na peça" / "Barra de rosca encosta na parede do furo": a mesma conferência do suporte da CODE-TORNO-01, agora também para rosca (cabeça, cabo e barra do desenho real).
5. T1 simula com os dentes na M30×1,5 (T4 SER2525M16); aviso novo na T1 vira achado mostrado ao Igor antes de seguir. F1 igual.

Decisões já tomadas:
- Os dentes começam (fase) no Z de início do ciclo; todos os passes do G76 usam o mesmo início. Entrada pelo flanco do G76 e roscas de várias entradas não mudam o desenho.
- A ponta do dente é viva (sem raio). Dente limitado à altura do dente da pastilha (1,5 mm); depois disso o corpo da pastilha corta reto.
- Conferência do suporte de rosca usa as peças do `LatheToolShape.Thread` (catálogo ou medidas digitadas); a padrão (sem código) continua ilustrativa e não confere.

## Fatias
- S1 Core, execução: `Move.Lead` (passo, mm/rot; 0 = não é rosca) gravado no `AddThreadLine`. Testes: G76, G92, G32, G33 e CYCLE97 dão Lead; G01 dá 0. Nenhum G-code muda.
- S2 Core, corte: `TurningStock.CutThread` (perfil em V por fatia, fase no início do movimento, externa e interna) chamado pelo `TurningSimulator` quando Lead > 0 e a ferramenta é de rosca. Testes: M30×1,5 dá crista 15 e raiz 14,08 a cada 1,5 mm; interna espelhada; passo fino cai no liso; mesmo resultado em fatias ou de uma vez.
- S3 Core, avisos: Dmin e suporte/barra de rosca no `TurningChecks` (lista nova no `TurningCheckResult` com valor padrão, para não mudar quem já chama). Testes com barra SNR0016Q16 em furo Ø18 e Ø24.
- S4 Peças e fotos: T1 pelo roteiro (2D e 3D da rosca, fotos 1280×720 e celular), F1 sem mudança.

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/<ID>-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
