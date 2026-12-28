using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;

public class Conta { public Carteira carteira; public string chave, nome, blocos = ""; public int vaga = -1; public readonly Dictionary<string, string> guardado = new(); public bool TemIlha => vaga >= 0; }
public class Sala { public int n; public Jogador[] lugar; public readonly string[] ilhas = new string[Regras.Vagas]; public IEnumerable<Jogador> Gente => lugar.Where(x => x != null); public int Quantos => lugar.Count(x => x != null); }

/// Quem está ligado. As mensagens saem por uma fila própria, para um computador lento não segurar os outros.
public partial class Jogador
{
    public Conta conta; public Sala sala; public int id, quer; public string casa = ""; public byte[] estado; public bool mudou, naFila; public long visto = Environment.TickCount64; public double fala = 4, eventos = 30, codigo = 3; public long tCodigo = Environment.TickCount64, tFala = Environment.TickCount64, tEv = Environment.TickCount64;
    public readonly Channel<(byte[] b, bool texto)> saida = Channel.CreateBounded<(byte[], bool)>(new BoundedChannelOptions(600) { SingleReader = true, FullMode = BoundedChannelFullMode.Wait }); public readonly CancellationTokenSource fim = new();
    public void Manda(Msg m) => Manda(J.Bytes(m), true); public void Manda(byte[] b, bool texto) { if (!saida.Writer.TryWrite((b, texto))) fim.Cancel(); }
    public void Recusa(string motivo) { Manda(new Msg { t = "nega", a = motivo }); saida.Writer.TryComplete(); }
    public static bool Gasta(ref double saldo, ref long t, double porSeg, double max) { long a = Environment.TickCount64; saldo = Math.Min(max, saldo + (a - t) * porSeg / 1000); t = a; if (saldo < 1) return false; saldo--; return true; }
}

/// O mundo inteiro anda em um laço só: tudo o que muda dado passa por Pede(), um de cada vez, então dois jogadores nunca compram o mesmo quarto.
public partial class Mundo
{
    readonly Banco db; readonly Channel<Action> fila = Channel.CreateUnbounded<Action>(new() { SingleReader = true }); readonly Sala[] salas; readonly Dictionary<string, Jogador> ligados = new(); readonly List<Jogador> espera = new(); readonly Dictionary<string, Casa> casas = new(); readonly Dictionary<string, Conta> contas = new();
    readonly DateTime inicio = DateTime.UtcNow; readonly int porSala; public int MinutosDia = 24, BolhasIniciais = 50; public volatile string Resumo = "{}";
    public Mundo(Banco b, int nSalas, int porSala)
    {
        db = b; this.porSala = Math.Clamp(porSala, 1, 16); salas = Enumerable.Range(1, Math.Clamp(nSalas, 1, 20)).Select(i => new Sala { n = i, lugar = new Jogador[this.porSala] }).ToArray(); foreach (var r in db.Le("SELECT dados FROM casa")) { var c = J.Casa(r[0]); casas[c.id] = c; } Conta_();
        TabelasContatos();
    }
    public Task<T> Pede<T>(Func<T> f) { var t = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously); fila.Writer.TryWrite(() => { try { t.SetResult(f()); } catch (Exception e) { t.SetException(e); } }); return t.Task; }
    public Task Pede(Action f) => Pede(() => { f(); return 0; });

    public async Task Anda(CancellationToken c)
    {
        const int passo = 83; long prox = Environment.TickCount64 + passo, limpa = 0; try { while (true)
        {
            while (fila.Reader.TryRead(out var f)) f(); long t = Environment.TickCount64; if (t >= prox) { prox = Math.Max(prox + passo, t); try { Espalha(); if (t > limpa) { limpa = t + 5000; Limpa(t); } } catch (Exception e) { Console.WriteLine("erro no laço: " + e); } }
            using var l = CancellationTokenSource.CreateLinkedTokenSource(c); l.CancelAfter((int)Math.Max(1, prox - Environment.TickCount64)); try { await fila.Reader.WaitToReadAsync(l.Token); } catch (OperationCanceledException) { c.ThrowIfCancellationRequested(); }
        } } catch (OperationCanceledException) { } foreach (var j in ligados.Values.Concat(espera).ToArray()) j.Recusa("O servidor está reiniciando. Volte em um minuto."); while (fila.Reader.TryRead(out var f)) f();
    }
    /// Junta a posição de quem se mexeu em um pacote só por sala.
    void Espalha()
    {
        PassaPartidas();
        foreach (var s in salas) { int n = 1; foreach (var j in s.Gente) if (j.mudou) n += 2 + j.estado.Length; if (n == 1) continue; var b = new byte[n]; b[0] = 1; n = 1; foreach (var j in s.Gente) if (j.mudou) { b[n++] = (byte)j.id; b[n++] = (byte)j.estado.Length; j.estado.CopyTo(b, n); n += j.estado.Length; j.mudou = false; } foreach (var j in s.Gente) if (j.saida.Reader.Count < 60) j.Manda(b, false); }
    }
    void Limpa(long t) { foreach (var j in ligados.Values.Concat(espera).ToArray()) if (t - j.visto > 35_000) { j.fim.Cancel(); Sai(j); } foreach (var j in ligados.Values) if (j.conta.carteira.Passou(Relogio)) Acerta(j.conta, j); db.Copia(); Conta_(); }
    void Conta_() => Resumo = JsonSerializer.Serialize(new { ok = true, protocolo = Regras.Protocolo, salas = salas.Select(s => s.Quantos), porSala, fila = espera.Count });

    // ---------- contas
    static string Hash(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));
    /// O nome como foi criado, ou null se ninguém usa.
    public string Existe(string nome) { var r = db.Le("SELECT nome FROM conta WHERE chave=?", nome.ToLowerInvariant()); return r.Count == 0 ? null : r[0][0]; }
    public string DoToken(string token) { var r = db.Le("SELECT c.nome FROM token t JOIN conta c ON c.chave=t.conta WHERE t.hash=?", Hash(token)); return r.Count == 0 ? null : r[0][0]; }
    public string NovoToken(string nome) { var k = nome.ToLowerInvariant(); var t = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)); db.Faz("INSERT INTO token VALUES(?,?,?)", Hash(t), k, Agora); db.Faz("DELETE FROM token WHERE conta=? AND hash NOT IN (SELECT hash FROM token WHERE conta=? ORDER BY quando DESC, rowid DESC LIMIT 5)", k, k); return t; }
    public bool Cria(string nome) { if (Existe(nome) != null) return false; db.Faz("INSERT INTO conta(chave,nome,criada,visto) VALUES(?,?,?,?)", nome.ToLowerInvariant(), nome, Agora, Agora); return true; }
    /// Código para ligar outro computador à conta: 8 letras, vale 10 minutos, uma vez só, e morre depois de 5 erros.
    public static string NovoCodigo(Banco db, string nome) { const string L = "ABCDEFGHJKMNPQRSTUVWXYZ23456789"; var c = RandomNumberGenerator.GetString(L, 8); db.Faz("INSERT OR REPLACE INTO codigo VALUES(?,?,?,0)", nome.ToLowerInvariant(), Hash(c), DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 600); return c[..4] + "-" + c[4..]; }
    public string UsaCodigo(string nome, string codigo)
    {
        var k = nome.ToLowerInvariant(); var r = db.Le("SELECT hash, ate, erros FROM codigo WHERE conta=?", k); if (r.Count == 0) return null; if (long.Parse(r[0][1]) < DateTimeOffset.UtcNow.ToUnixTimeSeconds() || int.Parse(r[0][2]) >= 5) { db.Faz("DELETE FROM codigo WHERE conta=?", k); return null; }
        var limpo = new string(codigo.ToUpperInvariant().Where(char.IsAsciiLetterOrDigit).ToArray()); if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Hash(limpo)), Encoding.ASCII.GetBytes(r[0][0]))) { db.Faz("UPDATE codigo SET erros=erros+1 WHERE conta=?", k); return null; } db.Faz("DELETE FROM codigo WHERE conta=?", k); return Existe(nome);
    }
    // ---------- Bolhas
    static long Relogio => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds(); void GravaCarteira(Conta c) => db.Faz("INSERT INTO carteira VALUES(?,?) ON CONFLICT(conta) DO UPDATE SET dados=excluded.dados", c.chave, c.carteira.Texto());
    void Guarda(Conta c, string k, string v) { c.guardado[k] = v; db.Faz("INSERT INTO guardado VALUES(?,?,?) ON CONFLICT(conta,chave) DO UPDATE SET valor=excluded.valor", c.chave, k, v); }
    /// Desfaz o que passou do possível e conta para o jogo como ficou.
    void Acerta(Conta c, Jogador j)
    {
        string a = c.guardado.GetValueOrDefault("aq_inventario", ""), b = c.guardado.GetValueOrDefault("aq_veiculos", ""); if (!c.carteira.Corrige(ref a, ref b, Relogio)) return; db.Junto(() => { Guarda(c, "aq_inventario", a); if (b != "") Guarda(c, "aq_veiculos", b); GravaCarteira(c); }); Console.WriteLine("Bolhas corrigidas em uma conta"); j?.Manda(new Msg { t = "saldo", l = b == "" ? new[] { "aq_inventario", a } : new[] { "aq_inventario", a, "aq_veiculos", b } });
    }
    static long Agora => DateTimeOffset.UtcNow.ToUnixTimeSeconds();
    Conta Abre(string nome)
    {
        var k = nome.ToLowerInvariant(); if (contas.TryGetValue(k, out var c)) return c; var r = db.Le("SELECT nome, vaga, blocos FROM conta WHERE chave=?", k); if (r.Count == 0) return null; c = new Conta { chave = k, nome = r[0][0], vaga = int.Parse(r[0][1]), blocos = r[0][2] }; foreach (var x in db.Le("SELECT chave, valor FROM guardado WHERE conta=?", k)) c.guardado[x[0]] = x[1]; var w = db.Le("SELECT dados FROM carteira WHERE conta=?", k); c.carteira = w.Count > 0 ? Carteira.De(w[0][0]) : Carteira.Antiga(c.guardado.GetValueOrDefault("aq_inventario", ""), c.guardado.GetValueOrDefault("aq_veiculos", ""), BolhasIniciais); return contas[k] = c;
    }

    // ---------- entrar e sair
    public void Entra(Jogador j, string nome, string token)
    {
        var c = Abre(nome); if (ligados.TryGetValue(c.chave, out var velho)) { velho.Recusa("Sua conta entrou em outro computador."); Sai(velho); } foreach (var e in espera.Where(x => x.conta == c).ToArray()) { e.Recusa("Sua conta entrou em outro computador."); espera.Remove(e); }
        j.conta = c; j.Manda(new Msg { t = "conta", a = c.nome, d = token }); db.Faz("UPDATE conta SET visto=? WHERE chave=?", Agora, c.chave); if (!Senta(j)) { j.naFila = true; espera.Add(j); Fila(); }
    }
    void Fila() { for (int i = 0; i < espera.Count; i++) espera[i].Manda(new Msg { t = "fila", n = i + 1 }); }
    /// Sala pedida, se tiver lugar; senão a mais cheia que ainda cabe gente, para os amigos se encontrarem.
    bool Senta(Jogador j)
    {
        var s = salas.FirstOrDefault(x => x.n == j.quer && x.Quantos < porSala) ?? salas.Where(x => x.Quantos < porSala).OrderByDescending(x => x.Quantos).FirstOrDefault(); if (s == null) return false;
        int k = Array.IndexOf(s.lugar, null); s.lugar[k] = j; j.id = k + 1; j.sala = s; j.naFila = false; j.casa = ""; ligados[j.conta.chave] = j; var c = j.conta; var g = new List<string>(); foreach (var (a, b) in c.guardado) { g.Add(a); g.Add(b); }
        j.Manda(new Msg { t = "ola", a = c.nome, n = j.id, m = s.n, f = Hora, l = g.ToArray(), d = FormattableString.Invariant($"{MinutosDia}|{(DateTime.UtcNow - inicio).TotalSeconds % 7200:0.000}") }); j.Manda(new Msg { t = "casas", l = casas.Values.Select(J.De).ToArray() });
        if (c.TemIlha) PoeIlha(s, c); for (int i = 0; i < Regras.Vagas; i++) if (s.ilhas[i] != null) j.Manda(DaIlha(s, i)); foreach (var o in s.Gente) if (o != j) { j.Manda(Gente(o)); o.Manda(Gente(j)); if (o.estado != null) j.Manda(new byte[] { 1, (byte)o.id, (byte)o.estado.Length }.Concat(o.estado).ToArray(), false); } Lista(); Conta_(); return true;
    }
    static Msg Gente(Jogador j) => new() { t = "gente", n = j.id, a = j.conta.nome, b = j.conta.guardado.GetValueOrDefault("aq_aparencia", ""), c = j.casa };
    float Hora => (float)((14.5 + (DateTime.UtcNow - inicio).TotalMinutes * 24 / MinutosDia) % 24);
    void Todos(Sala s, Msg m, Jogador menos = null) { var b = J.Bytes(m); foreach (var j in s.Gente) if (j != menos) j.Manda(b, true); }
    void Todos(Msg m) { var b = J.Bytes(m); foreach (var j in ligados.Values) j.Manda(b, true); }
    /// Quem está online em todas as salas: nome e sala, para o celular.
    void Lista() { var l = new List<string>(); foreach (var j in ligados.Values) { l.Add(j.conta.nome); l.Add(j.sala.n.ToString()); } Todos(new Msg { t = "online", l = l.ToArray(), n = salas.Length, m = porSala }); }
    public void Sai(Jogador j)
    {
        j.saida.Writer.TryComplete(); if (espera.Remove(j)) { Fila(); return; } var s = j.sala; if (s == null || s.lugar[j.id - 1] != j) return; s.lugar[j.id - 1] = null; j.sala = null; Acerta(j.conta, null); if (ligados.GetValueOrDefault(j.conta.chave) == j) ligados.Remove(j.conta.chave); if (j.conta.chave != null && !ligados.ContainsKey(j.conta.chave)) contas.Remove(j.conta.chave); Todos(s, new Msg { t = "foi", n = j.id });
        while (espera.Count > 0 && Senta(espera[0])) { espera.RemoveAt(0); Fila(); } Lista(); Conta_();
        SaiuContatos(j);
        SaiPartida(j);
    }

    // ---------- ilhas: cada sala tem 16 locais. A ilha fica no local preferido do dono; se estiver ocupado, vai para outro livre.
    // Quem saiu deixa a ilha no mar até alguém precisar do lugar, então sempre cabe a de quem está jogando.
    Msg DaIlha(Sala s, int v) { var k = s.ilhas[v]; var c = k == null ? null : Abre(k); var m = new Msg { t = "ilha", n = v, a = c?.nome ?? "", b = c?.blocos ?? "", m = k != null && ligados.TryGetValue(k, out var d) && d.sala == s ? 1 : 0 }; if (k != null && !ligados.ContainsKey(k)) contas.Remove(k); return m; }
    void PoeIlha(Sala s, Conta c)
    {
        int ja = Array.IndexOf(s.ilhas, c.chave); if (ja >= 0) { Todos(s, DaIlha(s, ja)); return; } bool Aqui(string k) => ligados.TryGetValue(k, out var d) && d.sala == s; int v = s.ilhas[c.vaga] == null ? c.vaga : -1; if (v < 0) v = Array.IndexOf(s.ilhas, null); if (v < 0) v = !Aqui(s.ilhas[c.vaga]) ? c.vaga : Array.FindIndex(s.ilhas, k => !Aqui(k)); if (v < 0) return; s.ilhas[v] = c.chave; Todos(s, DaIlha(s, v));
    }
    static bool BlocosOk(string s) { if (s.Length > 260_000) return false; if (s == "") return true; try { using var d = JsonDocument.Parse(s); return d.RootElement.ValueKind == JsonValueKind.Object && d.RootElement.TryGetProperty("blocos", out var b) && b.ValueKind == JsonValueKind.Array && b.GetArrayLength() <= 2500; } catch (JsonException) { return false; } }
    void Ilha(Jogador j, Msg m)
    {
        var c = j.conta; var s = j.sala; void Nao(string x) { j.Manda(new Msg { t = "ilhanega", a = x, c = m.a, n = m.n }); for (int i = 0; i < Regras.Vagas; i++) j.Manda(DaIlha(s, i)); } int onde = Array.IndexOf(s.ilhas, c.chave); if (m.a is "compra" or "muda") { if (m.n is < 0 or >= Regras.Vagas) return; if (m.a == "compra" == c.TemIlha) { Nao(c.TemIlha ? "Você já tem uma ilha" : "Você ainda não tem ilha"); return; } if (s.ilhas[m.n] != null) { Nao("Este local já tem dono"); return; } if (!c.carteira.Paga(m.a == "compra" ? Precos.Ilha : Precos.MudaIlha, Relogio)) { Nao("Faltam Bolhas"); return; } GravaCarteira(c); if (onde >= 0) { s.ilhas[onde] = null; Todos(s, DaIlha(s, onde)); } c.vaga = m.n; db.Faz("UPDATE conta SET vaga=? WHERE chave=?", c.vaga, c.chave); s.ilhas[m.n] = c.chave; Todos(s, DaIlha(s, m.n)); }
        else if (m.a == "blocos" && c.TemIlha && onde >= 0 && BlocosOk(m.b ?? "")) { if (Carteira.Obra(c.blocos, m.b) is not { } ob) return; if (ob.paga > 0 && !c.carteira.Paga(ob.paga, Relogio)) { Nao("Faltam Bolhas"); return; } c.carteira.Volta(ob.volta); GravaCarteira(c); c.blocos = m.b ?? ""; db.Faz("UPDATE conta SET blocos=? WHERE chave=?", c.blocos, c.chave); Todos(s, DaIlha(s, onde), j); }
    }

    // ---------- casas: as mesmas regras do jogo, conferidas aqui
    enum Acesso { Entrar, Usar, Decorar, Visitas }
    static bool Pode(Casa c, string eu, Acesso a) { if (c.dono == eu) return true; var m = c.moradores.Find(x => x.nome == eu && x.aceitou); if (m != null) return m.pode[(int)a]; return a == Acesso.Entrar && (c.porta == 0 || c.visitas.Contains(eu)); }
    void Grava(Casa c) { casas[c.id] = c; db.Faz("INSERT INTO casa VALUES(?,?) ON CONFLICT(id) DO UPDATE SET dados=excluded.dados", c.id, J.De(c)); Todos(new Msg { t = "casa", a = J.De(c) }); }
    void CasaOp(Jogador j, Msg m)
    {
        string eu = j.conta.nome, id = m.b ?? ""; casas.TryGetValue(id, out var c); void Nao(string x) { j.Manda(new Msg { t = "casanega", a = x, b = id, c = m.a }); j.Manda(c != null ? new Msg { t = "casa", a = J.De(c) } : new Msg { t = "casafora", a = id }); }
        if (m.a == "compra") { if (!Regras.Endereco(id, out var p, out int b) || b >= Regras.Blocos(casas.Values, p)) { Nao("Este endereço ainda não abriu"); return; } if (c != null) { Nao("Este quarto já tem dono"); return; } if (casas.Values.Count(x => x.dono == eu) >= Regras.CasasPorConta) { Nao($"O limite é de {Regras.CasasPorConta} quartos por pessoa"); return; } if (!j.conta.carteira.Paga(Precos.Casa(id), Relogio)) { Nao("Faltam Bolhas"); return; } GravaCarteira(j.conta); Grava(new Casa { id = id, dono = eu }); return; }
        if (c == null) { Nao("Este quarto não tem dono"); return; } bool dono = c.dono == eu; var quem = c.moradores.Find(x => x.nome == m.c);
        switch (m.a)
        {
            case "devolve": if (!dono) goto default; casas.Remove(id); db.Junto(() => { db.Faz("DELETE FROM casa WHERE id=?", id); db.Faz("DELETE FROM quarto WHERE id=?", id); }); j.conta.carteira.Volta(Precos.Casa(id) / 2); GravaCarteira(j.conta); Todos(new Msg { t = "casafora", a = id }); return;
            case "porta": if (!dono && !Pode(c, eu, Acesso.Decorar)) goto default; c.porta = Math.Clamp(m.n, 0, 2); break;
            case "convida": { var nome = Regras.Nome(m.c); if (!dono || nome == null || c.moradores.Count >= 8) goto default; nome = Existe(nome); if (nome == null) { Nao("Ninguém com esse nome joga aqui"); return; } if (nome == eu || c.moradores.Exists(x => x.nome == nome)) goto default; c.moradores.Add(new Morador { nome = nome }); } break;
            case "aceita": { var x = c.moradores.Find(y => y.nome == eu); if (x == null) goto default; x.aceitou = true; } break;
            case "tira": if (quem == null || !dono && m.c != eu) goto default; c.moradores.Remove(quem); break;
            case "permite": if (!dono || quem == null || m.p?.Length != 4) goto default; quem.pode = m.p; break;
            case "pede": if (c.porta == 2 || Pode(c, eu, Acesso.Entrar) || c.pedidos.Contains(eu) || c.pedidos.Count >= 20) goto default; c.pedidos.Add(eu); break;
            case "responde": if (!Pode(c, eu, Acesso.Visitas) || !c.pedidos.Remove(m.c ?? "")) goto default; if (m.n == 1) c.visitas.Add(m.c); break;
            case "embora": if (!Pode(c, eu, Acesso.Visitas)) goto default; c.visitas.Clear(); break;
            default: Nao(""); return;
        }
        Grava(c);
    }

    // ---------- mensagens de quem já está na sala
    public void Estado(Jogador j, byte[] b) { j.visto = Environment.TickCount64; if (j.sala == null) return; j.estado = b; j.mudou = true; }
    public void Chegou(Jogador j, Msg m)
    {
        j.visto = Environment.TickCount64; if (j.sala == null || m?.t == null) return; var c = j.conta;
        switch (m.t)
        {
            case "salva": { var v = m.b ?? ""; if (v.Length > Regras.Limite(m.a ?? "")) return; if (m.a is "aq_inventario" or "aq_veiculos") { if (!(m.a == "aq_inventario" ? c.carteira.Inventario(v, Relogio) : c.carteira.Veiculos(v, Relogio))) return; db.Junto(() => { Guarda(c, m.a, v); GravaCarteira(c); }); return; } Guarda(c, m.a, v); if (m.a == "aq_aparencia") Todos(j.sala, Gente(j), j); } break;
            case "codigo": if (Jogador.Gasta(ref j.codigo, ref j.tCodigo, .1, 3)) j.Manda(new Msg { t = "codigo", a = NovoCodigo(db, c.nome), n = 10 }); break;
            case "fala": { var x = Regras.Fala(m.a); if (x != "" && Jogador.Gasta(ref j.fala, ref j.tFala, 1, 4)) Todos(j.sala, new Msg { t = "fala", n = j.id, a = x, b = c.nome }); } break;
            case "ev": if ((m.a?.Length ?? 0) <= 24 && (m.b?.Length ?? 0) <= 200 && Jogador.Gasta(ref j.eventos, ref j.tEv, 15, 30)) Todos(j.sala, new Msg { t = "ev", n = j.id, a = m.a, b = m.b }, j); break;
            case "amigo": ContatoOp(j, m); break; case "sms": SmsOp(j, m); break;
            case "jogo": case "jogada": PartidaOp(j, m); break;
            case "casa": CasaOp(j, m); break;
            case "ilha": Ilha(j, m); break;
            case "dentro": j.casa = (m.a ?? "").Length <= 40 ? m.a ?? "" : ""; Todos(j.sala, new Msg { t = "dentro", n = j.id, a = j.casa }, j); break;
            case "quarto": { if (!casas.TryGetValue(m.a ?? "", out var k) || !Pode(k, c.nome, Acesso.Entrar)) { j.Manda(new Msg { t = "quarto", a = m.a, n = -1 }); return; } var r = db.Le("SELECT texto FROM quarto WHERE id=?", k.id); j.Manda(new Msg { t = "quarto", a = k.id, b = r.Count > 0 ? r[0][0] : "", n = 1 }); } break;
            case "guardaquarto": { if (!casas.TryGetValue(m.a ?? "", out var k) || !Pode(k, c.nome, Acesso.Usar) || (m.b?.Length ?? 0) is 0 or > 200_000) return; db.Faz("INSERT INTO quarto VALUES(?,?) ON CONFLICT(id) DO UPDATE SET texto=excluded.texto", k.id, m.b); foreach (var o in ligados.Values) if (o != j && o.casa == k.id) o.Manda(new Msg { t = "quarto", a = k.id, b = m.b, n = 2 }); } break;
            case "sala": { var s = salas.FirstOrDefault(x => x.n == m.n); if (s == null || s == j.sala) return; if (s.Quantos >= porSala) { j.Manda(new Msg { t = "aviso", a = "Essa sala está cheia" }); return; } SaiPartida(j); var velha = j.sala; velha.lugar[j.id - 1] = null; Todos(velha, new Msg { t = "foi", n = j.id }); j.quer = m.n; j.estado = null; j.mudou = false; Senta(j); while (espera.Count > 0 && Senta(espera[0])) { espera.RemoveAt(0); Fila(); } } break;
        }
    }
}
