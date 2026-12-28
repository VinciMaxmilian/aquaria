using System.Text.Json;
using System.Text.Json.Serialization;

/// Um formato só para todas as mensagens de texto. O jogo usa a mesma classe (Rede.cs): mudou aqui, muda lá e sobe o Protocolo.
/// Posições vão em binário, à parte, porque passam 12 vezes por segundo.
public class Msg { public string t, a, b, c, d; public int n, m; public float f; public string[] l; public bool[] p; }

public class Morador { public string nome = ""; public bool aceitou; public bool[] pode = { true, true, true, true }; }
public class Casa { public string id = "", dono = ""; public int porta = 1; public List<Morador> moradores = new(); public List<string> pedidos = new(), visitas = new(); }

public static class J
{
    static readonly JsonSerializerOptions o = new() { IncludeFields = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }, tudo = new() { IncludeFields = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
    public static byte[] Bytes(Msg m) => JsonSerializer.SerializeToUtf8Bytes(m, o); public static Msg Le(ReadOnlySpan<byte> b) => JsonSerializer.Deserialize<Msg>(b, o);
    public static string De(Casa c) => JsonSerializer.Serialize(c, tudo); public static Casa Casa(string s) => JsonSerializer.Deserialize<Casa>(s, tudo);
}
