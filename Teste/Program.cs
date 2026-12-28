using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net.WebSockets;
// Jogadores de mentira conferindo as regras do servidor. Uso: dotnet Teste.dll ws://127.0.0.1:7791/jogo CONVITE
if (args.Length > 1) { await Amigos.Anda(args[0], int.Parse(args[1]), int.Parse(args[2])); return 0; } var url = args[0]; int falhas = 0, certos = 0; void Ok(string n, bool v, string x = "") { if (v) certos++; else { falhas++; Console.WriteLine("FALHOU " + n + " " + x); } }
var chaves = new Dictionary<string, string>(); async Task<Cli> Entra(string nome, string codigo = null, string token = null, int sala = 0, int prot = 1) { var c = new Cli(); await c.Liga(url); if (token == null && codigo == null) chaves.TryGetValue(nome, out token); await c.Manda(new Msg { t = "entra", a = nome, b = codigo, d = token, n = prot, m = sala }); if (token == null) { for (int i = 0; i < 150 && !c.Tem("conta", m => true) && !c.Tem("nega", m => true); i++) await Task.Delay(20); if (c.Tem("conta", m => true)) chaves[nome] = (await c.Espera("conta")).d; } return c; }
var a = await Entra("Ana"); var ola = await a.Espera("ola"); Ok("entra", ola?.a == "Ana" && ola.n == 1); var tok = (await a.Espera("conta"))?.d; Ok("token", tok?.Length == 64);
Ok("nome tem dono", (await (await Entra("ana")).Espera("nega"))?.a.Contains("dono") == true); Ok("token inventado", (await (await Entra("Ana", token: new string('A', 64))).Espera("nega")) != null); Ok("codigo sem pedir", (await (await Entra("Ana", "ABCD-EFGH")).Espera("nega")) != null);
{ await a.Manda(new Msg { t = "codigo" }); var cd = (await a.Espera("codigo"))?.a; Ok("codigo tem forma certa", cd?.Length == 9 && cd[4] == '-', cd); Ok("codigo de outro nome", (await (await Entra("Zeca", cd)).Espera("nega")) != null); var pc = await Entra("ANA", " " + cd.ToLower().Replace("-", " ")); var nt = (await pc.Espera("conta"))?.d; Ok("outro computador entra pelo codigo", nt?.Length == 64 && nt != tok && (await pc.Espera("ola"))?.a == "Ana"); Ok("codigo so vale uma vez", (await (await Entra("Ana", cd)).Espera("nega")) != null); await pc.Fecha(); a = await Entra("", token: tok); Ok("a chave antiga continua valendo", (await a.Espera("ola"))?.a == "Ana"); }
Ok("versao velha", (await (await Entra("Zeca", prot: 0)).Espera("nega"))?.a.Contains("desatualizado") == true); Ok("nome ruim", (await (await Entra("<b>x")).Espera("nega")) != null);
var b = await Entra("Bia"); await b.Espera("ola"); Ok("ve quem chegou", (await a.Espera("gente", m => m.a == "Bia")) != null); Ok("ve quem ja estava", (await b.Espera("gente", m => m.a == "Ana")) != null);
await a.Bin(new byte[] { 9, 8, 7 }); Ok("posicao chega", await b.EsperaBin(x => x.Length == 6 && x[1] == 1 && x[3] == 9));
await a.Manda(new Msg { t = "fala", a = "oi <b>gente</b>\n" }); Ok("conversa limpa", (await b.Espera("fala"))?.a == "oi bgente/b"); await a.Manda(new Msg { t = "ev", a = "acena" }); Ok("gesto", (await b.Espera("ev"))?.a == "acena");
for (int i = 0; i < 12; i++) await a.Manda(new Msg { t = "fala", a = "spam" }); await Task.Delay(300); Ok("limite de conversa", b.Conta("fala") <= 5, b.Conta("fala").ToString());
// os dois tentam o mesmo quarto no mesmo instante
await Task.WhenAll(a.Manda(new Msg { t = "casa", a = "compra", b = "B-A-302" }), b.Manda(new Msg { t = "casa", a = "compra", b = "B-A-302" })); await Task.Delay(300); Ok("um dono so", a.Conta("casanega") + b.Conta("casanega") == 1); var dono = a.Conta("casanega") == 0 ? a : b; var outro = dono == a ? b : a; string nd = dono == a ? "Ana" : "Bia", no = dono == a ? "Bia" : "Ana";
await a.Manda(new Msg { t = "casa", a = "compra", b = "B-B-101" }); Ok("bloco fechado", (await a.Espera("casanega", m => m.b == "B-B-101")) != null); await a.Manda(new Msg { t = "casa", a = "compra", b = "X-A-999" }); Ok("endereco falso", (await a.Espera("casanega", m => m.b == "X-A-999")) != null);
await dono.Manda(new Msg { t = "guardaquarto", a = "B-A-302", b = "{\"piso\":1}" }); await outro.Manda(new Msg { t = "quarto", a = "B-A-302" }); Ok("quarto trancado", (await outro.Espera("quarto"))?.n == -1); await outro.Manda(new Msg { t = "guardaquarto", a = "B-A-302", b = "{\"piso\":9}" });
await outro.Manda(new Msg { t = "casa", a = "pede", b = "B-A-302" }); await dono.Espera("casa", m => m.a.Contains("\"pedidos\":[\"" + no)); await dono.Manda(new Msg { t = "casa", a = "responde", b = "B-A-302", c = no, n = 1 }); await outro.Espera("casa", m => m.a.Contains("\"visitas\":[\"" + no)); await outro.Manda(new Msg { t = "quarto", a = "B-A-302" }); Ok("visita ve o quarto do dono", (await outro.Espera("quarto", m => m.n == 1))?.b == "{\"piso\":1}");
await outro.Manda(new Msg { t = "casa", a = "permite", b = "B-A-302", c = no, p = new[] { true, true, true, true } }); Ok("so o dono da permissao", (await outro.Espera("casanega", m => m.c == "permite")) != null); await dono.Manda(new Msg { t = "casa", a = "convida", b = "B-A-302", c = "Fantasma" }); Ok("convida so quem existe", (await dono.Espera("casanega", m => m.c == "convida"))?.a.Contains("Ninguém") == true);
await outro.Manda(new Msg { t = "casa", a = "devolve", b = "B-A-302" }); Ok("so o dono devolve", (await outro.Espera("casanega", m => m.c == "devolve")) != null);
await a.Manda(new Msg { t = "ilha", a = "compra", n = 3 }); await a.Espera("ilha", m => m.n == 3 && m.a == "Ana"); await b.Manda(new Msg { t = "ilha", a = "compra", n = 3 }); Ok("local ocupado", (await b.Espera("ilhanega")) != null); await a.Manda(new Msg { t = "ilha", a = "blocos", b = "{\"blocos\":[{\"id\":\"piso\"}]}" }); Ok("obra aparece", (await b.Espera("ilha", m => m.n == 3 && (m.b ?? "").Contains("piso"))) != null);
await a.Manda(new Msg { t = "salva", a = "aq_inventario", b = "{\"bolhas\":77}" }); await a.Manda(new Msg { t = "salva", a = "hack", b = "x" }); await Task.Delay(100); await a.Fecha(); Ok("aviso de saida", (await b.Espera("foi")) != null);
a = await Entra("", token: tok); ola = await a.Espera("ola"); Ok("volta pelo token com tudo salvo", ola?.l?.Length == 2 && ola.l[1] == "{\"bolhas\":77}", string.Join("|", ola?.l ?? new string[0]));
var a2 = await Entra("Ana"); Ok("segundo computador troca", (await a.Espera("nega")) != null && (await a2.Espera("ola")) != null);
// enche a sala 1, passa para a 2 e forma fila
var muitos = new List<Cli>(); for (int i = 0; i < 31; i++) { var c = await Entra("Robo" + i); muitos.Add(c); } foreach (var c in muitos) for (int i = 0; i < 250 && !c.Tem("ola", m => true) && !c.Tem("fila", m => true); i++) await Task.Delay(20); Ok("16 por sala", muitos.Count(c => c.Tem("ola", m => m.m == 1)) == 14 && muitos.Count(c => c.Tem("ola", m => m.m == 2)) == 16, muitos.Count(c => c.Tem("ola", m => m.m == 1)) + "/" + muitos.Count(c => c.Tem("ola", m => m.m == 2))); var naFila = muitos.Find(c => !c.Tem("ola", m => true)); Ok("fila quando enche", naFila != null && (await naFila.Espera("fila", m => m.n == 1)) != null, naFila == null ? "todos entraram" : naFila.Tipos); var dentro = muitos.Where(c => c != naFila).ToList();
// carga: 32 pessoas andando por 6 s
foreach (var c in muitos) c.Zera(); var rel = Stopwatch.StartNew(); var est = new byte[40]; while (rel.ElapsedMilliseconds < 6000) { foreach (var c in dentro) await c.Bin(est); await Task.Delay(66); } double seg = rel.Elapsed.TotalSeconds; Console.WriteLine($"por jogador: {dentro[0].bin / seg:0.0} pacotes/s, {dentro[0].bytes / seg / 1024:0.0} KB/s"); Ok("12 pacotes por segundo", dentro[0].bin / seg is > 10 and < 14);
await b.Fecha(); Ok("fila anda", (await naFila.Espera("ola")) != null);
// as 16 ilhas de quem saiu cedem lugar
foreach (var c in muitos) await c.Fecha(); await Task.Delay(300); for (int g = 0; g < 2; g++) { var l = new List<Cli>(); for (int i = 0; i < 15; i++) { var c = await Entra("Robo" + (g * 15 + i), sala: 2); await c.Espera("ola"); l.Add(c); } await Task.Delay(200); for (int i = 0; i < 15; i++) { await l[i].Manda(new Msg { t = "ilha", a = "compra", n = i }); } await Task.Delay(300); if (g == 1) Ok("locais tomados sao recusados", l.Count(c => c.Conta("ilhanega") > 0) == 15, l.Count(c => c.Conta("ilhanega") > 0).ToString()); foreach (var c in l) await c.Fecha(); await Task.Delay(200); }
// abusos
var x1 = await Entra("Robo1"); await x1.Espera("ola"); await x1.Bin(new byte[500]); await Task.Delay(300); Ok("posicao gigante desliga", x1.Caiu); var x2 = new Cli(); await x2.Liga(url); await x2.Manda(new Msg { t = "fala", a = "oi" }); Ok("sem entrar nao fala", (await x2.Espera("nega")) != null); var x3 = await Entra("Robo2"); await x3.Espera("ola"); try { for (int i = 0; i < 1500; i++) await x3.Bin(est); } catch (Exception) { } await Task.Delay(400); Ok("enxurrada desliga", x3.Caiu); Ok("Ana segue no ar", !a2.Caiu);
Console.WriteLine($"{certos} certos, {falhas} falhas"); return falhas;

class Cli
{
    readonly ClientWebSocket w = new(); readonly List<Msg> l = new(); readonly List<byte[]> bs = new(); public int bin; public long bytes; public bool Caiu; readonly SemaphoreSlim tr = new(1);
    public async Task Liga(string u) { await w.ConnectAsync(new Uri(u), default); _ = Ouve(); }
    async Task Ouve() { var b = new byte[1 << 20]; try { while (true) { int n = 0; WebSocketReceiveResult r; do { r = await w.ReceiveAsync(new ArraySegment<byte>(b, n, b.Length - n), default); n += r.Count; } while (!r.EndOfMessage); if (r.MessageType == WebSocketMessageType.Close) break; if (r.MessageType == WebSocketMessageType.Text) { var m = J.Le(b.AsSpan(0, n)); lock (l) l.Add(m); } else { lock (l) { bin++; bytes += n; if (bs.Count < 50) bs.Add(b[..n]); } } } } catch (Exception) { } Caiu = true; }
    public async Task Manda(Msg m) { await tr.WaitAsync(); try { await w.SendAsync(J.Bytes(m), WebSocketMessageType.Text, true, default); } finally { tr.Release(); } } public Task Bin(byte[] b) => w.SendAsync(b, WebSocketMessageType.Binary, true, default);
    public async Task<Msg> Espera(string t, Func<Msg, bool> f = null) { for (int i = 0; i < 150; i++) { lock (l) { var m = l.FindLast(x => x.t == t && (f == null || f(x))); if (m != null) return m; } await Task.Delay(20); } return null; }
    public async Task<bool> EsperaBin(Func<byte[], bool> f) { for (int i = 0; i < 100; i++) { lock (l) if (bs.Exists(x => f(x))) return true; await Task.Delay(20); } return false; }
    public int Conta(string t) { lock (l) return l.Count(x => x.t == t); } public string Tipos { get { lock (l) return string.Join(",", l.Select(x => x.t + x.n + x.a)); } } public bool Tem(string t, Func<Msg, bool> f) { lock (l) return l.Exists(x => x.t == t && f(x)); } public void Zera() { lock (l) { bin = 0; bytes = 0; } }
    public async Task Fecha() { try { using var c = new CancellationTokenSource(1500); await w.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, c.Token); } catch (Exception) { } }
}

/// Amigos de mentira que entram na sala e fazem coisas, para ver o jogo com gente. Uso: Teste.dll URL CONVITE quantos segundos
static class Amigos
{
    static readonly string[] nomes = { "Lia", "Theo", "Nina", "Caio", "Maya", "Davi", "Luna", "Igor", "Cora", "Beto", "Yara", "Hugo", "Iris", "Noah", "Zoe" };
    static byte[] P(float x, float y, float z, float g, int flags, int item = 0, float my = 0, int veic = 0, int banco = 0, int pil = 0, float dir = 0, float vel = 0) { var b = new byte[27]; Buffer.BlockCopy(new[] { x, y, z }, 0, b, 0, 12); int q = (int)(((g % 360 + 360) % 360) / 360 * 65535); b[12] = (byte)q; b[13] = (byte)(q >> 8); b[14] = (byte)flags; b[15] = (byte)(flags >> 8); b[16] = (byte)item; b[17] = (byte)(((my % 360 + 360) % 360) / 360 * 255); b[18] = 127; b[19] = (byte)veic; b[20] = (byte)banco; b[21] = (byte)pil; b[22] = (byte)(sbyte)(dir * 100); int v = (int)(vel * 100); b[23] = (byte)v; b[24] = (byte)(v >> 8); return b; }
    public static async Task Anda(string url, int n, int seg)
    {
        var l = new List<Cli>(); var rng = new Random(5); string H() => $"{rng.Next(256):X2}{rng.Next(256):X2}{rng.Next(256):X2}"; for (int i = 0; i < n; i++) { var c = new Cli(); await c.Liga(url); await c.Manda(new Msg { t = "entra", a = nomes[i], n = 1, m = 1 }); await c.Espera("ola"); await c.Manda(new Msg { t = "salva", a = "aq_aparencia", b = $"{{\"corpo\":{i % 10},\"enfeite\":{i % 11},\"cabelo\":{i % 9},\"cima\":{i % 7},\"baixo\":{i % 5},\"sapato\":{i % 6},\"cCima\":\"{H()}\",\"cCabelo\":\"{H()}\"}}" }); l.Add(c); }
        int[] ids = l.Select(c => c.Espera("ola").Result.n).ToArray(); if (n > 5) { await l[5].Manda(new Msg { t = "ilha", a = "compra", n = 13 }); await l[5].Manda(new Msg { t = "ilha", a = "blocos", b = "{\"blocos\":[" + string.Join(",", Enumerable.Range(0, 16).Select(k => $"{{\"id\":\"piso\",\"x\":{4 + k % 4},\"z\":{4 + k / 4},\"a\":0,\"g\":0,\"h\":\"FFC21F\"}}")) + ",{\"id\":\"parede\",\"x\":4,\"z\":7,\"a\":0,\"g\":0,\"h\":\"2F9BFF\"},{\"id\":\"janela\",\"x\":5,\"z\":7,\"a\":0,\"g\":0,\"h\":\"FF6FB8\"}]}" }); await l[5].Manda(new Msg { t = "casa", a = "compra", b = "B-A-201" }); await l[5].Manda(new Msg { t = "casa", a = "porta", b = "B-A-201", n = 0 }); await l[5].Manda(new Msg { t = "guardaquarto", a = "B-A-201", b = "{\"v\":1,\"visitou\":true,\"piso\":4,\"parede\":2,\"vista\":0,\"porta\":0,\"pecas\":[{\"id\":\"pufe\",\"x\":1,\"z\":1,\"y\":0,\"g\":1,\"c\":4,\"p\":0,\"l\":true}]}" }); }
         var r = Stopwatch.StartNew(); int q = 0; float A(double x) => (float)(x * 180 / Math.PI);
        while (r.Elapsed.TotalSeconds < seg)
        {
            double t = r.Elapsed.TotalSeconds; for (int i = 0; i < n; i++)
            {
                byte[] b; double w = t * .45 + i * 1.3; if (i == 0) { double a = t * .5; b = P((float)(3 + Math.Cos(a) * 4), 1.2f, (float)(-46 + Math.Sin(a) * 4), A(-a), 1); }
                else if (i == 1) { double a = t * .25; b = P((float)(3 + Math.Cos(a) * 9), 1.22f, (float)(-46 + Math.Sin(a) * 9), A(-a), 1, veic: 201, dir: -.4f, vel: 2.2f); }
                else if (i == 2) b = P(0, 1, 0, 0, 9, banco: 1, pil: ids[1]); else if (i == 3) b = P(5, 1.2f, -43, 200, 1 | (t % 12 < 8 ? 512 : 0)); else if (i == 4) b = P(1, 1.2f, -43, 160, 1 | 4096, 1, 160);
                else if (i == 5) b = P(7, 1.2f, -45, 250, 1 | 16); else { double a = w; b = P((float)(3 + Math.Cos(a) * (3 + i * .6)), 1.2f, (float)(-46 + Math.Sin(a) * (3 + i * .6)), A(-a), 1); }
                if (!l[i].Caiu) await l[i].Bin(b);
            }
            if ((int)(t * 12) % 24 == 0) if (n > 1) await l[1].Manda(new Msg { t = "ev", a = "veic", b = "kombi|FF6FB8,FFFFFF,22CFE6,FFFFFF" }); if ((int)(t / 5) > q) { q = (int)(t / 5); await l[q % n].Manda(new Msg { t = "fala", a = new[] { "oi gente!", "alguém quer carona até a praia?", "que onda grande hoje", "bora jogar Maré no Clube" }[q % 4] }); }
            await Task.Delay(80);
        }
        foreach (var c in l) await c.Fecha();
    }
}
