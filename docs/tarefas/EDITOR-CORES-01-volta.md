# EDITOR-CORES-01 — Volta

Pedido do Igor (11/12, pelo celular): "Não gosto das cores do editor". Ele escolheu a opção **B · Calmo** para o MCS
(imagem de referência `editor-cores-01/opcoes-cores.png` nos arquivos do projeto) e pediu que o fundo vermelho/verde
das linhas de movimento fosse uma opção.

## O que mudou
- **Core:** `Dialects/McsSyntax.cs` separa a linha MCS em trechos só para pintar (":", número de bloco, comando,
  valor, F/S, M, T/D, nome de parâmetro do ciclo). Antes o MCS passava pelo lexer do Fanuc e POS, L, XA, CYC...
  saíam com a cor de erro.
- **Editor (desktop e web, `GCodeColorizer`):** com Controle = MCS usa a paleta B (comandos azul, valores branco,
  F/S verde, M laranja, T amarelo, parâmetros cinza); versão para o tema claro. Fanuc e Siemens não mudam.
- **Fundo das linhas (`LineMotionRenderer.Tint`):** desligado por padrão; fica só a faixa colorida na margem.
  - Web: menu Ver › CÓDIGO › "Fundo colorido nas linhas de movimento" (guarda `cc.linetint`).
  - Desktop: botão "Fundo" na faixa (grupo TEXTO, ao lado de Explicar), guarda `LineMotionTint` nas configurações.

## Conferido
- `McsSyntaxTests` (6 novos) e `Mcs01Tests` verdes; suíte do Core 2608 ok, 2 pulados (inclui `CamJobGoldenTests`).
- Build da sln e da Web sem avisos.
- Fotos do desktop headless (1280×720): MCS-REAL com a paleta B; T1 com e sem fundo.

## Não conferido
- Web no navegador (a prévia sai depois do merge) e o .exe do Windows.

## Testes alterados
- Nenhum.
