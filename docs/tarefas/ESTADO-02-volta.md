# ESTADO-02: Volta (atualização da documentação do repositório)

PR só de documento, autorizado pelo Igor em 02/12. Base: `dev` em `c753ddb`. Ramo `doc-ESTADO-02`, um commit. Nenhum código, teste, workflow ou arquivo protegido foi tocado.

## O que mudou
- `docs/ESTADO.md`: data e base (02/12, `dev` em `c753ddb`; `main` em `30fd860`, 1.2.0); torno com ferramenta de torno, compensação do raio da ponta e contornos com trechos e limites (FERR-01, TNR-01, PERFIL-01); arquivo da fresa até a versão 10 e chaves novas do torno; limites atualizados (bruto atualizado, resto e peça × bruto agora existem no `dev`, indicativos; limites do simulador do torno); seção "Próximo" com a trilha do torno; ponteiros para as peças-teste F1 e T1.
- `CLAUDE.md`: seção "Como trabalhar" com as regras de fluxo combinadas (testes com filtro, suíte uma vez no portão, teste mestre, teste existente só muda com autorização, um commit por fatia, parar em commit limpo, peças-teste, Volta).
- `docs/tarefas/_MODELO.md`: seção "Como trabalhar" para copiar em toda ficha.
- `AGENTS.md`: tarefas de CAM e de torno podem mexer no Core; lista do que nunca fazer (merge, push em `main`/`dev`, tag, workflow) com aviso de que a guarda não vale para agentes externos; arquivos protegidos de web citados.

## Conferir
- O texto do `ESTADO.md` sobre as versões 8 a 10 do `.casillas-job` da fresa é genérico (limite 3D, rampa do contorno, borda mista): o número da versão foi conferido no código (`CamJob.CurrentVersion = 10`), o mapa versão × recurso não.
- O `README.md` não mudou: o texto geral continua certo e ele aponta para o `ESTADO.md`.

Sem merge, sem tag e sem workflow à mão.
