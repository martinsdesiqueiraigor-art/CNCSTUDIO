# Novidades do Casillas Code para Windows

Uma seção `## <versão>` por versão (a mesma do `CasillasVersion` no `Directory.Build.props`), escrita no PR `dev → main`.
O CI (job `release`, DIST-01) copia a seção da versão atual para a Release do GitHub, e a página casillas.com.br/baixar/ mostra.
Linhas curtas, para o cliente, em português, sem preço.

## 1.3.0
- Conta Casillas e teste de 30 dias, a mesma conta da versão web.
- Versão no rodapé, janela "Sobre" e aviso de erro com relatório para enviar ao suporte.
- Simulação da fresa com 4º eixo muito mais rápida, também ao voltar a barra.
- Visual novo, com o Setup de Usinagem ao lado do programa e envio para a máquina pela porta serial.
- CAM: ferramentas sempre do armário, com a posição no magazine escolhida em cada peça.
- CAM: Validar também na fresa, com aviso quando o porta-ferramenta encosta no material.
- CAM: folha de setup para imprimir, e entrada e saída ajustáveis no torno.
- Assist: plano sugerido a partir de peça STEP e, agora, também para torno. Confere a morsa e orça pelo programa do CAM.
- Macro: os geradores também escrevem em Siemens.
