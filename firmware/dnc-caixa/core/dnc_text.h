// Preparo do programa para a porta e limpeza do que volta da máquina.
// Mesmas regras de src/CncStudio.Core/Dnc/DncText.cs, mas em fluxo: o aparelho lê o arquivo do pendrive
// aos pedaços e nunca guarda o programa inteiro na memória (gotejamento).
#pragma once

#include <cstddef>
#include <cstdint>
#include <functional>
#include <string>
#include <string_view>
#include <vector>

#include "dnc_profile.h"

namespace dnc {

// Problema que trava o envio (linha 1 = primeira linha do programa; 0 = o programa todo).
struct Problem {
    int line;
    std::string message;
};

// Separa linhas como o Code: \r\n, \r e \n contam como fim de linha; o fim de linha final não cria linha vazia.
class LineSplitter {
public:
    using OnLine = std::function<void(std::string_view)>;
    void feed(const char* data, size_t size, const OnLine& on_line);
    void finish(const OnLine& on_line);
    int lines() const { return lines_; }

private:
    std::string current_;
    bool pending_cr_ = false;
    int lines_ = 0;
};

// Primeira passada pelo arquivo: conta linhas, acha caracteres que a máquina não lê e guarda o que o cabeçalho precisa.
class Scanner {
public:
    void line(std::string_view line);
    int line_count() const { return count_; }
    int first_content() const { return first_; }      // índice (0..) ou -1
    int last_content() const { return last_; }
    const std::string& first_text() const { return first_text_; }  // sem espaços nas pontas
    const std::string& last_text() const { return last_text_; }
    const std::vector<Problem>& line_problems() const { return problems_; }

private:
    int count_ = 0, first_ = -1, last_ = -1;
    std::string first_text_, last_text_;
    std::vector<Problem> problems_;
};

// Bytes de cada parte do envio, já com o fim de linha do perfil.
class Emitter {
public:
    // Confere o perfil e o programa (depois da primeira passada). Sem problemas = pode enviar.
    static std::vector<Problem> check(const Profile& profile, const std::string& file_name, const Scanner& scan, Emitter* out);

    std::string start() const;                 // nulos antes + cabeçalho/% que faltam
    std::string line(std::string_view l) const;  // a linha como está + fim de linha
    std::string end() const;                   // % que falta + nulos depois

private:
    std::string eol_;
    std::vector<std::string> head_, tail_;
    int leader_ = 0, trailer_ = 0;
};

// Tudo na memória (para testes e programas pequenos), igual ao DncText.Prepare do Code.
struct Prepared {
    std::string bytes;
    std::vector<int> line_ends;  // posição logo depois do fim de cada linha do programa original
    std::vector<Problem> problems;
    bool can_send() const { return problems.empty(); }
};
Prepared prepare(std::string_view text, const std::string& file_name, const Profile& profile);

// "%_N_NOME_MPF" a partir do nome do arquivo (.spf = subprograma); vazio e erro se o nome não serve.
std::string siemens_header(const std::string& file_name, std::string* error);

// Limpa o que veio da máquina em fluxo (duas passadas: a primeira só procura a linha que começa com %).
class StartFinder {
public:
    explicit StartFinder(const Profile& profile) : seven_(profile.data_bits == 7) {}
    void feed(const uint8_t* data, size_t size);
    void finish();  // a última linha sem fim de linha também conta
    bool found() const { return found_; }

private:
    void on_line(std::string_view line);
    bool seven_;
    bool found_ = false;
    LineSplitter split_;
    std::string filtered_;
};

class Cleaner {
public:
    using OnText = std::function<void(std::string_view)>;
    // has_start: a primeira passada achou linha que começa com % (só conta com Início e fim = %).
    Cleaner(const Profile& profile, bool has_start, OnText out);
    void feed(const uint8_t* data, size_t size);
    void finish();

private:
    void on_line(std::string_view line);
    bool seven_;
    enum State { WaitStart, Body, Done } state_;
    bool started_ = false;  // já saiu a primeira linha com conteúdo
    int blank_ = 0;         // linhas em branco guardadas (saem só se vier conteúdo depois)
    bool marker_mode_ = false;  // guarda só do primeiro % até o % que fecha
    bool first_of_marker_ = true;
    LineSplitter split_;
    std::string filtered_;
    OnText out_;
};

// Igual ao DncText.Extract (para testes).
std::string extract(const uint8_t* data, size_t size, const Profile& profile);

// Recepção com marcador: true quando já chegou o % que fecha o programa (igual ao DncText.ReceiveComplete).
class ReceiveWatcher {
public:
    explicit ReceiveWatcher(const Profile& profile) : enabled_(profile.receive_end == ReceiveEnd::Marker) {}
    bool feed(const uint8_t* data, size_t size);
    bool complete() const { return complete_; }

private:
    bool enabled_;
    bool complete_ = false;
    bool line_start_ = true;
    int percent_lines_ = 0;
};

bool is_blank(std::string_view s);
std::string_view trim(std::string_view s);

}  // namespace dnc
