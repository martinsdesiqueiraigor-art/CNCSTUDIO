using System.Globalization;
using System.Text;

namespace CncStudio.Core.Cam;

/// <summary>Opções do pós de torno: dialeto, nome, número do programa, zero de peça e refrigeração.</summary>
public sealed record LathePostOptions(CamDialect Dialect, string ProgramName = "CASILLAS CAM TORNO", int ProgramNumber = 1002, int WorkOffset = 54, bool Coolant = true)
{
    /// <summary>Comentário do Z0 logo depois do G5x (TORNO-T5); null = nenhum (programa igual ao antigo).</summary>
    public string? ZeroNote { get; init; }

    /// <summary>DESK-01: comentário do bruto ("BRUTO D30 X 125"), logo depois do zero; null = sem a linha.</summary>
    public string? StockNote { get; init; }

    /// <summary>CODE-CAM-01: uma linha por ferramenta ("FERRAMENTA T1 DESBASTE-EXTERNO RC0.4"), depois do bruto; vazio = nenhuma.</summary>
    public IReadOnlyList<string> ToolNotes { get; init; } = [];
}

/// <summary>
/// Pós-processador de torno (Fanuc e Siemens): faceamento e furação em movimentos simples; desbaste e acabamento de perfil
/// com G71/G70 (Fanuc) ou CYCLE95 (Siemens). X é diâmetro; avanço em mm/rot (G99/G95); G96 com limite de rotação.
/// </summary>
public static class LathePost
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static string Generate(IReadOnlyList<LatheOperation> operations, LathePostOptions o)
    {
        bool fanuc = o.Dialect == CamDialect.Fanuc;
        var sb = new StringBuilder();
        var contours = new StringBuilder(); // Siemens: contornos depois do M30
        int tool = -1;
        string lastSpindle = "";
        int cycleCount = 0;
        double lastSafeZ = 0, lastSafeR = 0;

        string N(double v)
        {
            string s = Math.Round(v, 3).ToString("0.###", Inv);
            if (s is "-0" or "")
            {
                s = "0";
            }

            return fanuc && !s.Contains('.') ? s + "." : s;
        }

        string Clean(string t) => t.Replace('(', '[').Replace(')', ']').Replace(';', ',').Trim();
        void Line(string t) => sb.Append(t).Append('\n');
        string Comment(string t) => fanuc ? $"({Clean(t)})" : $"; {Clean(t)}";
        string Rapid(double z, double r) => $"{(fanuc ? "G00" : "G0")} X{N(2 * r)} Z{N(z)}";

        // TORNO-FERR-01 (achado 7, decisão 3): posição conhecida no texto do programa ("X.. Z.."); null depois da troca de
        // ferramenta (o corretor muda a referência) e dos ciclos (G71/G70/G76/CYCLE). Rápido e G1 até onde a ferramenta já está
        // não saem: o movimento da máquina é o mesmo, só somem linhas.
        string? at = null;
        // TORNO-VINCULOS-01: a operação em curso, para a ordem do rápido. Um bloco por eixo dispensa saber de onde se parte.
        LatheOperation? running = null;
        bool approached = false;
        void Move(double z, double r)
        {
            string target = $"X{N(2 * r)} Z{N(z)}";
            if (target == at)
            {
                return;
            }

            LatheRapidOrder order = LatheRapidOrder.Together;
            if (running is not null)
            {
                bool safe = z == running.SafeZ && r == running.SafeR;
                if (safe)
                {
                    order = running.ExitOrder;
                }
                else if (!approached)
                {
                    order = running.ApproachOrder;
                    approached = true;
                }
            }

            if (order == LatheRapidOrder.Together)
            {
                Line(Rapid(z, r));
            }
            else
            {
                string g = fanuc ? "G00" : "G0";
                string zOnly = $"{g} Z{N(z)}", xOnly = $"{g} X{N(2 * r)}";
                Line(order == LatheRapidOrder.ZThenX ? zOnly : xOnly);
                Line(order == LatheRapidOrder.ZThenX ? xOnly : zOnly);
            }

            at = target;
        }

        if (fanuc)
        {
            Line("%");
            Line($"O{o.ProgramNumber:0000} ({Clean(o.ProgramName)})");
            Line("(GERADO PELO CASILLAS CAM - SIMULE ANTES DE RODAR NA MAQUINA)");
            Line("G21 G18 G40 G97 G99");
        }
        else
        {
            Line($"; {Clean(o.ProgramName)}");
            Line("; GERADO PELO CASILLAS CAM - SIMULE ANTES DE RODAR NA MAQUINA");
            Line("G71 G18 G40 G90 G95 DIAMON");
        }

        Line($"G{o.WorkOffset}");
        if (o.ZeroNote is { } zero)
        {
            Line(Comment(zero));
        }

        if (o.StockNote is { } stock)
        {
            Line(Comment(stock));
        }

        foreach (string note in o.ToolNotes)
        {
            Line(Comment(note));
        }

        foreach (LatheOperation op in operations)
        {
            running = null; // a ida ao ponto seguro da troca é da operação anterior
            Line(Comment(op.Name));
            string spindle = op.Tool.Rpm > 0 ? $"RPM{(int)Math.Round(op.Tool.Rpm)}"
                : $"CSS{(int)Math.Round(op.Tool.SurfaceSpeed)}/{(int)Math.Round(op.Tool.MaxRpm)}"; // CAM-CRITICOS-01: Vc ou limite novo sai de novo
            if (op.Tool.Number != tool)
            {
                if (tool >= 0)
                {
                    if (o.Coolant)
                    {
                        Line("M9");
                    }

                    Line("M5");
                }

                Move(op.SafeZ, op.SafeR);
                string label = op.Tool.Name.Length > 0 ? Clean(op.Tool.Name) : $"FERRAMENTA {op.Tool.Number}";
                // TORNO-FERR-01: corretor da cópia da ferramenta; vazio = igual ao T (T0202 / T2 D1, como antes)
                Line(fanuc ? $"{ToolBankPick.LatheTCode(op.Tool.Number, op.Tool.Offset)} ({label})" : $"T{op.Tool.Number} D{op.Tool.Offset ?? 1} ; {label}");
                at = null;
                Spindle(op);
                if (o.Coolant)
                {
                    Line("M8");
                }

                tool = op.Tool.Number;
                lastSpindle = spindle;
            }
            else if (spindle != lastSpindle)
            {
                Spindle(op);
                lastSpindle = spindle;
            }

            lastSafeZ = op.SafeZ;
            lastSafeR = op.SafeR;
            running = op;
            approached = false;
            if (op.Thread is { } thread)
            {
                Thread(op, thread);
            }
            else if (op.Cycle is { } cycle)
            {
                cycleCount++;
                Cycle(op, cycle, cycleCount);
            }
            else
            {
                Moves(op);
            }

            // saída escolhida: volta ao ponto seguro no fim da operação (sem ela, a volta fica para a troca, como antes)
            if (op.ExitOrder != LatheRapidOrder.Together)
            {
                Move(op.SafeZ, op.SafeR);
            }
        }

        running = null;

        if (o.Coolant)
        {
            Line("M9");
        }

        Line("M5");
        Move(lastSafeZ, lastSafeR);
        Line("M30");
        if (fanuc)
        {
            Line("%");
        }
        else
        {
            sb.Append(contours);
        }

        return sb.ToString();

        void Spindle(LatheOperation op)
        {
            int max = (int)Math.Round(op.Tool.MaxRpm);
            if (op.Tool.Rpm > 0)
            {
                Line($"G97 S{(int)Math.Round(op.Tool.Rpm)} M3");
            }
            else if (fanuc)
            {
                Line($"G50 S{max}");
                Line($"G96 S{(int)Math.Round(op.Tool.SurfaceSpeed)} M3");
            }
            else
            {
                Line($"G96 S{(int)Math.Round(op.Tool.SurfaceSpeed)} M3 LIMS={max}");
            }
        }

        void Thread(LatheOperation op, LatheThread t)
        {
            double zIn = t.StartZ + t.Approach, zOut = t.EndZ - t.Overrun;
            Move(zIn, t.StartRadius);
            if (fanuc)
            {
                string Mic(double v) => Math.Round(v * 1000).ToString("0", Inv);
                Line($"G76 P{t.FinishPasses:00}0060 Q{Mic(t.MinDepth)} R{N(t.Allowance)}");
                Line($"G76 X{N(2 * t.RootRadius)} Z{N(zOut)} P{Mic(t.Height)} Q{Mic(t.FirstDepth)} F{N(t.Pitch)}");
            }
            else
            {
                // Passes de desbaste = profundidades antes do sobremetal e do acabamento
                int rough = Math.Max(1, t.Depths().Count - t.FinishPasses - (t.Allowance > 0 ? 1 : 0));
                int idle = t.Allowance > 0 ? t.FinishPasses - 1 : t.FinishPasses;
                Line($"CYCLE97({N(t.Pitch)},,{N(t.StartZ)},{N(t.EndZ)},{N(2 * t.CrestRadius)},{N(2 * t.CrestRadius)},{N(t.Approach)},{N(t.Overrun)},{N(t.Height)},{N(t.Allowance)},29,0,{rough},{Math.Max(0, idle)},{(t.Internal ? 4 : 3)},1,{N(t.Clearance)})");
            }

            at = null;
            Move(op.SafeZ, op.SafeR);
        }

        void Moves(LatheOperation op)
        {
            double feed = double.NaN;
            foreach (LatheMove m in op.Moves)
            {
                if (m.Kind == MoveKind.Rapid)
                {
                    Move(m.Z, m.R);
                    continue;
                }

                string target = $"X{N(2 * m.R)} Z{N(m.Z)}";
                if (target == at)
                {
                    continue; // G1 parado (comprimento zero): não sai, e o F fica para o próximo G1
                }

                string f = double.IsNaN(feed) || Math.Abs(m.Feed - feed) > 1e-9 ? $" F{N(m.Feed)}" : "";
                feed = m.Feed;
                Line($"G1 {target}{f}");
                at = target;
            }
        }

        // O arco como o comando o lê: X em diâmetro e Z com 3 casas, centro (I/K) a partir do início arredondado
        static Segment2 Posted(Segment2 s)
        {
            static Point2 At(Point2 p) => new(Math.Round(p.X, 3), Math.Round(2 * p.Y, 3) / 2);
            Point2 start = At(s.Start);
            var center = new Point2(start.X + Math.Round(s.Center.X - s.Start.X, 3), start.Y + Math.Round(s.Center.Y - s.Start.Y, 3));
            return Segment2.Arc(start, At(s.End), center, s.Ccw);
        }

        List<string> ProfileBlocks(LatheCycle c, bool approachBlock)
        {
            var blocks = new List<string>();
            Point2 p0 = c.Profile.Start;
            if (fanuc)
            {
                if (approachBlock && c.HasUndercut)
                {
                    // G71 tipo II: o 1º bloco leva X e Z; o avanço do acabamento vem no primeiro corte
                    blocks.Add($"G00 X{N(2 * p0.Y)} Z{N(p0.X)}");
                    blocks.Add($"G01 Z{N(p0.X)} F{N(c.FinishFeed)}");
                }
                else if (approachBlock)
                {
                    blocks.Add($"G00 X{N(2 * p0.Y)}");
                    blocks.Add($"G01 Z{N(p0.X)} F{N(c.FinishFeed)}");
                }
            }
            else
            {
                blocks.Add($"G1 X{N(2 * p0.Y)} Z{N(p0.X)} F{N(c.FinishFeed)}");
            }

            foreach (Segment2 s in c.Profile.Segments)
            {
                if (s.IsArc && PostedArc.Check(s, Posted(s)) == PostedArc.Shape.Tiny)
                {
                    // CAM-CRITICOS-01: arco menor que a casa do programa viraria volta inteira: reta, e nada se a ponta é a mesma
                    if (N(2 * s.End.Y) != N(2 * s.Start.Y) || N(s.End.X) != N(s.Start.X))
                    {
                        blocks.Add($"G01 X{N(2 * s.End.Y)} Z{N(s.End.X)}");
                    }
                }
                else if (s.IsArc)
                {
                    // Cartas com Z para a direita e raio para cima: anti-horário = G03
                    blocks.Add($"{(s.Ccw ? "G03" : "G02")} X{N(2 * s.End.Y)} Z{N(s.End.X)} I{N(s.Center.Y - s.Start.Y)} K{N(s.Center.X - s.Start.X)}");
                }
                else
                {
                    blocks.Add($"G01 X{N(2 * s.End.Y)} Z{N(s.End.X)}");
                }
            }

            blocks.Add($"G01 X{N(2 * c.StartR)}"); // sai do material
            return blocks;
        }

        void Cycle(LatheOperation op, LatheCycle c, int index)
        {
            Move(c.StartZ, c.StartR);
            // TORNO-TNR-01: compensação no comando só no acabamento (G42 externo, G41 interno; G40 no fim)
            string compOn = c.Internal ? "G41" : "G42";
            if (!c.Rough)
            {
                // só acabamento: o perfil em movimentos simples
                if (c.ControllerCompensation)
                {
                    Line(compOn);
                }

                foreach (string b in ProfileBlocks(c, approachBlock: true))
                {
                    Line(b);
                }

                if (c.ControllerCompensation)
                {
                    Line("G40");
                }

                at = null;
                Move(op.SafeZ, op.SafeR);
                return;
            }

            if (fanuc)
            {
                int ns = index * 100, nf = ns;
                List<string> blocks = ProfileBlocks(c, approachBlock: true);
                nf = ns + blocks.Count - 1;
                double allowX = (c.Internal ? -2 : 2) * c.AllowanceR;
                Line($"G71 U{N(c.DepthOfCut)} R{N(c.Retract)}");
                Line($"G71 P{ns} Q{nf} U{N(allowX)} W{N(c.AllowanceZ)} F{N(c.RoughFeed)}");
                for (int i = 0; i < blocks.Count; i++)
                {
                    Line($"N{ns + i} {blocks[i]}");
                }

                if (c.Finish)
                {
                    if (c.ControllerCompensation)
                    {
                        Line(compOn);
                    }

                    Line($"G70 P{ns} Q{nf}");
                    if (c.ControllerCompensation)
                    {
                        Line("G40");
                    }
                }
            }
            else
            {
                string start = $"CONT{index}", end = $"FIM{index}";
                string Cycle95(int vari) => $"CYCLE95(\"{start}:{end}\",{N(c.DepthOfCut)},{N(c.AllowanceZ)},{N(c.AllowanceR)},,{N(c.RoughFeed)},{N(c.FinishFeed)},{N(c.FinishFeed)},{vari},,,{N(c.Retract)})";
                if (c.ControllerCompensation)
                {
                    // desbaste sem compensação; acabamento (VARI 5 externo, 7 interno) entre G42/G41 e G40
                    Line(Cycle95(c.Internal ? 3 : 1));
                    Line(compOn);
                    Line(Cycle95(c.Internal ? 7 : 5));
                    Line("G40");
                }
                else
                {
                    Line(Cycle95(c.Finish ? (c.Internal ? 11 : 9) : (c.Internal ? 3 : 1)));
                }

                contours.Append($"{start}:\n");
                foreach (string b in ProfileBlocks(c, approachBlock: true))
                {
                    contours.Append(b).Append('\n');
                }

                contours.Append($"{end}:\n");
            }

            at = null;
            Move(op.SafeZ, op.SafeR);
        }
    }
}
