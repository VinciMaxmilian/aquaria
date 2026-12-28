using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

/// Quantas Bolhas a conta pode ter. O jogo continua contando na hora, para nada travar, mas quem decide é daqui:
/// compra baixa o teto, devolução sobe, e ganho só entra se for possível no tempo jogado. O que passar volta atrás.
public class Carteira
{
    public const double PorSegundo = 1.5, FolgaMax = 500; public const int PorDia = 6000, BonusDia = 450, BonusMax = 900, Espera = 10_000, Presente = 1500;
    static readonly string[] Primeiros = { "tapete", "cama", "escrivaninha", "cadeira", "abajur", "vasinho", "planta", "pufe", "quadro" };
    public long teto = 50, visto; public double folga = 300; public int bonus = BonusDia, ganho; public string dia = ""; public bool inicio; public Dictionary<string, int> itens = new(); public List<string> veiculos = new();
    [JsonIgnore] public long excesso; [JsonIgnore] long bolhas; [JsonIgnore] readonly List<(bool veic, string id, int n, int paga)> novos = new();
    static readonly JsonSerializerOptions o = new() { IncludeFields = true };
    public string Texto() => JsonSerializer.Serialize(this, o); public static Carteira De(string s) => JsonSerializer.Deserialize<Carteira>(s, o);

    /// Conta que já existia antes da carteira: vale o que ela tem hoje.
    public static Carteira Antiga(string inv, string veic, long inicial) { var c = new Carteira { teto = inicial }; if (Le(inv, out var b, out var it)) { c.teto = Math.Max(inicial, b); c.itens = it; c.inicio = it.ContainsKey("cama"); } if (LeVeiculos(veic, out var v)) c.veiculos = v; return c; }

    // ---------- tempo e ganhos possíveis
    void Anda(long agora) { if (visto > 0) folga = Math.Min(FolgaMax, folga + Math.Clamp(agora - visto, 0, 600_000) * PorSegundo / 1000); visto = agora; var h = DateTimeOffset.FromUnixTimeMilliseconds(agora).ToString("yyyy-MM-dd"); if (h == dia) return; if (dia != "") bonus = Math.Min(BonusMax, bonus + BonusDia); dia = h; ganho = 0; }
    int Jogo => (int)Math.Max(0, Math.Min(folga, PorDia - ganho)); long Livre => Jogo + bonus;
    void Toma(long n) { int j = (int)Math.Min(n, Jogo); folga -= j; ganho += j; bonus -= (int)(n - j); teto += n; }
    /// Paga uma casa, ilha ou peça. Falso se a conta não tem como ter esse dinheiro.
    public bool Paga(long preco, long agora) { Anda(agora); long falta = preco - teto; if (falta > Livre) return false; if (falta > 0) Toma(falta); teto -= preco; return true; }
    public void Volta(long n) => teto += n;

    // ---------- o que o jogo manda guardar
    static bool Le(string s, out long bolhas, out Dictionary<string, int> itens)
    {
        bolhas = 0; itens = new(); try
        {
            if (JsonNode.Parse(s ?? "") is not JsonObject r || r["bolhas"] is not JsonValue b || !b.TryGetValue(out int n) || n < 0) return false; bolhas = n; var t = r["tem"] as JsonArray; var q = r["quantos"] as JsonArray; if (t == null) return true;
            for (int i = 0; i < t.Count; i++) { var id = t[i].GetValue<string>(); int k = q != null && i < q.Count && int.TryParse(q[i].GetValue<string>(), out var x) ? x : 1; if (k is < 0 or > 99_999 || !itens.TryAdd(id, k)) return false; } return true;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or ArgumentException or NullReferenceException or FormatException) { return false; }
    }
    static bool LeVeiculos(string s, out List<string> l) { l = new(); try { if (JsonNode.Parse(s ?? "") is not JsonObject r) return false; if (r["l"] is JsonArray a) foreach (var x in a) if (x["tem"]?.GetValue<bool>() == true) { var id = x["id"].GetValue<string>(); if (!Precos.Veiculos.ContainsKey(id)) return false; if (!l.Contains(id)) l.Add(id); } return true; } catch (Exception e) when (e is JsonException or InvalidOperationException or ArgumentException or NullReferenceException or FormatException) { return false; } }
    /// Falso se o texto não é um inventário de verdade: aí nem é guardado.
    public bool Inventario(string s, long agora)
    {
        if (!Le(s, out long b, out var it)) return false; Anda(agora); bool presente = !inicio && Primeiros.All(x => it.GetValueOrDefault(x) > itens.GetValueOrDefault(x)); if (presente) { inicio = true; teto += Presente; }
        foreach (var (id, n) in it) { int mais = n - itens.GetValueOrDefault(id); if (presente && Primeiros.Contains(id)) mais--; if (mais <= 0 || !Precos.Itens.TryGetValue(id, out var p) || p.preco == 0) continue; long paga = (long)Math.Ceiling(mais * (double)p.preco / p.pacote); if (paga > int.MaxValue) return false; teto -= paga; novos.Add((false, id, mais, (int)paga)); }
        itens = it; bolhas = b; Confere(agora); return true;
    }
    public bool Veiculos(string s, long agora) { if (!LeVeiculos(s, out var l)) return false; Anda(agora); foreach (var id in l) if (!veiculos.Contains(id)) { int p = Precos.Veiculos[id]; teto -= p; novos.Add((true, id, 1, p)); } veiculos = l; Confere(agora); return true; }
    void Confere(long agora) { long sobra = bolhas - teto; if (sobra > Livre) { if (excesso == 0) excesso = agora; return; } if (sobra > 0) Toma(sobra); excesso = 0; novos.Clear(); }
    /// As mensagens de uma mesma compra chegam separadas; por isso espera um pouco antes de desfazer.
    public bool Passou(long agora) { if (excesso == 0) return false; Anda(agora); Confere(agora); return excesso > 0 && agora - excesso >= Espera; }
    /// Tira o que não tinha como existir: primeiro as compras sem fundo, depois as Bolhas a mais.
    public bool Corrige(ref string inv, ref string veic, long agora)
    {
        if (excesso == 0) return false; Anda(agora); Confere(agora); if (excesso == 0) return false; var i = JsonNode.Parse(inv == "" ? "{\"tem\":[],\"quantos\":[]}" : inv); var v = veic == "" ? null : JsonNode.Parse(veic);
        while (teto + Livre < 0 && novos.Count > 0)
        {
            var (ve, id, n, paga) = novos[^1]; novos.RemoveAt(novos.Count - 1); teto += paga; if (ve) { veiculos.Remove(id); if (v?["l"] is JsonArray l) foreach (var x in l) if ((string)x["id"] == id) x["tem"] = false; continue; }
            int fica = Math.Max(0, itens.GetValueOrDefault(id) - n); if (fica > 0) itens[id] = fica; else itens.Remove(id); if (i["tem"] is not JsonArray t || i["quantos"] is not JsonArray q) continue; for (int k = t.Count - 1; k >= 0; k--) if ((string)t[k] == id) { if (fica > 0 && k < q.Count) q[k] = fica.ToString(); else { t.RemoveAt(k); if (k < q.Count) q.RemoveAt(k); if ((string)i["mao"] == id) i["mao"] = ""; } }
        }
        long s = Math.Min(Livre, Math.Max(0, bolhas - teto)); if (s > 0) Toma(s); teto = Math.Max(0, teto); bolhas = Math.Min(bolhas, teto); i["bolhas"] = bolhas; excesso = 0; novos.Clear(); inv = i.ToJsonString(); if (v != null) veic = v.ToJsonString(); return true;
    }
    /// Diferença entre duas obras: peças novas pagam o preço cheio, peças tiradas devolvem metade. Nulo se houver peça desconhecida.
    public static (long paga, long volta)? Obra(string antes, string depois)
    {
        Dictionary<string, int> C(string s) { var d = new Dictionary<string, int>(); if (string.IsNullOrEmpty(s)) return d; using var j = JsonDocument.Parse(s); foreach (var b in j.RootElement.GetProperty("blocos").EnumerateArray()) { var id = b.GetProperty("id").GetString(); if (!Precos.Pecas.ContainsKey(id)) return null; d[id] = d.GetValueOrDefault(id) + 1; } return d; }
        try { var a = C(antes) ?? new(); var b = C(depois); if (b == null) return null; long p = 0, v = 0; foreach (var (id, preco) in Precos.Pecas) { int n = b.GetValueOrDefault(id) - a.GetValueOrDefault(id); if (n > 0) p += (long)n * preco; else v += -(long)n * (preco / 2); } return (p, v); } catch (Exception e) when (e is JsonException or InvalidOperationException or KeyNotFoundException or ArgumentNullException) { return null; }
    }
}
