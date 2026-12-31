using System.Globalization;
using System.Text;

namespace CncStudio.Core.Cam;

public enum CamDialect { Fanuc, Siemens }

/// <summary>Opções do pós-processador: dialeto, nome, zero de peça e refrigeração.</summary>
/// <summary>
/// Opções do pós. <see cref="Machine"/>: perfil da máquina, usado para conferir se o eixo rotativo pode voltar a 0° no fim
/// (null = não informado: o eixo não volta e o programa avisa).
/// </summary>
public sealed record PostOptions(CamDialect Dialect, string ProgramName = "CASILLAS CAM", int ProgramNumber = 1001, int WorkOffset = 54, bool Coolant = true, MachineProfile? Machine = null)
{
    /// <summary>Linha de comentário do zero da peça no cabeçalho (UX-04g PR B); null = nenhuma linha (como antes).</summary>
    public string? ZeroNote { get; init; }

    /// <summary>CAM-ZEROS-01: onde fica o zero de cada lado (<see cref="Execution.WorkOffsetHeader"/>); vazio = um zero só.</summary>
    public IReadOnlyList<string> SideNotes { get; init; } = [];

    /// <summary>DESK-01: comentário do bruto ("BRUTO 100 X 80 X 20"), logo depois do zero; null = sem a linha.</summary>
    public string? StockNote { get; init; }

    /// <summary>CODE-CAM-01: uma linha por ferramenta ("FERRAMENTA T1 TOPO D20"), depois do bruto; vazio = nenhuma.</summary>
    public IReadOnlyList<string> ToolNotes { get; init; } = [];
}

/// <summary>
/// Pós-processador: transforma as operações do CAM (movimentos neutros) em programa Fanuc ou Siemens de fresa.
/// O texto passa pelo mesmo analisador e simulador do Code; os testes conferem o percurso simulado contra o gerado.
/// </summary>
public static class CamPost
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    /// <summary>
    /// CAM-FIXACOES-01: um programa só com várias fixações. Entre uma e outra a máquina para (M00) com o Z no limite e a mesa na posição de
    /// parada do perfil, e a seguinte chama tudo de novo: G5x, ferramenta, rotação, compensação e refrigeração.
    /// </summary>
    /// <param name="blocks">Fixações na ordem: o G5x, o texto do M00 antes dela (null na primeira) e as operações já no zero dela.</param>
    internal static string GenerateFixtures(IReadOnlyList<(int WorkOffset, string? Stop, string? Step, IReadOnlyList<CamOperation> Operations)> blocks, PostOptions options)
    {
        var writer = new Writer(options);
        writer.Header();
        foreach ((int offset, string? stop, string? step, IReadOnlyList<CamOperation> operations) in blocks)
        {
            if (stop is not null)
            {
                writer.Stop(offset, stop, step);
            }

            foreach (CamOperation op in operations)
            {
                writer.Operation(op with { WorkOffset = offset });
            }
        }

        writer.Footer([]);
        return writer.ToString();
    }

    public static string Generate(IReadOnlyList<CamOperation> operations, PostOptions options)
    {
        var writer = new Writer(options);
        writer.Header();
        foreach (CamOperation op in operations)
        {
            writer.Operation(op);
        }

        writer.Footer(RotaryAtEnd(operations));
        return writer.ToString();
    }

    /// <summary>
    /// Eixos rotativos que o programa deixa fora de 0° no fim (último ângulo de cada letra), na ordem do primeiro uso.
    /// Programa sem eixo rotativo, ou que já termina em 0°, devolve lista vazia.
    /// </summary>
    public static IReadOnlyList<(string Letter, double Angle)> RotaryAtEnd(IReadOnlyList<CamOperation> operations)
    {
        var last = new Dictionary<string, double>();
        foreach (CamOperation op in operations)
        {
            // 3+2 na furação: o segundo eixo (giratório) gira antes do primeiro, e também precisa voltar a zero
            if (op.Drill is { RotaryLetter2: { } drillLetter2 } d2)
            {
                last[drillLetter2] = Math.Round(d2.RotaryAngle2, 3);
            }

            if (op.Drill is { RotaryLetter: { } drillLetter } d)
            {
                last[drillLetter] = Math.Round(d.RotaryAngle, 3);
            }

            foreach (ToolMove m in op.Moves)
            {
                if (m.RotaryLetter is { } letter)
                {
                    last[letter] = Math.Round(m.RotaryAngle, 3);
                }
            }
        }

        return last.Where(kv => Math.Abs(kv.Value) > 1e-9).Select(kv => (kv.Key, kv.Value)).ToList();
    }

    /// <summary>
    /// CAM-RAPIDO-02: operações sem eixo rotativo que vêm depois de uma face girada (eixo fora de 0°). Antes delas o pós leva o eixo a 0°;
    /// cada item diz a operação (índice na lista) e o eixo, na ordem em que voltam (o último usado primeiro).
    /// </summary>
    public static IReadOnlyList<(int Operation, string Letter)> UnwindsBefore(IReadOnlyList<CamOperation> operations)
    {
        var rot = new List<(string Letter, double Angle)>();
        void Set(string letter, double angle)
        {
            int i = rot.FindIndex(r => r.Letter == letter);
            if (i >= 0)
            {
                rot[i] = (letter, Math.Round(angle, 3));
            }
            else
            {
                rot.Add((letter, Math.Round(angle, 3)));
            }
        }

        var result = new List<(int, string)>();
        for (int k = 0; k < operations.Count; k++)
        {
            CamOperation op = operations[k];
            bool usesRotary = op.Drill is { RotaryLetter: not null } || op.Moves.Any(m => m.RotaryLetter is not null);
            if (!usesRotary)
            {
                foreach ((string letter, double angle) in Enumerable.Reverse(rot).ToList())
                {
                    if (Math.Abs(angle) > 1e-9)
                    {
                        result.Add((k, letter));
                        Set(letter, 0);
                    }
                }

                continue;
            }

            if (op.Drill is { RotaryLetter2: { } l2 } d2)
            {
                Set(l2, d2.RotaryAngle2);
            }

            if (op.Drill is { RotaryLetter: { } l1 } d1)
            {
                Set(l1, d1.RotaryAngle);
            }

            foreach (ToolMove m in op.Moves)
            {
                if (m.RotaryLetter is { } letter)
                {
                    Set(letter, m.RotaryAngle);
                }
            }
        }

        return result;
    }

    /// <summary>3+2: a operação usa dois eixos rotativos. O programa dela continua como antes do CAM-LOTE-B1 (gira na altura segura).</summary>
    private static bool IsTilted(CamOperation op) =>
        op.Drill is { RotaryLetter2: not null } || op.Moves.Where(m => m.RotaryLetter is not null).Select(m => m.RotaryLetter).Distinct().Skip(1).Any();

    /// <summary>O giro parado do começo de uma operação de 4º eixo (um eixo só); null = não gira, ou é 3+2.</summary>
    private static (string Letter, double Angle)? FirstTurn(CamOperation op)
    {
        if (IsTilted(op))
        {
            return null;
        }

        if (op.Drill is { } d)
        {
            return d.RotaryLetter is { } drillLetter ? (drillLetter, Math.Round(d.RotaryAngle, 3)) : null;
        }

        return op.Moves.FirstOrDefault(m => m.RotaryLetter is not null) is { RotaryLetter: { } letter } first ? (letter, Math.Round(first.RotaryAngle, 3)) : null;
    }

    /// <summary>Eixo rotativo pode voltar a 0° no fim: o perfil informa o eixo e 0° está dentro do curso.</summary>
    public static bool CanReturnToZero(MachineProfile? machine, string letter) => machine?.AxisOf(letter) is { } axis && axis.Contains(0);

    /// <summary>Aviso fixo do retorno a zero no fim do programa.</summary>
    public const string ReturnToZeroNotVerified = "NÃO VERIFICADO EM MÁQUINA: no fim do programa o eixo rotativo volta a 0° depois de Z subir à referência. Confira que a peça e a fixação giram livres e rode primeiro no ar.";

    /// <summary>Avisos antes de gerar: o mesmo T com diâmetros diferentes (o corretor e o raio do controle seriam os mesmos).</summary>
    public static IReadOnlyList<string> Check(IReadOnlyList<CamOperation> operations, MachineProfile? machine = null)
    {
        var warnings = new List<string>();
        foreach ((string letter, double angle) in RotaryAtEnd(operations))
        {
            warnings.Add(CanReturnToZero(machine, letter)
                ? $"Eixo {letter} termina em {angle.ToString("0.###", Inv)}° e volta a 0° no fim. " + ReturnToZeroNotVerified
                : $"Eixo {letter} termina em {angle.ToString("0.###", Inv)}° e NÃO volta a 0° no fim: {(machine?.AxisOf(letter) is null ? "o perfil da máquina não informa este eixo" : "0° está fora do curso do eixo no perfil")}. Leve o eixo a zero à mão antes do próximo programa.");
        }

        foreach ((int index, string letter) in UnwindsBefore(operations).Where(u => CanReturnToZero(machine, u.Letter)))
        {
            string where = operations.Take(index).Last(o => o.Drill is { RotaryLetter: not null } || o.Moves.Any(m => m.RotaryLetter is not null)) is var turned && IsTilted(turned) ? "na altura segura" : "com o Z no limite da máquina";
            warnings.Add($"{operations[index].Name}: o eixo {letter} volta a 0° antes desta operação (depois da face girada), {where}. NÃO VERIFICADO EM MÁQUINA: rode primeiro no ar.");
        }

        foreach (IGrouping<int, CamTool> group in operations.Select(o => o.Tool).GroupBy(t => t.Number))
        {
            double[] diameters = group.Select(t => Math.Round(t.Diameter, 3)).Distinct().ToArray();
            if (diameters.Length > 1)
            {
                warnings.Add($"T{group.Key} aparece com diâmetros diferentes ({string.Join(" e ", diameters.Select(d => "Ø" + d.ToString("0.###", Inv)))}): use um número de ferramenta para cada uma.");
            }
        }

        return warnings;
    }

    private sealed class Writer(PostOptions o)
    {
        private readonly StringBuilder _sb = new();
        private readonly bool _fanuc = o.Dialect == CamDialect.Fanuc;
        private int _tool = -1;
        private double _rpm;
        private MoveKind? _modal;
        private double _feed = double.NaN;
        private double _x = double.NaN, _y = double.NaN, _z = double.NaN;
        private double _height = double.NaN; // Z em que a ferramenta está de verdade, mesmo quando o próximo bloco repete X, Y e Z
        private Point2? _exact; // posição antes de arredondar (para conferir o arco)
        private readonly Dictionary<string, double> _rot = [];
        private int _offset = o.WorkOffset; // G5x ativo
        private bool _tilted; // a última operação que girou era 3+2
        private bool _atLimit; // o Z acabou de subir ao limite no M00

        /// <summary>
        /// CAM-LOTE-B1: Z ao limite da máquina. <paramref name="turning"/>: vem um giro do 4º eixo; no Siemens tira também o corretor (D0), para o
        /// comprimento da ferramenta não entrar na conta do G53.
        /// </summary>
        private void RaiseToLimit(bool turning)
        {
            Line(_fanuc ? "G91 G28 Z0" : turning ? "G0 G53 Z0 D0" : "G0 G53 Z0");
            Line("G90");
        }

        /// <summary>Mesa na posição de parada do perfil, em coordenada de máquina. Eixo vazio não se move. O Z já está no limite.</summary>
        private void Park()
        {
            string x = o.Machine?.ParkX is { } px ? " X" + N(px) : "", y = o.Machine?.ParkY is { } py ? " Y" + N(py) : "";
            if (x.Length + y.Length > 0)
            {
                Line("G0 G53" + x + y);
            }
        }

        /// <summary>CAM-FIXACOES-01: parada para trocar a posição da peça. Depois dela nada do que estava ligado vale.</summary>
        public void Stop(int offset, string text, string? step)
        {
            if (o.Coolant)
            {
                Line("M9");
            }

            Line("M5");
            RaiseToLimit(turning: true);
            if (o.Machine is { ParkAtStop: true })
            {
                Park();
            }

            Line(_fanuc ? $"M00 ({Clean(text)})" : $"M0 ; {Clean(text)}");
            if (step is not null)
            {
                Comment(Clean(step)); // CODE-FIXACOES-01: a máquina ignora; o Code lê para virar a peça na simulação
            }

            UseOffset(offset);
            _tool = -1;
            _feed = double.NaN;
            ForgetPosition();
            _atLimit = true;
        }

        /// <summary>CAM-ZEROS-01: troca o G5x, sempre com o Z no limite e antes de escrever a próxima posição.</summary>
        private void UseOffset(int code)
        {
            if (code != _offset)
            {
                Line($"G{code}");
                _offset = code;
            }
        }

        /// <summary>Depois de uma subida ao limite ou troca, a posição tem de ser escrita de novo.</summary>
        private void ForgetPosition()
        {
            _modal = null;
            _x = _y = _z = _height = double.NaN;
            _exact = null;
        }

        public override string ToString() => _sb.ToString();

        private string N(double v)
        {
            string s = Math.Round(v, 3).ToString("0.###", Inv);
            if (s is "-0" or "")
            {
                s = "0";
            }

            return _fanuc && !s.Contains('.') ? s + "." : s;
        }

        private static string Clean(string text) => text.Replace('(', '[').Replace(')', ']').Replace(';', ',').Trim();

        private void Line(string text) => _sb.Append(text).Append('\n');

        private void Comment(string text) => Line(_fanuc ? $"({text})" : $"; {text}");

        public void Header()
        {
            string name = Clean(o.ProgramName);
            if (_fanuc)
            {
                Line("%");
                Line($"O{o.ProgramNumber:0000} ({name})");
                Line("(GERADO PELO CASILLAS CAM - SIMULE ANTES DE RODAR NA MAQUINA)");
                Line("G21 G17 G40 G49 G80 G90 G94");
            }
            else
            {
                Line($"; {name}");
                Line("; GERADO PELO CASILLAS CAM - SIMULE ANTES DE RODAR NA MAQUINA");
                Line("G71 G17 G40 G90 G94");
            }

            if (o.ZeroNote is { } zero)
            {
                Comment(Clean(zero));
            }

            foreach (string side in o.SideNotes)
            {
                Comment(Clean(side));
            }

            if (o.StockNote is { } stock)
            {
                Comment(Clean(stock));
            }

            foreach (string tool in o.ToolNotes)
            {
                Comment(Clean(tool));
            }

            Line($"G{o.WorkOffset}");
        }

        public void Footer(IReadOnlyList<(string Letter, double Angle)> rotary)
        {
            if (o.Coolant)
            {
                Line("M9");
            }

            Line("M5");
            RaiseToLimit(rotary.Count > 0 && !_tilted);
            if (o.Machine is { ParkAtEnd: true })
            {
                Park();
            }

            UseOffset(o.WorkOffset); // a máquina termina no zero do Lado 1
            // Rotativo a zero só depois de Z na referência; o último eixo usado volta primeiro
            foreach ((string letter, _) in rotary.Reverse())
            {
                if (CanReturnToZero(o.Machine, letter))
                {
                    Comment($"EIXO {letter} A ZERO - NAO VERIFICADO EM MAQUINA");
                    Line($"G0 {letter}{N(0)}");
                }
                else
                {
                    Comment($"CONFIRA: EIXO {letter} NAO VOLTA A ZERO (FORA DO CURSO OU SEM PERFIL)");
                }
            }

            Line("M30");
            if (_fanuc)
            {
                Line("%");
            }
        }

        private void ChangeTool(CamTool tool, double safeZ, bool turning = false)
        {
            if (tool.Number == _tool)
            {
                if (Math.Abs(tool.SpindleRpm - _rpm) > 1e-9)
                {
                    Line($"S{(int)Math.Round(tool.SpindleRpm)}");
                    _rpm = tool.SpindleRpm;
                }

                return;
            }

            if (_tool >= 0)
            {
                if (o.Coolant)
                {
                    Line("M9");
                }

                Line("M5");
            }

            if (!_atLimit)
            {
                RaiseToLimit(turning);
            }

            _atLimit = false;
            string label = tool.Name.Length > 0 ? Clean(tool.Name) : $"FRESA D{N(tool.Diameter).TrimEnd('.')}";
            if (_fanuc)
            {
                Line($"T{tool.Number} M6 ({label})");
            }
            else
            {
                Line($"T{tool.Number}");
                Line("M6");
                Line($"D1 ; {label}"); // no Siemens o D é a aresta de corte daquela ferramenta, não o número dela
            }

            Line($"S{(int)Math.Round(tool.SpindleRpm)} M3");
            _tool = tool.Number;
            _rpm = tool.SpindleRpm;
            _feed = double.NaN;
            ForgetPosition();
            _ = safeZ;
        }

        /// <param name="again">A mesma ferramenta desce de novo depois de um giro no limite: o Siemens volta ao D1; a refrigeração já está ligada.</param>
        private void LengthOffset(CamTool tool, Point2 p, double safeZ, bool again = false)
        {
            Line($"G0 X{N(p.X)} Y{N(p.Y)}");
            if (again && !_fanuc)
            {
                Line("D1");
            }

            Line(_fanuc ? $"G43 H{tool.Number} Z{N(safeZ)}" : $"G0 Z{N(safeZ)}");
            if (o.Coolant && !again)
            {
                Line("M8");
            }

            _modal = MoveKind.Rapid;
            _x = Math.Round(p.X, 3);
            _y = Math.Round(p.Y, 3);
            _exact = p;
            _z = _height = Math.Round(safeZ, 3);
        }

        public void Operation(CamOperation op)
        {
            Line(_fanuc ? $"({Clean(op.Name)})" : $"; {Clean(op.Name)}");
            bool newTool = op.Tool.Number != _tool;
            bool turned = TurnAtLimit(op, newTool);
            if (!turned)
            {
                RaiseForSameTool(op);
                UnwindForFlatOp(op);
            }

            if (op.Moves.Any(m => m.RotaryLetter is not null) || op.Drill is { RotaryLetter: not null })
            {
                _tilted = IsTilted(op);
            }

            if (op.Drill is { } drill)
            {
                Drilling(op.Tool, drill, again: turned && !newTool);
                return;
            }

            ChangeTool(op.Tool, op.Moves.Count > 0 ? op.Moves[0].Z : 0);

            // Eixo rotativo andando junto com X/Y/Z no avanço (gravação no cilindro): no Siemens o rotativo entra no avanço de trajetória
            string? continuous = null;
            for (int k = 1; k < op.Moves.Count && continuous is null; k++)
            {
                ToolMove prev = op.Moves[k - 1], cur = op.Moves[k];
                if (!_fanuc && cur.Kind == MoveKind.Feed && cur.RotaryLetter is { } l && prev.RotaryLetter == l && Math.Abs(cur.RotaryAngle - prev.RotaryAngle) > 1e-9 && (cur.XY.DistanceTo(prev.XY) > 1e-9))
                {
                    continuous = l;
                }
            }

            if (continuous is not null)
            {
                Line($"FGROUP(X,Y,Z,{continuous})");
            }

            for (int i = 0; i < op.Moves.Count; i++)
            {
                ToolMove m = op.Moves[i];
                if (i == 0 && (newTool || turned) && m.Kind == MoveKind.Rapid)
                {
                    LengthOffset(op.Tool, m.XY, m.Z, again: !newTool);
                    continue;
                }

                if (i == 0 && m.Kind == MoveKind.Rapid && Math.Round(m.Z, 3) < _height - 1e-9)
                {
                    Move(m with { Z = _height }, op.Tool); // anda na altura em que está, depois desce reto
                }

                Move(m, op.Tool);
            }

            if (continuous is not null)
            {
                Line("FGROUP(X,Y,Z)");
            }
        }

        /// <summary>
        /// CAM-LOTE-B1 (A5): giro do 4º eixo com o Z no limite da máquina. Sobe (ou aproveita a subida da troca de ferramenta), gira e deixa a
        /// posição por escrever: quem chama posiciona X e Y e só então desce, com a compensação de comprimento de novo. Falso = o ângulo não
        /// muda, ou é 3+2 (que segue como antes).
        /// </summary>
        private bool TurnAtLimit(CamOperation op, bool newTool)
        {
            (string Letter, double Angle)? turn = FirstTurn(op);
            bool usesRotary = op.Drill is { RotaryLetter: not null } || op.Moves.Any(m => m.RotaryLetter is not null);
            bool changes = turn is { } t ? !_rot.TryGetValue(t.Letter, out double current) || Math.Abs(current - t.Angle) > 1e-9
                : !usesRotary && !_tilted && _rot.Values.Any(a => Math.Abs(a) > 1e-9);
            // CAM-ZEROS-01: outro zero também pede o Z no limite, mesmo sem giro
            changes |= (op.WorkOffset ?? o.WorkOffset) != _offset;
            // depois de 3+2 os dois eixos voltam do jeito antigo
            if (!changes || (_tilted && _rot.Values.Count(a => Math.Abs(a) > 1e-9) > 1))
            {
                return false;
            }

            if (newTool)
            {
                ChangeTool(op.Tool, 0, turning: true);
            }
            else
            {
                RaiseToLimit(turning: true);
                ForgetPosition();
            }

            if (turn is { } to)
            {
                Rotate(to.Letter, to.Angle);
            }
            else
            {
                UnwindForFlatOp(op);
            }

            UseOffset(op.WorkOffset ?? o.WorkOffset);
            return true;
        }

        /// <summary>
        /// CAM-DESCIDAS-01: sem troca de ferramenta, a operação começa de onde a anterior parou. Se ela trabalha mais alto, sobe reto antes de
        /// andar ou girar.
        /// </summary>
        private void RaiseForSameTool(CamOperation op)
        {
            double start = Math.Round(op.Drill?.SafeZ ?? (op.Moves is [{ Kind: MoveKind.Rapid } first, ..] ? first.Z : double.NaN), 3);
            if (op.Tool.Number == _tool && start > _height + 1e-9)
            {
                Line($"G0 Z{N(start)}");
                _modal = MoveKind.Rapid;
                _z = _height = start;
            }
        }

        private void Move(ToolMove m, CamTool tool)
        {
            double x = Math.Round(m.X, 3), y = Math.Round(m.Y, 3), z = Math.Round(m.Z, 3);
            var sb = new StringBuilder();
            bool arc = m.IsArc;
            if (arc && !double.IsNaN(_x) && !double.IsNaN(_y))
            {
                // CAM-CRITICOS-01: o arco como o comando o lê (I/J arredondados, a partir do início arredondado)
                var from = new Point2(_x, _y);
                var center = new Point2(_x + Math.Round(m.Center.X - _x, 3), _y + Math.Round(m.Center.Y - _y, 3));
                bool ccw = m.Kind == MoveKind.ArcCcw;
                switch (PostedArc.Check(Segment2.Arc(_exact ?? from, m.XY, m.Center, ccw), Segment2.Arc(from, new Point2(x, y), center, ccw)))
                {
                    case PostedArc.Shape.Tiny when x == _x && y == _y && z == _z && m.Comp is null && m.RotaryLetter is null:
                        _exact = m.XY;
                        return; // a ferramenta já está lá
                    case PostedArc.Shape.Tiny:
                        m = m with { Kind = MoveKind.Feed };
                        arc = false;
                        break;
                    case PostedArc.Shape.Full:
                        (x, y) = (_x, _y);
                        break;
                }
            }

            _exact = m.XY;
            if (m.Kind != _modal || arc)
            {
                sb.Append(m.Kind switch
                {
                    MoveKind.Rapid => "G0",
                    MoveKind.Feed => "G1",
                    MoveKind.ArcCw => "G2",
                    _ => "G3",
                }).Append(' ');
            }

            if (m.Comp is { } comp)
            {
                string code = comp switch { CutterComp.Left => "G41", CutterComp.Right => "G42", _ => "G40" };
                sb.Append(code).Append(' ');
                if (_fanuc && comp != CutterComp.Off)
                {
                    sb.Append('D').Append(tool.Number).Append(' ');
                }
            }

            bool any = false;
            if (arc || Math.Abs(x - _x) > 1e-9 || double.IsNaN(_x))
            {
                sb.Append('X').Append(N(x)).Append(' ');
                any = true;
            }

            if (arc || Math.Abs(y - _y) > 1e-9 || double.IsNaN(_y))
            {
                sb.Append('Y').Append(N(y)).Append(' ');
                any = true;
            }

            if (Math.Abs(z - _z) > 1e-9 || double.IsNaN(_z))
            {
                sb.Append('Z').Append(N(z)).Append(' ');
                any = true;
            }

            if (m.RotaryLetter is { } letter)
            {
                double a = Math.Round(m.RotaryAngle, 3);
                if (!_rot.TryGetValue(letter, out double cur) || Math.Abs(cur - a) > 1e-9)
                {
                    sb.Append(letter).Append(N(a)).Append(' ');
                    _rot[letter] = a;
                    any = true;
                }
            }

            if (arc)
            {
                sb.Append('I').Append(N(m.Center.X - _x)).Append(' ').Append('J').Append(N(m.Center.Y - _y)).Append(' ');
            }

            if (m.Kind != MoveKind.Rapid && (double.IsNaN(_feed) || Math.Abs(m.Feed - _feed) > 1e-9))
            {
                sb.Append('F').Append(N(m.Feed)).Append(' ');
                _feed = m.Feed;
            }

            if (any || m.Comp is not null)
            {
                Line(sb.ToString().TrimEnd());
            }

            _modal = m.Kind;
            _x = x;
            _y = y;
            _z = _height = z;
        }

        // Gira um eixo rotativo em rápido, numa linha própria, só quando o ângulo muda
        /// <summary>CAM-RAPIDO-02: operação sem eixo rotativo depois de uma face girada leva os eixos a 0° antes (o último usado primeiro).</summary>
        private void UnwindForFlatOp(CamOperation op)
        {
            bool usesRotary = op.Drill is { RotaryLetter: not null } || op.Moves.Any(m => m.RotaryLetter is not null);
            if (usesRotary)
            {
                return;
            }

            foreach (string letter in _rot.Where(kv => Math.Abs(kv.Value) > 1e-9).Select(kv => kv.Key).Reverse().ToList())
            {
                if (CanReturnToZero(o.Machine, letter))
                {
                    Comment($"EIXO {letter} A ZERO - NAO VERIFICADO EM MAQUINA");
                    Line($"G0 {letter}{N(0)}");
                    _rot[letter] = 0;
                }
                else
                {
                    Comment($"CONFIRA: EIXO {letter} NAO VOLTA A ZERO (FORA DO CURSO OU SEM PERFIL)");
                }
            }
        }

        private void Rotate(string letter, double angle)
        {
            angle = Math.Round(angle, 3);
            if (!_rot.TryGetValue(letter, out double current) || Math.Abs(current - angle) > 1e-9)
            {
                Line($"G0 {letter}{N(angle)}");
                _rot[letter] = angle;
            }
        }

        private void Drilling(CamTool tool, DrillCycle d, bool again)
        {
            ChangeTool(tool, d.SafeZ);
            Point2 first = d.Points[0];
            LengthOffset(tool, first, d.SafeZ, again);
            // 3+2: gira na altura segura, o giratório antes do basculante. No 4º eixo o giro já foi feito com o Z no limite (TurnAtLimit)
            if (d.RotaryLetter2 is { } letter2)
            {
                Rotate(letter2, d.RotaryAngle2);
            }

            if (d.RotaryLetter is { } letter)
            {
                Rotate(letter, d.RotaryAngle);
            }

            if (_fanuc)
            {
                string cycle = d.Kind switch
                {
                    DrillCycleKind.Drill => "G81",
                    DrillCycleKind.Dwell => $"G82 P{(int)Math.Round(d.DwellSeconds * 1000)}",
                    DrillCycleKind.Peck => $"G83 Q{N(d.Peck)}",
                    DrillCycleKind.Tap => "G84",
                    DrillCycleKind.BoreFeed => d.DwellSeconds > 0 ? $"G89 P{(int)Math.Round(d.DwellSeconds * 1000)}" : "G85",
                    DrillCycleKind.BoreStop => "G86",
                    _ => $"G73 Q{N(d.Peck)}",
                };
                if (d.Kind == DrillCycleKind.Tap)
                {
                    // Macho rígido: M29 liga o modo antes do ciclo; o avanço é o digitado (passo × rotação)
                    Line($"M29 S{N(tool.SpindleRpm)}");
                }

                Line($"G98 {cycle} X{N(first.X)} Y{N(first.Y)} Z{N(d.BottomZ)} R{N(d.RetractZ)} F{N(d.Feed)}");
                foreach (Point2 p in d.Points.Skip(1))
                {
                    Line($"X{N(p.X)} Y{N(p.Y)}");
                }

                Line("G80");
            }
            else
            {
                double sdis = d.RetractZ - d.TopZ;
                string args = $"{N(d.SafeZ)},{N(d.TopZ)},{N(sdis)},{N(d.BottomZ)},0";
                string cycle = d.Kind switch
                {
                    DrillCycleKind.Drill => $"CYCLE81({args})",
                    DrillCycleKind.Dwell => $"CYCLE82({args},{N(d.DwellSeconds)})",
                    DrillCycleKind.Peck => $"CYCLE83({args},{N(d.TopZ - d.Peck)},0,0,0,0,1,1)",
                    _ => $"CYCLE83({args},{N(d.TopZ - d.Peck)},0,0,0,0,1,0)",
                };
                Line($"F{N(d.Feed)}");
                Line($"MCALL {cycle}");
                foreach (Point2 p in d.Points)
                {
                    Line($"X{N(p.X)} Y{N(p.Y)}");
                }

                Line("MCALL");
            }

            _modal = null;
            _x = _y = _z = double.NaN;
            _height = Math.Round(d.SafeZ, 3); // o ciclo volta à altura segura depois de cada furo
            _exact = null;
            _feed = double.NaN;
        }
    }
}
