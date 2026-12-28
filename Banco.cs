using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;

/// Banco em um arquivo só, usando a biblioteca SQLite do sistema. Só o laço do Mundo chama estas funções.
public sealed class Banco : IDisposable
{
    const string L = "sqlite3"; IntPtr db; readonly string arquivo;
    static Banco() => NativeLibrary.SetDllImportResolver(Assembly.GetExecutingAssembly(), (n, a, p) => { if (n == L) foreach (var x in new[] { "sqlite3", "libsqlite3.so.0", "libsqlite3.dylib" }) if (NativeLibrary.TryLoad(x, a, p, out var h)) return h; return IntPtr.Zero; });
    [DllImport(L)] static extern int sqlite3_open_v2(byte[] f, out IntPtr db, int flags, IntPtr vfs); [DllImport(L)] static extern int sqlite3_close_v2(IntPtr db);
    [DllImport(L)] static extern int sqlite3_prepare_v2(IntPtr db, byte[] sql, int n, out IntPtr st, IntPtr resto); [DllImport(L)] static extern int sqlite3_step(IntPtr st); [DllImport(L)] static extern int sqlite3_finalize(IntPtr st);
    [DllImport(L)] static extern int sqlite3_bind_text(IntPtr st, int i, byte[] s, int n, IntPtr d); [DllImport(L)] static extern int sqlite3_bind_int64(IntPtr st, int i, long v); [DllImport(L)] static extern int sqlite3_bind_null(IntPtr st, int i);
    [DllImport(L)] static extern int sqlite3_column_count(IntPtr st); [DllImport(L)] static extern IntPtr sqlite3_column_text(IntPtr st, int i); [DllImport(L)] static extern int sqlite3_column_bytes(IntPtr st, int i); [DllImport(L)] static extern IntPtr sqlite3_errmsg(IntPtr db);

    public Banco(string arq)
    {
        arquivo = Path.GetFullPath(arq); Directory.CreateDirectory(Path.GetDirectoryName(arquivo)); if (sqlite3_open_v2(Z(arquivo), out db, 2 | 4 | 0x10000, IntPtr.Zero) != 0) throw new Exception("Não abriu o banco: " + Erro);
        foreach (var s in new[] { "PRAGMA journal_mode=WAL", "PRAGMA synchronous=NORMAL", "PRAGMA busy_timeout=4000",
            "CREATE TABLE IF NOT EXISTS conta(chave TEXT PRIMARY KEY, nome TEXT NOT NULL, vaga INTEGER NOT NULL DEFAULT -1, blocos TEXT NOT NULL DEFAULT '', criada INTEGER NOT NULL, visto INTEGER NOT NULL)",
            "CREATE TABLE IF NOT EXISTS token(hash TEXT PRIMARY KEY, conta TEXT NOT NULL, quando INTEGER NOT NULL)",
            "CREATE TABLE IF NOT EXISTS codigo(conta TEXT PRIMARY KEY, hash TEXT NOT NULL, ate INTEGER NOT NULL, erros INTEGER NOT NULL DEFAULT 0)",
            "CREATE TABLE IF NOT EXISTS guardado(conta TEXT NOT NULL, chave TEXT NOT NULL, valor TEXT NOT NULL, PRIMARY KEY(conta, chave)) WITHOUT ROWID",
            "CREATE TABLE IF NOT EXISTS carteira(conta TEXT PRIMARY KEY, dados TEXT NOT NULL)",
            "CREATE TABLE IF NOT EXISTS casa(id TEXT PRIMARY KEY, dados TEXT NOT NULL)", "CREATE TABLE IF NOT EXISTS quarto(id TEXT PRIMARY KEY, texto TEXT NOT NULL)" }) Faz(s);
    }
    static byte[] Z(string s) => Encoding.UTF8.GetBytes(s + "\0"); string Erro => Marshal.PtrToStringUTF8(sqlite3_errmsg(db));
    /// Roda um comando com ? no lugar dos valores (nunca texto colado) e devolve as linhas.
    public List<string[]> Le(string sql, params object[] v)
    {
        if (sqlite3_prepare_v2(db, Z(sql), -1, out var st, IntPtr.Zero) != 0) throw new Exception(Erro);
        try
        {
            for (int i = 0; i < v.Length; i++) { if (v[i] is null) sqlite3_bind_null(st, i + 1); else if (v[i] is int or long) sqlite3_bind_int64(st, i + 1, Convert.ToInt64(v[i])); else { var b = Encoding.UTF8.GetBytes((string)v[i]); sqlite3_bind_text(st, i + 1, b.Length == 0 ? new byte[1] : b, b.Length, -1); } }
            var l = new List<string[]>(); int n = sqlite3_column_count(st), r; while ((r = sqlite3_step(st)) == 100) { var x = new string[n]; for (int i = 0; i < n; i++) { var p = sqlite3_column_text(st, i); x[i] = p == IntPtr.Zero ? "" : Marshal.PtrToStringUTF8(p, sqlite3_column_bytes(st, i)); } l.Add(x); }
            if (r != 101) throw new Exception(Erro); return l;
        }
        finally { sqlite3_finalize(st); }
    }
    public void Faz(string sql, params object[] v) => Le(sql, v);
    /// Várias mudanças que valem juntas ou nenhuma.
    public void Junto(Action f) { Faz("BEGIN IMMEDIATE"); try { f(); Faz("COMMIT"); } catch { Faz("ROLLBACK"); throw; } }
    /// Cópia inteira e segura, com o servidor ligado. Guarda as 7 mais novas.
    public void Copia() { var d = Path.Combine(Path.GetDirectoryName(arquivo), "copias"); Directory.CreateDirectory(d); var f = Path.Combine(d, $"aquaria-{DateTime.UtcNow:yyyy-MM-dd}.db"); if (File.Exists(f)) return; Faz("VACUUM INTO ?", f); foreach (var x in Directory.GetFiles(d, "aquaria-*.db").OrderByDescending(x => x).Skip(7)) File.Delete(x); }
    public void Dispose() { if (db != IntPtr.Zero) { sqlite3_close_v2(db); db = IntPtr.Zero; } }
}
