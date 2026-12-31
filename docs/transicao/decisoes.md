# Decisões vigentes (enxutas, 28/12/2026)

## Método
- Nada de código sem autorização. "Comente e aguarde" = só comentar.
- O Claude analisa e decide o técnico; o Igor autoriza.
- Ficha aprovada autoriza: editar no escopo, testar, commit e push no ramo da tarefa, PR rascunho para o `dev`.
- Só com ordem específica: merge, `main`/`dev`, publicação, tag, workflow à mão, apagar arquivos ou pastas.
- Plan Mode em M e G; segurança e licença são sempre G. Mudar G-code ou formato não sobe para G por si só.
- Regra de fluxo combinada com o Igor entra neste arquivo na mesma conversa.
- Toda ficha tem "Como trabalhar" (texto no `CLAUDE.md`); formato `docs/tarefas/_MODELO.md`.
- Relatório em `docs/tarefas/<ID>-volta.md`.
- Testes: filtro da área durante a fatia; no portão, suíte do Core uma vez e o teste mestre (8 G-codes). Teste existente só muda se a ficha listar.
- O teste é do Claude, no Linux (desde 29/11); dizer o que não deu para testar.
- Tela nova: imagem aprovada antes da ficha. F1 e T1 rodam no fim de cada ficha da área.
- Sprint só quando o Igor pedir. Parar em commit limpo se bater o limite.

## Git
- `ajuste-<ID>` (código) ou `doc-<ID>` → PR rascunho para o `dev` → `dev` entra na `main` por PR.
- **Merge na `main` publica a web na hora.**
- CNCSTUDIO está **público** (10/12): nada de preço, estratégia ou SQL de licença.
- A Prévia só roda em `dev`, `ajuste-*`, `fase-*` e `ext-*`. Em ramo `claude/*`, os testes ficam com o Claude até o merge no `dev`.
- Licença do repositório: todos os direitos reservados (22/12).
- Documentação por produto em `docs/produtos/` (22/12). CNCSTUDIO é o repositório principal; Calculadoras, site e Fábrica continuam nos deles, com link.

## Técnicas
- Um Core só em C#/.NET. Nada suposto: campo vazio = Incompleta e trava Gerar; Salvar nunca trava.
- Sem usuários ainda: não precisa manter arquivo antigo abrindo ou gerando igual (28/11). Confirmado em 10/12.
- G-code: comentários sem acento, ponto decimal, "Simule antes de rodar na máquina".
- Simulação é verificação, nunca garantia; primeira execução em máquina no ar.
- Tela mínima 1280×720. Servidor decide teste e licença; nenhum segredo no cliente; offline 7 dias.
- Supabase, painel de ativação, termos e vendas: só com ordem.
- Conteúdo técnico nasce rascunho. Só pt-BR até vender.

## Produto
- Casillas CNC; Cloudflare Pages. Conta e licença únicas; teste de 30 dias; 2 aparelhos.
- Desktop com o pesado (CAM, Assist). Code web é produto à parte do desktop.
- O Code desktop segue o visual da web e funciona sem internet (19/12). Os módulos ficam na coluna da esquerda (21/12).
- Macro e Otimizador viram recursos do Code; o CAM rápido da web sai depois que o 4º eixo passar para o Macro (18/12). Ainda não feito.
- Calculadoras: entregar só a versão enxuta (18/12). Ainda não feito.
- CAM como os de mercado (referência Fusion); aceite pela peça-teste.
- O F é a ferramenta no armário; o T é só a posição no magazine ou na torre, por peça. O CAM só gera com ferramenta do armário, nunca digitada na operação; o Assist segue a mesma regra (22/12).
- Comprimento de corte da broca: 10, 15 ou 20 × Ø; broca de centro, 2 × Ø (22/12).
- Caixa DNC: aparelho separado, por pendrive e RS-232, sem Wi-Fi na primeira versão; gotejamento faz parte dela (22/12).
- Z0 no topo da peça pronta; máquina do Igor Fanuc 21i, sem G68.2 nem TCP.
- CAM → Code por `.casillas-cam` ao lado do programa.
- Não vende agora. Preço público só o da página de vendas.

## Torno
- Refazer por etapas: FERR-01 (feita) → TNR-01 (feita) → PERFIL-01 → PERFIL-02 → CODE-TORNO-01 → 3D-01 → RESTO-01. **Todas feitas** (10/12).
- Compensação padrão "No computador"; por operação "No comando" (só acabamento) ou "Nenhuma".
- Valores de fábrica digitados; limite de rotação obrigatório; sangramento é a última operação.
- Bancos de fresa e torno separados. O T é posição no magazine. MAT-01 (corte por material) depois, nunca sugerido.

## Novas (relatadas em 09/12)
- Pastilha por listas, não pelo código inteiro.
- Autorizados naquela conversa: mudar o teste WebFerrIso01 da T1 e os arquivos da T1; editar `.github/workflows/` para a retenção; aceitar os termos do WindFire pela conta de teste.
- Canal de face "anelar de verdade" (escolha seguida pela thread).

## Novas (24 a 28/12)
- **Todo PR que muda um produto atualiza o [PLANO-MESTRE](../PLANO-MESTRE.md) e a lista de defeitos no mesmo PR** (28/12).
- A arquitetura alvo é direção, não ordem de reescrever: mudança só entra quando uma ficha precisar (28/12).
- O produto a distribuir é tudo o que está no programa do Windows; o Code web fica de lado (27/12).
- Aviso grave trava o Gerar na fresa, com liberação consciente; Copiar e Salvar ficam livres (27/12).
- Uma simulação só para Code e CAM; na dúvida, "não conferido" (28/12).
- Conferir batida na morsa e no porta-ferramenta pode esperar (28/12).
- Ordem do trabalho: lotes A, B1 e B2, vários zeros num programa só, validar na tela, publicar, validar em máquina, melhorar, distribuir; papelada em paralelo. Está no plano (29/12).
- 4º eixo: o Z sobe ao limite da máquina antes de cada giro, depois gira, posiciona X e Y e desce. No texto no cilindro, só antes do primeiro giro e no fim (29/12).
- O centro do giro é guardado e confirmado em cada trabalho, porque o zero muda; o perfil só sugere (29/12).
- Programas de teste e de referência podem ser trocados sem perguntar; a Volta diz quais e por quê. Código de teste (.cs) segue a regra de antes (24/12).
- Zero que o controle não tem (G58 e G59 no Siemens) trava o Gerar, em qualquer trabalho de fresa ou torno, até escolher outro (29/12).
- No Siemens, o zero seguinte ao G57 é o G505, até o G599 (29/12).
- O Assist só deixa uma parte fora com duas provas: a operação que a fez e a simulação sem material ali. Com uma só, avisa e continua sugerindo (29/12).
- Ordem do Assist na fresa: não repetir, etapa 2 da PECA-EXATA-01 com nome por região e o porquê, plano da peça inteira, regras da oficina, comparar dois planos. O faceamento entra no plano da peça inteira, e o chanfro depois da leitura exata das faces. Está no plano (29/12).

## Interface
**Code desktop (19/12):** azul-escuro como a web, abas grandes no topo, editor sempre à esquerda. Referências aprovadas nas fichas DESK.
**CAM (19/11):** faixa superior em grupos que cabe em 1280×720; barra de módulos à esquerda; tema escuro; laranja = ação, azul = seleção, amarelo = pendência, verde = pronto; fonte Inter. Quadro: https://claude.ai/artifact/RCwEkj2CpH88xfFrag4oMW

## Em aberto
FreeCAD; `casillas-plataforma` público × regra de preço; o que a licença perpétua cobre; `Step.Tests` no CI.
