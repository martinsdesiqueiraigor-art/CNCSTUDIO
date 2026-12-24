# Ficha CAM-SOBRA-01: mostrar a sobra de material
Tamanho: M
Base: origin/dev em 6ec8917 (com o PR 369) · Ramo: ajuste-CAM-SOBRA-01
Objetivo: o CAM da fresa diz quanto material sobrou, em qual operação e onde, e pinta a sobra no 3D.
Aprovada pelo Igor em 24/12/2026, com duas imagens de referência da tela.
Pode mexer: `CamStockCompare`, `CamJobValidation`, `CamJob`, `CamJobJson` (Core); `JobView` (Compare, Validar, Stock, Tree) e `MillJobSceneView` (App).
Testes autorizados a mudar: nenhum.

## O que muda
- Botão "Ver sobra" no 3D, no lugar de "Peça × bruto". Peça e operações em cinza; ao desligar, a vista volta como estava.
- Cores: magenta com contorno = sobra; bege = sobremetal programado; vermelho = corte além da peça.
- Validar: uma linha por operação com sobra (volume, maior altura, posição) e "Ver no 3D".
- Mínimo para avisar: campo em mm, digitado e salvo no trabalho. Vazio, o Validar mostra a sobra e pede o valor.
- No desbaste a sobra é só informação; o aviso vale no fim do programa.

## O que conta como sobra
1. Material acima da peça, dentro da área de uma operação e acima do fundo digitado nela.
2. Canto vivo que a esférica não limpa conta.
3. Sobremetal digitado não conta. Se ficar até o fim, aparece em bege.
4. Região que nenhuma operação usina não acende: uma linha só, de informação.
5. Cone da ponta da broca não conta.

## Fatias
1. Cálculo da sobra por operação, com testes na F1 e na F2.
2. Linhas no Validar e campo do mínimo. A linha do bolsão em anéis some quando a simulação já acusa a mesma operação.
3. Botão "Ver sobra", cores e "Ver no 3D".
4. Aba Verificação e selo com "sobra" no lugar de "excesso". Fotos com a F2 e relatório.

## Fica de fora
"Usinar resto", mudança no desbaste ou no acabamento, separação de avisos graves e torno.

## Pronto quando
1. A F2 mostra um aviso de sobra na calota e nenhum no bolsão.
2. "Ver no 3D" leva ao anel magenta no pé da parede.
3. Furos, canal e o outro bolsão da F2 não acendem.
4. Com o mínimo em 5 mm, o aviso da F2 vira informação.

## Como trabalhar
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Peça-teste F1 (fresa) ou T1 (torno) no fim, quando a ficha for dessa área.
- Volta em `docs/tarefas/CAM-SOBRA-01-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
