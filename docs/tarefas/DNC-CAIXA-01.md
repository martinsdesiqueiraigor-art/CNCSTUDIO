# Ficha DNC-CAIXA-01: aparelho DNC (recebe sem fio e por USB, entrega pela RS-232)
Tamanho: G · Modelo: Opus no plano + Sonnet na execução
Base: origin/dev em a65ba30 (depois da DNC-01) · Ramo: ajuste-DNC-CAIXA-01 · Pasta: C:\Projetos\_worktrees\DNC-CAIXA-01
Objetivo: uma caixa pequena presa em cada máquina que recebe programas sem fio (Wi-Fi) e por USB, guarda num cartão SD e envia ao comando (MCS, Fanuc, Siemens) pela RS-232, e também recebe programas do comando.
Ler: @docs/tarefas/DNC-01.md · @src/CncStudio.Core/Dnc/ (perfil e preparo de texto, da DNC-01)
Pode mexer: @firmware/dnc-caixa/ (novo, fora da .sln) · @docs/hardware/dnc-caixa/ (esquema, lista de peças, montagem) · @src/CncStudio.Web/ só na fatia A4
Não pode mexer: src/CncStudio.Core (o aparelho reusa o formato de perfil; mudança no Core vira ficha própria), arquivos protegidos, .github/workflows/
Testes autorizados a mudar: nenhum

Começa só depois da DNC-01 testada nas máquinas: o perfil de cada máquina descoberto lá é o mesmo que o aparelho usa.

## Proposta (rascunho)
- **Cérebro:** ESP32-S3 (Wi-Fi + USB nativo, que pode ser "aparelho USB" ou "leitor de pendrive"). Placa pronta tipo DevKitC-1 no protótipo.
- **RS-232:** conversor MAX3232 (ou equivalente) **com isolamento** (ex.: ADM3251E) para não ligar o terra do aparelho ao da máquina. XON/XOFF e RTS/CTS feitos pela própria UART do ESP32.
- **Memória:** cartão microSD (programas e perfis).
- **Conector:** DB25 ou DB9, macho ou fêmea, cabo direto ou cruzado: depende de cada máquina (pergunta ao Igor).
- **Alimentação:** USB 5 V (carregador) no protótipo; 24 V do armário da máquina só com eletricista e conversor isolado.
- **Firmware:** C++ com PlatformIO (ESP-IDF/Arduino), em `firmware/dnc-caixa/`. Perfis no mesmo JSON da DNC-01.

### Ponto técnico que decide o "sem fio"
O Code web roda em `https://`. O navegador bloqueia a página https de falar direto com um aparelho `http://192.168.x.x` da rede local (conteúdo misto; o Chrome tem regras novas de "rede local" ainda a conferir). Por isso o sem fio tem três caminhos:
1. **Página do próprio aparelho** (recomendado no início): o celular ou PC entra na Wi-Fi da caixa (ou a caixa entra na Wi-Fi da oficina), abre `http://dnc-torno.local`, escolhe o arquivo e manda. Não depende do Code web. Simples e funciona no iPhone.
2. **Code web pela nuvem:** o Code manda o programa para a conta e a caixa busca. Mexe em Supabase e conta: só com ordem do Igor, ficha própria.
3. **Code web por Bluetooth (Web Bluetooth):** sem iPhone; a conferir.

### USB (três jeitos; Igor escolhe)
- **a) Caixa vira porta serial USB do PC/Android:** o Code web (DNC-01) manda para a caixa como se fosse o adaptador; a caixa guarda no SD e passa à máquina no ritmo dela. Reusa a DNC-01 inteira.
- **b) Pendrive na caixa:** espeta o pendrive, escolhe o programa no aparelho (precisa tela e botões) e envia.
- **c) Caixa vira pendrive no PC:** arrasta o arquivo para a caixa pelo Explorador do Windows.

## Fatias
**A0 · Decisões do Igor (sem código).** Respostas às perguntas abaixo; escolher sem fio (1, 2 ou 3) e USB (a, b ou c); quantas caixas e para quais máquinas.
**A1 · Protótipo de bancada (sem solda).** Lista de peças, esquema de ligação e foto da montagem em `docs/hardware/dnc-caixa/`. Igor compra e monta.
**A2 · Firmware base.** SD, perfis, envio e recepção RS-232 com XON/XOFF ou RTS/CTS, registro das transmissões. Teste com jumper 2–3 (volta igual) e depois com a máquina.
**A3 · Sem fio.** Caminho escolhido na A0 (no 1: Wi-Fi da caixa ou da oficina, página do aparelho com lista, enviar, receber, apagar).
**A4 · USB.** Jeito escolhido na A0 (no "a": a caixa aparece como porta serial e o Code web a lista na aba Máquina).
**A5 · Caixa e instalação.** Caixa impressa ou comprada, conector da máquina, alimentação, isolamento, roteiro de instalação e de uso em `docs/hardware/dnc-caixa/`.

Pronto quando (o Igor, na oficina):
1. Um programa mandado do celular sem fio chega inteiro no comando.
2. Um programa mandado por USB chega inteiro no comando.
3. Um programa mandado do comando aparece na caixa e pode ser baixado.
4. Desligar e ligar a caixa não perde programas nem perfis.

Fora do escopo: gotejamento, Ethernet do comando, venda do aparelho (produto, certificação e preço são outra conversa).

## O que o Claude não testa
A nuvem compila o firmware (se o PlatformIO baixar os pacotes pela rede liberada; conferir) mas não grava a placa nem liga em máquina. Montagem, gravação e todos os testes da caixa são do Igor, com roteiro passo a passo.

## Como trabalhar (copiar em toda ficha; ficha sem esta seção não sai)
- Testes na execução: compilar só o projeto mexido e rodar só a classe de teste da área (filtro). No portão de cada fatia, a suíte do Core uma única vez mais o teste mestre (8 G-codes). Nunca a suíte inteira para conferir ajuste de uma linha.
- Teste existente só muda se a ficha listar qual e por quê. Sem autorização escrita, parar e perguntar. A Volta lista cada teste alterado.
- Um commit por fatia, com o nome dela no título; uma fatia de cada vez.
- Parar em commit limpo se bater o limite de uso ou algo não fechar; abrir o PR rascunho e dizer na Volta onde parou.
- `dev` não muda sem ordem do Igor: PR rascunho, sem merge, sem tag, sem rodar workflow à mão.
- Ligação elétrica em máquina: só com a máquina desligada e, no 24 V, com eletricista.
- Volta em `docs/tarefas/DNC-CAIXA-01-volta.md`: por fatia, o que foi conferido, o que não deu para conferir, testes alterados, decisões pendentes.
