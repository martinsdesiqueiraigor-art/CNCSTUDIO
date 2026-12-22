# Ficha DNC-CAIXA-01: aparelho DNC na máquina (pendrive → RS-232)
Tamanho: G · Modelo: Opus no plano + Sonnet na execução
Base: origin/dev em 1cc8358 · Ramo: ajuste-DNC-CAIXA-01 · Pasta: C:\Projetos\_worktrees\DNC-CAIXA-01
Objetivo: uma caixa presa em cada máquina que lê os programas de um pendrive, deixa escolher na própria tela e envia ao comando (MCS, Fanuc, Siemens) pela RS-232; também recebe programas do comando e grava no pendrive.
Ler: @docs/produtos/dnc.md · @src/CncStudio.Core/Dnc/ (perfil, preparo de texto e ritmo do envio)
Pode mexer: @firmware/dnc-caixa/ (novo, fora da .sln) · @docs/hardware/dnc-caixa/ (ligação, lista de peças, montagem, uso) · na fatia A4 o botão "Exportar perfil" do Code web e do desktop e o campo Gotejamento em `src/CncStudio.Core/Dnc/DncProfile.cs` (com teste novo; o Code por cabo só mostra e guarda o campo)
Não pode mexer: o DNC por cabo do Code (web e desktop) continua como está; src/CncStudio.Core só se a ficha listar; arquivos protegidos; .github/workflows/
Testes autorizados a mudar: nenhum

## Decisões do Igor (A0, 22/12)
- O Code continua com o DNC pela porta serial, por cabo (DNC-01 e DESK-DNC-01). O aparelho é separado.
- O aparelho fica na máquina. Os programas ficam num **pendrive** espetado nele, e ele entrega à máquina pela RS-232.
- Sem Wi-Fi na primeira versão (pode voltar depois, ver "Depois").
- Conector na máquina: **DB25 fêmea**.
- A caixa também **recebe** programas da máquina e grava no pendrive.
- Máquina: o torno com comando **MCS** (confirmado 22/12). Os ajustes de porta vêm do parâmetro dessa máquina (tabela do CIMCO de 13/12: XON/XOFF, 9600, 8N1 ou 7E2).
- Motivo do aparelho (22/12): o MCS tem **pouca memória**.
- **Placa (22/12):** a tela de 1,3" da ESP32-S3-USB-OTG ficou pequena. Igor escolheu a **Waveshare ESP32-P4-WIFI6-Touch-LCD-4.3** (tela de 4,3" em pé, 480×800, com toque). O pendrive entra pela USB OTG (Type-C) da placa, com adaptador OTG. A placa da versão anterior sai da lista.
- **Pastas pela tela (22/12):** criar pasta (teclado na tela para o nome), abrir as pastas do pendrive e escolher em qual pasta gravar o que vem da máquina. Renomear, mover e apagar pela tela também (Igor, 22/12): apagar sempre pede confirmação, e pasta só se apaga vazia.
- **Lista como no Windows (Igor, 22/12):** caminho no topo (tocar numa parte volta àquela pasta), pastas e subpastas, tamanho e data de cada arquivo, pesquisa por parte do nome na pasta aberta e nas subpastas, barra de rolar larga sempre visível e botões ▲ ▼ de página. A caixa não tem relógio: o que ela grava fica sem data (módulo de relógio é decisão pendente).
- **Cadastro de perfil na tela (Igor, 22/12):** lista de perfis (usar, editar, copiar, apagar, novo) e formulário em 3 abas (Porta, Texto, Receber) com escolha por toque e números pelo teclado. Nada vem preenchido. Grava no próprio casillas-dnc.json do pendrive, o mesmo arquivo que o Code exporta. Campo novo Gotejamento (sim/não) na caixa e no Code; só informa, não trava o envio. Exportar para a caixa no Code (web e PC) adiantado da fatia A4.
- **Envio sem gotejamento (Igor, 22/12):** o mesmo Enviar; a máquina grava na memória. O que muda é o modo do comando (receber na memória ou executar pela serial); o campo Gotejamento do perfil (A4) ajusta os avisos da tela.

## Programa maior que a memória (gotejamento)
O manual de operação do MCS série 500 (versão 2.2, 08/03) diz que o comando pode rodar "programas longos" guardados num computador pela porta serial, como **opção** do comando: capítulo 15 (transmissão serial) e capítulo 16 ("Protocolo de Comunicação DNC para Comandos MCS"). Só o índice está público; o texto dos capítulos não.
**Decisão do Igor (22/12): a primeira versão já inclui o gotejamento**, porque outras máquinas dele aceitam, mesmo que o MCS não aceite.
- O MCS é a primeira máquina; a caixa atende as outras pelo perfil de cada uma.
- Campo novo no perfil: **Gotejamento** (sim/não), vazio até o Igor escolher, como os outros campos. Com "não", a caixa só transmite programas para a memória.
- **Suposições (a confirmar):** se o MCS do Igor tem a opção "execução de programas longos" ligada; o protocolo do capítulo 16 ainda não foi visto, e a fatia começa supondo texto com XON/XOFF (como o envio comum). A segunda máquina é o torno Romi com comando **Mach 9** (22/12); se há outras, ainda falta saber.
A caixa vira a fonte do programa durante a usinagem, e muda isto:
- Envio em fluxo direto do arquivo do pendrive, sem limite de tamanho; a caixa nunca carrega o programa inteiro na memória.
- A pausa pedida pela máquina (XOFF) pode durar o tempo de um corte inteiro: a caixa espera sem cancelar e só mostra "máquina pausou há N min".
- Tirar o pendrive ou desligar a caixa no meio para a máquina: a tela avisa para não mexer enquanto usina, e o firmware lê o próximo trecho antes de precisar dele.
- Se o capítulo 16 for um protocolo próprio (com pedido e resposta, e não só texto com XON/XOFF), ele entra numa fatia nova e precisa do texto do manual.
- Recomeçar do meio (escolher o bloco de partida) é pedido comum de quem usa gotejamento: só com decisão do Igor, porque mexe em segurança (posição, ferramenta e rotação no bloco escolhido).
Falta conferir (Igor, na máquina): se o comando tem a opção "execução de programas longos" ligada, como ela é ativada na máquina, e o texto dos capítulos 15 e 16 (foto das páginas serve).

## Como funciona
1. No PC, o Igor copia os programas para o pendrive (como hoje para qualquer pendrive) e, uma vez por máquina, o arquivo de perfil `casillas-dnc.json`.
2. Espeta o pendrive na caixa. A tela lista as pastas e os programas (`.nc`, `.txt`, `.mpf`, `.spf` e sem extensão); toque na pasta abre.
3. Toque no programa: a tela mostra as linhas e "Enviar?". Enviar começa; a tela mostra "linha N de M", a pausa pedida pela máquina (XOFF) e Parar.
4. **Receber:** escolhe a pasta (ou cria uma), toca em Receber nesta pasta e manda do comando; a caixa grava `RECEBIDO_001.NC`, `RECEBIDO_002.NC`… na pasta (nunca por cima de outro). A placa não tem relógio, por isso o número em vez de data e hora.
5. **Testar cabo:** com jumper 2–3 no conector (o mesmo teste do Code).
6. Problema no programa (acento, linha fora do ASCII) aparece na tela com o número da linha, e o envio não sai. É a mesma regra do Code.

## Perfil da máquina
- O mesmo perfil do Code (velocidade, bits, paridade, stop, fluxo, fim de linha, %, nulos, cabeçalho Siemens, bloco, recepção). Nada suposto: sem perfil completo, a caixa não envia.
- Chega pelo pendrive: o Code web e o desktop ganham **Exportar perfil** (grava `casillas-dnc.json` com o mesmo JSON de `DncProfileJson`). A caixa lê o arquivo da raiz do pendrive e guarda uma cópia na memória dela, para seguir funcionando com outro pendrive.
- O preparo do texto e o ritmo do envio seguem `DncText` e `DncSendPacer` do Core; o firmware em C++ repete as regras e usa os mesmos casos de teste (mesmas entradas, mesmos bytes de saída).

## Hardware (pesquisado em 22/12)
| Peça | Por que | Onde, preço |
|---|---|---|
| Placa **Waveshare ESP32-P4-WIFI6-Touch-LCD-4.3** (escolha do Igor, 22/12) | Tela de 4,3" com toque, USB OTG para o pendrive, conector de 40 pinos com 3,3 V e GPIO livres para a RS-232, Wi-Fi para depois | Waveshare US$ 35 a 44 + importação; não achei à venda no Brasil |
| Conversor RS-232 MAX3232 com DB9 fêmea | Nível RS-232 para a máquina; 4 fios (3,3 V, GND, TX, RX) nos pinos GPIO21/22 do conector de 40 pinos | Usinainfo R$ 11,61 (chegada 04/01) |
| Fonte USB-C 5 V, 2 A | Alimenta a placa pela USB-C "USB TO UART"; carregador de celular já é isolado da rede | qualquer |
| Adaptador OTG USB-C macho ↔ USB-A fêmea | Para espetar o pendrive na USB OTG da placa | qualquer |
| Cabo DB9 macho ↔ DB25 macho, blindado, até 10 m | Liga o conversor da caixa (DB9 fêmea) à máquina (DB25 fêmea); pinagem abaixo | montar ou mandar fazer |
| Caixa e pendrive | | a definir |

### Segunda máquina: torno Romi com comando Mach 9 (DB25 fêmea)
- Mach 9 é o comando da Romi. Um estudo de 2006 (SciELO, revista Produção, "Desenvolvimento e avaliação de uma tecnologia de baixo custo para programação CNC em pequenas empresas") transmitiu para um ROMI MACH9-MP pela RS-232C a 9600, cabo de menos de 10 m, com velocidade, paridade, bits e stop **definidos pelo usuário** no comando, arquivo só em ASCII e do tamanho da memória livre. A empresa teve de "confeccionar o cabo".
- Não achei em fonte aberta a pinagem da DB25 do Mach 9, os ajustes de fábrica nem se ele executa por gotejamento. Os manuais (manutenção e programação do Mach 9) existem, mas as cópias online não abriram.
- Mesmo conector não quer dizer mesma pinagem: o cabo do Mach 9 só é feito depois de ver o manual dele ou medir o conector (o TX da máquina tem tensão negativa parado). Até lá o cabo do MCS **não** serve para o Mach 9.
- Precisa do Igor: foto da tela de parâmetros da serial do Mach 9 e, se tiver, das páginas do manual sobre transmissão e DNC.

### Cabo até a máquina MCS (DB25 fêmea)
A caixa faz o papel do PC. Pinagem da tabela do CIMCO para o MCS com DB25 (13/12):
| Caixa (DB9) | Máquina (DB25) |
|---|---|
| 2 (RX) | 2 (TX) |
| 3 (TX) | 3 (RX) |
| 5 (GND) | 7 (GND) |
- Malha ligada ao corpo do conector só no lado da máquina.
- Conferir antes de ligar: alguns módulos MAX3232 com DB9 fêmea vêm com 2 e 3 trocados. Com o Testar cabo e o jumper 2–3 no próprio módulo, e depois medindo qual pino tem tensão negativa parado (é o TX), se confirma.
- Se a máquina esperar os sinais de controle, no lado da máquina fecham-se 4–5 (RTS–CTS) e 6–8–20 (DSR–DCD–DTR). Conferir no manual do MCS; com XON/XOFF normalmente não precisa.

**Histórico (antes da troca pela P4):** a ESP32-S3 continua sendo o chip certo (USB host nativo, a Espressif tem o exemplo de pendrive `usb_host_msc`). A DevKitC-1 (R$ 135,79, Baú da Eletrônica) não alimenta o pendrive sozinha e não tem tela nem botões: seria preciso soldar a alimentação do USB, um display e botões. A placa USB-OTG já traz tudo isso.
**Isolação:** não achei módulo RS-232 isolado pronto no Brasil. Como a caixa não liga no PC, a alimentação por carregador isolado evita o laço de terra entre PC e máquina. Um RS-232 isolado (ADM3251E) fica para uma placa própria, se a caixa virar produto.

## Fatias
**A1 · Montagem de bancada.** Lista de peças, ligação MAX3232 ↔ placa, foto, roteiro de gravação do firmware pelo USB. Igor compra e monta. Feita em 22/12 e refeita para a P4: `docs/hardware/dnc-caixa/montagem.md`.
**A2 · Firmware base.** Perfil (lê `casillas-dnc.json`), envio e recepção RS-232 com XON/XOFF (RTS/CTS não: o módulo só tem TX e RX), Testar cabo, registro das transmissões no pendrive (`casillas-dnc-registro.txt`), telas básicas com toque, pastas (abrir, criar, receber na escolhida). Envio em fluxo (base do gotejamento). Teste: jumper 2–3 e depois a máquina. Volta: `docs/tarefas/DNC-CAIXA-01-A2-volta.md`.
**A3 · Acabamento da tela.** Começa por imagem de referência aprovada pelo Igor (as telas básicas da A2 servem de ponto de partida), tamanho das letras e botões para uso na oficina, rolagem de pastas grandes, mensagens de problema com a linha.
**A4 · Exportar perfil no Code.** Campo Gotejamento no perfil (Core, com teste) e botão Exportar no web e no desktop (só grava o arquivo; não muda o envio por cabo).
**A4b · Gotejamento (parte da 1ª versão; vale para o perfil com Gotejamento = sim).** Envio em fluxo do pendrive enquanto a máquina usina, pausa longa sem cancelar, aviso de não mexer. Se o capítulo 16 pedir protocolo próprio, ele entra aqui com o texto do manual.
**A5 · Caixa e instalação.** Caixa (impressa ou comprada), passagem do cabo, fixação na máquina, roteiro de instalação e de uso em `docs/hardware/dnc-caixa/`.

Pronto quando (o Igor, na oficina):
1. Pendrive com 3 programas: a tela lista os 3, e o escolhido chega inteiro no comando.
2. Parar no meio interrompe, e a caixa volta à lista.
3. Programa mandado do comando aparece no pendrive como RECEBIDO_….
4. Programa com acento mostra a linha e não envia.
5. Desligar e ligar a caixa não perde o perfil.
6. Numa máquina com gotejamento, um programa maior que a memória usina do começo ao fim vindo da caixa.

Fora do escopo: Wi-Fi, recomeçar do meio do programa, Ethernet do comando, venda do aparelho (produto, certificação e preço são outra conversa).

## Depois (só ideia)
- Wi-Fi: o Chrome agora deixa uma página https falar com um aparelho da rede local com permissão do usuário (Local Network Access), então o Code web no PC poderia mandar direto para a caixa. Android não confirmado.

## O que o Claude não testa
A nuvem compila o firmware (se o PlatformIO ou o ESP-IDF baixar os pacotes pela rede liberada; conferir) e roda os casos de teste do texto no PC, mas não grava a placa nem liga em máquina. Montagem, gravação e os testes da caixa são do Igor, com roteiro passo a passo.

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Ligação elétrica em máquina: só com a máquina desligada.
- Volta em `docs/tarefas/DNC-CAIXA-01-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
