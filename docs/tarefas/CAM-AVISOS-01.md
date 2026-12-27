# Ficha CAM-AVISOS-01: separar avisos graves de lembretes
Tamanho: M · Aprovada pelo Igor em 24/12 ("Aprovar como está")
Base: origin/dev em cdc748c · Ramo: ajuste-CAM-AVISOS-01
Objetivo: no CAM da fresa, o que bate, quebra ou corta errado fica no alto; os lembretes ficam recolhidos. Uma lista só para painel de avisos, árvore, rodapé e Validar.
Pode mexer: `CamJobValidation`, `CamJobInfo`, `ToolBankPick.SuggestT` e a classe nova `CamWarnings` no Core; `AvisosConsole`, `JobBar`, `CamShell`, `CamOpRow`, `CamTree` e `JobView` no App. `AvisosConsole`, `JobBar` e `CamShell` são comuns com o torno: a tela dele não muda.
Não pode mexer: torno, G-code, cálculo novo de colisão, OK e Cancelar nas Propriedades.
Testes autorizados a mudar: `BancoT01Tests` (T repetido); `CamJobValidationTests`, `CamSuporte01Tests`, `FlangeAvisos01Tests`, `CamAnel01Tests` e `CamSobra01Tests`, só onde conferem nível, texto ou ordem. Outro: parar e perguntar.
Programas de referência: nenhum previsto para mudar.

## A regra
- **Grave:** o CAM calculou que bate, quebra ou corta errado.
- **Conferir:** pode dar errado, ou o CAM não conseguiu conferir.
- **Lembrete:** só explica como a operação funciona.
- Mensagem nova, sem classe, entra em Conferir. Nunca nasce como lembrete.

| Código | Mensagem |
|---|---|
| G1 | G00 entra no material |
| G2 | Cortou além da peça |
| G3 | Porta-ferramenta encosta no material |
| G4 | Parede mais alta que o corte da fresa ou da broca |
| G5 | Passe em Z maior que o comprimento de corte |
| G6 | Mesmo T com diâmetros diferentes |
| G7 | Ø do trabalho diferente do armário |
| G8 | Eixo rotativo não volta a 0° no fim |
| C1 | Sobra acima do mínimo digitado, ou mínimo vazio |
| C2 | Broca passa abaixo do fundo |
| C3 | Contorno por dentro desce na vertical |
| C4 | Rampa muito inclinada, ou descida trocada por mergulho reto |
| C5 | A fresa não entra em um canto, ou o bolsão deixa material (vira lembrete quando a simulação não acha sobra ali) |
| C6 | Face girada, 3+2 e volta do eixo a 0° |
| C7 | Fixação não definida, ou algo não conferido (rotação, porta, G00) |
| C8 | DXF sem unidade, desenho ou malha aberta, dado do arquivo ignorado, controle diferente do perfil |
| C9 | Nome da ferramenta diferente do armário |
| C10 | "Começar no material" não aplicado |
| L1 | Desbaste adaptativo: simule antes de rodar |
| L2 | Bolsão sem ilhas, com ilhas ou em zigue-zague |
| L3 | Desbaste 3D: sobremetal, área, níveis e descida |
| L4 | Cúspide teórica da esférica |
| L5 | Limite usado pela operação |
| L6 | Entrada em rampa pelo contorno |
| L7 | Chanfro considera ponta afiada |
| L8 | STL lida em mm |
| L9 | Simulação do bruto e do resto: verificação, nunca garantia |
| L10 | Peça achada ao lado do trabalho |
| L11 | Corte além da peça desprezível, por diferença de malha |
| L12 | "Começar no material" aplicado, com o novo Z |
| L13 | Região que nenhuma operação usina |
| L14 | Ferramenta mais larga que a peça no faceamento |

## O que muda
- Painel, árvore, Validar e rodapé usam a mesma lista. A sobra também aparece no painel.
- Selo da árvore: vermelho para grave ou falta, amarelo para conferir; só lembrete fica verde.
- Rodapé: conta graves, faltas e itens para conferir. Lembrete não entra.
- Gerar continua travando só pelo que travava. Grave avisa, não trava nada novo.
- O que falta para gerar fica na barra de baixo e no topo do Validar.
- "Pendente" sempre abre a operação no campo que falta; uma falta só por operação sem ferramenta; o corte além da peça acusa só quem cortou; operação incompleta não esconde os avisos das outras; a árvore mostra a contagem, não os textos; escolher de novo uma ferramenta usa o T que ela já tem; mensagem de andamento não é Erro.

## Fatias
1. Classificação única no Core, com a operação em cada mensagem, e testes na F1 e na F2.
2. Painel de avisos com graves no alto e lembretes recolhidos.
3. Árvore, rodapé e Validar com a mesma lista.
4. Clique em "pendente", item único por falta e T repetido. Fotos com a F1 e relatório.

## Pronto quando (o Igor no .exe)
1. A F1 abre com 5 itens para conferir e 17 lembretes recolhidos, com o mínimo de sobra em 0,5 mm.
2. Com a op. 8 da F1 4 mm mais funda, aparece um grave, só nela.
3. Com a op. 10 sem ferramenta, a barra mostra um item, e o clique abre a escolha do armário, mesmo com o Validar aberto.
4. Escolher F2 em outra operação usa o T que o F2 já tem.
5. A árvore não cresce com o texto dos avisos.

## Como trabalhar
- Durante a fatia: compilar só o projeto mexido e rodar só a classe de teste da área. A suíte do Core, com os 8 G-codes, roda uma vez antes do PR.
- Teste existente só muda se estiver na lista acima. A Volta lista cada um.
- Um commit por fatia, uma de cada vez. Parar em commit limpo se algo não fechar.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. F1 e F2 no fim.
- Volta em `docs/tarefas/CAM-AVISOS-01-volta.md`, com o que não deu para conferir no .exe.
