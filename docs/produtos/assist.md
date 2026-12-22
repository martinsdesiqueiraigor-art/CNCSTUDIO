# Assist

**O que é:** ajuda a planejar e orçar uma peça de fresa a partir do desenho.
**Onde roda:** só no desktop. Na web o cartão avisa que ele está no Code para Windows.

## Pronto
- **Plano:** abre DXF ou STEP, sugere as operações e mostra o plano para revisar. O material é obrigatório; profundidades, alturas e soltura da peça são digitadas por você.
- **Ferramentas do plano:** só as do armário ativo da fresa, o mesmo do CAM (F). Sem ferramenta certa, a operação fica fora e a tela diz o que cadastrar. A fresa usa o corte calculado pelo material; a broca, o do cadastro. O T no magazine é sugerido e pode ser trocado na revisão.
- **Orçamento:** usa o tempo da simulação e os valores digitados pelo usinador, e gera a proposta.
- **Bibliotecas:** materiais, morsas e castanhas de torno, com arquivo próprio para salvar e abrir.
- **Teste rápido:** sugere o corte e a fixação pela medida da peça.

## Limites
- O plano é só de fresa 2D; não há plano de torno.
- O plano não compara a profundidade com o comprimento de corte da ferramenta.
- A fixação aparece como nota e não é verificada.
- Os itens iniciais das bibliotecas são rascunho, sem revisão.

## Falta conferir
- Uso no `.exe`, com DXF e STEP reais, incluindo a escolha pelo armário (ASSIST-BANCO-01).
- Revisão dos dados de material, morsa e castanha pelo Igor.

## Próximos passos
Nenhuma ficha aprovada.

## Código
Core `src/CncStudio.Core/Assist/`; telas `src/CncStudio.App/Modules/AssistView*.cs`.
