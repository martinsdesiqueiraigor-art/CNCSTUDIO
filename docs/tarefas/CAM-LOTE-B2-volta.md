## CAM-LOTE-B2: relatório
Segunda parte do lote B do [plano mestre](https://github.com/martinsdesiqueiraigor-art/CNCSTUDIO/blob/dev/docs/PLANO-MESTRE.md). Sem ficha: o Igor aprovou o desenho e deu a ordem na conversa, em 29/12/2026. Base: `dev` em 385c91c.

**Depende do Igor:** 4 testes antigos reprovam até ele autorizar a troca (ver "Testes antigos que reprovam").

**Feito:**
1. **Centro do giro por trabalho.** Medido a partir do zero do programa (peça pronta), e a tela diz isso. O perfil da máquina só sugere. Sem centro confirmado, as operações com giro não geram; Salvar continua livre. Zero confirmado é um valor válido. Digitar não confirma: só o botão.
2. **Trocar o zero** refaz a conta do centro e pede confirmar de novo.
3. **Zero no centro do giro.** Y0 e Z0 na linha de giro, X0 na ponta esquerda da peça pronta (padrão) ou na direita. O lado da placa é escolhido; sem escolha, a tela diz "não informado". Com bruto redondo no mesmo eixo, a linha é o eixo do bruto. Com outro bruto, o usuário digita onde ela passa e confirma.
4. **Quina mais distante,** calculada pelo bruto. Só na tela: o G-code e o limite do Z não mudam.
5. **Desconto do sobremetal,** com a medida de cada lado: "Para zerar pelo bruto: a face esquerda do bruto fica em X-2...". Sem peça, bruto ou zero: "não calculado".
6. **Trabalho antigo** gera como antes, com o centro do perfil, e o rodapé fica amarelo: "Pode gerar, centro não conferido".
7. **Tela.** Cartão "Lado 1" ao lado do 3D, vista pela ponta (diz qual ponta), linha de giro e seta no 3D. A seta segue o sentido do perfil, normal ou invertido.
8. **Arquivo do trabalho:** versão 11 quando há centro guardado, zero no centro do giro ou trabalho novo com giro. Os outros saem na mesma versão de antes.
9. **Cabeçalho do programa:** a linha do 4º eixo termina em `CONFIRMADO` quando o centro foi confirmado. Com isso o Code não acusa diferença de centro para o perfil. O sentido do giro continua conferido.

**Diferenças para o desenho aprovado:**
- O trabalho antigo com o centro do perfil diferente de 0 (caso da F1, Z-25) também gera como "não conferido", não só o que tinha tudo em 0.
- Se o perfil tem o centro todo em 0, a tela não sugere nada: pode ser só um perfil não preenchido.

**Testes:**
- Novos: `LoteB2CentroTests` (20 casos no Core) e `LoteB2ViewTests` (3 na janela real do Windows). Passam todos.
- Suíte do Core inteira, uma vez, em 3 partes: 3.858 aprovados, 4 reprovados (abaixo), 2 ignorados (já eram). Os 8 G-codes de referência e a F1 não mudaram.
- Testes de tela antigos: 10 aprovados e 4 reprovados. Os mesmos 4 reprovam na base sem o B2. Rodados de novo, 2 passaram no B2 (`CamTyping02Tests` e `CamGeom01Tests`, instáveis) e 2 seguem reprovando nas duas (`AssistEstrategia01ViewTests`).

**Testes antigos que reprovam, à espera de autorização:** usam a versão 11 como exemplo de "arquivo mais novo", e a 11 passou a existir. A troca é de 11 para 12, a mesma feita nas versões anteriores:
- `CamJobTests.Versao_mais_nova_ou_dado_estranho_sao_recusados`
- `CamJobProgramTests.Leitor_ate_v2_exige_os_dois_campos_e_v3_aceita_sem_eles`
- `CamJobZeroTests.Leitor_recusa_versao_maior_e_abre_v3_com_e_sem_zero`
- `CamJobStockShapeTests.Leitor_recusa_versao_maior_que_a_atual`

**Limitações e pendências:**
- Nada rodou em máquina.
- Placa, castanhas, contraponto e dispositivo: não conferidos.
- O 3+2 ficou fora: segue com o centro do perfil e o zero na origem do desenho.
- Bruto em STEP: a quina e o desconto são medidos pela caixa do STEP, e a tela avisa.
- Vários lados (G54, G55) ficam para a próxima etapa.
- Não testado no `.exe`: o caminho do CAM até o Code. As fotos são da tela do CAM na janela real, em 1280×720.

🤖 Generated with [Claude Code](https://claude.com/claude-code)
