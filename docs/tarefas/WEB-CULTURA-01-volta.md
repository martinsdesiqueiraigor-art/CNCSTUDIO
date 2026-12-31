## WEB-CULTURA-01: relatório
**Feito:** o Code web voltou a simular. Desde o PR 414, todo programa dava "Erro ao analisar: TypeInitialization_Type, CncStudio.Core.Scene.RotaryCenter". A web roda sem as tabelas de idioma (`InvariantGlobalization`), e o centro do 4º eixo pede o formato "pt-BR", o que lá dava erro. `PredefinedCulturesOnly=false` aceita o pedido com o formato neutro. Autorizado pelo Igor em 30/12/2026.
**Arquivos:** `src/CncStudio.Web/CncStudio.Web.csproj` (só a web; o `.exe` não muda) e este relatório, mais a linha "Publicado" do `docs/PLANO-MESTRE.md`.
**Testes:**
- Aprovados: publicação da web aberta no Chromium. Sem o conserto, o erro aparece. Com ele, `REBAIXO_CANAL.nc` é analisado, e F1, T1 e um programa de 4º eixo (B90/B180) simulam até o fim no 2D e no 3D.
- Aprovados: suíte do Core, 4.035 aprovados e 2 ignorados (já eram).
- Reprovados: nenhum
- Não executados: celular de verdade, Safari.
- Teste mestre (8 G-codes): verde, dentro da suíte do Core.
- Testes alterados: nenhum
**Limitações e pendências:** na web, as mensagens do Core que usam pt-BR mostram 0.5 em vez de 0,5. Os testes do Core não pegam este erro, porque ele só aparece no navegador: a web publica sem abrir um programa antes (D3, segue aberto).
**Como validar:** no Code web, Arquivo > Exemplos > Peças de teste > T1 e depois F1, tocar em Simular. A peça aparece e o rodapé não mostra "Erro ao analisar".
