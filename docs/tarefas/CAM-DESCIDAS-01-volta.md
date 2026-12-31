<!-- claude-projects-attribution: {"github_login":"martinsdesiqueiraigor-art"} -->
_Requested by **Igor** · [project thread](https://claude.ai/code/project/chan_015zcza3P5EPPu55GwH1uoyo?thread=cmsg_015zcza3P5EPPu55GwH1uoyoTABxttLjCX5VH6Dc9FK7Vs)_

## CAM-DESCIDAS-01: relatório
Fecha o grupo "descidas e brocas": a rotação da broca no Assist e os achados A6, C4 e A12 da auditoria (`docs/auditoria-engenharia-casillas/CAM/11-diagnostico-tecnico.md`). Base: `dev` em a01a34a.

**Feito:**
- **Pré-furo no CAM (A6).** O bolsão com entrada "Pré-furo" só gera se o furo tiver o Ø da fresa ou mais, aberto até o fundo. A ponta cônica da broca não conta. Se não serve, é recusado, com o motivo e a altura que a ponta precisa alcançar.
  - Sem nenhum furo dentro do bolsão, também é recusado (Igor, 27/12). Antes avisava e descia reto. O mesmo vale quando a fresa não consegue ir do furo ao primeiro passe.
  - O adaptativo entra em hélice, com aviso, se a operação tiver Ø e passo de hélice; sem eles, é recusado.
  - Bolsão com ilha: o furo vale para o primeiro anel. Os outros desciam reto no material cheio; agora descem em rampa.
  - Furação que vem depois do bolsão não conta mais como pré-furo. Contava com borda aberta, "começar no material" ou resto.
- **Mesma ferramenta em seguida (A12).** Se a próxima operação trabalha mais alto, sobe reto antes de andar ou girar. Se trabalha mais baixo, anda no alto e depois desce. Fanuc e Siemens.
- **Broca no Assist.** Sem rotação ou avanço no cadastro da broca e sem o dado de broca no material, a broca não entra no plano e o Assist diz o que falta. Vale também para a broca de centro. No furo grande, sem broca pronta, o plano usa só a fresa, e avisa.
- **Furo cego grande no Assist (C4).** A fresa entra em hélice, porque a ponta da broca deixa um cone no fundo. Na revisão, se as profundidades digitadas deixarem material, a entrada também passa para hélice, com nota.

**Testes:**
- Suíte do Core, em 4 partes ao mesmo tempo, com a versão final: 3673 aprovados, nenhum reprovado e 2 ignorados que já eram.
- Teste mestre verde, com um programa trocado (abaixo). App e Web compilam.
- Novos: `CamDescidas01Tests` (17 casos).
- **Testes antigos alterados, com autorização do Igor (27/12, no cartão):**
  - `PlanBank`: a broca de exemplo ganhou rotação e avanço; há uma versão sem eles.
  - `PlanCabinetTests`: 2 casos esperavam a conta da fresa; agora esperam o furo fora do plano e o pedido do dado.
  - `CamPocketOptionsTests`: o pré-furo era Ø6 para fresa Ø10; agora é Ø10 passante. Sem furo, esperava o aviso; agora espera a recusa.
  - `CamCriticos02EntradaTests`, `CamJobOriginTests` e `AssistEstrategia01Tests`: só dados de corte nas brocas de exemplo.
- **Referências trocadas:**
  - `fresa-texto-cilindro.nc`: era o defeito. Saía `X27 Y23 Z50` partindo de Z-2, em diagonal; agora sai `G0 Z50` e depois `X27 Y23`.
  - `F1`, `F1-lateral` e `F1-unico` (`.casillas-job`): só o ângulo da ponta da broca, que passou a ser guardado. Os `.nc` da F1 não mudaram.

**Limitações e pendências:**
- Não testado: `.exe` do Windows, tela e máquina real.
- Bolsão cego quase sempre recusa o pré-furo, porque a ponta teria de passar do fundo. O caminho é a hélice.
- Trabalho salvo antes sem o ângulo da ponta pede esse dado ao gerar.
- Os materiais que vêm de fábrica não têm dado de broca. Quem não preencher verá os furos fora do plano, com o pedido.

**Como validar no `.exe`:**
1. Assist, alumínio sem dado de broca e broca Ø22 sem rotação: o Assist pede o dado. Com 30 m/min e 0,13 mm/volta no material, a Ø22 sai com 434 rpm.
2. Furação Ø3 até Z-1 e bolsão com fresa Ø10 até Z-10, entrada Pré-furo: recusa e explica. Com Ø10 "Ponta passa" até Z-10, gera.
3. O mesmo bolsão, sem a Furação ou com ela desligada: recusa e manda criar o furo antes ou escolher hélice ou rampa.
4. Assist, furo cego Ø24 com broca Ø22 e fresa Ø16: a fresa desce em hélice.
5. Dois contornos com a mesma ferramenta, Z seguro 5 e depois 40: o segundo começa com `G0 Z40.` sozinho.

🤖 Generated with [Claude Code](https://claude.com/claude-code)

https://claude.ai/code/session_01B7m9Dv8MdbvmrB8pw3TkDZ
