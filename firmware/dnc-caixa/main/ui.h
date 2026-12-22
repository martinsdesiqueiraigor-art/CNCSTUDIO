#pragma once

namespace ui {
// Monta a tela inicial e o relógio que mostra o andamento. Chamar com a trava da tela (bsp_display_lock).
void start();
}

#ifdef DNC_PREVIEW
namespace ui {
// Só para gerar as fotos das telas no PC (não entra no firmware).
void preview(int screen, int mode);
}
#endif
