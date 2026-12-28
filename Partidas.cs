/// Jogos entre amigos da mesma sala: mesa, convite, começo, jogadas só entre os participantes e fim. Quem confere cada jogo está em Arbitros.cs.
/// Mensagens (classe Msg, sem campos novos). Do jogo: jogo (oi, hora, abre, muda, chama, entra, recusa, sai, comeca, pronto) e jogada.
/// Para o jogo: jogos, jogoconvite, mesa, mesafora, jogonega, jogoaviso, jogohora, jogocomeca, jogada, jogosaiu, jogofim.
/// Quem não mandou "jogo/oi" (jogo antigo) nunca recebe nada disto.
public partial class Jogador { public Partida partida; public bool jogos; public double pJogo = 90, pMesa = 12, pChama = 6; public long tJogo = Environment.TickCount64, tMesa = Environment.TickCount64, tChama = Environment.TickCount64; }

public class Partida
{
    public int id, nivel, lugares, vezes; public Sala sala; public Arbitro.Tipo tipo; public string opcao, local; public bool aberta; public long mexeu, tTodos; public Arbitro arb; public Jogador[] lugar = Array.Empty<Jogador>();
    /// Na ordem de chegada; o primeiro é quem manda na mesa.
    public readonly List<Jogador> gente = new(); public readonly HashSet<Jogador> prontos = new(); public readonly Dictionary<string, long> convites = new(); public bool Valendo => arb != null;
}

public partial class Mundo
{
    public const int MesasPorSala = 6, ConviteJogo = 60, MesaParada = 300; readonly List<Partida> partidas = new(); int nPartida;
    /// Só para os testes: tudo o que é das partidas anda mais depressa (relógio, robôs, prazos).
    static readonly double Pressa = double.TryParse(Environment.GetEnvironmentVariable("AQUARIA_PRESSA"), System.Globalization.CultureInfo.InvariantCulture, out var p) && p is >= 1 and <= 50 ? p : 1; static long TJogo => (long)(Environment.TickCount64 * Pressa);

    void PartidaOp(Jogador j, Msg m)
    {
        if (!Jogador.Gasta(ref j.pJogo, ref j.tJogo, 45, 90)) return; if ((m.a?.Length ?? 0) + (m.b?.Length ?? 0) + (m.c?.Length ?? 0) + (m.d?.Length ?? 0) > 1000 || m.l is { Length: > 0 }) return; var p = j.partida;
        if (m.t == "jogada") { if (p?.arb == null || p.arb.Acabou) return; int i = Array.IndexOf(p.lugar, j); if (i < 0 || !p.arb.L[i].humano) return; p.arb.Recebe(i, m, TJogo); Confere(p); return; }
        if (m.a == "hora") { j.Manda(new Msg { t = "jogohora", b = m.b, d = TJogo.ToString(), f = (float)Pressa }); return; } if (!Jogador.Gasta(ref j.pMesa, ref j.tMesa, 3, 12)) return; void Nao(string x) => j.Manda(new Msg { t = "jogonega", a = x, b = m.a, n = m.n });
        switch (m.a)
        {
            case "oi": j.jogos = true; j.Manda(Mesas(j.sala)); return;
            case "abre":
                {
                    if (p != null) { Nao("Você já está em uma mesa"); return; } var t = Array.Find(Arbitro.Tipos, x => x.nome == m.b); if (t == null || (m.d?.Length ?? 0) > 16) { Nao("O servidor ainda não conhece este jogo"); return; } if (partidas.Count(x => x.sala == j.sala) >= MesasPorSala) { Nao("Já há mesas demais nesta sala"); return; }
                    var local = m.d ?? ""; var ja = partidas.Find(x => x.sala == j.sala && x.tipo == t && x.local == local); if (ja != null) { Nao(ja.gente[0].conta.nome + " já está usando este lugar"); return; }
                    p = new Partida { id = ++nPartida, sala = j.sala, tipo = t, local = local, mexeu = TJogo }; Ajusta(p, m); partidas.Add(p); Senta(p, j); return;
                }
            case "muda": if (p == null || p.Valendo || p.gente[0] != j) return; Ajusta(p, m); if (p.lugares < p.gente.Count) p.lugares = p.tipo.tamanhos.Max(); MostraMesa(p); return;
            case "chama":
                {
                    if (p == null || p.Valendo) { Nao("Abra uma mesa primeiro"); return; } if (p.gente.Count >= p.lugares) { Nao("A mesa já está cheia"); return; } if (!Jogador.Gasta(ref j.pChama, ref j.tChama, .2, 6)) { Nao("Calma! Espere um pouco para convidar de novo"); return; }
                    if (m.b == "*") { if (TJogo < p.tTodos) { Nao("A sala já foi avisada. Espere um pouco"); return; } p.tTodos = TJogo + 30_000; p.aberta = true; int n = 0; foreach (var x in j.sala.Gente) if (x != j && x.jogos && x.partida == null && !Bloqueou(x.conta.chave, j.conta.chave)) { Chama(p, j, x); n++; } j.Manda(new Msg { t = "jogoaviso", a = "sala", n = n }); Mesas_(p.sala); return; }
                    var nome = Regras.Nome(m.b); if (nome != null) nome = Existe(nome); if (nome == null || nome == j.conta.nome) { Nao("Ninguém com esse nome joga aqui"); return; } var ele = nome.ToLowerInvariant(); ligados.TryGetValue(ele, out var o);
                    if (o == null) { Nao("Essa pessoa não está jogando agora"); return; } if (o.sala != j.sala && !Relacao(j.conta.chave, ele, 1)) { Nao("Essa pessoa está em outra sala"); return; } if (!o.jogos) { Nao("O jogo dessa pessoa é antigo e não recebe convites"); return; } if (o.partida == p) { Nao("Essa pessoa já está na mesa"); return; } if (o.partida != null) { Nao("Essa pessoa já está em outra mesa"); return; }
                    if (p.convites.TryGetValue(ele, out var ate) && ate - ConviteJogo * 1000 + 10_000 > TJogo) { Nao("Você acabou de convidar essa pessoa"); return; } // quem bloqueou não recebe nada, e quem convidou não fica sabendo
                    if (Bloqueou(ele, j.conta.chave)) p.convites[ele] = TJogo + ConviteJogo * 1000; else Chama(p, j, o); j.Manda(new Msg { t = "jogoaviso", a = "convidado", b = nome }); return;
                }
            case "entra":
                {
                    var q = partidas.Find(x => x.id == m.n); var eu = j.conta.chave; if (q != null && q == p) return; bool convidado = q != null && q.convites.TryGetValue(eu, out var ate) && ate > TJogo; if (q == null || !convidado && !(q.aberta && q.sala == j.sala) || Bloqueou(q.gente[0].conta.chave, eu)) { Nao("Esse convite não vale mais"); return; }
                    if (p != null) { Nao("Você já está em uma mesa"); return; } if (q.Valendo) { Nao("Essa partida já começou"); return; } if (q.gente.Count >= q.lugares) { Nao("A mesa já está cheia"); return; } if (!MudaSala(j, q.sala)) { Nao($"A sala {q.sala.n} está cheia"); return; } Senta(q, j); return;
                }
            case "recusa": { var q = partidas.Find(x => x.id == m.n); if (q != null && q.convites.Remove(j.conta.chave) && q.gente[0].jogos) q.gente[0].Manda(new Msg { t = "jogoaviso", a = "naovai", b = j.conta.nome }); return; }
            case "sai": SaiPartida(j); return;
            case "pronto": if (p != null && p.prontos.Add(j)) { p.mexeu = TJogo; if (!p.Valendo) MostraMesa(p); } return;
            case "comeca":
                if (p == null || p.Valendo || p.gente[0] != j) return; if (p.gente.Count(x => p.prontos.Contains(x) || x == j) < p.tipo.minimo) { Nao("Espere mais alguém entrar"); return; } p.prontos.Add(j); foreach (var x in p.gente.Where(x => !p.prontos.Contains(x)).ToArray()) { x.Manda(new Msg { t = "mesafora", a = "O grupo começou outra partida sem você" }); x.partida = null; p.gente.Remove(x); }
                Comeca(p); return;
        }
    }
    static void Ajusta(Partida p, Msg m) { p.opcao = p.tipo.opcoes.Contains(m.c ?? "") ? m.c ?? "" : p.tipo.opcoes[0]; p.nivel = Math.Clamp(m.m, 0, 2); p.lugares = p.tipo.tamanhos.Contains(m.n) ? m.n : p.tipo.tamanhos[0]; p.mexeu = TJogo; }
    void Chama(Partida p, Jogador de, Jogador para) { p.mexeu = TJogo; p.convites[para.conta.chave] = TJogo + ConviteJogo * 1000; para.Manda(new Msg { t = "jogoconvite", a = de.conta.nome, b = p.tipo.nome, c = p.opcao, d = p.local, n = p.id, m = ConviteJogo, f = p.sala.n, l = p.gente.Select(x => x.conta.nome).ToArray() }); }
    void Senta(Partida p, Jogador j) { p.gente.Add(j); p.prontos.Add(j); p.convites.Remove(j.conta.chave); p.mexeu = TJogo; j.partida = p; MostraMesa(p); Mesas_(p.sala); }
    void MostraMesa(Partida p) { var l = new List<string>(); foreach (var x in p.gente) { l.Add(x.conta.nome); l.Add(x.id.ToString()); l.Add(p.prontos.Contains(x) ? "1" : "0"); } var m = new Msg { t = "mesa", n = p.id, a = p.tipo.nome, b = p.opcao, c = p.gente[0].conta.nome, d = p.local, m = p.nivel, f = p.lugares, l = l.ToArray() }; foreach (var x in p.gente) x.Manda(m); }
    /// As mesas da sala, de 9 em 9: número, jogo, local, 1 se está valendo, quem abriu, opção, lugares, 1 se é aberta à sala, e quem está nela (números na sala, na ordem dos lugares; 0 é robô).
    Msg Mesas(Sala s) { var l = new List<string>(); foreach (var p in partidas) if (p.sala == s) l.AddRange(new[] { p.id.ToString(), p.tipo.nome, p.local, p.Valendo ? "1" : "0", p.gente[0].conta.nome, p.opcao, p.lugares.ToString(), p.aberta ? "1" : "0", string.Join(',', p.Valendo ? p.lugar.Select(x => x?.id ?? 0) : p.gente.Select(x => x.id)) }); return new Msg { t = "jogos", l = l.ToArray() }; }
    void Mesas_(Sala s) { var b = J.Bytes(Mesas(s)); foreach (var j in s.Gente) if (j.jogos) j.Manda(b, true); }

    void Comeca(Partida p)
    {
        // a cada nova partida do mesmo grupo a ordem dos lugares roda, para ninguém começar sempre
        int g = p.gente.Count, n = p.lugares; p.lugar = new Jogador[n]; for (int i = 0; i < g; i++) p.lugar[Lugar(p, i, g)] = p.gente[(i + p.vezes) % g]; p.vezes++; var a = p.tipo.novo(); a.L = p.lugar.Select(x => new LugarJogo { nome = x?.conta.nome ?? "", humano = x != null }).ToArray(); a.Nivel = p.nivel; a.Opcao = p.opcao; a.Semente = System.Security.Cryptography.RandomNumberGenerator.GetInt32(1, int.MaxValue); a.Simulador = Array.IndexOf(p.lugar, p.gente[0]);
        // o começo vai antes de qualquer jogada: o que o árbitro mandar enquanto prepara espera na fila
        var fila = new List<(int, Msg)>(); a.Para = (i, m) => fila.Add((i, m)); a.Onde = i => p.lugar[i]?.estado is { Length: >= 12 } e ? (BitConverter.ToSingle(e, 0), BitConverter.ToSingle(e, 8)) : null; a.Ausente = i => { var x = p.lugar[i]; if (x == null) return; x.Manda(new Msg { t = "mesafora", a = "Você ficou parado e um robô assumiu o seu lugar" }); SaiPartida(x); };
        p.arb = a; p.prontos.Clear(); p.convites.Clear(); a.Comeca(TJogo); var l = new List<string>(); for (int i = 0; i < n; i++) { l.Add(a.L[i].nome); l.Add((p.lugar[i]?.id ?? 0).ToString()); } var com = new Msg { t = "jogocomeca", n = p.id, m = a.Semente, d = a.Inicio.ToString(), a = p.tipo.nome, b = p.opcao, c = p.local, f = p.nivel, l = l.ToArray(), };
        for (int i = 0; i < n; i++) p.lugar[i]?.Manda(com); foreach (var x in p.lugar) x?.Manda(new Msg { t = "jogada", a = "dono", n = a.Simulador }); a.Para = (i, m) => p.lugar[i]?.Manda(m); foreach (var (i, m) in fila) a.Para(i, m); Mesas_(p.sala);
    }
    /// No vôlei a opção diz se os amigos jogam no mesmo time (0 e 1) ou um contra o outro (0 e 2).
    static int Lugar(Partida p, int i, int g) => p.tipo.nome == "volei" && p.opcao == "contra" ? new[] { 0, 2, 1, 3 }[i] : i;

    /// Acabou? Conta para todos e volta a ser mesa, com o mesmo grupo.
    void Confere(Partida p)
    {
        var a = p.arb; if (a == null || !a.Acabou) return; p.arb = null; p.mexeu = TJogo; var l = new List<string>(); foreach (var x in a.L) { l.Add(x.nome); l.Add(x.pos.ToString()); l.Add(x.placar); l.Add(x.saiu ? "1" : "0"); } var m = new Msg { t = "jogofim", n = p.id, a = a.Motivo, l = l.ToArray() }; foreach (var x in p.gente) x.Manda(m); p.lugar = Array.Empty<Jogador>(); if (p.gente.Count == 0) partidas.Remove(p); else MostraMesa(p); Mesas_(p.sala);
    }
    /// Saiu porque quis, caiu ou trocou de sala. O robô assume (Maré, vôlei), o barco some (corrida) ou a partida acaba (tênis).
    void SaiPartida(Jogador j)
    {
        var p = j.partida; if (p == null) return; j.partida = null; p.gente.Remove(j); p.prontos.Remove(j); p.mexeu = TJogo; int i = Array.IndexOf(p.lugar, j); if (i >= 0) p.lugar[i] = null; if (j.sala != null) j.Manda(new Msg { t = "mesafora" });
        if (p.gente.Count == 0) { p.arb = null; partidas.Remove(p); Mesas_(p.sala); return; }
        if (p.arb is { Acabou: false } a && i >= 0) { a.L[i].humano = false; a.L[i].saiu = true; foreach (var x in p.gente) x.Manda(new Msg { t = "jogosaiu", n = i, a = j.conta.nome }); a.Saiu(i, TJogo); Confere(p); } if (!p.Valendo) MostraMesa(p); Mesas_(p.sala);
    }
    void PassaPartidas()
    {
        if (partidas.Count == 0) return; long t = TJogo; foreach (var p in partidas.ToArray())
        {
            if (p.Valendo) { p.arb.Passo(t); Confere(p); continue; } foreach (var k in p.convites.Where(c => c.Value < t).Select(c => c.Key).ToArray()) p.convites.Remove(k);
            if (t - p.mexeu > MesaParada * 1000) { foreach (var x in p.gente.ToArray()) { x.Manda(new Msg { t = "mesafora", a = "A mesa fechou: ninguém mexeu nela por 5 minutos" }); x.partida = null; } p.gente.Clear(); partidas.Remove(p); Mesas_(p.sala); }
        }
    }
}
