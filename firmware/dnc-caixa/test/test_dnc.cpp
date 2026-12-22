// Testes do núcleo do firmware no PC (g++), com os mesmos casos de
// tests/CncStudio.Core.Tests/Dnc/DncTests.cs e DeskDnc01Tests.cs: mesmas entradas, mesmos bytes de saída.
// Rodar: cmake -S firmware/dnc-caixa/test -B /tmp/dnc-test && cmake --build /tmp/dnc-test && /tmp/dnc-test/dnc_tests
#include <cstdio>
#include <cstring>
#include <algorithm>
#include <functional>
#include <memory>
#include <string>
#include <vector>

#include "dnc_profile.h"
#include "dnc_sender.h"
#include "dnc_text.h"

#include "mcs_real.inc"

using namespace dnc;

static int g_fail = 0, g_checks = 0;
static const char* g_test = "";
#define CHECK(cond)                                                                    \
    do {                                                                               \
        g_checks++;                                                                    \
        if (!(cond)) { g_fail++; std::printf("FALHOU %s:%d [%s] %s\n", __FILE__, __LINE__, g_test, #cond); } \
    } while (0)
#define CHECK_EQ(a, b)                                                                 \
    do {                                                                               \
        g_checks++;                                                                    \
        if (!((a) == (b))) { g_fail++; std::printf("FALHOU %s:%d [%s] %s == %s\n", __FILE__, __LINE__, g_test, #a, #b); } \
    } while (0)

static std::vector<std::pair<const char*, std::function<void()>>>& tests() {
    static std::vector<std::pair<const char*, std::function<void()>>> t;
    return t;
}
struct Reg {
    Reg(const char* n, std::function<void()> f) { tests().emplace_back(n, std::move(f)); }
};
#define TEST(name) static void name(); static Reg reg_##name(#name, name); static void name()

static bool contains(const std::vector<std::string>& v, const std::string& s) {
    for (auto& x : v) if (x == s) return true;
    return false;
}
static bool has(const std::string& text, const std::string& part) { return text.find(part) != std::string::npos; }
static std::string nulls(int n) { return std::string(size_t(n), '\0'); }
static std::string replace_all(std::string s, const std::string& a, const std::string& b) {
    for (size_t p = 0; (p = s.find(a, p)) != std::string::npos; p += b.size()) s.replace(p, a.size(), b);
    return s;
}

static Profile Fanuc() {
    Profile p;
    p.name = "Torno Fanuc"; p.baud_rate = 9600; p.data_bits = 7; p.parity = Parity::Even; p.stop_bits = 2;
    p.flow = Flow::XonXoff; p.line_end = LineEnd::Lf; p.leader_nulls = 10; p.trailer_nulls = 5;
    p.marker = Marker::Percent; p.siemens_header = false; p.block_size = 32; p.pause_warning_seconds = 30;
    p.receive_end = ReceiveEnd::Marker;
    return p;
}
static Profile Siemens() {
    Profile p;
    p.name = "Fresa Siemens"; p.baud_rate = 19200; p.data_bits = 8; p.parity = Parity::None; p.stop_bits = 1;
    p.flow = Flow::XonXoff; p.line_end = LineEnd::Lf; p.leader_nulls = 0; p.trailer_nulls = 0;
    p.marker = Marker::None; p.siemens_header = true; p.block_size = 64; p.pause_warning_seconds = 30;
    p.receive_end = ReceiveEnd::Silence; p.silence_seconds = 5;
    return p;
}
static Profile Mcs() {
    Profile p;
    p.name = "Torno MCS"; p.baud_rate = 9600; p.data_bits = 8; p.parity = Parity::None; p.stop_bits = 1;
    p.flow = Flow::XonXoff; p.line_end = LineEnd::CrLf; p.leader_nulls = 0; p.trailer_nulls = 0;
    p.marker = Marker::None; p.siemens_header = false; p.block_size = 32; p.pause_warning_seconds = 30;
    p.receive_end = ReceiveEnd::Silence; p.silence_seconds = 5;
    return p;
}

static std::string extract_s(const std::string& s, const Profile& p) {
    return extract(reinterpret_cast<const uint8_t*>(s.data()), s.size(), p);
}
static bool receive_complete(const std::string& s, const Profile& p) {
    ReceiveWatcher w(p);
    return w.feed(reinterpret_cast<const uint8_t*>(s.data()), s.size());
}

// ---------- DncTests.cs ----------
TEST(PerfilNovoVemVazioETravaEnvioERecepcao) {
    Profile p;
    CHECK(contains(p.missing_for_send(), "Velocidade (baud)"));
    CHECK(contains(p.missing_for_send(), "Controle de fluxo"));
    CHECK(contains(p.missing_for_receive(), "Fim da recepção"));
    Prepared r = prepare("G0 X0\n", "a.nc", p);
    CHECK(!r.can_send());
    CHECK(r.bytes.empty());
    for (auto& x : r.problems) CHECK(x.message.rfind("Perfil incompleto", 0) == 0);
}

TEST(PerfisCompletosPassam) {
    CHECK(Fanuc().missing_for_send().empty());
    CHECK(Fanuc().missing_for_receive().empty());
    CHECK(Siemens().missing_for_receive().empty());
    CHECK(Mcs().missing_for_send().empty());
}

TEST(VelocidadeForaDaListaTrava) {
    Profile p = Fanuc();
    p.baud_rate = 9601;
    CHECK(contains(p.missing_for_send(), "Velocidade (baud)"));
}

TEST(ReceberPeloPorcentoExigeMarcadorPorcento) {
    Profile p = Mcs();
    p.receive_end = ReceiveEnd::Marker;
    CHECK_EQ(p.missing_for_receive().size(), 1u);
}

TEST(FanucGanhaPorcentoENulosSemMudarAsLinhas) {
    Prepared r = prepare("O1001\nG0 X10.\nM30", "o1001.nc", Fanuc());
    CHECK(r.can_send());
    CHECK_EQ(r.bytes, nulls(10) + "%\nO1001\nG0 X10.\nM30\n%\n" + nulls(5));
    CHECK_EQ(r.line_ends.size(), 3u);
    CHECK_EQ(r.line_ends[0], int(10 + std::strlen("%\nO1001\n")));
}

TEST(PorcentoQueOProgramaJaTemNaoSeRepete) {
    Prepared r = prepare("%\nO1001\nM30\n%\n", "o.nc", Fanuc());
    CHECK_EQ(r.bytes, nulls(10) + "%\nO1001\nM30\n%\n" + nulls(5));
}

TEST(SiemensGanhaCabecalhoComONomeDoArquivo) {
    Prepared r = prepare("G0 X0\nM30\n", "eixo_01.mpf", Siemens());
    CHECK_EQ(r.bytes, std::string("%_N_EIXO_01_MPF\n;$PATH=/_N_MPF_DIR\nG0 X0\nM30\n"));
}

TEST(SiemensSubprogramaVaiComoSpf) {
    Prepared r = prepare("G0 X0\nM17\n", "furo.spf", Siemens());
    CHECK(r.bytes.rfind("%_N_FURO_SPF\n;$PATH=/_N_SPF_DIR\n", 0) == 0);
}

TEST(SiemensComCabecalhoProprioNaoGanhaOutro) {
    Prepared r = prepare("%_N_PECA_MPF\nG0 X0\nM30\n", "outro.mpf", Siemens());
    CHECK_EQ(r.bytes, std::string("%_N_PECA_MPF\nG0 X0\nM30\n"));
}

TEST(SiemensNomeInvalidoTrava) {
    for (const char* file : {"peça 1.mpf", "a.mpf"}) {
        Prepared r = prepare("G0 X0\n", file, Siemens());
        CHECK(!r.can_send());
        bool found = false;
        for (auto& p : r.problems) found |= has(p.message, "Siemens");
        CHECK(found);
    }
}

TEST(SiemensComPorcentoSozinhoNoInicioTrava) {
    Prepared r = prepare("%\nO1\nM30\n%\n", "peca.mpf", Siemens());
    CHECK(!r.can_send());
    CHECK_EQ(r.problems[0].line, 1);
}

TEST(AcentoTravaEMostraALinha) {
    Prepared r = prepare("O1\n(PEÇA)\nM30\n", "o.nc", Fanuc());
    CHECK(!r.can_send());
    CHECK_EQ(r.problems.size(), 1u);
    CHECK_EQ(r.problems[0].line, 2);
    CHECK(has(r.problems[0].message, "Ç"));
}

TEST(TabTrava) {
    Prepared r = prepare("G0\tX0\n", "o.nc", Fanuc());
    CHECK_EQ(r.problems.size(), 1u);
    CHECK(has(r.problems[0].message, "TAB"));
}

TEST(ProgramaVazioTrava) {
    CHECK(!prepare("\n\n", "o.nc", Fanuc()).can_send());
}

TEST(McsRealTravaSoNaLinhaComAcento) {
    std::string program = kMcsReal;
    int accented = 0, n = 1;
    for (size_t a = 0; a <= program.size();) {
        size_t z = program.find('\n', a);
        if (z == std::string::npos) z = program.size();
        if (program.substr(a, z - a).find("FURAÇÃO") != std::string::npos) accented = n;
        n++;
        a = z + 1;
    }
    Prepared r = prepare(program, "MCS-REAL.nc", Mcs());
    CHECK_EQ(r.problems.size(), 1u);
    CHECK_EQ(r.problems[0].line, accented);
    CHECK(has(r.problems[0].message, "Ç Ã"));
}

TEST(McsSemAcentoSaiLinhaPorLinhaComCrLfEVoltaIgual) {
    std::string program = replace_all(kMcsReal, "FURAÇÃO", "FURACAO");
    while (!program.empty() && program.back() == '\n') program.pop_back();
    program += "\n";
    Prepared r = prepare(program, "MCS-REAL.nc", Mcs());
    CHECK(r.can_send());
    CHECK_EQ(r.bytes, replace_all(program, "\n", "\r\n"));
    CHECK_EQ(int(r.bytes.size()), r.line_ends.back());
    CHECK_EQ(extract_s(r.bytes, Mcs()), program);
}

TEST(FanucIdaEVoltaDevolveOMesmoPrograma) {
    const std::string program = "%\nO1001 (EIXO)\nG0 X52. Z2.\nM30\n%\n";
    Prepared r = prepare(program, "o.nc", Fanuc());
    CHECK_EQ(extract_s(r.bytes, Fanuc()), program);
}

TEST(RecebidoPerdeLeaderControlesEOQueVemDepoisDoPorcento) {
    std::string raw = std::string("\0\0\x12", 3) + "\r\n%\r\nO0001\r\nG0 X1.\r\n%\r\nlixo" + "\x14\x7F";
    CHECK_EQ(extract_s(raw, Fanuc()), std::string("%\nO0001\nG0 X1.\n%\n"));
}

TEST(SeteBitsTiraOBitDeParidade) {
    std::string raw = {char('%' | 0x80), '\n', char('G' | 0x80), '0', '\n', '%', '\n'};
    CHECK_EQ(extract_s(raw, Fanuc()), std::string("%\nG0\n%\n"));
}

TEST(RecepcaoComPorcentoTerminaNoSegundoPorcento) {
    Profile p = Fanuc();
    CHECK(!receive_complete(std::string("\0\0%\nO1\nG0 X10%\n", 15), p));
    CHECK(receive_complete(std::string("\0\0%\nO1\nM30\n%", 13), p));
    CHECK(!receive_complete("%\nO1\n%\n", Mcs()));
}

// Texto igual ao que o DncProfileJson.Serialize do Code grava (conferido rodando o Core em 22/12).
TEST(PerfisDoCodeEmJson) {
    const char* json =
        "{\"Version\":1,\"Profiles\":[{\"Name\":\"Torno Fanuc\",\"BaudRate\":9600,\"DataBits\":7,\"Parity\":\"Even\","
        "\"StopBits\":2,\"Flow\":\"XonXoff\",\"LineEnd\":\"Lf\",\"LeaderNulls\":10,\"TrailerNulls\":5,\"Marker\":\"Percent\","
        "\"SiemensHeader\":false,\"BlockSize\":32,\"PauseWarningSeconds\":30,\"ReceiveEnd\":\"Marker\"},{\"Name\":\"Vazio\"}]}";
    ParseResult r = parse_profiles(json);
    CHECK(r.warning.empty());
    CHECK_EQ(r.list.profiles.size(), 2u);
    CHECK(r.list.profiles[0].parity == Parity::Even);
    CHECK(r.list.profiles[0].missing_for_send().empty());
    CHECK(!r.list.profiles[1].baud_rate.has_value());
    CHECK_EQ(r.list.profiles[1].name, std::string("Vazio"));
}

TEST(JsonRuimVoltaVazioComAviso) {
    for (const char* json : {"{quebrado", "{\"Version\":99,\"Profiles\":[]}", "{\"Profiles\":[{\"BaudRate\":\"9600\"}]}", "[]"}) {
        ParseResult r = parse_profiles(json);
        CHECK(r.list.profiles.empty());
        CHECK(!r.warning.empty());
    }
    ParseResult empty = parse_profiles("  ");
    CHECK(empty.warning.empty());
}

TEST(JsonComAcentoEEscape) {
    ParseResult r = parse_profiles("{\"Version\":1,\"Profiles\":[null,{\"Name\":\"Torno \\u00c7\\\"A\\\"\"}]}");
    CHECK(r.warning.empty());
    CHECK_EQ(r.list.profiles.size(), 1u);
    CHECK_EQ(r.list.profiles[0].name, std::string("Torno Ç\"A\""));
}

// ---------- DeskDnc01Tests.cs (ritmo) ----------
static Profile PacerProfile(Flow flow, int block = 8) {
    Profile p;
    p.name = "Teste"; p.baud_rate = 9600; p.data_bits = 8; p.parity = Parity::None; p.stop_bits = 1;
    p.flow = flow; p.line_end = LineEnd::Lf; p.leader_nulls = 0; p.trailer_nulls = 0;
    p.marker = Marker::None; p.siemens_header = false; p.block_size = block; p.pause_warning_seconds = 2;
    return p;
}

static const std::string kProgram = "O0001\nG00 X10. Z2.\nG01 Z-20. F0.2\nM30\n";

// Envio em fluxo: o arquivo é lido em pedaços de read_size bytes (como no pendrive).
struct Rig {
    Profile profile;
    Emitter emitter;
    Scanner scan;
    std::string file;
    size_t pos = 0, read_size;
    std::unique_ptr<Sender> sender;

    Rig(const std::string& text, Profile p, size_t read_size = 7) : profile(std::move(p)), file(text), read_size(read_size) {
        LineSplitter split;
        auto on = [&](std::string_view l) { scan.line(l); };
        split.feed(text.data(), text.size(), on);
        split.finish(on);
        auto problems = Emitter::check(profile, "O0001.nc", scan, &emitter);
        if (!problems.empty()) std::printf("problemas no Rig: %s\n", problems[0].message.c_str());
        sender = std::make_unique<Sender>(profile, emitter, scan.line_count(), [this](char* buf, size_t size) -> long {
            size_t n = std::min({size, this->read_size, file.size() - pos});
            std::memcpy(buf, file.data() + pos, n);
            pos += n;
            return long(n);
        });
    }
};

struct RunResult {
    std::string out;
    double time;
};

static RunResult Run(Sender& s, const std::function<bool(double, const Step&)>& machine = nullptr) {
    RunResult r{"", 0};
    for (int guard = 0; guard < 100000; guard++) {
        Step step = s.next(r.time);
        if (machine && !machine(r.time, step)) return r;
        switch (step.action) {
            case Action::Write: r.out += step.data; break;
            case Action::Wait: r.time += step.wait_seconds; break;
            case Action::Paused: r.time += 0.05; break;
            case Action::Done: r.time += step.wait_seconds; return r;
            case Action::Stopped: case Action::Failed: return r;
        }
    }
    std::printf("envio não terminou\n");
    g_fail++;
    return r;
}

TEST(EnviaTudoEmBlocosNoRitmoDaPorta) {
    Rig rig(kProgram, PacerProfile(Flow::None));
    std::vector<size_t> writes;
    RunResult r = Run(*rig.sender, [&](double, const Step& s) { if (s.action == Action::Write) writes.push_back(s.data.size()); return true; });
    CHECK_EQ(r.out, prepare(kProgram, "O0001.nc", rig.profile).bytes);
    for (size_t i = 0; i + 1 < writes.size(); i++) CHECK_EQ(writes[i], 8u);
    double expected = r.out.size() * 10.0 / 9600;
    CHECK(r.time >= expected - 1e-9 && r.time <= expected + 1e-6);
    CHECK_EQ(rig.sender->lines_sent(), rig.sender->line_count());
}

TEST(XoffPausaEXonRetomaSemPerderByte) {
    Rig rig(kProgram, PacerProfile(Flow::XonXoff));
    Sender& s = *rig.sender;
    int paused = 0;
    bool sent_xoff = false;
    RunResult r = Run(s, [&](double, const Step& st) {
        if (!sent_xoff && s.sent() >= 16) { uint8_t b[] = {0x41, kXoff}; s.received(b, 2); sent_xoff = true; }
        if (st.action == Action::Paused && ++paused == 10) { uint8_t b[] = {kXon}; s.received(b, 1); }
        return true;
    });
    CHECK(sent_xoff);
    CHECK_EQ(paused, 10);
    CHECK_EQ(r.out, prepare(kProgram, "O0001.nc", rig.profile).bytes);
}

TEST(PausaLongaAvisaDepoisDoTempoDoPerfil) {
    Rig rig(kProgram, PacerProfile(Flow::XonXoff));
    Sender& s = *rig.sender;
    uint8_t xoff[] = {kXoff}, xon[] = {kXon};
    s.next(0);
    s.received(xoff, 1);
    CHECK(!s.next(1).long_pause);
    CHECK(!s.next(2.5).long_pause);
    CHECK(s.next(3.5).long_pause);
    s.received(xon, 1);
    CHECK(s.next(3.5).action != Action::Paused);
    s.received(xoff, 1);
    CHECK(!s.next(4).long_pause);
}

TEST(SemXonXoffOsBytesDaMaquinaNaoPausam) {
    Rig rig(kProgram, PacerProfile(Flow::None));
    uint8_t xoff[] = {kXoff};
    rig.sender->received(xoff, 1);
    CHECK(!rig.sender->holding());
    CHECK(rig.sender->next(0).action == Action::Write);
}

TEST(RtsCtsPausaPeloSinal) {
    Rig rig(kProgram, PacerProfile(Flow::RtsCts));
    Sender& s = *rig.sender;
    uint8_t xoff[] = {kXoff};
    s.received(xoff, 1);
    CHECK(s.next(0).action == Action::Write);
    s.clear_to_send(false);
    CHECK(s.next(1).action == Action::Paused);
    s.clear_to_send(true);
    CHECK(s.next(1).action == Action::Write);
}

TEST(PararNoMeioNaoEscreveMais) {
    Rig rig(kProgram, PacerProfile(Flow::None));
    Sender& s = *rig.sender;
    RunResult r = Run(s, [&](double, const Step&) { if (s.sent() >= 16) s.stop(); return true; });
    CHECK_EQ(r.out.size(), 16u);
    CHECK(s.next(100).action == Action::Stopped);
}

TEST(LinhaEnviadaAcompanhaOsBytes) {
    Rig rig(kProgram, PacerProfile(Flow::None, 1));
    Sender& s = *rig.sender;
    std::vector<int> lines;
    Run(s, [&](double, const Step& st) { if (st.action == Action::Write) lines.push_back(s.lines_sent()); return true; });
    CHECK_EQ(lines.front(), 0);
    CHECK_EQ(s.line_count(), 4);
    CHECK_EQ(lines.back(), 4);
    for (size_t i = 1; i < lines.size(); i++) CHECK(lines[i] >= lines[i - 1]);
}

// ---------- só do aparelho: fluxo e gotejamento ----------
TEST(FluxoDaOMesmoQueTudoNaMemoria) {
    std::string big;
    for (int i = 0; i < 20000; i++) big += "N" + std::to_string(i) + " G01 X" + std::to_string(i % 97) + ".5 Z-" + std::to_string(i % 13) + "\r\n";
    for (Profile p : {Fanuc(), Mcs()}) {
        for (size_t rs : {1u, 5u, 512u}) {
            Rig rig(big, p, rs);
            RunResult r = Run(*rig.sender);
            CHECK(r.out == prepare(big, "O0001.nc", p).bytes);
            CHECK_EQ(rig.sender->lines_sent(), 20000);
        }
    }
}

TEST(PausaDeUmCorteInteiroNaoCancela) {
    Rig rig(kProgram, PacerProfile(Flow::XonXoff));
    Sender& s = *rig.sender;
    uint8_t xoff[] = {kXoff}, xon[] = {kXon};
    s.next(0);
    s.received(xoff, 1);
    CHECK(s.next(1).action == Action::Paused);
    Step st = s.next(3601);  // uma hora parada
    CHECK(st.action == Action::Paused);
    CHECK(st.long_pause);
    s.received(xon, 1);
    RunResult r = Run(s);
    CHECK_EQ(s.lines_sent(), 4);
    (void)r;
}

TEST(ErroDeLeituraParaOEnvio) {
    Profile p = PacerProfile(Flow::None);
    Scanner scan;
    scan.line("G0");
    Emitter e;
    CHECK(Emitter::check(p, "a.nc", scan, &e).empty());
    Sender s(p, e, 1, [](char*, size_t) -> long { return -1; });
    CHECK(s.next(0).action == Action::Failed);
}

TEST(ReceberEmPedacosDaOMesmoTexto) {
    std::string raw = std::string("\0\0", 2) + "\r\n%\r\nO0001\r\n\r\nG0 X1.\r\n%\r\nlixo";
    Profile p = Fanuc();
    StartFinder f(p);
    for (char c : raw) f.feed(reinterpret_cast<const uint8_t*>(&c), 1);
    f.finish();
    std::string out;
    Cleaner cl(p, f.found(), [&](std::string_view s) { out += s; });
    for (char c : raw) cl.feed(reinterpret_cast<const uint8_t*>(&c), 1);
    cl.finish();
    CHECK_EQ(out, std::string("%\nO0001\n\nG0 X1.\n%\n"));
    CHECK_EQ(out, extract_s(raw, p));
}

TEST(GravarPerfisLeDeVoltaIgual) {
    ProfileList list;
    Profile a = Fanuc();
    a.name = "Torno \"MCS\" \\ ção";
    a.drip_feed = true;
    Profile b;  // vazio: nada vai para o arquivo além do nome
    b.name = "Mach 9";
    b.flow = Flow::XonXoff;
    b.drip_feed = false;
    list.profiles = {a, b};
    std::string json = write_profiles(list);
    CHECK(json.find("\"Version\":1") != std::string::npos);
    CHECK(json.find("BaudRate", json.find("Mach 9")) == std::string::npos);
    ParseResult r = parse_profiles(json);
    CHECK(r.warning.empty());
    CHECK_EQ(r.list.profiles.size(), size_t(2));
    CHECK_EQ(r.list.profiles[0].name, a.name);
    CHECK(r.list.profiles[0].baud_rate == a.baud_rate);
    CHECK(r.list.profiles[0].parity == a.parity);
    CHECK(r.list.profiles[0].receive_end == a.receive_end);
    CHECK(r.list.profiles[0].drip_feed == std::optional<bool>(true));
    CHECK(r.list.profiles[1].drip_feed == std::optional<bool>(false));
    CHECK(!r.list.profiles[1].baud_rate);
    CHECK(r.list.profiles[1].flow == std::optional<Flow>(Flow::XonXoff));
    CHECK_EQ(write_profiles(r.list), json);
}

TEST(GotejamentoNaoTravaEnvio) {
    Profile p = Fanuc();
    p.drip_feed.reset();
    CHECK(p.missing_for_send().empty());
    CHECK(parse_profiles("{\"Profiles\":[{\"Name\":\"A\",\"DripFeed\":1}]}").warning.size() > 0);
}

TEST(NomeDoPerfilVazioOuRepetido) {
    ProfileList list;
    Profile a;
    a.name = "Torno MCS";
    list.profiles = {a};
    CHECK(!profile_name_problem(list, "  ", -1).empty());
    CHECK(!profile_name_problem(list, " torno mcs ", -1).empty());
    CHECK(profile_name_problem(list, "Torno MCS", 0).empty());
    CHECK(profile_name_problem(list, "Mach 9", -1).empty());
}

int main() {
    for (auto& [name, fn] : tests()) {
        g_test = name;
        fn();
    }
    std::printf("%zu testes, %d conferências, %d falhas\n", tests().size(), g_checks, g_fail);
    return g_fail == 0 ? 0 : 1;
}
