using System.Globalization;

/// Um amigo de mentira que aceita convites e joga Maré, tênis e corrida até o fim, como o jogo faria.
/// Uso: Teste.dll URL joga segundos   (ou dentro dos testes, um chamando o outro).
class Parceiro
{
    public readonly Cli c; public readonly string nome; public string motivo; public int fins, posicao; public bool acabou; double pressa = 1; int eu; string jogo = ""; long t0; double rel0; readonly Dictionary<int, MareRegras.Carta> todas = new(); int visto; double Agora => (Environment.TickCount64 - t0) * pressa / 1000 + rel0; readonly bool desiste;
    public Parceiro(Cli c, string nome, bool desiste = false) { this.c = c; this.nome = nome; this.desiste = desiste; var r = new MareRegras(2, 1); foreach (var x in r.Monte.Concat(r.Mesa).Concat(r.Maos.SelectMany(m => m))) todas[x.id] = x; }
    public static async Task Anda(string url, int seg) { var c = new Cli(); await c.Liga(url); await c.Manda(new Msg { t = "entra", a = "Parceiro", n = 1, m = 1 }); await c.Espera("ola"); await c.Manda(new Msg { t = "salva", a = "aq_aparencia", b = "{\"corpo\":3,\"enfeite\":2,\"cabelo\":2,\"cima\":2}" }); await c.Bin(Pos(4, 1.2f, -30)); var p = new Parceiro(c, "Parceiro"); await p.Oi(); await p.Roda(seg * 1000); await c.Fecha(); }
    public static byte[] Pos(float x, float y, float z) { var b = new byte[27]; Buffer.BlockCopy(new[] { x, y, z }, 0, b, 0, 12); b[14] = 1; b[18] = 127; return b; }
    Task Diz(string op, int n = 0, string b = null, string cc = null, string d = null, int m = 0) => c.Manda(new Msg { t = "jogo", a = op, n = n, b = b, c = cc, d = d, m = m }); Task Joga(string op, int n = 0, int m = 0, string b = null, float f = 0) => c.Manda(new Msg { t = "jogada", a = op, n = n, m = m, b = b, f = f });
    public async Task Oi() { await Diz("oi"); await Diz("hora", b: "1"); var h = await c.Espera("jogohora"); pressa = h?.f > 0 ? h.f : 1; } public Task Abre(string tipo, int lugares, string opcao = "") => Diz("abre", lugares, tipo, opcao, "Bip", 1); public Task Chama(string quem) => Diz("chama", b: quem); public Task Comeca() => Diz("comeca"); public Task Pronto() => Diz("pronto");
    static string N(params double[] v) => string.Join(' ', v.Select(x => x.ToString("0.####", CultureInfo.InvariantCulture)));
    int Espera_(double s) => (int)Math.Max(1, s * 1000 / pressa);
    public async Task Roda(int ms)
    {
        long fim = Environment.TickCount64 + ms; int batidas = 0; long vivo = 0; while (Environment.TickCount64 < fim && !c.Caiu)
        {
            var l = c.Desde(ref visto); if (l.Count == 0) { await Task.Delay(5); if (jogo != "corrida" && Environment.TickCount64 - vivo > 3000) { vivo = Environment.TickCount64; await c.Bin(Pos(4, 1.2f, -30)); } continue; }
            foreach (var m in l) switch (m.t)
                {
                    case "jogoconvite": await Diz("entra", m.n); break; case "mesafora": acabou = true; break;
                    case "jogocomeca": acabou = false; jogo = m.a; batidas = 0; { var ola = (await c.Espera("ola")).n.ToString(); eu = -1; for (int i = 0; i + 1 < m.l.Length; i += 2) if (m.l[i + 1] == ola) eu = i / 2; } t0 = Environment.TickCount64; rel0 = jogo == "corrida" ? -7 : -1.5; if (desiste) { await Task.Delay(100); await Diz("sai"); break; } if (jogo == "tenis" && eu == 0) _ = Saca(2.5); if (jogo == "corrida") _ = Corre(m.b); break;
                    case "jogofim": jogo = ""; fins++; motivo = m.a; posicao = int.Parse(m.l[eu * 4 + 1]); acabou = true; if (nome == "Parceiro") await Diz("pronto"); break;
                    case "jogada" when m.a == "mare": await Mare(m); break;
                    case "jogada" when m.a == "bate": batidas++; _ = Devolve(batidas % 5 == 0); break;
                    case "jogada" when m.a == "ponto": if (m.c == eu.ToString() && jogo == "tenis" && Math.Max(m.m / 100, m.m % 100) < 20) _ = Saca(1.6); break;
                }
        }
    }
    async Task Mare(Msg m)
    {
        var e = m.l[3].Split(',').Select(int.Parse).ToArray(); if (e[4] >= 0 || e[1] != eu) return; var mao = m.l[0] == "" ? new List<MareRegras.Carta>() : m.l[0].Split(',').Select(x => todas[int.Parse(x)]).ToList(); var topo = todas[int.Parse(m.l[2].Split(',')[^1])]; int n = m.n; await Task.Delay(Espera_(.9 + (nome == "Parceiro" ? .5 : 0)));
        bool Pode(MareRegras.Carta c) => e[3] > 0 ? c.t is MareRegras.Tipo.Onda or MareRegras.Tipo.Tsunami or MareRegras.Tipo.Bolha : c.Livre || (int)c.e == e[0] || c.t == topo.t && (c.t != MareRegras.Tipo.Numero || c.n == topo.n);
        var x = e[7] >= 0 ? mao.Find(c => c.id == e[7]) : mao.Find(Pode); if (x == null) await Joga("compra"); else { await Joga("joga", x.id, 1); if (mao.Count == 2) await Joga("gota"); }
    }
    async Task Saca(double s) { await Task.Delay(Espera_(s)); if (!acabou) await Joga("bate", 0, 1, N(0, .2, -1.47, 0, -1, 5.7, 0, 0)); }
    async Task Devolve(bool erra) { await Task.Delay(Espera_(.75)); if (acabou) return; if (erra) { await Joga("ponto", 0, 0, ""); return; } await Joga("bate", 0, 0, N(.1, .25, -1.52, .2, 1.994, 4.6, 0, 0)); }
    async Task Corre(string veiculo)
    {
        var B = CorridaPercurso.Boias; int total = B.Length * CorridaPercurso.Voltas + 1; double t = .8; for (int k = 0; k < total && !acabou; k++) { var b = B[k % B.Length]; while (Agora < t && !acabou) await Task.Delay(10); await c.Bin(Pos(b.x, .4f, b.z)); await Task.Delay(15); await Joga("boia", k + 1, eu, f: (float)t); var q = B[(k + 1) % B.Length]; t += Math.Sqrt((b.x - q.x) * (b.x - q.x) + (b.z - q.z) * (b.z - q.z)) / (nome == "Parceiro" ? 9 : 14); }
    }
    /// Duas pessoas jogam uma partida inteira de cada tipo, e as trapaças comuns são recusadas.
    public static async Task Testa(Func<string, Task<Cli>> entra, Action<string, bool, string> ok)
    {
        var a = new Parceiro(await entra("Jogador A"), "A"); var b = new Parceiro(await entra("Jogador B"), "B"); await a.Oi(); await b.Oi(); var ra = a.Roda(60_000); var rb = b.Roda(60_000); async Task Ate(Func<bool> f, int ms) { for (int i = 0; i < ms / 20 && !f(); i++) await Task.Delay(20); }
        int k = 0; foreach (var (tipo, lug, op) in new[] { ("mare", 4, ""), ("mare", 2, ""), ("tenis", 2, ""), ("corrida", 4, "jetski") })
        {
            k++; a.c.Zera("mesa"); await a.Abre(tipo, lug, op); await a.c.Espera("mesa", m => m.a == tipo); await a.Chama("Jogador B"); var me = await a.c.Espera("mesa", m => m.l.Length == 6); ok($"{tipo}: convite aceito", me != null, ""); await a.Comeca(); await Ate(() => a.fins >= k && b.fins >= k, 22_000); ok($"{tipo} {lug}: partida inteira", a.fins == k && b.fins == k && a.motivo is null or "", $"{a.fins} {b.fins} '{a.motivo}'"); ok($"{tipo}: colocação", a.posicao != b.posicao && a.posicao is >= 1 and <= 4, $"{a.posicao} {b.posicao}"); if (tipo == "mare") ok("mão dos outros não vaza", !b.c.Tem("jogada", m => m.a == "mare" && m.l.Length != 6), ""); await a.Diz("sai"); await b.Diz("sai"); await Task.Delay(120);
        }
        // trapaça na corrida: todas as boias de uma vez, e boia longe de onde está
        await a.Abre("corrida", 4, "jetski"); await a.Chama("Jogador B"); await Task.Delay(200); a.acabou = b.acabou = false; await a.Comeca(); await b.c.Espera("jogocomeca"); await Task.Delay(100); b.c.Zera("jogada"); await a.Joga("boia", 43, 0, f: 1); await Task.Delay(200); ok("boias inventadas não valem", !b.c.Tem("jogada", m => m.a == "boia" && m.n == 43), ""); await b.Diz("sai"); await a.Diz("sai"); await Task.Delay(150);
        // quem sai no meio do tênis cedo anula a partida
        int f0 = a.fins; await a.Abre("tenis", 2); await a.Chama("Jogador B"); await Task.Delay(200); await a.Comeca(); await b.c.Espera("jogocomeca", m => m.a == "tenis"); await Task.Delay(50); await b.c.Fecha(); await Ate(() => a.fins > f0, 4000); ok("queda encerra o tênis", a.fins == f0 + 1 && a.motivo is "anulada" or "saiu", a.motivo ?? "-"); await a.c.Fecha(); await Task.WhenAll(ra, rb);
    }
}
