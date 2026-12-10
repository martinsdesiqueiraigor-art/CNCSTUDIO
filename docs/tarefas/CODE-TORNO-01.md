# Ficha CODE-TORNO-01: simulador do torno pela forma da pastilha e do suporte
Tamanho: G (simulação, Core usado por Code desktop, Code web e Validar do CAM) · Modelo: Opus no plano + Sonnet na execução
Base: origin/dev depois do merge do PR 266 (TORNO-PERFIL-02) · Ramo: claude/project-thread-ykhajv · Pasta: nuvem
Objetivo: o simulador do torno tira material pela pastilha inteira (não só pela ponta) e avisa quando o suporte ou a aresta de trás encosta no material.
Ler: @src/CncStudio.Core/Simulation/TurningSimulator.cs, @src/CncStudio.Core/Simulation/TurningStock.cs, @src/CncStudio.Core/Scene/LatheToolShape.cs
Pode mexer: `src/CncStudio.Core/Simulation/Turning*.cs`, `SimulationFactory.cs`, `src/CncStudio.Core/Scene/LatheToolShape.cs` (só leitura de polígonos, sem mudar o desenho), `src/CncStudio.Core/Cam/LatheJobValidation.cs`, o aviso de G00 do Code desktop e o botão "⚠ N G00" da web (só o texto e a contagem), `tests/CncStudio.Core.Tests/` (novos).
Não pode mexer: G-code gerado, CAM (operações, pós), os 8 G-codes do teste mestre, `T1.nc`, `F1.nc`, banco de ferramentas, desenho 3D das ferramentas.
Testes autorizados a mudar: nenhum. Se um teste do simulador do torno mudar de resultado, parar e perguntar.
Decisões já tomadas: Igor está sem o PC; a conferência dele é na prévia web pelo celular. O desktop é conferido na nuvem, sem tela.

## Hoje (conferido no dev ec44cfd + PR 266)
- `TurningSimulator.CutPiece` corta com `LatheToolShape.CutOf`: torneamento e rosca = faixa do raio da ponta em Z; bedame = largura do inserto; bedame de face = anel. A forma da pastilha (`LatheToolShape.Of(...).Insert`) e o suporte (`Holders`) só são desenhados, não cortam nem batem.
- Colisão hoje = só G00 que tira material (`RapidCollisions`).
- Consequência: copiar um rebaixo mais fundo que o ângulo livre da pastilha (ex.: VCMT 35° descendo ombro), ou entrar com barra de mandrilar grossa num furo pequeno, aparece como corte bom.

## Comportamento
1. **Corte pela pastilha:** a cada ponto do trajeto, o polígono da pastilha (com o raio da ponta) tira material das fatias que ele cobre, pelo envelope do lado da peça (externo: menor X do polígono naquela fatia; interno: maior). O resultado de um passe com a ponta só (T1 inteira) não pode mudar mais que 0,01 mm em nenhuma fatia.
2. **Aresta de trás:** material tirado pela pastilha fora da aresta que corta naquele sentido vira aviso "Pastilha corta com a aresta de trás: linhas …" (mesmo formato do G00).
3. **Suporte:** o polígono do suporte (cabeça e cabo; barra na interna) que encosta no material vira aviso "Suporte encosta no material: linhas …". O suporte não tira material (o simulador mostra o que a peça seria, e o aviso diz onde bateu).
4. **Onde aparece:** console de avisos do Code desktop, botão da web ("⚠ 2 G00 · 1 suporte"), e o Validar do CAM torno ganha as duas linhas novas ao lado de "G00 no material".
5. Ferramenta sem forma (sem cadastro no cabeçalho nem no setup): corta como hoje e o aviso diz "forma não conferida" para aquele T.

## Fora
Fresa; contraponto e luneta; castanha no simulador (a folga já é do Validar); 3D novo; colisão de torre e de máquina; dados por material.

## Riscos
- Velocidade na web (WASM): medir a T1 antes e depois; aceitar até 1,5× do tempo de hoje, senão amostrar o polígono mais grosso.
- O polígono do bedame já é a largura; não pode cortar dobrado.
- Rosca: o perfil do inserto de rosca não entra (fica a faixa de hoje).

## Pronto quando (nuvem; o Igor na prévia web pelo celular)
1. T1 (com o PR 266): 0 G00 no material, 0 suporte, 0 aresta de trás; a peça simulada igual à de hoje (± 0,01 mm por fatia).
2. Programa de teste novo: VCMT descendo ombro a 90° → aviso de aresta de trás na linha certa.
3. Programa de teste novo: barra Ø16 mandrilando furo Ø12 → aviso de suporte na linha certa.
4. Os 8 G-codes do teste mestre e `T1.nc` não mudam; F1 (fresa) igual.
5. Web: abrir a T1 e os dois programas de teste (Exemplos › Peças de teste) e ver os botões de aviso.

## Fatias
S1 Core: corte pela pastilha (envelope por fatia) + teste de igualdade da T1 · S2 Core: aresta de trás e suporte como avisos + 2 programas de teste · S3 Code desktop e web: texto dos avisos; Validar do CAM com as linhas novas · S4: roteiro T1 (parte I), Volta, PR rascunho.

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/<ID>-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
