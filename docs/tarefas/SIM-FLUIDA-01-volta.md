## SIM-FLUIDA-01: relatório
**Feito:**
- Fatia 1: na vista 3D, o programa não pinta mais a peça do 2D escondido a cada quadro. Era a maior parte do atraso. Os blocos da peça são refeitos entre os núcleos, e a caixa da cena não é mais recalculada.
- Fatia 2: o relógio do play respeita a velocidade escolhida até 4 quadros por segundo (antes, 10). Aviso "Calculando…" quando a conta demora com a simulação parada. Ao chegar ao fim, a lista do programa vai para a última linha.
- Fatia 3: em Mostrar, a trajetória tem **Completa** e **Acompanhando a usinagem**, no 2D e no 3D. A escolha fica gravada.
- O cálculo do corte, os alarmes e o G-code não foram alterados.

**Antes e depois** (molde com 3 operações, 79 mil movimentos, só 3D, sólido, trajetória, modo técnico e cores fortes; medido a 5%, 45% e 85% do programa; Xeon E5-2680 v4 e RX 7600):

| Velocidade | Quadros por segundo antes | Depois | Ritmo antes | Ritmo depois |
|---|---|---|---|---|
| 20x | 9 a 14 | 28 a 29 | 18 a 20x | 20x |
| 50x | 8 a 11 | 28 a 30 | 41 a 48x | 50x |
| 100x | 8 | 25 a 30 | 73 a 80x | 99 a 100x* |
| 50x com HD | 3 | 5 a 14 | 14 a 16x | 42 a 50x |
| 50x no 2D + 3D | 7 a 10 | 10 a 15 | 38 a 47x | 50x |

\* O trecho de 85% a 100x chega ao fim do programa durante a medida (85x) e não entra no ritmo.
Uma medida de 4,5 s por ponto; varia um pouco de uma rodada para outra. O limite da tela é cerca de 30 quadros por segundo.

**No programa completo** (contado na tela, sem HD): 50x foi de 8 a 10 para 22 quadros por segundo; 100x, de 7 para 22, com o programa de 50 min em 30 s (antes, 40 s).

**Decisões:**
- A cópia para a placa (1 a 6 ms) e o desenho (cerca de 10 ms) foram medidos em separado e não eram o gargalo. Por isso a peça não foi simplificada.
- O 2D + 3D ficou sem mais ajustes: o Igor não usa as duas vistas juntas em programa grande.

**Arquivos:**
- Core: `HeightMapMesh`, `SimulationScene`, `SceneLines`.
- App: `GraphicsPanel`, `GlSceneView`, `GraphicsView`, `MainWindow`, `AppSettings`.
- Teste novo: `SimFluida01Tests`.

**Testes:**
- Aprovados: suíte completa do Core, 3504, com 2 novos que comparam os blocos e a caixa com os feitos do zero e conferem até onde vai a trajetória.
- Reprovados: nenhum
- Na tela real do gráfico, em janela de teste: as duas trajetórias no 3D e no 2D + 3D, o menu Mostrar, o aviso "Calculando…", a última linha ao ir ao fim e a volta ao 2D depois de andar só no 3D.
- Não executados: `CncStudio.App.Tests`, a simulação na web.
- No programa completo (`.exe` deste ramo): molde até o fim a 50x e 100x, 0 erros e 0 avisos; T1 até o fim no 3D, vista 2D do torno e as duas trajetórias.
- Teste mestre (8 G-codes): verde
- Testes alterados: nenhum

**Limitações e pendências:**
- Com HD melhorou, mas ainda não é fluido.
- Ir ao fim continua levando cerca de 7 s neste programa sem HD: agora há aviso, mas a conta é a mesma. Com HD não foi medido.
- Ao passar do 3D para o 2D, o desenho antigo aparece por um instante, até chegar o quadro novo.

**Como validar:** abrir o `.exe` deste ramo com um programa grande de fresa.
1. Em 3D, com sólido e trajetória, simular a 50x: movimento contínuo.
2. Mostrar > Trajetória > Acompanhando a usinagem: só aparece o que a ferramenta já percorreu.
3. Voltar para Completa: aparece o programa inteiro.
4. Voltar ao início e clicar no botão de ir ao fim: aparece "Calculando…" e a lista termina na última linha.
5. Fechar e abrir: a opção de trajetória continua a mesma.
