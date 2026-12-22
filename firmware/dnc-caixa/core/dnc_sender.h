// Ritmo do envio: o mesmo de src/CncStudio.Core/Dnc/DncSendPacer.cs, lendo o arquivo aos pedaços.
// Blocos do tamanho do perfil, no máximo um bloco na fila da porta (para parar logo depois do XOFF),
// XON/XOFF pelos bytes que a máquina manda (DC1 retoma, DC3 pausa) e RTS/CTS pelo sinal.
// O tempo vem de fora (segundos), para o teste rodar sem relógio.
#pragma once

#include <cstddef>
#include <cstdint>
#include <deque>
#include <functional>
#include <string>
#include <string_view>

#include "dnc_text.h"

namespace dnc {

enum class Action {
    Write,    // escrever data na porta
    Wait,     // esperar wait_seconds (a linha ainda transmite o bloco anterior)
    Paused,   // a máquina pediu pausa: esperar um pouco e perguntar de novo
    Done,     // tudo entregue: esperar wait_seconds a linha terminar
    Stopped,  // Parar pedido
    Failed,   // erro ao ler o arquivo
};

struct Step {
    Step(Action a) : action(a) {}  // NOLINT: conversão de Action é de propósito
    Action action;
    std::string_view data;  // só em Write; vale até a próxima chamada
    double wait_seconds = 0;
    bool long_pause = false;  // em pausa há mais que o "aviso de pausa" do perfil
    double paused_seconds = 0;
};

constexpr uint8_t kXon = 0x11;
constexpr uint8_t kXoff = 0x13;

// Segundos que um byte leva na linha (start + dados + paridade + stop).
double byte_seconds(const Profile& profile);

class Sender {
public:
    // read: copia até size bytes do arquivo para buf; devolve quantos (0 = fim, < 0 = erro).
    using ReadFn = std::function<long(char* buf, size_t size)>;

    // Só criar depois de Emitter::check sem problemas (perfil completo).
    Sender(const Profile& profile, const Emitter& emitter, int line_count, ReadFn read);

    Step next(double now);
    void received(const uint8_t* data, size_t size);  // bytes da máquina durante o envio
    void clear_to_send(bool on) { clear_to_send_ = on; }
    void stop() { stop_ = true; }

    bool holding() const;
    uint64_t sent() const { return sent_; }
    int lines_sent() const { return lines_sent_; }
    int line_count() const { return line_count_; }

private:
    void fill();
    const Emitter& emitter_;
    ReadFn read_;
    LineSplitter split_;
    std::string buffer_;        // bytes prontos ainda não escritos
    size_t consumed_ = 0;       // bytes do início do buffer já escritos
    std::deque<uint64_t> line_ends_;  // posição (total) do fim de cada linha ainda não contada
    uint64_t produced_ = 0, sent_ = 0;
    int lines_sent_ = 0, line_count_;
    bool started_ = false, eof_ = false, failed_ = false;
    size_t block_;
    double byte_seconds_;
    Flow flow_;
    double pause_warning_;
    double line_busy_until_ = -1e300;
    double paused_since_ = -1;
    bool xoff_ = false, clear_to_send_ = true, stop_ = false;
};

}  // namespace dnc
