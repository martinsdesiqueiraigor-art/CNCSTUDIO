# Assist

**O que é:** ajuda a planejar e orçar uma peça de fresa a partir do desenho.
**Onde roda:** só no desktop. Na web o cartão avisa que ele está no Code para Windows.

## Pronto
- **Plano:** abre DXF ou STEP, sugere as operações e mostra o plano para revisar. O material é obrigatório; profundidades, alturas e soltura da peça são digitadas por você.
- **Ferramentas do plano:** só as do armário ativo da fresa, o mesmo do CAM (F). Sem ferramenta certa, a operação fica fora e a tela diz o que cadastrar. A fresa usa o corte calculado pelo material; a broca, o do cadastro. O T no magazine é sugerido e pode ser trocado na revisão.
- **Peça STEP:** lê contorno, furos e bolsões fechados com a profundidade do modelo. O fundo de furo cego não vira bolsão, e só vira ilha o que sobe do fundo. Bolsão aberto, degrau, furo inclinado e superfície curva ficam fora, com aviso.
- **Comprimento de corte:** ferramenta que não alcança o fundo não entra; a tela diz quantos milímetros faltam. Vale para DXF e STEP.
- **Furo passante:** a ponta da broca desce além do fundo, mais a saída que você digita na revisão (uma para todos os furos). Vale quando a profundidade é igual à espessura da peça; mais fundo que isso fica como digitado.
- **Bolsão de canto pequeno e canal:** desbaste adaptativo, com a fresa maior no desbaste e a que entra no canto só no resto. Largura de corte sugerida: 15% do diâmetro.
- **Morsa:** na revisão, você escolhe a morsa da biblioteca, o sentido do aperto e a pega. O Assist confere abertura, pega e comprimento, e avisa se alguma operação entra no mordente. Ao aplicar, a morsa vai para a Fixação do Trabalho se ela estiver vazia.
- **Orçamento:** usa o tempo simulado do Trabalho fresa do CAM ou do programa aberto no Code (o usuário escolhe) e os valores digitados pelo usinador, e gera a proposta. Avisa as partes que o plano aplicado deixou fora e quando o resultado ficou desatualizado.
- **Bibliotecas:** materiais, morsas e castanhas de torno, com arquivo próprio para salvar e abrir.
- **Teste rápido:** sugere o corte e a fixação pela medida da peça.

## Limites
- O plano é só de fresa 2D; não há plano de torno.
- O bolsão com resto só gera no CAM depois de definir o bruto.
- Furo grande sem broca no armário fica fora; o Assist não abre furo com fresa em hélice.
- Da fixação, só as medidas da morsa são conferidas, com bruto em bloco. Força, calço, corpo da morsa, grampos e vácuo não são verificados.
- Os itens iniciais das bibliotecas são rascunho, sem revisão.

## Falta conferir
- Uso no `.exe`, com DXF e STEP reais, incluindo a escolha pelo armário (ASSIST-BANCO-01) o plano da F1 em STEP (ASSIST-STEP-01), a saída dos furos passantes (ASSIST-FURO-01) e a morsa (ASSIST-FIXAR-01).
- Revisão dos dados de material, morsa e castanha pelo Igor.

## Próximos passos
Nenhuma ficha aprovada.

## Código
Core `src/CncStudio.Core/Assist/`; telas `src/CncStudio.App/Modules/AssistView*.cs`.
