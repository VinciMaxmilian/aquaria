using System.Globalization;
using System.Security.Cryptography;

/// Quem confere cada jogo entre amigos. Nada aqui conhece a internet, o banco ou as salas: recebe jogadas e a hora, e diz o que mandar.
/// Um jogo novo (boliche, por exemplo) é uma classe destas e uma linha em Arbitro.Tipos.
public class LugarJogo { public string nome = "", placar = ""; public bool humano, saiu; public int pos; }

public abstract class Arbitro
{
    /// nome, mínimo de pessoas para valer a pena abrir pela rede, lugares e opções aceitas (a primeira é a padrão).
    public record Tipo(string nome, int minimo, int[] tamanhos, string[] opcoes, Func<Arbitro> novo);
    public static readonly Tipo[] Tipos = {
        new("mare", 2, new[] { 4, 2 }, new[] { "" }, () => new ArbMare()), new("tenis", 2, new[] { 2 }, new[] { "" }, () => new ArbTenis()),
        new("volei", 2, new[] { 4 }, new[] { "juntos", "contra" }, () => new ArbVolei()), new("corrida", 2, new[] { 4 }, new[] { "jetski", "lancha", "golfinho", "prancha", "carrinho", "kombi", "moto", "abelha", "heli" }, () => new ArbCorrida()), new("dojo", 2, new[] { 2 }, new[] { "" }, () => new ArbDojo()) };
    public LugarJogo[] L; public int Nivel, Semente; public string Opcao = "", Motivo = ""; public bool Acabou; public long Inicio; /// Lugar do computador que faz as contas que são de todos (robôs, bola do vôlei).
    public int Simulador; public Action<int, Msg> Para; public Func<int, (float x, float z)?> Onde = _ => null; public Action<int> Ausente = _ => { };
    protected static Msg J(string op, int n = 0, int m = 0, string b = null, string c = null, float f = 0, string[] l = null) => new() { t = "jogada", a = op, n = n, m = m, b = b, c = c, f = f, l = l };
    protected void Todos(Msg m, int menos = -1) { for (int i = 0; i < L.Length; i++) if (i != menos) Manda(i, m); } protected void Manda(int i, Msg m) { if (i >= 0 && i < L.Length && L[i].humano) Para(i, m); }
    public int Humanos => L.Count(x => x.humano);
    public abstract void Comeca(long t); public abstract void Recebe(int i, Msg m, long t); public virtual void Passo(long t) { }
    /// O lugar já está marcado como sem gente quando isto é chamado.
    public virtual void Saiu(int i, long t) { if (i == Simulador) Passa(); }
    protected void Passa() { for (int k = 1; k < L.Length; k++) { int q = (Simulador + k) % L.Length; if (!L[q].humano) continue; Simulador = q; Todos(J("dono", q)); return; } }
    protected void Fim(string motivo = "") { Acabou = true; Motivo = motivo; }
    protected static bool Numeros(string s, int n, out float[] v) { v = new float[n]; var p = (s ?? "").Split(' '); if (p.Length != n) return false; for (int i = 0; i < n; i++) if (!float.TryParse(p[i], NumberStyles.Float, CultureInfo.InvariantCulture, out v[i]) || !(Math.Abs(v[i]) < 5000)) return false; return true; }
    /// Balde de fichas: quantas mensagens deste tipo por segundo.
    protected struct Balde { double s; long a; bool tem; public bool Gasta(long t, double porSeg, double max) { if (!tem) { tem = true; s = max; a = t; } s = Math.Min(max, s + (t - a) * porSeg / 1000); a = t; if (s < 1) return false; s--; return true; } }
}

/// Maré: a partida inteira roda aqui. Cada jogador recebe só a própria mão; dos outros, quantas cartas têm.
public class ArbMare : Arbitro
{
    MareRegras r; readonly List<string> ev = new(); int comprada = -1, seq; long pensa, limite; long[] gota; int[] faltas; const int Turno = 25_000, TurnoCurto = 8_000, PrazoGota = 3_200;
    public MareRegras Regras => r;
    public override void Comeca(long t)
    {
        r = new MareRegras(L.Length, Semente); // dá as cartas de novo com sorteio do sistema: a semente não serve para adivinhar a mão de ninguém
        var c = r.Monte.Concat(r.Maos.SelectMany(x => x)).ToArray(); RandomNumberGenerator.Shuffle<MareRegras.Carta>(c); r.Monte.Clear(); foreach (var m in r.Maos) m.Clear(); int k = 0; for (int i = 0; i < 6; i++) foreach (var m in r.Maos) m.Add(c[k++]); r.Monte.AddRange(c[k..]);
        r.Conta += (p, o) => ev.Add($"{o}:{p}"); gota = new long[L.Length]; faltas = new int[L.Length]; Inicio = t + 1500; Vira(Inicio + 2000); Mostra();
    }
    void Vira(long t) { pensa = t + 900 + RandomNumberGenerator.GetInt32(900); limite = t + (L[r.Vez].humano && faltas[r.Vez] >= 2 ? TurnoCurto : Turno); }
    void Mostra()
    {
        seq++; var topo = string.Join(',', r.Mesa.Skip(Math.Max(0, r.Mesa.Count - 8)).Select(c => c.id)); var conta = string.Join(',', r.Maos.Select(m => m.Count)); var got = string.Join(',', r.Gota.Select(g => g ? 1 : 0)); var e = string.Join(';', ev); ev.Clear();
        for (int i = 0; i < L.Length; i++) if (L[i].humano) Manda(i, J("mare", seq, l: new[] { string.Join(',', r.Maos[i].Select(c => c.id)), conta, topo, $"{(int)r.Vale},{r.Vez},{r.Sentido},{r.Onda},{r.Vencedor},{r.Monte.Count},{r.Mesa.Count},{(r.Vez == i ? comprada : -1)}", got, e }));
    }
    void Joga(int p, MareRegras.Carta c, MareRegras.Elem e, long t)
    {
        ev.Add($"joga:{p}:{c.id}"); r.Joga(p, c, e); comprada = -1; gota[p] = 0; if (r.Vencedor >= 0) { Mostra(); int q = 1; foreach (var (l, i) in L.Select((l, i) => (l, i)).OrderBy(x => r.Maos[x.i].Count).ThenBy(x => x.i)) { l.pos = q++; l.placar = r.Maos[i].Count.ToString(); } Fim(); return; }
        if (r.Maos[p].Count == 1) { if (L[p].humano) gota[p] = t + PrazoGota; else { r.Avisa(p); ev.Add($"gota:{p}"); } } Vira(t); Mostra();
    }
    void Compra(int p, long t) { var l = r.Compra(p); ev.Add($"compra:{p}:{l.Count}"); comprada = r.Vez == p && l.Count == 1 ? l[0].id : -1; gota[p] = 0; Vira(t); Mostra(); }
    void Larga(int p, long t) { r.Passa(p); comprada = -1; Vira(t); Mostra(); }
    /// Joga por quem não está: robô, ou pessoa que deixou o tempo passar.
    void Sozinho(int p, long t) { var (c, e) = r.Pensa(p); if (comprada >= 0) c = r.Maos[p].Find(x => x.id == comprada); if (c != null) Joga(p, c, e, t); else if (comprada >= 0) Larga(p, t); else Compra(p, t); }
    public override void Recebe(int i, Msg m, long t)
    {
        if (r.Vencedor >= 0 || t < Inicio) return; if (m.a == "gota") { if (r.Maos[i].Count == 1 && !r.Gota[i]) { r.Avisa(i); gota[i] = 0; ev.Add($"gota:{i}"); Mostra(); } return; }
        if (r.Vez != i) return; switch (m.a)
        {
            case "joga": { var c = r.Maos[i].Find(x => x.id == m.n); if (c == null || comprada >= 0 && c.id != comprada || !r.Pode(c) || m.m is < 0 or > 3) { Mostra(); return; } faltas[i] = 0; Joga(i, c, (MareRegras.Elem)m.m, t); } return;
            case "compra": if (comprada >= 0) return; faltas[i] = 0; Compra(i, t); return; case "passa": if (comprada >= 0) { faltas[i] = 0; Larga(i, t); } return;
        }
    }
    public override void Passo(long t)
    {
        if (Acabou || t < Inicio) return; for (int i = 0; i < L.Length; i++) if (gota[i] > 0 && t > gota[i]) { gota[i] = 0; if (r.Esqueceu(i).Count > 0) { ev.Add($"esqueceu:{i}"); Mostra(); } }
        int v = r.Vez; if (!L[v].humano) { if (t >= pensa) Sozinho(v, t); } else if (t > limite) { if (++faltas[v] >= 5) Ausente(v); else Sozinho(v, t); }
    }
    public override void Saiu(int i, long t) { base.Saiu(i, t); gota[i] = 0; if (r.Maos[i].Count == 1) r.Avisa(i); if (r.Vez == i) Vira(t); }
}

/// Tênis de mesa: quem recebe decide a própria batida. Aqui se conferem a vez, o ritmo, a força e, com as mesmas contas do jogo,
/// se a bola que "foi para fora" foi mesmo.
public class ArbTenis : Arbitro
{
    public const int Meta = 7; public readonly int[] Pontos = new int[2]; int sacador, vez; bool lance; long tBate, tSaque; int previsto; Balde raq, bate; public int Sacador => sacador; public int Vez => lance ? vez : -1;
    public override void Comeca(long t) { Inicio = t + 1500; tSaque = Inicio; }
    public override void Recebe(int i, Msg m, long t)
    {
        if (Acabou) return; switch (m.a)
        {
            case "raq": if ((m.b?.Length ?? 0) <= 32 && raq.Gasta(t, 32, 32)) Manda(1 - i, J("raq", i, b: m.b)); return;
            case "bate":
                {
                    if (!bate.Gasta(t, 12, 12) || (m.b?.Length ?? 0) > 160 || !Numeros(m.b, 8, out var v)) return; bool saque = !lance; if (saque ? i != sacador || t < tSaque - 300 : i != vez || t - tBate < 200) return; if (Math.Abs(v[0]) > 1.7f || v[1] is < -.8f or > 1.7f || v[2] is < -1.75f or > -1.2f || v[5] <= 0 || v[3] * v[3] + v[4] * v[4] + v[5] * v[5] > 256 || Math.Abs(v[6]) > 1.5f || Math.Abs(v[7]) > 2.5f) return;
                    lance = true; vez = 1 - i; tBate = t; previsto = Preve(v, saque); Manda(vez, J("bate", i, saque ? 1 : 0, m.b)); return;
                }
            // só quem recebe decide: perdeu a bola (sempre vale) ou a bola do outro foi ruim (vale se não for claramente boa)
            case "ponto": if (!lance || i != vez || t - tBate < 150) return; Ponto(m.n == 1 && previsto != 1 ? i : 1 - i, (m.b?.Length ?? 0) <= 16 ? m.b : "", t); return;
        }
    }
    void Ponto(int quem, string por, long t)
    {
        lance = false; Pontos[quem]++; if ((Pontos[0] + Pontos[1]) % 2 == 0) sacador = 1 - sacador; tSaque = t + 1200; Todos(J("ponto", quem, Pontos[0] * 100 + Pontos[1], por, sacador.ToString())); if (Math.Max(Pontos[0], Pontos[1]) >= Meta && Math.Abs(Pontos[0] - Pontos[1]) >= 2) { Coloca(Pontos[0] > Pontos[1] ? 0 : 1); Fim(); }
    }
    void Coloca(int v) { L[v].pos = 1; L[1 - v].pos = 2; for (int i = 0; i < 2; i++) L[i].placar = Pontos[i].ToString(); }
    public override void Passo(long t) { if (Acabou) return; if (lance ? t - tBate > 8000 : t - tSaque > 20_000) Ponto(lance ? 1 - vez : 1 - sacador, "tempo", t); }
    public override void Saiu(int i, long t) { if (Acabou) return; Coloca(1 - i); Fim(Pontos[0] + Pontos[1] >= 4 ? "saiu" : "anulada"); }

    // ---------- a mesma física de TenisMesa.cs, no lado de quem bateu: 1 boa com folga, -1 ruim com folga, 0 na dúvida
    const double L_ = 1.37, W = .7625, Rede = .1525, R = .022, Chao = -.764, G = 9.8;
    public static int Preve(float[] v, bool saque) { int s = 0; foreach (var (k, h) in new[] { (1.0, 0.0), (1.012, 0.012), (.988, -.012) }) s += Cai(v, saque, k, h) ? 1 : -1; return s == 3 ? 1 : s == -3 ? -1 : 0; }
    static bool Cai(float[] q, bool saque, double k, double h)
    {
        double x = q[0], y = q[1], z = q[2], vx = q[3] * k, vy = q[4] + h * 3, vz = q[5] * k, topo = q[6], lado = q[7]; const double dt = 1 / 240.0; for (double t = 0; t < 5; t += dt)
        {
            double ay = -G * (1 + .32 * topo), z0 = z; x += vx * dt + .5 * lado * dt * dt; y += vy * dt + .5 * ay * dt * dt; z += vz * dt; vx += lado * dt; vy += ay * dt; if (z0 * z <= 0 && z0 != z && y < Rede + R * .5 && y > 0 && Math.Abs(x) < W + .15) return false; if (y < Chao + R) return false;
            if (vy >= 0 || y > R || y < -.06 || Math.Abs(x) > W + .01 || Math.Abs(z) > L_ + .01) continue; if (z < 0) { if (!saque) return false; saque = false; } else return !saque; y = R; vy *= -(topo > 0 ? .86 - .10 * topo : .86 - .04 * topo); vz *= 1 + (topo > 0 ? .14 : .26) * topo; vx += lado * .14; topo *= .5; lado *= .4;
        }
        return false;
    }
}

/// Vôlei: um computador (o Simulador) faz a partida e manda o retrato; os outros mandam comandos. Aqui se confere se o placar é possível.
public class ArbVolei : Arbitro
{
    public const int Meta = 7, Teto = 9, MinimoPonto = 3000; public readonly int[] Pontos = new int[2]; long ultimo, tFoto; Balde foto; Balde[] cmd = new Balde[4];
    public override void Comeca(long t) { Inicio = t + 1500; ultimo = Inicio - 1500; tFoto = Inicio + 4000; }
    public override void Recebe(int i, Msg m, long t)
    {
        if (Acabou) return; int tam = m.b?.Length ?? 0; switch (m.a)
        {
            case "foto": if (i == Simulador && tam is > 0 and <= 900 && foto.Gasta(t, 24, 24)) { tFoto = t; Todos(J("foto", m.n, m.m, m.b), i); } return; case "cmd": if (i != Simulador && tam is > 0 and <= 200 && cmd[i].Gasta(t, 32, 40)) Manda(Simulador, J("cmd", m.n, i, m.b)); return;
            case "ponto": if (i != Simulador || m.n is < 0 or > 1) return; Pontos[m.n]++; int a = Pontos[m.n], b = Pontos[1 - m.n]; bool fim = a >= Teto || a >= Meta && a - b >= 2; if (t - ultimo < MinimoPonto || m.m != Pontos[0] * 100 + Pontos[1]) { Fim("anulada"); return; } ultimo = t; Todos(J("ponto", m.n, m.m)); if (fim) { for (int k = 0; k < 4; k++) { L[k].pos = k / 2 == m.n ? 1 : 2; L[k].placar = Pontos[k / 2].ToString(); } Fim(); } return;
        }
    }
    public override void Passo(long t) { if (Acabou || Humanos < 2 || t - tFoto < 8000) return; tFoto = t; Passa(); }
    public override void Saiu(int i, long t) { base.Saiu(i, t); tFoto = t; }
}

/// Corrida: cada um move o seu veículo e avisa as boias. Aqui se conferem a ordem, o tempo mínimo entre elas e se o jogador está perto,
/// e se decide a posição pela hora da chegada (não por quem tem a internet mais rápida).
public class ArbCorrida : Arbitro
{
    public class Estado { public int passadas, pos; public float ultima, tempo = -1; } public Estado[] E; float primeira = -1; Balde robos; int chegaram;
    static float Vmax(string v) => v switch { "jetski" or "heli" => 15, "prancha" or "moto" => 13, _ => 12 }; float Limite => Vmax(Opcao) * 1.45f * 1.08f; Pista P => CorridaPercurso.De(Opcao); int N => P.Boias.Length; int Total => N * P.Voltas + 1;
    public override void Comeca(long t) { Inicio = t + 7000; E = L.Select(_ => new Estado()).ToArray(); }
    public float Relogio(long t) => (t - Inicio) / 1000f;
    /// O menor tempo possível entre duas passagens, cortando por dentro de todos os arcos.
    public float Minimo(int de, int ate) { float d = 0; for (int k = de; k < ate; k++) { if (k == 0) { d += 6; continue; } var a = P.Boias[(k - 1) % N]; var b = P.Boias[k % N]; d += Math.Max(5, MathF.Sqrt((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z)) - 12); } return d / Limite; }
    public override void Recebe(int i, Msg m, long t)
    {
        if (Acabou) return; switch (m.a)
        {
            case "robos": if (i == Simulador && (m.b?.Length ?? 0) is > 0 and <= 200 && robos.Gasta(t, 16, 16)) Todos(J("robos", b: m.b), i); return;
            case "boia":
                {
                    int q = m.m; if (q < 0 || q >= L.Length || L[q].saiu || (L[q].humano ? q != i : i != Simulador)) return; var e = E[q]; float r = Relogio(t); if (m.n <= e.passadas) { Manda(i, J("boia", e.passadas, q, f: e.ultima)); return; } if (m.n > Total || r < 0 || !float.IsFinite(m.f)) return; float f = Math.Clamp(m.f, r - 1.5f, r + .1f); if (f - e.ultima < Minimo(e.passadas, m.n)) return;
                    if (L[q].humano && Onde(q) is { } p) { var b = P.Boias[(m.n - 1) % N]; if ((p.x - b.x) * (p.x - b.x) + (p.z - b.z) * (p.z - b.z) > 60 * 60) return; }
                    e.passadas = m.n; e.ultima = f; Todos(J("boia", e.passadas, q, f: f)); if (e.passadas == Total) { e.tempo = f; if (primeira < 0) primeira = r; } return;
                }
        }
    }
    public override void Passo(long t)
    {
        if (Acabou) return; float r = Relogio(t); // espera um instante: a mensagem de quem chegou antes pode vir depois
        while (true) { int k = -1; for (int i = 0; i < E.Length; i++) if (E[i].tempo >= 0 && E[i].pos == 0 && r - E[i].tempo > 1.7f && (k < 0 || E[i].tempo < E[k].tempo)) k = i; if (k < 0) break; E[k].pos = L[k].pos = ++chegaram; L[k].placar = Hora(E[k].tempo); Todos(J("chegou", k, chegaram, f: E[k].tempo)); }
        bool falta = false; for (int i = 0; i < L.Length; i++) falta |= L[i].humano && E[i].pos == 0; if (falta && !(primeira >= 0 && r > primeira + 92) && r < 600) return; foreach (var i in Enumerable.Range(0, L.Length).Where(i => E[i].pos == 0).OrderBy(i => L[i].saiu).ThenByDescending(i => E[i].passadas)) L[i].pos = ++chegaram; Fim();
    }
    static string Hora(float s) => s.ToString("0.00", CultureInfo.InvariantCulture);
}

/// Duelo dos Elementos: a partida inteira roda aqui e cada um recebe só a própria mão. A carta de cada um só aparece quando os dois escolheram.
public class ArbDojo : Arbitro
{
    DojoRegras r; long abre, limite; readonly int[] faltas = new int[2]; int seq; const int Prazo = 22_000, Curto = 8_000, Cena = 3_300; public DojoRegras Regras => r;
    public override void Comeca(long t) { r = new DojoRegras(RandomNumberGenerator.GetInt32(int.MaxValue)); Inicio = t + 1500; Mostra(false); Abre(Inicio + 2000); }
    void Abre(long t) { abre = t; limite = t + (faltas[0] > 1 || faltas[1] > 1 ? Curto : Prazo); }
    void Mostra(bool lance)
    {
        seq++; string S(int[] v) => string.Join(',', v); var u = r.Ultimo; for (int i = 0; i < 2; i++) if (L[i].humano) Manda(i, J("dojo", r.Rodada, seq, l: new[] { string.Join(',', r.Maos[i].Select(c => c.id)), S(r.Selos[0]), S(r.Selos[1]), lance ? $"{u.a.id},{u.b.id},{u.venceu},{u.na},{u.nb}" : "", $"{(r.Forca[0] ? 1 : 0)},{(r.Forca[1] ? 1 : 0)},{(r.Virada ? 1 : 0)},{r.Vencedor}" }));
    }
    void Resolve(long t) { if (!r.Prontos) return; r.Resolve(); Mostra(true); if (r.Vencedor >= 0) { Coloca(r.Vencedor); Fim(); return; } Abre(t + Cena); }
    void Coloca(int v) { L[v].pos = 1; L[1 - v].pos = 2; for (int i = 0; i < 2; i++) L[i].placar = r.Selos[i].Sum().ToString(); }
    public override void Recebe(int i, Msg m, long t) { if (Acabou || m.a != "carta" || t < abre - 600 || !r.Escolhe(i, m.n)) return; faltas[i] = 0; Resolve(t); }
    public override void Passo(long t) { if (Acabou || t < limite) return; for (int i = 0; i < 2; i++) if (!r.Escolheu(i)) { if (++faltas[i] >= 4) { Ausente(i); return; } r.Escolhe(i, r.Pensa(i, 0)); } Resolve(t); }
    public override void Saiu(int i, long t) { if (Acabou) return; Coloca(1 - i); Fim(r.Rodada >= 2 ? "saiu" : "anulada"); }
}
