/// Contas de endereço iguais às do jogo (Imoveis.cs). Prédios B, O, V e L; blocos A, B, C...; 5 andares de 5 portas.
public static class Regras
{
    public const int Protocolo = 1, Andares = 5, Portas = 5, Vagas = 16, CasasPorConta = 6; public const string Predios = "BOVL";
    public static bool Endereco(string id, out char predio, out int bloco)
    {
        predio = ' '; bloco = 0; var p = (id ?? "").Split('-'); if (p.Length != 3 || p[0].Length != 1 || !Predios.Contains(p[0][0]) || p[1].Length is < 1 or > 3 || p[2].Length != 3 || !p[2].All(char.IsAsciiDigit)) return false;
        foreach (var ch in p[1]) { if (ch is < 'A' or > 'Z') return false; bloco = bloco * 26 + ch - 'A' + 1; } bloco--; predio = p[0][0]; int n = int.Parse(p[2]), a = n / 100, q = n % 100; return a is >= 1 and <= Andares && q is >= 1 and <= Portas;
    }
    /// O próximo bloco abre quando 80% do anterior está vendido.
    public static int Blocos(IEnumerable<Casa> casas, char predio) { var c = new Dictionary<int, int>(); foreach (var x in casas) if (x.dono != "" && Endereco(x.id, out var p, out int b) && p == predio) c[b] = c.GetValueOrDefault(b) + 1; for (int b = 0; ; b++) if (c.GetValueOrDefault(b) < 20) return b + 1; }
    public static string Nome(string s) { s = string.Join(' ', (s ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)); return s.Length is >= 2 and <= 16 && s.All(c => char.IsLetterOrDigit(c) || c is ' ' or '_' or '-' or '.') && s.ToLowerInvariant() is not ("eu" or "aquaria" or "admin") ? s : null; }
    public static string Fala(string s) { s = new string((s ?? "").Where(c => !char.IsControl(c) && c != '<' && c != '>').ToArray()).Trim(); return s.Length > 140 ? s[..140] : s; }
    /// O que o jogo pode guardar na conta, e o tamanho máximo de cada coisa.
    public static int Limite(string chave) => chave switch { "aq_aparencia" => 4_000, "aq_inventario" => 60_000, "aq_veiculos" => 8_000, "aq_corrida" => 24_000, "aq_principal" => 40, "aq_quarto" => 200_000, _ => 0 };
}
