## CODE-TORNO-01: relatório
**Feito:**
- S1: o simulador do torno corta pela pastilha inteira (`TurningStock.CutInsert`): a área varrida pela pastilha em cada trecho é a envoltória dela no começo e no fim (`LatheToolShape.Swept`, a pastilha é convexa). Só no torneamento externo e interno de ferramenta cadastrada (setup ou cabeçalho do programa); rosca, bedame, broca e ferramenta sem cadastro cortam como antes. Vale no Code desktop, na web (mesma fábrica) e no Validar.
- S2: `TurningChecks` simula duas vezes (pela ponta e pela pastilha) e devolve as linhas de G00 no material, **aresta de trás** (a pastilha passou mais de 0,1 mm de uma superfície que a ponta usinou) e **suporte** (cabeça e cabo, ou barra na interna, encostam no material; conferido a cada 1 mm). Suporte só no torneamento: o corpo do bedame e do suporte de rosca é ilustrativo e dava aviso falso.
- S3: botão de avisos do Code desktop ("⚠ 1 G00 no material · 1 suporte · 1 aresta de trás", com a lista de linhas) e da web ("⚠ 1 G00 · 1 suporte · 1 aresta"); Validar do CAM torno com as linhas "Suporte" e "Pastilha" (e "Forma não conferida" quando falta cadastro).
- S4: dois programas de teste em `tests/pecas-teste/CODE-TORNO-01/`, roteiro T1 parte I.

**Arquivos:** Core `Simulation/TurningStock.cs`, `TurningSimulator.cs`, `SimulationFactory.cs`, novo `TurningChecks.cs`, `Scene/LatheToolShape.cs` (só `CuttingInsert` e `Swept`; o desenho não mudou), `Cam/LatheJobValidation.cs`; App `Graphics/GraphicsPanel.axaml.cs`, `Modules/LatheJobView.Validar.cs`; Web `MainView.Sim3D.cs`; testes `CodeTorno01Tests.cs` (10); `tests/pecas-teste/CODE-TORNO-01/*.nc`; docs (ficha, roteiro).

**Testes:**
- Aprovados: suíte do Core inteira, 2.533 (2 pulados, os de antes), em cada portão (S1, S2, S3).
- Reprovados: nenhum.
- Não executados: `CncStudio.Step.Tests` (Step não mudou).
- Teste mestre (8 G-codes): verde. `T1.nc` e `F1.nc` não mudaram (o G-code gerado não muda).
- Testes alterados: nenhum.

**Conferido na nuvem:** T1 pela pastilha igual à de antes (diferença 0 mm em todas as fatias); tempo da T1 1,1× o de antes (26 → 29 ms no Linux); mergulho a 90° com VCMT: o Ø40 atrás baixa para r15,15 (52° da aresta de trás) e avisa a linha 13; barra Ø16 em furo Ø12 avisa suporte. Code desktop sem tela: o botão mostra "⚠ 1 aresta de trás" ao abrir o programa (foto em /mnt/project-files/code-torno-01/).

**Achado e correção (Igor, 10/12: "Barra pelo código + T1 com barra menor"):** a T7 da T1 era uma barra Ø16 (S16Q-SCLCR09, furo mínimo ~Ø20) no pré-furo Ø12 e no Ø18, e o aviso de suporte acusava o G71/G70 interno. Correção (segundo PR): o Ø da barra sai do código do suporte (`InsertIso.BoringBarDiameter`: S08H = 8, S16Q = 16; sem código, 16) e o eixo dela fica a Ø/2 + 0,3 × a largura da pastilha (perto do "f" de catálogo); a T7 da T1 virou S08H-SCLCR06 com CCMT060204. No `T1.nc` só mudou o comentário `(FERRAMENTA T7 …)`; `T1.casillas-ferramentas` e `T1.casillas-job` regravados com `T1_REGRAVAR=1`. Teste alterado com essa autorização: `WebFerrIso01Tests.FerramentaDoSetupSemCodigoRecebeODoPrograma` (o T7 da T1 agora traz código ISO). A T1 não avisa mais suporte; suíte do Core 2.539 verde.

**Limitações e pendências:**
- A forma do inserto de rosca e do bedame não entra no corte (fica a faixa de hoje), como a ficha pede.
- "Aresta de trás" compara com o que a ponta usinou: gouge numa superfície que só existia no bruto (não usinada) não avisa.
- Web: compilada, mas não aberta na prévia (fica para o Igor pelo celular, roteiro parte I item 6). 3D e o .exe do Windows não conferidos.

**Como validar:**
1. Code (web ou desktop) › abrir `tests/pecas-teste/CODE-TORNO-01/aresta-de-tras.nc`, 3D.
2. O botão ⚠ mostra "1 aresta de trás"; simular até o fim: o Ø40 perto do mergulho baixa.
3. Abrir `suporte-no-furo.nc`: o botão mostra "suporte".
4. Abrir a T1: só o interno da T7 avisa suporte (achado acima).

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01B7m9DwU6YvsRAs3vcs3jfw
