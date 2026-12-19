# SETUP-DESK-01 · S0: mapa do Setup web → desktop (sem código)

Base: `dev` em f2f3d6f (depois da DESK-TEMA-01).

## O que o Core já tem (reaproveitar, não refazer)
| Web (JS) | Core (C#) |
|---|---|
| `checkTool` (tool-drawing.js) | `SetupTool.Validate()` e `MachiningSetup.Validate()` |
| `parseInsertIso`, `ISO_SHAPES`, `ISO_NAMES` | `InsertIso.Parse`, `InsertIso.ShapeName` |
| `parseHolderCode` (κ do suporte), barra Ø | `InsertIso.HolderApproach`, `InsertIso.BoringBarDiameter` |
| `latheDrawing` (pastilha, sede, cabo, barra, bedame, rosca) | `LatheToolShape.Of(tool)`: os mesmos contornos no plano XZ (insert, holders, shim, pin) |
| `roundedFront` | `LatheToolShape.RoundedFront` |
| `threadHolderOf`, `THREAD_HOLDERS` | `LatheToolShape.ThreadHolderOf` |
| BRUTO/FERRAMENTA no programa | `ProgramSetupHeader.Detect/Write/FromHeader/KnownFields` |
| "Do programa" × "Outro bruto" | `SetupBinding.ProgramFirst`, `SetupBinding.OverrideNote`, `SetupStock.OverridesProgram` |

## O que falta no Core (S1)
- **`ToolSketch`** (Scene): desenho 2D da ferramenta em mm, pronto para a tela desenhar.
  - Fresa: meio contorno de revolução do corte (topo, esférica, toroidal, broca, macho, facear), haste, porca ER e corpo BT40, com as mesmas contas do `btOutline` do web e do `SceneMeshes.BtHolder`. Cotas Ø, Lc, Ø do porta e Lp; medida vazia vira "?" e contorno tracejado.
  - Torno: os polígonos do `LatheToolShape.Of` + a peça em volta da ponta (material em corte) + legenda ("ponta · raio R …", "Bedame: …").
- Testes novos: pontos-chave iguais aos do web (ponta na origem, largura do bedame, altura do flange BT40, ponta da broca a 118°).

## Campos da tela (S2–S4), do `setup-ui.js` e `tools-ui.js`
| Passo | Fresa | Torno |
|---|---|---|
| 01 Bruto | Origem (Do programa / Outro bruto); tipo: prisma, redondo, tubo, sextavado; L × P × A ou Ø (Ø interno no tubo); eixo do cilindro | Origem; tipo: barra redonda, tubo, quadrada, sextavada; Ø (Ø interno), comprimento |
| 02 Fixação | Sem fixação, morsa, grampo, placa 3 castanhas; L × P × A, abertura e espessura da mordente, rotação | Sem fixação ou placa; preso (GripLength), ponta (Tailstock) |
| 03 Posição | Centro XY e topo Z no programa | Z da face do bruto (X0 = eixo) |
| 04 Ferramentas | Lista dos T (do setup + os que o programa chama, marcados "do programa"); tipo, T, Ø, raio, ângulo, Lc, Ø e comprimento do porta (último valor salvo) | Tipo, T; desbaste/barra: forma, tamanho, raio (listas) e κ do suporte, código completo opcional; bedame: largura e raio; rosca: suporte da lista e medidas |
| Rodapé | "Minhas ferramentas" (guardar/trocar), "Escrever bruto e ferramentas no programa", Cancelar, Salvar, Salvar e simular | igual |

## Onde fica no desktop
- Pasta nova `src/CncStudio.App/Setup/`: `SetupPanel` (abas dos passos, rodapé), `SetupDrawing` (desenha `ToolSketch` e as cotas do bruto/fixação com Avalonia `DrawingContext`), um arquivo por passo.
- `MainWindow`: botão Setup abre o painel no lugar do gráfico (o gráfico volta ao fechar; a simulação pausa). Guarda como hoje em `AppSettings.Setups` (sem mudar formato). "Minhas ferramentas" no desktop = o banco ativo (já existe), não um segundo cadastro.
- `StockDialog` sai na S2; o diálogo de ferramentas/zeros fica para os zeros G54–G59 até a DESK-CONFIG-01.

## Ordem
S1 Core (`ToolSketch` + testes) → S2 painel + Bruto → S3 Fixação + Posição → S4 Ferramentas → S5 Conferência, linhas do editor, gravar → S6 F1/T1 e fotos. Um commit por fatia.
