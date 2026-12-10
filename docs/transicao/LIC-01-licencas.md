# Licenças antes de vender o .exe (enxuto)
Inventário técnico de 01/11; não é parecer jurídico.

**Situação (decisões):** o advogado liberou as licenças; aviso na tela basta; as DLLs podem ficar no `.exe`. Guardar a resposta por escrito.

**A confirmar:** texto do aviso do OpenCASCADE (LGPL 2.1 + exceção); DLLs do OcctNet compiladas do 7.9.3 sem modificação; licença e origem do OcctNet.Wrapper; textos de zlib, libpng, bzip2, brotli, FreeType (FTL, com crédito), Visual C++, MicroCom, Tmds.DBus; avisos no instalador; fonte Inter (OFL). Testar uma peça real em STEP.

**Achado de 01/11:** 33 das 69 DLLs nativas não são carregadas (inclui FFmpeg e FreeImage); remover elimina os pontos mais incômodos.
