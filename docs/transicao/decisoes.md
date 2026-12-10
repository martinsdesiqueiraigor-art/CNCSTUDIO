# Decisões vigentes (enxutas, 09/12/2026)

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
- CNCSTUDIO está **privado** (09/12).

## Técnicas
- Um Core só em C#/.NET. Nada suposto: campo vazio = Incompleta e trava Gerar; Salvar nunca trava.
- Sem usuários ainda: não precisa manter arquivo antigo abrindo ou gerando igual (28/11). O `CLAUDE.md` diz o contrário: conferir com o Igor.
- G-code: comentários sem acento, ponto decimal, "Simule antes de rodar na máquina".
- Simulação é verificação, nunca garantia; primeira execução em máquina no ar.
- Tela mínima 1280×720. Servidor decide teste e licença; nenhum segredo no cliente; offline 7 dias.
- Supabase, painel de ativação, termos e vendas: só com ordem.
- Conteúdo técnico nasce rascunho. Só pt-BR até vender.

## Produto
- Casillas CNC; Cloudflare Pages. Conta e licença únicas; teste de 30 dias; 2 aparelhos.
- Desktop com o pesado (CAM, Assist). Code web é produto à parte do desktop.
- CAM como os de mercado (referência Fusion); aceite pela peça-teste.
- Z0 no topo da peça pronta; máquina do Igor Fanuc 21i, sem G68.2 nem TCP.
- CAM → Code por `.casillas-cam` ao lado do programa.
- Não vende agora. Preço público só o da página de vendas.

## Torno
- Refazer por etapas: FERR-01 (feita) → TNR-01 (feita) → PERFIL-01 (feita) → **PERFIL-02** → 3D-01 → CODE-TORNO-01 → RESTO-01.
- Compensação padrão "No computador"; por operação "No comando" (só acabamento) ou "Nenhuma".
- Valores de fábrica digitados; limite de rotação obrigatório; sangramento é a última operação.
- Bancos de fresa e torno separados. O T é posição no magazine. MAT-01 (corte por material) depois, nunca sugerido.

## Novas (relatadas em 09/12)
- Pastilha por listas, não pelo código inteiro.
- Autorizados naquela conversa: mudar o teste WebFerrIso01 da T1 e os arquivos da T1; editar `.github/workflows/` para a retenção; aceitar os termos do WindFire pela conta de teste.
- Canal de face "anelar de verdade" (escolha seguida pela thread).

## Interface (19/11)
Faixa superior em grupos que cabe em 1280×720; barra de módulos à esquerda; tema escuro; laranja = ação, azul = seleção, amarelo = pendência, verde = pronto; fonte Inter. Quadro: https://claude.ai/artifact/RCwEkj2CpH88xfFrag4oMW

## Em aberto
FreeCAD; `casillas-plataforma` público × regra de preço; o que a licença perpétua cobre; `Step.Tests` no CI.
