// Pendrive na USB da placa: monta em /usb, lista pastas e programas, cria pastas, dá nome ao que chega.
#pragma once

#include <string>
#include <vector>

namespace disk {

constexpr const char* kRoot = "/usb";

struct Entry {
    std::string name;
    bool folder;
};

void start();          // liga a USB (host) e o driver de pendrive
bool mounted();
// Pastas primeiro, depois programas (.nc .txt .mpf .spf e sem extensão), em ordem alfabética.
std::vector<Entry> list(const std::string& dir);
// Cria a pasta; devolve mensagem de erro (vazia = criou).
std::string make_folder(const std::string& dir, const std::string& name);
// Próximo RECEBIDO_NNN.NC livre na pasta (nunca por cima de outro).
std::string next_received_path(const std::string& dir);
// Acrescenta uma linha ao registro das transmissões (casillas-dnc-registro.txt na raiz).
void log_line(const std::string& line);
// Organizar (pedido do Igor, 22/12). Devolvem mensagem de erro (vazia = feito).
std::string rename_entry(const std::string& dir, const std::string& old_name, const std::string& new_name);
std::string move_entry(const std::string& from_dir, const std::string& name, const std::string& to_dir);
// Apaga arquivo; pasta só se estiver vazia.
std::string remove_entry(const std::string& dir, const std::string& name, bool folder);
// Nome válido para pasta no pendrive (FAT): devolve o problema ou vazio.
std::string folder_name_problem(const std::string& name);

}  // namespace disk
