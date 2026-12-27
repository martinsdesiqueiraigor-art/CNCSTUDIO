# Ficha CAM-SUPERF-01: desbaste 3D acompanhando a superfície
Tamanho: G · Aprovada pelo Igor em 24/12 ("Aprovar como está")
Base: origin/dev em 0876240 · Ramo: ajuste-CAM-SUPERF-01
Objetivo: o Desbaste 3D ganha uma passada opcional que segue a superfície depois das alturas fixas, e sobra menos material para a esférica.
Pode mexer: `SurfaceRoughing`, `Surface3D`, `CamJobJson`, `CamJobInfo`, `CamJob` e classe nova no Core; `JobView.Props` no App.
Não pode mexer: acabamento 3D, bolsões, torno, Assist, tela do Code.
Testes autorizados a mudar: nenhum. Se algum precisar: parar e perguntar.
Programas de referência: nenhum previsto para mudar (F1 e F2 ficam com a caixa desmarcada).

## O que muda
- **Tela:** na aba Estratégia do Desbaste 3D, seção "Passada na superfície", com a caixa "Acompanhar a superfície depois dos níveis" (nasce desmarcada: programa igual ao de antes) e o campo "Passo lateral" (nasce vazio; vazio = Incompleta; até o Ø da ferramenta). Sobras, limite, ferramenta e alturas são os da operação.
- **Caminho:** linhas ao longo de X em zigue-zague, só onde ficou material entre os níveis, conferido também entre as amostras para não comer a sobra da parede.
- **Descida:** pode ser a prumo no material, cerca de um passe em Z, no avanço em Z, com aviso na operação. Descendo a superfície, a velocidade em Z não passa do avanço em Z.
- **Arquivo:** dois campos opcionais, gravados só com a caixa marcada.

Não resolve: a sobra do fim do programa (o ganho é a esférica pegar menos material) nem o fundo do vão onde a ferramenta não entra. Pode cortar no ar quando o Z topo está acima do bruto ou sem limite.

## Fatias
1. Cálculo da passada, com testes.
2. Campos na tela e no arquivo.
3. Conferência com F1 e F2, fotos e relatório.

## Pronto quando (Windows)
- F2, op. 2: marcar a caixa sem o passo deixa a operação Incompleta.
- Com passo 1,5 e OK, "Ver sobra" depois da op. 2 mostra a calota quase toda só com o sobremetal.
- O Validar não acusa corte além da peça nem rápido no material nessa operação.
- Desmarcar e dar OK gera o mesmo programa de antes.
- Salvar e abrir de novo mantém a caixa e o passo.
