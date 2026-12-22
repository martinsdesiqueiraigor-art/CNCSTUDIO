// Trabalhos da porta serial (enviar, receber, testar cabo), numa tarefa própria.
// A tela só pede e lê o estado; nunca mexe na porta.
#pragma once

#include <string>
#include <vector>

#include "dnc_profile.h"
#include "dnc_text.h"

namespace jobs {

// Fios da RS-232 no conector de 40 pinos da placa (módulo MAX3232).
constexpr int kTxGpio = 21;
constexpr int kRxGpio = 22;

enum class Kind { None, Analyze, Send, Receive, Test };
enum class Phase { Idle, Running, Finished };

struct Status {
    Kind kind = Kind::None;
    Phase phase = Phase::Idle;
    std::string file;              // programa (enviar) ou arquivo gravado (receber)
    int lines_sent = 0, line_count = 0;
    bool paused = false, long_pause = false;
    int paused_seconds = 0;
    long bytes = 0;                // recebidos
    bool ok = false;               // resultado
    std::string message;           // resultado ou erro, para a tela
    std::vector<dnc::Problem> problems;  // da análise
};

void start();
Status status();
void clear();  // volta a Idle depois de mostrar o resultado

// Perfil escolhido (guardado na memória da placa).
bool has_profile();
dnc::Profile profile();
// Lê casillas-dnc.json da raiz do pendrive: perfis e aviso. Sem arquivo = lista vazia sem aviso.
// Com aviso (arquivo corrompido ou de versão mais nova) a tela não grava por cima.
dnc::ParseResult read_profiles_from_disk();
// Grava a lista em casillas-dnc.json (arquivo novo e troca). Devolve o erro, ou vazio.
std::string save_profiles_to_disk(const dnc::ProfileList& list);
// Perfil desta máquina: fica guardado na memória da placa (vale sem o pendrive).
void choose_profile(const dnc::Profile& p);

void analyze(const std::string& path);   // primeira passada: linhas e problemas
void send(const std::string& path);      // só depois de analyze sem problemas
void receive(const std::string& folder); // grava RECEBIDO_NNN.NC na pasta
void test_cable();
void stop();

}  // namespace jobs
