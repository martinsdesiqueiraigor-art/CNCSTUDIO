# Otimizador

**O que é:** procura repetições num programa de CAM e propõe laços em Macro B, com conferência bloco a bloco contra o original.
**Onde roda:** web e desktop. Pede conta com teste ou licença.

## Pronto
- Separa o programa em operações e mostra quantas linhas cada proposta economiza.
- Só aceita a proposta que passa na conferência de equivalência; as outras trazem o motivo.
- Mostra quanto do programa ele conseguiu interpretar e as linhas que não entendeu.

## Limites
- **A saída é só para simulador.** O programa sai marcado "SOMENTE SIMULADOR - NAO USAR EM MAQUINA CNC".
- Só Fanuc 0i-MF, com dois modos de número sem ponto.

## Próximos passos
Liberar para máquina ou aceitar outros comandos exige ficha própria e prova em máquina. Nada aprovado.

## Código
Core `src/CncStudio.Core/Optimizer/`; web `MainView.Optimizer.cs` e `wwwroot/optimizer-ui.js`; desktop `Modules/OptimizerView`.
