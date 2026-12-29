using System;
using System.Collections.Generic;

/// Regras das corridas (mar, terra e ar): ordem das boias, voltas, tempo e posição. Não usa a Unity: o servidor pode rodar estas mesmas contas.
/// Só conta quem passa POR DENTRO do arco aceso, no sentido certo. Passou por fora: a boia continua valendo e é preciso voltar.
public class CorridaRegras
{
    public struct Boia { public float x, z, fx, fz, y; } // centro e frente (comprimento 1)
    public enum Fase { Espera, Contagem, Valendo, Fim } public enum Tipo { Local, Robo, Remoto } public enum Fato { Conta, Larga, Boia, Perdeu, Volta, Chegou, Desistiu, Fim }
    public class Corredor
    {
        public int id, passadas, posicao = 1, perdidas; public string nome = ""; public Tipo tipo; public float x, z, y, t, tempo, inicioVolta, melhorVolta, progresso; public bool chegou, desistiu, perdida, tem;
        public bool Correndo => !chegou && !desistiu;
    }
    public readonly Boia[] Boias; public readonly int Voltas; public readonly float Meia; public readonly List<Corredor> Todos = new(); readonly List<Corredor> ordem = new(); public IReadOnlyList<Corredor> Ordem => ordem;
    /// Segundos desde a largada; negativo durante a contagem.
    public float Relogio { get; private set; } public Fase Agora { get; private set; } public int Conta { get; private set; }
    /// Segundos de espera depois do primeiro a chegar; 0 espera todos. Um passo maior que Salto é teletransporte e não vale boia.
    public float Limite = 90, Salto = 30, Altura = 0; /* aros no ar: até que diferença de altura vale; 0 não olha */ float primeiro = -1;
    public event Action<Corredor, Fato> Houve;

    public CorridaRegras(Boia[] boias, int voltas, float meia) { Boias = boias; Voltas = voltas; Meia = meia; }
    public Corredor Entra(int id, string nome, Tipo tipo, float x, float z) { var c = new Corredor { id = id, nome = nome, tipo = tipo, x = x, z = z, tem = true, posicao = Todos.Count + 1 }; Todos.Add(c); ordem.Add(c); return c; }
    public void Sai(Corredor c) { if (!c.Correndo) return; c.desistiu = true; c.tempo = Math.Max(0, Relogio); Houve?.Invoke(c, Fato.Desistiu); Ordena(); Confere(); }
    public void Larga(float falta = 3) { Relogio = -falta; Conta = 0; Agora = Fase.Contagem; }
    /// Online: acerta o relógio pelo do servidor.
    public void Acerta(float relogio) => Relogio = relogio;
    public int Proxima(Corredor c) => c.passadas % Boias.Length;
    public int VoltaDe(Corredor c) => Math.Min(Voltas, Math.Max(0, c.passadas - 1) / Boias.Length + 1);
    /// Última boia que valeu, ou -1 se ainda nem largou.
    public int Ultima(Corredor c) => c.passadas == 0 ? -1 : (c.passadas - 1) % Boias.Length;

    public void Passo(float dt)
    {
        if (Agora is Fase.Espera or Fase.Fim) return; Relogio += dt;
        if (Agora == Fase.Contagem) { if (Relogio >= 0) { Conta = 0; Agora = Fase.Valendo; Houve?.Invoke(null, Fato.Larga); } else { int n = (int)Math.Ceiling(-Relogio); if (n != Conta && n <= 3) { Conta = n; Houve?.Invoke(null, Fato.Conta); } } }
        if (Agora == Fase.Valendo && Limite > 0 && primeiro >= 0 && Relogio > primeiro + Limite) { foreach (var c in Todos) if (c.Correndo) { c.desistiu = true; c.tempo = Relogio; Houve?.Invoke(c, Fato.Desistiu); } Ordena(); Confere(); }
    }
    /// Onde o corredor está no instante t. A hora da passagem é calculada entre este ponto e o anterior.
    public void Move(Corredor c, float x, float z, float t, float y = 0)
    {
        c.y = y;
        if (Agora == Fase.Valendo && c.tem && c.Correndo)
        {
            float dx = x - c.x, dz = z - c.z; if (dx * dx + dz * dz < Salto * Salto)
            {
                var b = Boias[Proxima(c)]; float a0 = (c.x - b.x) * b.fx + (c.z - b.z) * b.fz, a1 = (x - b.x) * b.fx + (z - b.z) * b.fz;
                if (a0 < 0 && a1 >= 0) { float k = -a0 / (a1 - a0), l = Math.Abs((c.x + dx * k - b.x) * b.fz - (c.z + dz * k - b.z) * b.fx); if (Altura > 0) l = Math.Max(l, Math.Abs(y - b.y) * Meia / Altura); if (l <= Meia) Passa(c, Math.Max(0, c.t + (t - c.t) * k)); else if (l < Meia * 5 && !c.perdida) { c.perdida = true; c.perdidas++; Houve?.Invoke(c, Fato.Perdeu); } }
            }
        }
        c.x = x; c.z = z; c.t = t; c.tem = true;
    }
    /// Voltou à última boia (encalhou ou perdeu uma): muda de lugar sem contar passagem.
    public void Repoe(Corredor c, float x, float z) { c.x = x; c.z = z; c.t = Relogio; c.perdida = false; }
    /// Online: o dono do corredor avisa quantas boias já passou e quando.
    public void Informa(Corredor c, int passadas, float t) { while (c.Correndo && c.passadas < passadas) Passa(c, t); }
    void Passa(Corredor c, float t)
    {
        c.passadas++; c.perdida = false; int n = c.passadas - 1; if (n > 0 && n % Boias.Length == 0)
        {
            float v = t - c.inicioVolta; if (c.melhorVolta <= 0 || v < c.melhorVolta) c.melhorVolta = v; c.inicioVolta = t;
            if (n / Boias.Length >= Voltas) { c.chegou = true; c.tempo = t; if (primeiro < 0) primeiro = t; Ordena(); Houve?.Invoke(c, Fato.Chegou); Confere(); return; }
            Houve?.Invoke(c, Fato.Volta); return;
        }
        Houve?.Invoke(c, Fato.Boia);
    }
    void Confere() { if (Agora == Fase.Fim || Agora == Fase.Espera) return; foreach (var c in Todos) if (c.Correndo) return; Agora = Fase.Fim; Houve?.Invoke(null, Fato.Fim); }
    /// Quem chegou vem primeiro, pelo tempo; depois quem está mais adiante; quem desistiu fica no fim.
    public void Ordena()
    {
        foreach (var c in Todos)
        {
            var b = Boias[Proxima(c)]; float falta = (float)Math.Sqrt((c.x - b.x) * (c.x - b.x) + (c.z - b.z) * (c.z - b.z)), trecho = 25; if (c.passadas > 0) { var a = Boias[Ultima(c)]; trecho = (float)Math.Sqrt((a.x - b.x) * (a.x - b.x) + (a.z - b.z) * (a.z - b.z)); }
            c.progresso = c.passadas + Math.Min(.99f, Math.Max(0, 1 - falta / trecho));
        }
        for (int i = 1; i < ordem.Count; i++) { var c = ordem[i]; int k = i - 1; while (k >= 0 && Antes(c, ordem[k])) { ordem[k + 1] = ordem[k]; k--; } ordem[k + 1] = c; }
        for (int i = 0; i < ordem.Count; i++) ordem[i].posicao = i + 1;
    }
    static bool Antes(Corredor a, Corredor b) { if (a.chegou != b.chegou) return a.chegou; if (a.chegou) return a.tempo < b.tempo; if (a.desistiu != b.desistiu) return b.desistiu; return a.progresso > b.progresso; }
    /// 83,46 vira "1:23.4".
    public static string Hora(float s) { int d = (int)(Math.Max(0, s) * 10 + .001f); return $"{d / 600}:{d / 10 % 60:00}.{d % 10}"; }
}

/// Um circuito fechado: boias, linha do meio e altura.
public sealed class Pista
{
    public readonly string Nome; public readonly int Voltas, Tipo; const int Sub = 16; /// 0 mar, 1 terra, 2 ar.
    public readonly CorridaRegras.Boia[] Boias; public readonly float[] X, Y, Z, S; public readonly float Total, Espaco;
    /// pontos: x, altura, z
    public Pista(string nome, int tipo, int voltas, float espaco, params float[] P)
    {
        Nome = nome; Tipo = tipo; Voltas = voltas; Espaco = espaco; int n = P.Length / 3; Boias = new CorridaRegras.Boia[n]; for (int i = 0; i < n; i++) { int a = (i + n - 1) % n, b = (i + 1) % n; float fx = P[b * 3] - P[a * 3], fz = P[b * 3 + 2] - P[a * 3 + 2], l = (float)Math.Sqrt(fx * fx + fz * fz); Boias[i] = new CorridaRegras.Boia { x = P[i * 3], y = P[i * 3 + 1], z = P[i * 3 + 2], fx = fx / l, fz = fz / l }; }
        X = new float[n * Sub]; Y = new float[n * Sub]; Z = new float[n * Sub]; S = new float[n * Sub + 1]; float C(int i, int e, float t) { float q(int k) => P[(i + k + n) % n * 3 + e]; float a = q(-1), b = q(0), c = q(1), d = q(2); return .5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t); }
        for (int i = 0; i < X.Length; i++) { float t = i % Sub / (float)Sub; X[i] = C(i / Sub, 0, t); Y[i] = C(i / Sub, 1, t); Z[i] = C(i / Sub, 2, t); } for (int i = 0; i < X.Length; i++) { int k = (i + 1) % X.Length; S[i + 1] = S[i] + (float)Math.Sqrt((X[k] - X[i]) * (X[k] - X[i]) + (Z[k] - Z[i]) * (Z[k] - Z[i])); } Total = S[X.Length];
    }
    /// Distância da boia i ao longo da linha.
    public float SBoia(int i) => S[i * Sub];
    int Trecho(ref float s, out float t) { s %= Total; if (s < 0) s += Total; int a = 0, b = X.Length; while (b - a > 1) { int m = (a + b) / 2; if (S[m] <= s) a = m; else b = m; } t = (s - S[a]) / (S[a + 1] - S[a]); return a; }
    /// Ponto e frente da linha a s metros da largada.
    public void Em(float s, out float x, out float z, out float fx, out float fz) { int a = Trecho(ref s, out float t), k = (a + 1) % X.Length; float d = S[a + 1] - S[a]; fx = (X[k] - X[a]) / d; fz = (Z[k] - Z[a]) / d; x = X[a] + (X[k] - X[a]) * t; z = Z[a] + (Z[k] - Z[a]) * t; }
    public float AlturaEm(float s) { int a = Trecho(ref s, out float t), k = (a + 1) % X.Length; return Y[a] + (Y[k] - Y[a]) * t; }
    int Perto(float x, float z, out float d) { float m = 1e9f; int q = 0; for (int i = 0; i < X.Length; i++) { float e = (X[i] - x) * (X[i] - x) + (Z[i] - z) * (Z[i] - z); if (e < m) { m = e; q = i; } } d = (float)Math.Sqrt(m); return q; }
    /// Distância de um ponto até a linha, e altura da linha ali.
    public float Longe(float x, float z) { Perto(x, z, out float d); return d; } public float AlturaPerto(float x, float z) => Y[Perto(x, z, out _)];
    /// Lugar na largada: quatro por fila, atrás do primeiro arco.
    public void Vaga(int i, out float x, out float z, out float giro) { var b = Boias[0]; float l = (i % 4 - 1.5f) * Espaco, t = 10 + i / 4 * 8; x = b.x - b.fx * t + b.fz * l; z = b.z - b.fz * t - b.fx * l; giro = CorridaPercurso.Giro(b); }
}

/// Os três circuitos. Atual é o da corrida deste computador; o servidor usa De(veículo).
public static class CorridaPercurso
{
    public const float Meia = 8, AlturaAro = 7.5f; public const int Versao = 2;
    /// Mar: do cais da Marina pela costa leste e em volta da ponta sul. Terra: autódromo na parte nova da ilha. Ar: aros por cima das duas ilhas.
    public static readonly Pista Mar = new("Corrida no mar", 0, 2, 3.6f, 118, 0, -186, 136, 0, -150, 164, 0, -112, 184, 0, -64, 184, 0, -8, 187, 0, 36, 194, 0, 66, 207, 0, 79, 219, 0, 62, 218, 0, 24, 214, 0, -20, 212, 0, -66, 206, 0, -112, 202, 0, -162, 190, 0, -212, 178, 0, -262, 162, 0, -312, 134, 0, -354, 90, 0, -390, 36, 0, -403, -16, 0, -401, -44, 0, -396, -58, 0, -381, -42, 0, -366, -8, 0, -367, 40, 0, -369, 86, 0, -353, 116, 0, -314, 126, 0, -268, 126, 0, -226);
    public static readonly Pista Terra = new("Corrida em terra", 1, 3, 2.7f, -148, 2.2f, -30, -149, 2.4f, 8, -155, 3.0f, 44, -160, 3.4f, 78, -169, 2.6f, 105, -190, 1.7f, 109, -206, 1.6f, 92, -205, 2.4f, 64, -188, 3.6f, 46, -173, 3.0f, 24, -178, 1.8f, 2, -197, 1.6f, -14, -208, 1.6f, -38, -200, 2.2f, -65, -181, 2.6f, -81, -159, 2.2f, -70);
    public static readonly Pista Ar = new("Corrida aérea", 2, 2, 5, 72, 16, -134, 102, 20, -116, 136, 28, -90, 160, 38, -34, 158, 46, 24, 134, 52, 76, 92, 50, 108, 40, 44, 92, -14, 40, 70, -68, 46, 94, -114, 38, 70, -130, 28, 18, -118, 22, -40, -104, 28, -92, -90, 36, -142, -98, 40, -200, -94, 34, -262, -76, 28, -316, -28, 32, -352, 32, 38, -354, 78, 32, -318, 92, 24, -262, 80, 18, -206, 66, 15, -168);
    public static readonly Pista[] Lista = { Mar, Terra, Ar }; public static Pista Atual = Mar; public static Pista De(string v) => v is "carrinho" or "kombi" or "moto" ? Terra : v is "abelha" or "heli" ? Ar : Mar;
    public static CorridaRegras.Boia[] Boias => Atual.Boias; public static int Voltas => Atual.Voltas; public static float Total => Atual.Total; public static float[] X => Atual.X; public static float[] Z => Atual.Z; public static float[] S => Atual.S;
    public static float SBoia(int i) => Atual.SBoia(i); public static void Em(float s, out float x, out float z, out float fx, out float fz) => Atual.Em(s, out x, out z, out fx, out fz); public static float Longe(float x, float z) => Atual.Longe(x, z); public static void Vaga(int i, out float x, out float z, out float giro) => Atual.Vaga(i, out x, out z, out giro);
    public static float Giro(in CorridaRegras.Boia b) => (float)(Math.Atan2(b.fx, b.fz) * 180 / Math.PI);
}

/// Um robô ao volante: usa as mesmas contas de velocidade e curva do veículo do jogador, com a mesma velocidade máxima. Vira pelo caminho, sente as ondas e erra.
public class CorridaPiloto
{
    public struct Carro { public float vmax, acel, curva, boia; public bool empe; }
    public float x, y, z, giro, v, dir; public bool turbo, ar; public int Saltos, Tropecos; public float s;
    static readonly float[] Forca = { .34f, .66f, .92f }, Tropeca = { .17f, .10f, .05f }, Fora = { .012f, .006f, .003f };
    readonly Carro c; readonly int nivel; readonly Random r; readonly Func<float, float, float> onda; readonly float jeito; float vy, sup0, subida, espera, tropeco, lado, ladoA; int marcada = -1, volta;
    public CorridaPiloto(Carro carro, int nivel, int semente, Func<float, float, float> altura, float x, float z, float giro) { c = carro; this.nivel = nivel; r = new Random(semente); onda = altura; this.x = x; this.z = z; this.giro = giro; sup0 = y = CorridaPercurso.Atual.Tipo == 2 ? CorridaPercurso.Atual.Boias[0].y : altura(x, z) + c.boia; jeito = .97f + .06f * (float)r.NextDouble(); s = -10; }
    float Sorte(float a, float b) => a + (float)r.NextDouble() * (b - a);
    static float Para(float a, float b, float d) => Math.Abs(b - a) <= d ? b : a + Math.Sign(b - a) * d;
    static float Prende(float q, float a, float b) => q < a ? a : q > b ? b : q;
    static float Ang(float a) { a %= 360; return a > 180 ? a - 360 : a < -180 ? a + 360 : a; }
    /// Jogo em pausa: só sobe e desce com a água.
    public void Flutua(float dt) => Onda(dt);
    /// Esperando a largada ou depois da chegada: vai parando.
    public void Boia(float dt) { v = Para(v, 0, c.acel * .4f * dt); dir *= .9f; turbo = false; float a = giro * (float)Math.PI / 180; x += (float)Math.Sin(a) * v * dt; z += (float)Math.Cos(a) * v * dt; Onda(dt); }
    /// folga: metros à frente do jogador. Quem dispara nos níveis fáceis relaxa um pouco; ninguém ganha velocidade extra.
    public void Passo(float dt, CorridaRegras.Corredor eu, int proxima, float folga)
    {
        var b = CorridaPercurso.Boias[proxima]; if (marcada != eu.passadas) { marcada = eu.passadas; if (volta != 0) { Reacha(); volta = 0; } ladoA = lado; double q = r.NextDouble(); lado = q < Fora[nivel] && eu.passadas > 2 ? (r.Next(2) * 2 - 1) * (CorridaPercurso.Meia + 2.5f) : Sorte(-.5f, .5f) * CorridaPercurso.Meia; if (r.NextDouble() < Tropeca[nivel]) { tropeco = Sorte(1.1f, 2.2f); Tropecos++; } }
        Acha(); float ax, az; if (eu.perdida)
        { // passou por fora: dá a volta e tenta de novo pelo meio
            float atras = (x - b.x) * b.fx + (z - b.z) * b.fz; if (Math.Abs(volta) == 2 && atras > 4) volta = 0; if (volta == 0) volta = (x - b.x) * b.fz - (z - b.z) * b.fx > 0 ? 1 : -1; lado = 0; if (Math.Abs(volta) == 1 && atras < -20) volta *= 2; float l = Math.Abs(volta) == 1 ? volta * 14 : 0, f = Math.Abs(volta) == 1 ? -30 : 6; ax = b.x + b.fx * f + b.fz * l; az = b.z + b.fz * f - b.fx * l;
        }
        else { float d = 7 + v * .75f; CorridaPercurso.Em(s + d, out ax, out az, out float fx, out float fz); float s1 = CorridaPercurso.SBoia(proxima), s0 = CorridaPercurso.SBoia((proxima + CorridaPercurso.Boias.Length - 1) % CorridaPercurso.Boias.Length), tr = (s1 - s0 + CorridaPercurso.Total) % CorridaPercurso.Total, falta = ((s1 - s) % CorridaPercurso.Total + CorridaPercurso.Total) % CorridaPercurso.Total; if (falta > CorridaPercurso.Total / 2) falta = 0; float k = Prende(1 - (falta - d) / tr, 0, 1), l = ladoA + (lado - ladoA) * k; if (eu.passadas == 0) l = lado; ax += fz * l; az -= fx * l; }
        float erro = Ang((float)(Math.Atan2(ax - x, az - z) * 180 / Math.PI) - giro); dir += (Prende(erro / 16, -1, 1) - dir) * (1 - (float)Math.Exp(-dt * 7)); tropeco -= dt;
        float usa = 1 + .45f * Prende(Forca[nivel] * jeito, 0, 1); if (tropeco > 0) usa = .62f; if (Math.Abs(erro) > 40) usa = Math.Min(usa, .7f); if (nivel < 2 && folga > 25) usa *= 1 - .07f * Prende((folga - 25) / 40, 0, 1); turbo = usa > 1.12f;
        float alvo = c.vmax * usa; v = Para(v, alvo, c.acel * (c.empe && v > alvo ? .28f : turbo ? 1.5f : 1) * dt); giro += dir * c.curva * Prende(v / 3.5f, -1, 1) * (1 - .38f * Prende(v / (c.vmax * 1.45f), 0, 1)) * dt; giro = Ang(giro);
        float a = giro * (float)Math.PI / 180, sx = (float)Math.Sin(a), sz = (float)Math.Cos(a); if (c.empe && !ar) v = Prende(v + Prende(-(onda(x + sx, z + sz) - onda(x - sx, z - sz)) * 13, -3, 9) * dt, -4, 18); x += sx * v * dt; z += sz * v * dt; Onda(dt);
    }
    void Onda(float dt)
    { // decola quando a onda cai mais depressa que o casco, igual ao veículo de verdade
        if (CorridaPercurso.Atual.Tipo == 2) { float a = CorridaPercurso.Atual.AlturaEm(s) + jeito * 2 - 2; y += (a - y) * (1 - (float)Math.Exp(-dt * 3)); return; } // no ar, segue a altura da linha
        float sup = onda(x, z) + c.boia; espera -= dt; if (ar) { vy -= 11.5f * dt; y += vy * dt; if (y <= sup) { y = sup; ar = false; vy = 0; } }
        else if (dt > 0) { float sobe = (sup - sup0) / dt; y += sup - sup0; y += (sup - y) * (1 - (float)Math.Exp(-dt * 8)); subida += (sobe - subida) * (1 - (float)Math.Exp(-dt * 14)); if (espera <= 0 && v > c.vmax * .55f && subida > .85f && sobe < subida - .16f) { vy = Prende(subida * 1.35f + 1.1f, 2.4f, 6.5f); ar = true; espera = .22f; Saltos++; } }
        sup0 = sup;
    }
    /// Anda pela linha até o ponto mais perto do casco.
    void Acha() { float m = 1e9f, q = s; for (int i = -3; i < 9; i++) { CorridaPercurso.Em(s + i * 1.5f, out float px, out float pz, out _, out _); float d = (px - x) * (px - x) + (pz - z) * (pz - z); if (d < m) { m = d; q = s + i * 1.5f; } } s = q; if (s > CorridaPercurso.Total) s -= CorridaPercurso.Total; }
    /// Depois de voltar por uma boia perdida a linha pode ter ficado para trás.
    void Reacha() { float m = 1e9f; for (int i = 0; i < CorridaPercurso.X.Length; i++) { float d = (CorridaPercurso.X[i] - x) * (CorridaPercurso.X[i] - x) + (CorridaPercurso.Z[i] - z) * (CorridaPercurso.Z[i] - z); if (d < m) { m = d; s = CorridaPercurso.S[i]; } } }
}

/// O caminho do melhor tempo, em 3 bytes a cada quarto de segundo: quanto andou em x e z (décimos de metro) e para onde olha.
public class CorridaFantasma
{
    public const float Passo = .25f; readonly List<byte> b = new(); int qx, qz; float ax, az, ag, at; bool tem; int n; public int Pontos => n; const int Max = 1200;
    static int Q(float f) => (int)Math.Round(f * 10); static byte G(float g) => (byte)((int)Math.Round((g % 360 + 360) % 360 / 360 * 256) & 255);
    /// Grava o ponto do quadro; entre dois quadros, calcula o instante exato de cada amostra.
    public void Anota(float t, float x, float z, float giro)
    {
        if (!tem) { tem = true; qx = Q(x); qz = Q(z); foreach (int q in new[] { qx, qz }) { b.Add((byte)q); b.Add((byte)(q >> 8)); } ax = x; az = z; ag = giro; at = t; }
        while (n < Max && t >= n * Passo) { float k = t > at ? Math.Max(0, Math.Min(1, (n * Passo - at) / (t - at))) : 1; int dx = Math.Max(-127, Math.Min(127, Q(ax + (x - ax) * k) - qx)), dz = Math.Max(-127, Math.Min(127, Q(az + (z - az) * k) - qz)); qx += dx; qz += dz; b.Add((byte)(sbyte)dx); b.Add((byte)(sbyte)dz); b.Add(G(k < .5f ? ag : giro)); n++; }
        ax = x; az = z; ag = giro; at = t;
    }
    public string Texto() => n >= Max ? "" : Convert.ToBase64String(b.ToArray());
    float[] px, pz, pg; public float Fim => (px.Length - 1) * Passo;
    public static CorridaFantasma Le(string s)
    {
        byte[] d; try { d = Convert.FromBase64String(s ?? ""); } catch (FormatException) { return null; } int m = (d.Length - 4) / 3; if (m < 2 || m > Max) return null; var f = new CorridaFantasma { px = new float[m], pz = new float[m], pg = new float[m], n = m }; int x = (short)(d[0] | d[1] << 8), z = (short)(d[2] | d[3] << 8);
        for (int i = 0; i < m; i++) { x += (sbyte)d[4 + i * 3]; z += (sbyte)d[5 + i * 3]; f.px[i] = x / 10f; f.pz[i] = z / 10f; f.pg[i] = d[6 + i * 3] * 360f / 256; } return f;
    }
    public void Em(float t, out float x, out float z, out float giro) { float q = Math.Max(0, Math.Min(px.Length - 1.001f, t / Passo)); int i = (int)q; float k = q - i, g = pg[i + 1] - pg[i]; if (g > 180) g -= 360; if (g < -180) g += 360; x = px[i] + (px[i + 1] - px[i]) * k; z = pz[i] + (pz[i + 1] - pz[i]) * k; giro = pg[i] + g * k; }
}
