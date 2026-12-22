// Perfil da porta de uma máquina: o mesmo de src/CncStudio.Core/Dnc/DncProfile.cs.
// Nada suposto: campo vazio fica vazio e trava o envio até o perfil estar completo.
#pragma once

#include <optional>
#include <string>
#include <vector>

namespace dnc {

enum class Parity { None, Even, Odd };
enum class Flow { None, XonXoff, RtsCts };
enum class LineEnd { Lf, CrLf, Cr };
enum class Marker { None, Percent };
enum class ReceiveEnd { Marker, Silence };

struct Profile {
    std::string name;
    std::optional<int> baud_rate;
    std::optional<int> data_bits;
    std::optional<Parity> parity;
    std::optional<int> stop_bits;
    std::optional<Flow> flow;
    std::optional<LineEnd> line_end;
    std::optional<int> leader_nulls;
    std::optional<int> trailer_nulls;
    std::optional<Marker> marker;
    std::optional<bool> siemens_header;
    std::optional<int> block_size;
    std::optional<int> pause_warning_seconds;
    std::optional<ReceiveEnd> receive_end;
    std::optional<int> silence_seconds;

    // Campos que faltam (ou estão fora do aceito) para enviar. Vazio = pode enviar.
    std::vector<std::string> missing_for_send() const;
    // Campos que faltam para receber. Vazio = pode receber.
    std::vector<std::string> missing_for_receive() const;

private:
    void check_port(std::vector<std::string>& missing) const;
};

// Velocidades aceitas (as mesmas do Code).
extern const int kBaudRates[11];

struct ProfileList {
    int version = 1;
    std::vector<Profile> profiles;
};

struct ParseResult {
    ProfileList list;
    std::string warning;  // vazio = sem aviso
};

// Lê o JSON de DncProfileJson (Code). Texto inválido ou de versão mais nova = lista vazia e aviso.
ParseResult parse_profiles(const std::string& json);

}  // namespace dnc
