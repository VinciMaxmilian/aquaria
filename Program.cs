using System.Collections.Concurrent;
using System.Net;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.HttpOverrides;

// Segredos e limites vêm de variáveis de ambiente: nada disso fica no código.
string Env(string n, string p = null) => Environment.GetEnvironmentVariable(n) is { Length: > 0 } v ? v : p;
// Para quem perdeu o computador: "dotnet Aquaria.dll codigo NOME", na VPS, mostra um código novo para essa conta.
if (args.Length == 2 && args[0] == "codigo") { using var bd = new Banco(Env("AQUARIA_DB", "dados/aquaria.db")); var alvo = bd.Le("SELECT nome FROM conta WHERE chave=?", args[1].ToLowerInvariant()); if (alvo.Count == 0) { Console.Error.WriteLine("Ninguém com esse nome."); return 1; } Console.WriteLine($"Código de {alvo[0][0]}, vale 10 minutos: {Mundo.NovoCodigo(bd, alvo[0][0])}"); return 0; }
using var banco = new Banco(Env("AQUARIA_DB", "dados/aquaria.db")); var mundo = new Mundo(banco, int.Parse(Env("AQUARIA_SALAS", "3")), int.Parse(Env("AQUARIA_POR_SALA", "16"))) { MinutosDia = int.Parse(Env("AQUARIA_MINUTOS_DIA", "24")), BolhasIniciais = int.Parse(Env("AQUARIA_BOLHAS_INICIAIS", "50")) };
var porIp = int.Parse(Env("AQUARIA_POR_IP", "20")); var b = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args }); b.Logging.SetMinimumLevel(LogLevel.Warning); b.WebHost.ConfigureKestrel(k => { k.Limits.MaxConcurrentConnections = 300; k.Limits.MaxRequestBodySize = 1024; }); b.WebHost.UseUrls(Env("AQUARIA_ESCUTA", "http://127.0.0.1:7777"));
// Atrás do Caddy, o endereço de quem conecta vem no cabeçalho; só vale quando o vizinho é uma rede interna.
b.Services.Configure<ForwardedHeadersOptions>(o => { o.ForwardedHeaders = ForwardedHeaders.XForwardedFor; o.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse("172.16.0.0"), 12)); o.KnownIPNetworks.Add(new System.Net.IPNetwork(IPAddress.Parse("192.168.0.0"), 16)); });
var app = b.Build(); app.UseForwardedHeaders(); app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(15) }); app.MapGet("/saude", () => Results.Text(mundo.Resumo, "application/json"));
var contasPorIp = int.Parse(Env("AQUARIA_CONTAS_POR_IP", "6")); var criou = new ConcurrentDictionary<string, (int n, long ate)>(); var erros = new ConcurrentDictionary<string, (int n, long ate)>(); var abertas = new ConcurrentDictionary<string, int>();
app.Map("/jogo", async ctx =>
{
    if (!ctx.WebSockets.IsWebSocketRequest) { ctx.Response.StatusCode = 400; return; } var ip = Origem(ctx.Connection.RemoteIpAddress); if (abertas.AddOrUpdate(ip, 1, (_, n) => n + 1) > porIp) { abertas.AddOrUpdate(ip, 0, (_, n) => n - 1); ctx.Response.StatusCode = 429; return; }
    try { using var ws = await ctx.WebSockets.AcceptWebSocketAsync(); await Conversa(ws, ip); } catch (Exception e) when (e is WebSocketException or OperationCanceledException or IOException) { } finally { if (abertas.AddOrUpdate(ip, 0, (_, n) => n - 1) <= 0) abertas.TryRemove(ip, out _); }
});
var parar = new CancellationTokenSource(); var laco = mundo.Anda(parar.Token); app.Lifetime.ApplicationStopping.Register(() => { parar.Cancel(); laco.Wait(3000); Thread.Sleep(300); });
Console.WriteLine("Aquaria no ar em " + Env("AQUARIA_ESCUTA", "http://127.0.0.1:7777")); await app.RunAsync(); return 0;

// Em IPv6 cada casa recebe uma faixa inteira: conta a faixa, não o endereço.
static string Origem(IPAddress a) { if (a == null) return "?"; if (a.IsIPv4MappedToIPv6) a = a.MapToIPv4(); return a.AddressFamily == System.Net.Sockets.AddressFamily.InterNetworkV6 ? Convert.ToHexString(a.GetAddressBytes(), 0, 8) : a.ToString(); }
async Task<(string nome, string token, string erro)> Identifica(Msg m, string ip)
{
    if (m?.t != "entra") return (null, null, "Mensagem inesperada"); if (m.n != Regras.Protocolo) return (null, null, m.n < Regras.Protocolo ? "Seu jogo está desatualizado. Baixe a versão nova." : "O servidor ainda não foi atualizado."); long t = Environment.TickCount64; if (erros.TryGetValue(ip, out var e) && e.ate > t && e.n >= 10) return (null, null, "Muitas tentativas. Espere 5 minutos.");
    (string, string, string) Falha(string x) { erros.AddOrUpdate(ip, (1, t + 300_000), (_, v) => v.ate < t ? (1, t + 300_000) : (v.n + 1, v.ate)); return (null, null, x); }
    // Sem senha: cada computador tem a sua chave secreta (m.d). O IP só serve para limitar abuso, nunca para dizer quem é a pessoa.
    if (!string.IsNullOrEmpty(m.d)) { var n = await mundo.Pede(() => mundo.DoToken(m.d)); return n != null ? (n, m.d, null) : Falha("Este computador não está mais ligado a essa conta."); }
    var nome = Regras.Nome(m.a); if (nome == null) return (null, null, "O nome precisa ter de 2 a 16 letras ou números.");
    if (!string.IsNullOrWhiteSpace(m.b)) { nome = m.b.Length > 20 ? null : await mundo.Pede(() => mundo.UsaCodigo(nome, m.b)); if (nome == null) return Falha("Código errado ou vencido. Peça outro no computador onde você já joga."); }
    else
    {
        if (await mundo.Pede(() => mundo.Existe(nome)) != null) return (null, null, "Este nome já tem dono. Escolha outro ou, se é você, use um código."); if (criou.AddOrUpdate(ip, (1, t + 86_400_000), (_, v) => v.ate < t ? (1, t + 86_400_000) : (v.n + 1, v.ate)).n > contasPorIp) return (null, null, "Muitas contas novas nesta internet hoje. Tente amanhã.");
        if (!await mundo.Pede(() => mundo.Cria(nome))) return (null, null, "Este nome acabou de ser usado.");
    }
    return (nome, await mundo.Pede(() => mundo.NovoToken(nome)), null);
}
async Task Conversa(WebSocket ws, string ip)
{
    var j = new Jogador(); var buf = new byte[600_000]; using var prazo = new CancellationTokenSource(12_000);
    var (tipo, n) = await Recebe(ws, buf, 4000, prazo.Token); if (tipo != WebSocketMessageType.Text) return; Msg m; try { m = J.Le(buf.AsSpan(0, n)); } catch (System.Text.Json.JsonException) { return; } var (nome, token, erro) = await Identifica(m, ip);
    var envia = Envia(ws, j); if (erro != null) { j.Recusa(erro); await envia; return; } j.quer = m.m; await mundo.Pede(() => mundo.Entra(j, nome, token));
    double saldo = 120; long tS = Environment.TickCount64;
    try
    {
        while (true)
        {
            (tipo, n) = await Recebe(ws, buf, buf.Length, j.fim.Token); if (tipo == WebSocketMessageType.Close) break; if (!Jogador.Gasta(ref saldo, ref tS, 60, 120)) break; // ninguém precisa de mais de 60 mensagens por segundo
            if (tipo == WebSocketMessageType.Binary) { if (n is 0 or > 64) break; var e = buf.AsSpan(0, n).ToArray(); _ = mundo.Pede(() => mundo.Estado(j, e)); }
            else { Msg x; try { x = J.Le(buf.AsSpan(0, n)); } catch (System.Text.Json.JsonException) { break; } await mundo.Pede(() => mundo.Chegou(j, x)); }
        }
    }
    finally { await mundo.Pede(() => mundo.Sai(j)); j.saida.Writer.TryComplete(); await Task.WhenAny(envia, Task.Delay(2000)); }
}
static async Task<(WebSocketMessageType, int)> Recebe(WebSocket ws, byte[] buf, int max, CancellationToken c)
{
    int n = 0; while (true) { if (n >= max) throw new WebSocketException("mensagem grande demais"); var r = await ws.ReceiveAsync(new ArraySegment<byte>(buf, n, max - n), c); n += r.Count; if (r.MessageType == WebSocketMessageType.Close || r.EndOfMessage) return (r.MessageType, n); }
}
static async Task Envia(WebSocket ws, Jogador j)
{
    try { await foreach (var (d, texto) in j.saida.Reader.ReadAllAsync()) { using var c = new CancellationTokenSource(10_000); await ws.SendAsync(d, texto ? WebSocketMessageType.Text : WebSocketMessageType.Binary, true, c.Token); } using var f = new CancellationTokenSource(2000); await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, f.Token); }
    catch (Exception e) when (e is WebSocketException or OperationCanceledException or IOException or ObjectDisposedException or InvalidOperationException) { j.fim.Cancel(); }
}
