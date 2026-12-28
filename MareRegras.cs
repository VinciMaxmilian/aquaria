using System;
using System.Collections.Generic;

/// Regras do Maré, sem nada de tela. Baralho próprio de 104 cartas: 4 elementos, números de 1 a 9, três marés e duas cartas livres.
/// Ganha quem ficar sem cartas. Combina por elemento ou por símbolo.
public class MareRegras
{
    public enum Elem { Agua, Folha, Sol, Coral, Livre } public enum Tipo { Numero, Onda, Bolha, Redemoinho, Arco, Tsunami }
    public sealed class Carta { public Elem e; public Tipo t; public int n; public int id; public bool Livre => t is Tipo.Arco or Tipo.Tsunami; public string Nome => t switch { Tipo.Numero => $"{n} de {Elemento(e)}", Tipo.Onda => "Onda de " + Elemento(e), Tipo.Bolha => "Bolha de " + Elemento(e), Tipo.Redemoinho => "Redemoinho de " + Elemento(e), Tipo.Arco => "Arco-íris", _ => "Tsunami" }; }
    public static string Elemento(Elem e) => e switch { Elem.Agua => "Água", Elem.Folha => "Folha", Elem.Sol => "Sol", Elem.Coral => "Coral", _ => "todos" };
    public readonly List<Carta> Monte = new(), Mesa = new(); public readonly List<Carta>[] Maos; public Elem Vale { get; private set; } public int Vez { get; private set; } public int Sentido { get; private set; } = 1; public int Vencedor { get; private set; } = -1; public int Onda { get; private set; } public readonly bool[] Gota; readonly Random rng; public int Jogadas { get; private set; }
    /// Avisos para a tela: quem, o quê.
    public event Action<int, string> Conta;
    public Carta Topo => Mesa[^1]; public int N => Maos.Length;
    public MareRegras(int jogadores, int semente)
    {
        rng = new Random(semente); Maos = new List<Carta>[jogadores]; Gota = new bool[jogadores]; int id = 0; void P(Elem e, Tipo t, int n, int v) { for (int i = 0; i < v; i++) Monte.Add(new Carta { e = e, t = t, n = n, id = id++ }); }
        for (int e = 0; e < 4; e++) { for (int n = 1; n <= 9; n++) P((Elem)e, Tipo.Numero, n, 2); P((Elem)e, Tipo.Onda, 0, 2); P((Elem)e, Tipo.Bolha, 0, 2); P((Elem)e, Tipo.Redemoinho, 0, 2); } P(Elem.Livre, Tipo.Arco, 0, 4); P(Elem.Livre, Tipo.Tsunami, 0, 4); Mistura(Monte);
        for (int i = 0; i < jogadores; i++) Maos[i] = new(); for (int k = 0; k < 6; k++) for (int i = 0; i < jogadores; i++) Maos[i].Add(Tira()); int m = Monte.FindLastIndex(c => c.t == Tipo.Numero); var pr = Monte[m]; Monte.RemoveAt(m); Mesa.Add(pr); Vale = pr.e; Vez = 0;
    }
    void Mistura(List<Carta> l) { for (int i = l.Count - 1; i > 0; i--) { int k = rng.Next(i + 1); (l[i], l[k]) = (l[k], l[i]); } }
    Carta Tira() { if (Monte.Count == 0) { if (Mesa.Count < 2) return null; var t = Topo; Mesa.RemoveAt(Mesa.Count - 1); Monte.AddRange(Mesa); Mesa.Clear(); Mesa.Add(t); Mistura(Monte); Conta?.Invoke(-1, "embaralha"); } var c = Monte[^1]; Monte.RemoveAt(Monte.Count - 1); return c; }
    public int Proximo(int p, int k = 1) => ((p + Sentido * k) % N + N) % N;
    /// Com uma onda vindo, só outra onda, um tsunami ou uma bolha (que protege) podem responder.
    public bool Pode(Carta c) => Onda > 0 ? c.t is Tipo.Onda or Tipo.Tsunami || c.t == Tipo.Bolha : c.Livre || c.e == Vale || c.t == Topo.t && (c.t != Tipo.Numero || c.n == Topo.n);
    public bool TemJogada(int p) => Maos[p].Exists(Pode);
    public bool Joga(int p, Carta c, Elem escolha = Elem.Agua)
    {
        if (Vencedor >= 0 || p != Vez || !Maos[p].Contains(c) || !Pode(c)) return false; Maos[p].Remove(c); Mesa.Add(c); Vale = c.Livre ? escolha == Elem.Livre ? Elem.Agua : escolha : c.e; Gota[p] = false; Jogadas++; if (Maos[p].Count == 0) { Vencedor = p; return true; }
        int pula = 1; switch (c.t) { case Tipo.Onda: Onda += 2; break; case Tipo.Tsunami: Onda += 3; break; case Tipo.Bolha: if (Onda > 0) { Onda = 0; Conta?.Invoke(p, "protegeu"); } else { pula = 2; Conta?.Invoke(Proximo(p), "pulou"); } break; case Tipo.Redemoinho: Sentido = -Sentido; if (N == 2) pula = 2; Conta?.Invoke(p, "virou"); break; }
        Vez = Proximo(p, pula); return true;
    }
    /// Compra: a onda inteira, ou uma carta. Devolve as cartas; se for uma só e servir, quem comprou ainda pode jogá-la.
    public List<Carta> Compra(int p) { var l = new List<Carta>(); if (p != Vez || Vencedor >= 0) return l; int k = Onda > 0 ? Onda : 1; bool onda = Onda > 0; for (int i = 0; i < k; i++) { var c = Tira(); if (c == null) break; Maos[p].Add(c); l.Add(c); } Onda = 0; Gota[p] = false; if (onda || l.Count == 0 || !Pode(l[0])) Vez = Proximo(p); return l; }
    public void Passa(int p) { if (p == Vez && Onda == 0) Vez = Proximo(p); }
    /// "Última gota!": com uma carta na mão tem que avisar; quem esquece leva duas.
    public void Avisa(int p) => Gota[p] = true; public List<Carta> Esqueceu(int p) { var l = new List<Carta>(); if (Maos[p].Count != 1 || Gota[p]) return l; for (int i = 0; i < 2; i++) { var c = Tira(); if (c != null) { Maos[p].Add(c); l.Add(c); } } return l; }
    /// Escolha do robô: guarda as livres, segura bolha para se proteger e ataca quem está perto de ganhar.
    public (Carta c, Elem e) Pensa(int p)
    {
        Carta m = null; float melhor = -1e9f; var mao = Maos[p]; int perigo = Maos[Proximo(p)].Count; foreach (var c in mao) { if (!Pode(c)) continue; float v = (float)rng.NextDouble() * 2; v += c.t switch { Tipo.Numero => 4 + c.n * .1f, Tipo.Onda => perigo < 3 ? 9 : 4.5f, Tipo.Tsunami => perigo < 3 ? 8 : 1, Tipo.Bolha => Onda > 0 ? 7 : perigo < 3 ? 6 : 2.5f, Tipo.Redemoinho => perigo < 3 ? 6 : 4, _ => 0 }; v += mao.FindAll(x => x.e == c.e).Count * .5f; if (v > melhor) { melhor = v; m = c; } }
        var e = Elem.Agua; int q = -1; for (int i = 0; i < 4; i++) { int n = mao.FindAll(x => x.e == (Elem)i).Count; if (n > q) { q = n; e = (Elem)i; } } return (m, e);
    }
    /// Online: o servidor manda como está a mesa; aqui só se copia.
    public void Retrato(Elem vale, int vez, int sentido, int onda, int vencedor) { Vale = vale; Vez = vez; Sentido = sentido; Onda = onda; Vencedor = vencedor; }
    public int Total { get { int s = Monte.Count + Mesa.Count; foreach (var m in Maos) s += m.Count; return s; } }
}
