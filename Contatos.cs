/// Amigos, SMS e convites. Tudo roda no laço do Mundo e tudo é conferido aqui: o jogo só pede.
/// Quem não falou "amigo/lista" (jogo antigo) nunca recebe nada destas mensagens; os SMS ficam guardados para depois.
/// Mensagens (classe Msg): amigo, sms -> amigos, amigoaviso, amigonega, amigoir, convite, conversa, sms, smsnega.
public partial class Jogador { public bool contatos; public double pContato = 30, pPedido = 6, pSms = 8, pConvite = 3; public long tContato = Environment.TickCount64, tPedido = Environment.TickCount64, tSms = Environment.TickCount64, tConvite = Environment.TickCount64; }

public partial class Mundo
{
    const int MaxAmigos = 100, MaxEnviados = 20, MaxRecebidos = 50, MaxBloqueados = 200, MaxConversa = 100, DiasSms = 60, ConviteVale = 300;
    readonly Dictionary<(string de, string para), (string casa, long ate)> convites = new(); long limpaSms;

    /// amizade: uma linha por sentido. estado 1 é amigo (sempre nos dois sentidos); 0 é pedido de "a" para "b".
    void TabelasContatos()
    {
        foreach (var s in new[] { "CREATE TABLE IF NOT EXISTS amizade(a TEXT NOT NULL, b TEXT NOT NULL, estado INTEGER NOT NULL, quando INTEGER NOT NULL, PRIMARY KEY(a, b)) WITHOUT ROWID", "CREATE INDEX IF NOT EXISTS amizade_b ON amizade(b, estado)",
            "CREATE TABLE IF NOT EXISTS bloqueio(quem TEXT NOT NULL, alvo TEXT NOT NULL, quando INTEGER NOT NULL, PRIMARY KEY(quem, alvo)) WITHOUT ROWID",
            "CREATE TABLE IF NOT EXISTS sms(id INTEGER PRIMARY KEY, par TEXT NOT NULL, de TEXT NOT NULL, para TEXT NOT NULL, texto TEXT NOT NULL, quando INTEGER NOT NULL, lida INTEGER NOT NULL DEFAULT 0)", "CREATE INDEX IF NOT EXISTS sms_par ON sms(par, id)", "CREATE INDEX IF NOT EXISTS sms_para ON sms(para, lida)" }) db.Faz(s);
    }
    static string Par(string a, string b) => string.CompareOrdinal(a, b) < 0 ? a + "|" + b : b + "|" + a; // "|" não cabe em nome
    long Quantas(string sql, params object[] v) => long.Parse(db.Le(sql, v)[0][0]);
    bool Relacao(string a, string b, int estado) => db.Le("SELECT 1 FROM amizade WHERE a=? AND b=? AND estado=?", a, b, estado).Count > 0;
    bool Bloqueou(string quem, string alvo) => db.Le("SELECT 1 FROM bloqueio WHERE quem=? AND alvo=?", quem, alvo).Count > 0;
    long NAmigos(string k) => Quantas("SELECT COUNT(*) FROM amizade WHERE a=? AND estado=1", k);
    /// Ligado e com um jogo que conhece os contatos.
    Jogador Fala_(string k) => ligados.TryGetValue(k, out var j) && j.contatos ? j : null;
    void SaiuContatos(Jogador j) { db.Faz("UPDATE conta SET visto=? WHERE chave=?", Agora, j.conta.chave); foreach (var k in convites.Keys.Where(k => k.para == j.conta.chave).ToArray()) convites.Remove(k); }
    void LimpaSms() { long t = Agora; if (t < limpaSms) return; limpaSms = t + 3600; long v = t - DiasSms * 86400L; db.Faz("DELETE FROM sms WHERE quando<?", v); db.Faz("DELETE FROM amizade WHERE estado=0 AND quando<?", v); }

    /// Só o que é do próprio jogador. De 8 em 8: tipo (a amigo, r pedido recebido, e enviado, b bloqueado), nome, sala, segundos desde que saiu, não lidas, última mensagem, segundos dela, 1 se foi minha.
    void ListaContatos(Jogador j)
    {
        if (j == null) return; var eu = j.conta.chave; long t = Agora; var l = new List<string>(); void Poe(string tipo, string nome, params object[] x) { l.Add(tipo); l.Add(nome); for (int i = 0; i < 6; i++) l.Add(i < x.Length ? x[i].ToString() : ""); }
        var novas = db.Le("SELECT de, COUNT(*) FROM sms WHERE para=? AND lida=0 GROUP BY de", eu).ToDictionary(r => r[0], r => r[1]);
        foreach (var r in db.Le("SELECT c.nome, c.chave, c.visto FROM amizade a JOIN conta c ON c.chave=a.b WHERE a.a=? AND a.estado=1", eu))
        {
            bool on = ligados.TryGetValue(r[1], out var o); var u = db.Le("SELECT texto, quando, de FROM sms WHERE par=? ORDER BY id DESC LIMIT 1", Par(eu, r[1])); Poe("a", r[0], on ? o.sala.n : 0, on ? 0 : Math.Max(0, t - long.Parse(r[2])), novas.GetValueOrDefault(r[1], "0"), u.Count > 0 ? u[0][0] : "", u.Count > 0 ? Math.Max(0, t - long.Parse(u[0][1])) : 0, u.Count > 0 && u[0][2] == eu ? 1 : 0);
        }
        foreach (var r in db.Le("SELECT c.nome FROM amizade a JOIN conta c ON c.chave=a.a WHERE a.b=?1 AND a.estado=0 AND NOT EXISTS(SELECT 1 FROM bloqueio x WHERE x.quem=?1 AND x.alvo=a.a) ORDER BY a.quando DESC", eu)) Poe("r", r[0]);
        foreach (var r in db.Le("SELECT c.nome FROM amizade a JOIN conta c ON c.chave=a.b WHERE a.a=? AND a.estado=0 ORDER BY a.quando DESC", eu)) Poe("e", r[0]);
        foreach (var r in db.Le("SELECT c.nome FROM bloqueio b JOIN conta c ON c.chave=b.alvo WHERE b.quem=? ORDER BY c.nome", eu)) Poe("b", r[0]);
        j.Manda(new Msg { t = "amigos", l = l.ToArray(), n = MaxAmigos });
    }
    void Separa(string a, string b)
    {
        db.Junto(() => { db.Faz("DELETE FROM amizade WHERE estado=1 AND (a=?1 AND b=?2 OR a=?2 AND b=?1)", a, b); db.Faz("DELETE FROM sms WHERE par=?", Par(a, b)); }); convites.Remove((a, b)); convites.Remove((b, a));
    }
    void Aceita(Jogador j, string ele, string nome, Action<string> nao)
    {
        var eu = j.conta.chave; if (NAmigos(eu) >= MaxAmigos) { nao($"O limite é de {MaxAmigos} amigos"); return; } if (NAmigos(ele) >= MaxAmigos) { nao("A lista de amigos dessa pessoa está cheia"); return; }
        db.Junto(() => { foreach (var (a, b) in new[] { (eu, ele), (ele, eu) }) db.Faz("INSERT INTO amizade VALUES(?,?,1,?) ON CONFLICT(a,b) DO UPDATE SET estado=1, quando=excluded.quando", a, b, Agora); });
        ListaContatos(j); j.Manda(new Msg { t = "amigoaviso", a = "amigos", b = nome }); var o = Fala_(ele); ListaContatos(o); o?.Manda(new Msg { t = "amigoaviso", a = "aceito", b = j.conta.nome });
    }

    void ContatoOp(Jogador j, Msg m)
    {
        if (!Jogador.Gasta(ref j.pContato, ref j.tContato, 3, 30)) return; LimpaSms(); var eu = j.conta.chave; var op = m.a ?? ""; if (op == "lista") { j.contatos = true; ListaContatos(j); return; }
        string nome = Regras.Nome(m.b); if (nome != null) nome = Existe(nome); void Nao(string x) => j.Manda(new Msg { t = "amigonega", a = x, b = nome, c = op });
        if (nome == null) { Nao(op is "pede" or "bloqueia" ? "Ninguém com esse nome joga aqui" : "Vocês não são amigos"); return; } var ele = nome.ToLowerInvariant(); if (ele == eu) { Nao("Esse é o seu próprio nome"); return; } bool amigos = Relacao(eu, ele, 1); var o = Fala_(ele);
        switch (op)
        {
            case "pede":
                if (amigos) { Nao("Vocês já são amigos"); return; } if (Bloqueou(eu, ele)) { Nao("Você bloqueou essa pessoa. Desbloqueie primeiro"); return; } if (Relacao(ele, eu, 0)) { Aceita(j, ele, nome, Nao); return; } if (Relacao(eu, ele, 0)) { Nao("Você já mandou um pedido. Agora é esperar"); return; }
                if (!Jogador.Gasta(ref j.pPedido, ref j.tPedido, .1, 6)) { Nao("Calma! Espere um pouco para mandar outro pedido"); return; } if (NAmigos(eu) >= MaxAmigos) { Nao($"O limite é de {MaxAmigos} amigos"); return; } if (Quantas("SELECT COUNT(*) FROM amizade WHERE a=? AND estado=0", eu) >= MaxEnviados) { Nao("Você tem pedidos demais esperando resposta"); return; }
                // quem está bloqueado recebe a mesma resposta de sempre, e o outro lado nunca fica sabendo
                bool escondido = Bloqueou(ele, eu); if (!escondido && Quantas("SELECT COUNT(*) FROM amizade a WHERE b=?1 AND estado=0 AND NOT EXISTS(SELECT 1 FROM bloqueio x WHERE x.quem=?1 AND x.alvo=a.a)", ele) >= MaxRecebidos) { Nao("Essa pessoa tem pedidos demais para responder"); return; }
                db.Faz("INSERT INTO amizade VALUES(?,?,0,?)", eu, ele, Agora); ListaContatos(j); j.Manda(new Msg { t = "amigoaviso", a = "enviado", b = nome }); if (!escondido && o != null) { ListaContatos(o); o.Manda(new Msg { t = "amigoaviso", a = "pedido", b = j.conta.nome }); } return;
            case "aceita": if (!Relacao(ele, eu, 0) || Bloqueou(eu, ele)) { Nao("Esse pedido não existe mais"); ListaContatos(j); return; } Aceita(j, ele, nome, Nao); return;
            case "recusa": db.Faz("DELETE FROM amizade WHERE a=? AND b=? AND estado=0", ele, eu); ListaContatos(j); return; // sem avisar quem pediu
            case "cancela": db.Faz("DELETE FROM amizade WHERE a=? AND b=? AND estado=0", eu, ele); ListaContatos(j); if (!Bloqueou(ele, eu)) ListaContatos(o); return;
            case "tira": if (amigos) { Separa(eu, ele); ListaContatos(o); } ListaContatos(j); return;
            case "bloqueia":
                if (Quantas("SELECT COUNT(*) FROM bloqueio WHERE quem=?", eu) >= MaxBloqueados) { Nao("Sua lista de bloqueados está cheia"); return; } db.Faz("INSERT OR IGNORE INTO bloqueio VALUES(?,?,?)", eu, ele, Agora); db.Faz("DELETE FROM amizade WHERE a=? AND b=? AND estado=0", eu, ele); if (amigos) { Separa(eu, ele); ListaContatos(o); } ListaContatos(j); return;
            case "desbloqueia": db.Faz("DELETE FROM bloqueio WHERE quem=? AND alvo=?", eu, ele); ListaContatos(j); return;
        }
        if (!amigos) { Nao("Vocês não são amigos"); return; }
        switch (op)
        {
            case "vai":
                {
                    if (!ligados.TryGetValue(ele, out var x)) { Nao("Essa pessoa não está jogando agora"); return; } var onde = x.casa; bool pode = true; if (onde != "") { if (!casas.TryGetValue(onde, out var k)) { Nao("Seu amigo está em um lugar só dele"); return; } pode = Pode(k, j.conta.nome, Acesso.Entrar); }
                    if (!MudaSala(j, x.sala)) { Nao($"A sala {x.sala.n} está cheia"); return; } j.Manda(new Msg { t = "amigoir", a = "vai", b = nome, c = onde, n = pode ? 1 : 0, m = x.id }); return;
                }
            case "convida":
                {
                    if (!casas.TryGetValue(m.c ?? "", out var k) || !Pode(k, j.conta.nome, Acesso.Visitas)) { Nao("Você não pode convidar para essa casa"); return; } if (o == null) { Nao(ligados.ContainsKey(ele) ? "O jogo do seu amigo é antigo e não recebe convites" : "Essa pessoa não está jogando agora"); return; }
                    if (!Jogador.Gasta(ref j.pConvite, ref j.tConvite, .1, 3)) { Nao("Calma! Espere um pouco para convidar de novo"); return; } convites[(eu, ele)] = (k.id, Agora + ConviteVale); j.Manda(new Msg { t = "amigoaviso", a = "convidado", b = nome }); o.Manda(new Msg { t = "convite", a = j.conta.nome, b = k.id, n = j.sala.n, m = ConviteVale }); return;
                }
            case "recusaconvite": if (convites.Remove((ele, eu))) o?.Manda(new Msg { t = "amigoaviso", a = "naopode", b = j.conta.nome }); return;
            case "aceitaconvite":
                {
                    if (!convites.TryGetValue((ele, eu), out var v) || v.ate < Agora || !casas.TryGetValue(v.casa, out var k) || !Pode(k, nome, Acesso.Visitas)) { convites.Remove((ele, eu)); Nao("Esse convite não vale mais"); return; }
                    if (ligados.TryGetValue(ele, out var x) && !MudaSala(j, x.sala)) { Nao($"A sala {x.sala.n} está cheia"); return; } convites.Remove((ele, eu)); if (!Pode(k, j.conta.nome, Acesso.Entrar) || k.pedidos.Contains(j.conta.nome)) { k.pedidos.Remove(j.conta.nome); if (!Pode(k, j.conta.nome, Acesso.Entrar)) k.visitas.Add(j.conta.nome); Grava(k); }
                    j.Manda(new Msg { t = "amigoir", a = "casa", b = nome, c = k.id, n = Pode(k, j.conta.nome, Acesso.Entrar) ? 1 : 0, m = x?.id ?? 0 }); o?.Manda(new Msg { t = "amigoaviso", a = "vem", b = j.conta.nome }); return;
                }
        }
    }
    /// Falso se não cabe. O laço é um só, então o lugar visto aqui ainda está livre na troca.
    bool MudaSala(Jogador j, Sala s) { if (s == j.sala) return true; if (s.Quantos >= porSala) return false; Chegou(j, new Msg { t = "sala", n = s.n }); return j.sala == s; }

    void SmsOp(Jogador j, Msg m)
    {
        if (m.a != "manda" && !Jogador.Gasta(ref j.pContato, ref j.tContato, 3, 30)) return; var eu = j.conta.chave; var nome = Regras.Nome(m.b); if (nome != null) nome = Existe(nome); var ele = nome?.ToLowerInvariant(); void Nao(string x) => j.Manda(new Msg { t = "smsnega", a = x, b = nome, m = m.m }); if (nome == null || !Relacao(eu, ele, 1)) { Nao("Vocês não são amigos"); return; } var par = Par(eu, ele);
        switch (m.a)
        {
            case "manda":
                {
                    var x = Regras.Fala(m.c); if (x == "") { Nao("Escreva alguma coisa"); return; } if (!Jogador.Gasta(ref j.pSms, ref j.tSms, 20 / 60.0, 8)) { Nao("Calma! Espere um pouco para mandar outra"); return; } long t = Agora, id = 0;
                    db.Junto(() => { db.Faz("INSERT INTO sms(par,de,para,texto,quando) VALUES(?,?,?,?,?)", par, eu, ele, x, t); id = Quantas("SELECT last_insert_rowid()"); db.Faz("DELETE FROM sms WHERE par=?1 AND id<=(SELECT id FROM sms WHERE par=?1 ORDER BY id DESC LIMIT 1 OFFSET ?2)", par, MaxConversa); });
                    j.Manda(new Msg { t = "sms", a = "foi", b = nome, c = x, n = (int)id, m = m.m }); Fala_(ele)?.Manda(new Msg { t = "sms", a = "chegou", b = j.conta.nome, c = x, n = (int)id }); return;
                }
            case "abre": { db.Faz("UPDATE sms SET lida=1 WHERE para=? AND lida=0 AND de=?", eu, ele); var l = new List<string>(); long t = Agora; foreach (var r in db.Le("SELECT id, de, quando, texto FROM sms WHERE par=? ORDER BY id", par)) { l.Add(r[0]); l.Add(r[1] == eu ? "1" : "0"); l.Add(Math.Max(0, t - long.Parse(r[2])).ToString()); l.Add(r[3]); } j.Manda(new Msg { t = "conversa", b = nome, l = l.ToArray() }); return; }
            case "leu": db.Faz("UPDATE sms SET lida=1 WHERE para=? AND lida=0 AND de=?", eu, ele); return;
        }
    }
}
