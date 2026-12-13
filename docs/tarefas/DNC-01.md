# Ficha DNC-01: enviar e receber programas pela RS-232 no Code web
Tamanho: G · Modelo: Opus no plano + Sonnet na execução
Base: origin/dev em a65ba30 · Ramo: ajuste-DNC-01 · Pasta: C:\Projetos\_worktrees\DNC-01
Objetivo: o Code web envia o programa aberto para a máquina (MCS, Fanuc, Siemens) pela RS-232 e recebe programas dela, por um adaptador USB-RS232 ligado ao PC ou ao Android, com perfis por máquina.
Ler: @src/CncStudio.Core/Dialects/Dialect.cs · @src/CncStudio.Web/wwwroot/web.js (shareFiles, biblioteca) · @src/CncStudio.Web/MainView.axaml.cs (abas e menu Arquivo, ~linha 413)
Pode mexer: @src/CncStudio.Core/Dnc/ (novo) · @src/CncStudio.Web/ (exceto arquivos protegidos) · testes novos em tests/CncStudio.Core.Tests/Dnc/
Não pode mexer: src/CncStudio.App (desktop fica sem DNC nesta ficha), account.js, manifest.webmanifest, service-worker.js, PlatformModules.cs, .github/workflows/
Testes autorizados a mudar: nenhum

Referência de tela: project files `dnc-01/referencia-dnc.png` (fonte em `dnc-01/fonte/`). Aguarda aprovação do Igor.

## Por que G
Sai G-code para a máquina e nasce um formato novo (perfil de porta, guardado no navegador). Pela regra do modelo, os dois sobem para G.

## Como funciona (técnico)
- Navegador: **Web Serial** (`navigator.serial`). Funciona no Chrome/Edge do PC (Windows, Linux, macOS, ChromeOS) e no Chrome do Android 148 ou mais novo, com portas USB com fio (cabo OTG + adaptador). Não funciona no iPhone/iPad nem no Firefox: a aba mostra o aviso e esconde os botões.
- Web Serial só tem `flowControl: "none" | "hardware"`. **XON/XOFF é feito no nosso código**: o leitor olha cada byte que chega; DC3 (0x13) pausa o envio, DC1 (0x11) retoma. O envio sai em blocos pequenos (tamanho no perfil) para o adaptador não despejar o buffer depois do XOFF.
- RTS/CTS: `flowControl: "hardware"`. DTR/RTS fixos por `setSignals` quando o perfil pedir.
- Tudo que é texto (preparar para enviar e limpar o recebido) fica no **Core**, com teste. O JS só abre a porta e move bytes.

## Perfil da máquina (campos)
Nome · velocidade (baud) · bits de dados (7 ou 8) · paridade (nenhuma, par, ímpar) · stop (1 ou 2) · fluxo (nenhum, XON/XOFF, RTS/CTS) · fim de linha (LF, CR LF, CR) · nulos antes e depois (quantidade) · caractere de início e fim (ex.: `%`) · cabeçalho Siemens (`%_N_<NOME>_MPF` + `;$PATH=/_N_MPF_DIR`, liga/desliga) · tamanho do bloco de envio (bytes) · espera sem XON até avisar (s) · fim da recepção (caractere de fim ou silêncio de N s).
- **Nada suposto:** perfil novo nasce com os campos vazios e "Enviar" travado até preencher. Os valores típicos aparecem só como dica cinza ao lado ("Fanuc costuma 4800/9600, 7 bits par, 2 stop; conferir no manual da máquina"). O Igor preenche com o que o comando de cada máquina mostra.
- Guardado em `localStorage cc.dnc.perfis` (JSON com versão). Exportar/importar perfil em arquivo `.casillas-dnc` fica para a DNC-CAIXA-01 (o aparelho usa o mesmo JSON).

## O que muda por comando (rascunho, conferir no manual de cada máquina)
| Comando | Início e fim do arquivo | Observações |
|---|---|---|
| Fanuc | `%` sozinho na primeira e na última linha; `O1234` logo depois | Costuma ler em código ISO ou EIA (parâmetro do comando); ISO é o que o Code gera. Nulos antes ajudam leitores antigos. Acentos e minúsculas: o comando recusa; o Core bloqueia e mostra a linha. |
| Siemens | `%_N_<NOME>_MPF` (ou `_SPF`), `;$PATH=/_N_MPF_DIR`, programa, `M30`, às vezes `%` no fim | Formato "fita" (Lochstreifen). Nome de 2 a 24 letras/números/sublinhado. Sem BOM. Alguns 840D/802 mais antigos querem espaço antes do `%`. |
| MCS 500 | A conferir: o programa real tem blocos começando com `:`; o artigo COBEF 2013 mostra `%0.103` no início | Igor (13/12, tabela de ajuste do CIMCO): fluxo XON/XOFF por software; 9600 (ou 4800 em cabo longo), 8N1 ou 7E2 conforme o parâmetro do comando; cabo cruzado (null modem) com malha, até 10 m: DB9 2↔3, 3↔2, 5↔5 (7–8 e 4–6 em curto de cada lado, opcional); MCS antigo DB25: PC 2↔2, 3↔3, 5↔7. Valores exatos: ler no parâmetro da máquina. |
Fonte Siemens: artigo de terceiro (industrialmonitordirect, "Siemens 840D Program Send Failures"), não é manual Siemens.

## Fatias
**S1 · Core: preparar e limpar texto (P de código, G pela saída).** `CncStudio.Core/Dnc/`: `DncProfile`, `DncProfileJson` (ler/gravar, versão 1, campo vazio = ausente), `DncSender.Prepare(texto, perfil, dialeto)` → bytes prontos (fim de linha, nulos, `%`, cabeçalho Siemens com nome tirado do arquivo) e lista de problemas que travam (caractere fora do ASCII 7 bits, nome Siemens inválido, perfil incompleto). `DncReceiver.Extract(bytes, perfil)` → texto (tira nulos, DC1–DC4, leader, guarda o que está entre os marcadores). Testes `DncTests`: Fanuc com `%`, Siemens com cabeçalho, MCS-REAL (project files mcs-01) passa sem mudança de conteúdo, acento bloqueia, ida e volta Prepare→Extract devolve o mesmo programa.

**S2 · Porta (JS).** `wwwroot/dnc.js`: escolher porta (`requestPort`), abrir com o perfil, envio em blocos com XON/XOFF por software ou RTS/CTS, progresso por linha, Parar (fecha o escritor na hora), aviso quando a máquina fica em XOFF além do tempo do perfil, receber até o fim do perfil. Lembrar a porta já autorizada (`getPorts`). **Testar cabo:** com um jumper entre os pinos 2 e 3 do adaptador, envia um texto e confere que voltou igual (teste do Igor sem máquina). Teste automático: porta falsa injetada no Playwright (`navigator.serial` simulado) com XOFF no meio.

**S3 · Tela "⇄ Máquina".** Aba nova ao lado de Config. (PC e celular), igual à referência: Porta (perfil, editar perfil, trocar porta, estado), Enviar (como vai sair, progresso, Parar), Receber (abre o recebido numa aba nova, nunca grava por cima), registro das últimas transmissões. Navegador sem Web Serial: só o aviso. Fotos 1280×720, 412×915 e 915×412.

**S4 · Conferência com máquina real (Igor).** Igor cria um perfil por máquina, faz o Testar cabo, envia F1/T1 ou um programa curto, recebe um programa de volta. Achados viram ajuste nesta ficha só se forem de texto/porta; o resto vira ficha própria.

Pronto quando (o Igor, prévia dev):
1. Testar cabo com jumper 2–3 volta o texto igual, no PC e no Android.
2. Um programa curto chega inteiro no comando de cada máquina (MCS, Fanuc, Siemens) com o perfil dela.
3. Parar no meio interrompe e o comando acusa fim de leitura; nada fica travado no navegador.
4. Receber da máquina abre o programa igual ao que está no comando.
5. No iPhone aparece só o aviso.

Fora do escopo: gotejamento (rodar programa maior que a memória do comando, DNC "drip feed"), DNC no desktop .exe, aparelho (DNC-CAIXA-01), Ethernet/FTP do comando.

Decisões pendentes (Igor):
- Enviar para a máquina exige conta (como Salvar e exportar) ou é livre?
- Precisa de gotejamento agora?

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Tela mínima 1280×720. Mudança de tela começa pela imagem aprovada.
- A nuvem não tem porta serial nem máquina: a Volta diz o que só o Igor pode testar (adaptador, Android, cada comando).
- Volta em `docs/tarefas/DNC-01-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
