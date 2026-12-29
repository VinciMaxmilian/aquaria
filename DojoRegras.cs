using System;
using System.Collections.Generic;

/// Regras do Duelo dos Elementos, sem nada de tela: o servidor roda este mesmo arquivo.
/// Os dois escolhem uma carta ao mesmo tempo. Fogo queima Planta, Planta bebe Água, Água apaga Fogo; no mesmo elemento vale o número.
/// Quem ganha a rodada fica com o selo da carta. Vence quem juntar um selo de cada elemento, ou três do mesmo.
public class DojoRegras
{
    public enum Elem { Fogo, Agua, Planta } public enum Poder { Nada, Forca, Vira }
    public sealed class Carta { public int id, n; public Elem e; public Poder p; }
    public static readonly Carta[] Todas = Faz(); public const int NaMao = 5;
    static Carta[] Faz() { var l = new List<Carta>(); for (int e = 0; e < 3; e++) { for (int n = 2; n <= 9; n++) l.Add(new Carta { id = l.Count, e = (Elem)e, n = n }); l.Add(new Carta { id = l.Count, e = (Elem)e, n = 5, p = Poder.Forca }); l.Add(new Carta { id = l.Count, e = (Elem)e, n = 4, p = Poder.Vira }); } return l.ToArray(); }
    public static string Nome(Elem e) => e switch { Elem.Fogo => "Fogo", Elem.Agua => "Água", _ => "Planta" };
    /// 1 se a vence b, -1 se perde, 0 se é o mesmo elemento.
    public static int Contra(Elem a, Elem b) => a == b ? 0 : ((int)a - (int)b + 3) % 3 == 1 ? 1 : -1;

    readonly Random rng; readonly List<Carta>[] monte = { new(), new() }; public readonly List<Carta>[] Maos = { new(), new() }; public readonly int[][] Selos = { new int[3], new int[3] }; readonly Carta[] escolha = new Carta[2];
    /// Na próxima rodada a carta deste jogador vale +3; ou o menor número vence.
    public readonly bool[] Forca = new bool[2]; public bool Virada { get; private set; } public int Rodada { get; private set; } public int Vencedor { get; private set; } = -1;
    public struct Lance { public Carta a, b; public int venceu; public bool elemento, virada; public int na, nb; } public Lance Ultimo { get; private set; }
    public DojoRegras(int semente) { rng = new Random(semente); for (int p = 0; p < 2; p++) { monte[p].AddRange(Todas); for (int i = monte[p].Count - 1; i > 0; i--) { int k = rng.Next(i + 1); (monte[p][i], monte[p][k]) = (monte[p][k], monte[p][i]); } Enche(p); } }
    void Enche(int p) { while (Maos[p].Count < NaMao) { Maos[p].Add(monte[p][0]); monte[p].RemoveAt(0); } }
    public bool Escolheu(int p) => escolha[p] != null; public Carta Da(int p, int id) => Maos[p].Find(c => c.id == id);
    /// Falso se a carta não está na mão ou se já escolheu. Quando os dois escolhem, chame Resolve.
    public bool Escolhe(int p, int id) { var c = Da(p, id); if (Vencedor >= 0 || c == null || escolha[p] != null) return false; escolha[p] = c; return true; }
    public bool Prontos => escolha[0] != null && escolha[1] != null;
    public Lance Resolve()
    {
        var a = escolha[0]; var b = escolha[1]; int na = a.n + (Forca[0] ? 3 : 0), nb = b.n + (Forca[1] ? 3 : 0), r = Contra(a.e, b.e); bool el = r != 0; if (!el) r = Math.Sign(na - nb) * (Virada ? -1 : 1);
        var l = new Lance { a = a, b = b, na = na, nb = nb, virada = Virada, elemento = el, venceu = r > 0 ? 0 : r < 0 ? 1 : -1 }; Forca[0] = a.p == Poder.Forca; Forca[1] = b.p == Poder.Forca; Virada = a.p == Poder.Vira ^ b.p == Poder.Vira; Rodada++;
        if (l.venceu >= 0) { var s = Selos[l.venceu]; s[(int)(l.venceu == 0 ? a : b).e]++; if (Ganhou(s)) Vencedor = l.venceu; } for (int p = 0; p < 2; p++) { Maos[p].Remove(escolha[p]); monte[p].Add(escolha[p]); escolha[p] = null; Enche(p); } return Ultimo = l;
    }
    public static bool Ganhou(int[] s) => s[0] > 0 && s[1] > 0 && s[2] > 0 || s[0] > 2 || s[1] > 2 || s[2] > 2;
    /// Quanto vale ganhar um selo deste elemento: fechar a partida vale muito.
    static float Vale(int[] s, int e) { var t = (int[])s.Clone(); t[e]++; return Ganhou(t) ? 6 : s[e] == 0 ? 2 : s[e] == 2 ? 6 : 1.2f; }
    /// Escolha do sensei. Nível 0 joga quase ao acaso; 1 pensa no que interessa a cada um; 2 pensa mais e erra menos. Nunca olha a mão do outro.
    public int Pensa(int p, int nivel)
    {
        var mao = Maos[p]; var ele = Selos[1 - p]; if (rng.NextDouble() < (nivel == 0 ? .65 : nivel == 1 ? .28 : .08)) return mao[rng.Next(mao.Count)].id; var peso = new float[3]; float soma = 0; for (int e = 0; e < 3; e++) soma += peso[e] = 1 + Vale(ele, e) * (nivel == 2 ? .55f : .3f); int melhor = mao[0].id; float m = -1e9f;
        foreach (var c in mao) { float v = (float)rng.NextDouble() * .4f; for (int e = 0; e < 3; e++) { float q = peso[e] / soma; int r = Contra(c.e, (Elem)e); float eu = Vale(Selos[p], (int)c.e), dele = Vale(ele, e), meio = Math.Clamp((c.n + (Forca[p] ? 3 : 0) - 5.5f) / 4.5f, -1, 1) * (Virada ? -1 : 1); v += q * (r > 0 ? eu : r < 0 ? -dele : meio > 0 ? meio * eu : meio * dele); } v += c.p == Poder.Forca ? .25f : 0; if (v > m) { m = v; melhor = c.id; } } return melhor;
    }
    /// Online: copia o retrato que o servidor mandou. A mão é a minha; a do outro nunca vem.
    public void Retrato(IEnumerable<int> mao, int[] meus, int[] dele, bool forcaMinha, bool forcaDele, bool virada, int rodada, int vencedor) { Maos[0].Clear(); foreach (var i in mao) Maos[0].Add(Todas[i]); meus.CopyTo(Selos[0], 0); dele.CopyTo(Selos[1], 0); Forca[0] = forcaMinha; Forca[1] = forcaDele; Virada = virada; Rodada = rodada; Vencedor = vencedor; }
}
