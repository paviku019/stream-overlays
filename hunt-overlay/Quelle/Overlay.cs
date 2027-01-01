// Hunt Showdown Streaming Overlay - (c) 2026 PaViKu. Alle Rechte vorbehalten. twitch.tv/paviku019
// Eigenes Fenster zum Eintragen der Kills. Liest von Hunt nur die Textdatei Game.log mit.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Hunt Showdown Streaming Overlay")]
[assembly: AssemblyProduct("Hunt Showdown Streaming Overlay")]
[assembly: AssemblyCompany("PaViKu")]
[assembly: AssemblyCopyright("© 2026 PaViKu. Alle Rechte vorbehalten.")]
[assembly: AssemblyVersion("1.0.0.0")]

public class Tag
{
    public string tag = "";
    public List<string> liste = new List<string>();
    public bool offen;
    public int runden;
}

public class Einstellungen
{
    public string sprache = "de";
    public string ordner = "";
}

// Zaehlen, Speichern und Mitlesen, ohne Oberflaeche
public class Kern
{
    public const int Tagesstart = 6;   // Uhrzeit, zu der das Blatt wieder bei 0 anfaengt
    public static readonly string[] Waffen = { "rifle", "bow", "shot", "pistol", "melee", "bomb", "trap" };
    const string RundeVorbei = "GotoDeepLinkingTarget(Lobby, PostMatchSummary) - Cause:add";

    public readonly object Sperre = new object();
    public readonly string Daten;
    public Tag Heute;
    public Einstellungen Einst = new Einstellungen();
    public string Spiel = "";
    readonly JavaScriptSerializer json = new JavaScriptSerializer();
    long pos;
    string rest = "";

    public Kern(string daten, string spiel)
    {
        Daten = daten;
        Directory.CreateDirectory(daten);
        try { Einst = json.Deserialize<Einstellungen>(File.ReadAllText(EinstDatei)) ?? Einst; } catch (Exception) { }
        if (!Texte.Alle.ContainsKey(Einst.sprache ?? "")) Einst.sprache = "de";
        Spiel = spiel ?? (IstSpiel(Einst.ordner) ? Einst.ordner : SucheSpiel());
        Heute = Lade(HeutigerTag());
        LogEnde();
    }

    string EinstDatei { get { return Path.Combine(Daten, "einstellungen.json"); } }
    public string Log { get { return Spiel == "" ? "" : Path.Combine(Spiel, @"USER\Game.log"); } }
    static string HeutigerTag() { return DateTime.Now.AddHours(-Tagesstart).ToString("yyyy-MM-dd"); }

    public static bool IstSpiel(string ordner)
    {
        try { return !string.IsNullOrEmpty(ordner) && File.Exists(Path.Combine(ordner, "hunt.exe")); }
        catch (ArgumentException) { return false; }
    }

    static string SucheSpiel()
    {
        try
        {
            string steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
            if (steam == null) return "";
            List<string> orte = new List<string> { steam.Replace('/', '\\') };
            string vdf = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
            if (File.Exists(vdf))
                foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                    orte.Add(m.Groups[1].Value.Replace(@"\\", @"\"));
            return orte.Select(o => Path.Combine(o, @"steamapps\common\Hunt Showdown 1896")).FirstOrDefault(IstSpiel) ?? "";
        }
        catch (Exception) { return ""; }
    }

    static void Schreibe(string datei, string text)
    {
        string tmp = datei + ".tmp";
        File.WriteAllText(tmp, text, new UTF8Encoding(false));
        if (File.Exists(datei)) File.Replace(tmp, datei, null); else File.Move(tmp, datei);
    }

    Tag Lade(string tag)
    {
        string datei = Path.Combine(Daten, tag + ".json");
        try
        {
            if (File.Exists(datei))
            {
                Tag t = json.Deserialize<Tag>(File.ReadAllText(datei));
                if (t != null && t.liste != null) { t.tag = tag; return t; }
            }
        }
        catch (Exception) { try { File.Copy(datei, datei + ".defekt", true); } catch (Exception) { } }
        return new Tag { tag = tag };
    }

    void Speichere() { Schreibe(Path.Combine(Daten, Heute.tag + ".json"), json.Serialize(Heute)); }
    public void SpeichereEinst() { Schreibe(EinstDatei, json.Serialize(Einst)); }

    public void PruefeTag()
    {
        lock (Sperre) if (HeutigerTag() != Heute.tag) Heute = Lade(HeutigerTag());
    }

    // "rifle" = Kill, "rifle+" = Kill mit Headshot, "boss", "extract"
    public void Plus(string was)
    {
        lock (Sperre) { PruefeTag(); Heute.liste.Add(was); Heute.offen = false; Speichere(); }
    }

    // Nimmt den letzten passenden Eintrag weg. Bei einer Waffe zuerst einen ohne Headshot.
    public bool Minus(string was)
    {
        lock (Sperre)
        {
            PruefeTag();
            int i = Heute.liste.LastIndexOf(was);
            if (i < 0) i = Heute.liste.LastIndexOf(was + "+");
            if (i < 0) return false;
            Heute.liste.RemoveAt(i);
            Speichere();
            return true;
        }
    }

    public void Fertig() { lock (Sperre) { Heute.offen = false; Speichere(); } }

    public int Zahl(string was)
    {
        lock (Sperre) return Heute.liste.Count(e => e == was || e == was + "+");
    }

    public int Gesamt { get { lock (Sperre) return Heute.liste.Count(e => e != "boss" && e != "extract"); } }

    public void SetzeSpiel(string ordner)
    {
        lock (Sperre) { Spiel = Einst.ordner = ordner; LogEnde(); SpeichereEinst(); }
    }

    void LogEnde()
    {
        rest = ""; pos = 0;
        if (Log != "" && File.Exists(Log)) pos = new FileInfo(Log).Length;
    }

    // Liest neue Zeilen aus Game.log. Die Datei wird nur kurz und nur zum Lesen geoeffnet.
    public bool LiesLog()
    {
        lock (Sperre)
        {
            if (Log == "" || !File.Exists(Log)) { pos = 0; rest = ""; return false; }
            byte[] puffer; int n;
            using (FileStream f = new FileStream(Log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (f.Length < pos) { pos = 0; rest = ""; }   // Hunt wurde neu gestartet
                if (f.Length == pos) return false;
                f.Seek(pos, SeekOrigin.Begin);
                puffer = new byte[Math.Min(f.Length - pos, 8 << 20)];
                n = f.Read(puffer, 0, puffer.Length);
                pos += n;
            }
            string text = rest + Encoding.UTF8.GetString(puffer, 0, n);
            int ende = text.LastIndexOf('\n') + 1;
            rest = text.Substring(ende);
            int treffer = 0;
            for (int i = text.IndexOf(RundeVorbei, 0, ende, StringComparison.Ordinal); i >= 0;
                 i = text.IndexOf(RundeVorbei, i + 1, ende - i - 1, StringComparison.Ordinal)) treffer++;
            if (treffer == 0) return false;
            PruefeTag();
            Heute.runden += treffer;
            Heute.offen = true;
            Speichere();
            return true;
        }
    }

    public string Stand()
    {
        PruefeTag();
        lock (Sperre) return json.Serialize(new { Heute.tag, Heute.liste, Einst.sprache });
    }
}

// Gibt nur dem Blatt in OBS die aktuellen Zahlen. Von aussen laesst sich nichts aendern.
public class Sender
{
    public const int Port = 17897;
    readonly HttpListener server = new HttpListener();

    public Sender(Kern kern)
    {
        server.Prefixes.Add("http://localhost:" + Port + "/");
        server.Start();
        Thread t = new Thread(() =>
        {
            while (server.IsListening)
            {
                try
                {
                    HttpListenerContext c = server.GetContext();
                    bool ok = c.Request.HttpMethod == "GET" && c.Request.Url.AbsolutePath == "/stand";
                    byte[] b = Encoding.UTF8.GetBytes(ok ? kern.Stand() : "");
                    c.Response.StatusCode = ok ? 200 : 404;
                    c.Response.ContentType = "application/json; charset=utf-8";
                    c.Response.Headers["Access-Control-Allow-Origin"] = "*";
                    c.Response.Headers["Cache-Control"] = "no-store";
                    c.Response.ContentLength64 = b.Length;
                    c.Response.OutputStream.Write(b, 0, b.Length);
                    c.Response.Close();
                }
                catch (Exception) { Thread.Sleep(20); }
            }
        });
        t.IsBackground = true;
        t.Start();
    }

    public void Stopp() { server.Close(); }
}

public class Fenster : Form
{
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int w, int n);
    [DllImport("user32.dll")] static extern bool FlashWindowEx(ref Blink b);
    [StructLayout(LayoutKind.Sequential)] struct Blink { public int Groesse; public IntPtr Fenster; public int Art, Anzahl, Zeit; }

    class Feld { public RectangleF R; public Action Links, Rechts; public string Id, Tipp; }

    const string Name_ = "Hunt Showdown Streaming Overlay";
    const int Breite = 460, Hoehe = 752;
    static readonly Color Grund = Color.FromArgb(23, 16, 31), Karte = Color.FromArgb(36, 22, 51), Knopf = Color.FromArgb(51, 33, 74),
        Hell = Color.FromArgb(70, 46, 102), Rand = Color.FromArgb(86, 57, 122), Tuerkis = Color.FromArgb(47, 211, 220),
        Weiss = Color.FromArgb(239, 232, 247), Grau = Color.FromArgb(190, 175, 208), Dunkel = Color.FromArgb(13, 26, 28);

    readonly Kern kern;
    public string Seite = "kills";
    readonly List<Feld> felder = new List<Feld>();
    readonly Image zikade = Bild("zikade.png"), symbole = Bild("symbole.png");
    readonly ToolTip tipp = new ToolTip { InitialDelay = 500 };
    readonly System.Windows.Forms.Timer takt = new System.Windows.Forms.Timer { Interval = 1500 };
    readonly System.Windows.Forms.Timer glanz = new System.Windows.Forms.Timer { Interval = 450 };
    readonly Dictionary<string, Font> schriften = new Dictionary<string, Font>();
    string unterMaus = "", geklickt = "", hinweis = "";
    Graphics g;

    static Image Bild(string name) { return Image.FromStream(Assembly.GetExecutingAssembly().GetManifestResourceStream(name)); }
    string T(string k) { return Texte.Alle[kern.Einst.sprache][k]; }

    public Fenster(Kern kern)
    {
        this.kern = kern;
        BackColor = Grund;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterScreen;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        try { Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location); } catch (Exception) { }
        float s;
        using (Graphics x = CreateGraphics()) s = x.DpiX / 96f;
        s = Math.Min(s, (Screen.PrimaryScreen.WorkingArea.Height - 60) / (float)Hoehe);
        ClientSize = new Size((int)(Breite * s), (int)(Hoehe * s));
        MinimumSize = new Size(300, 480);
        Text = Name_;
        takt.Tick += delegate
        {
            try { if (kern.LiesLog()) RundeVorbei(); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            try { kern.PruefeTag(); } catch (Exception) { }
            Invalidate();
        };
        glanz.Tick += delegate { glanz.Stop(); geklickt = ""; Invalidate(); };
        takt.Start();
    }

    void RundeVorbei()
    {
        Seite = "kills";
        Blink b = new Blink { Groesse = Marshal.SizeOf(typeof(Blink)), Fenster = Handle, Art = 2 | 12, Anzahl = 5 };   // Taskleiste blinkt bis zum Anklicken
        FlashWindowEx(ref b);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int an = 1;
        try { DwmSetWindowAttribute(Handle, 20, ref an, 4); } catch (Exception) { }   // dunkle Titelleiste
    }

    // ---------- Zeichnen ----------
    Font F(string art, float px, FontStyle stil)
    {
        string k = art + px + stil;
        if (!schriften.ContainsKey(k)) schriften[k] = new Font(art, px, stil, GraphicsUnit.Pixel);
        return schriften[k];
    }
    Font Ui(float px) { return F("Segoe UI", px, FontStyle.Regular); }
    Font Fett(float px) { return F("Segoe UI Semibold", px, FontStyle.Regular); }
    Font Titel(float px) { return F("Georgia", px, FontStyle.Bold); }

    static GraphicsPath Rund(RectangleF r, float d)
    {
        GraphicsPath p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    void Flaeche(RectangleF r, Color c, Color rand)
    {
        using (GraphicsPath p = Rund(r, 16))
        {
            using (SolidBrush b = new SolidBrush(c)) g.FillPath(b, p);
            if (rand != Color.Empty) using (Pen s = new Pen(rand)) g.DrawPath(s, p);
        }
    }

    void Schrift(string t, Font f, Color c, RectangleF r, StringAlignment x, StringAlignment y)
    {
        using (StringFormat sf = new StringFormat { Alignment = x, LineAlignment = y })
        using (SolidBrush b = new SolidBrush(c)) g.DrawString(t, f, b, r, sf);
    }

    void Taste(string id, RectangleF r, Color farbe, Action links, Action rechts, string tippText)
    {
        bool maus = unterMaus == id;
        bool lila = farbe == Knopf;
        Flaeche(r, maus ? (lila ? Hell : ControlPaint.Light(farbe, .3f)) : farbe, geklickt == id ? Tuerkis : lila ? Rand : Color.Empty);
        felder.Add(new Feld { Id = id, R = r, Links = links, Rechts = rechts, Tipp = tippText });
    }

    void Symbol(int nr, RectangleF ziel)
    {
        float h = nr == 7 ? 96 : 384;
        g.DrawImage(symbole, ziel, new RectangleF(0, nr * 128, nr == 7 ? 128 : h, 128), GraphicsUnit.Pixel);
    }

    void Zaehler(string id, float x, float y, float b, string name, string info, int symbol)
    {
        Taste(id, new RectangleF(x, y, b, 50), Knopf, () => Zaehle(id, true), () => Zaehle(id, false), T("tipp"));
        float tx = x + 12;
        if (symbol >= 0) { Symbol(symbol, new RectangleF(x + 10, y + 13, 72, 24)); tx = x + 92; }
        Schrift(name, Fett(16), Weiss, new RectangleF(tx, y + 5, b, 22), StringAlignment.Near, StringAlignment.Near);
        Schrift(info, Ui(12), Grau, new RectangleF(tx + 1, y + 27, b, 18), StringAlignment.Near, StringAlignment.Near);
        Schrift(kern.Zahl(id).ToString(), Fett(23), geklickt == id ? Tuerkis : Color.White, new RectangleF(x, y, b - 10, 50), StringAlignment.Far, StringAlignment.Center);
    }

    void Zaehle(string was, bool plus)
    {
        if (plus) kern.Plus(was); else if (!kern.Minus(was)) return;
        geklickt = was;
        glanz.Stop(); glanz.Start();
    }

    protected override void OnPaint(PaintEventArgs e) { Zeichne(e.Graphics, ClientSize); }

    public void Zeichne(Graphics ziel, Size platz)
    {
        g = ziel;
        felder.Clear();
        float s = Skala(platz);
        g.TranslateTransform((platz.Width - Breite * s) / 2, 0);
        g.ScaleTransform(s, s);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.AntiAlias;

        g.DrawImage(zikade, new RectangleF(12, 15, 80, 20));
        Schrift(Name_, Titel(17.5f), Color.White, new RectangleF(94, 8, 364, 34), StringAlignment.Near, StringAlignment.Center);
        string[] sprachen = { "de", "en", "es" }, namen = { "Deutsch", "English", "Español" };
        for (int i = 0; i < 3; i++)
        {
            string l = sprachen[i];
            bool an = kern.Einst.sprache == l;
            RectangleF r = new RectangleF(16 + i * 144, 48, 140, 30);
            Taste("sprache" + l, r, an ? Tuerkis : Karte, () => { kern.Einst.sprache = l; kern.SpeichereEinst(); }, null, T("sprache_i"));
            Schrift(namen[i], Fett(14), an ? Dunkel : Grau, r, StringAlignment.Center, StringAlignment.Center);
        }
        string[] seiten = { "kills", "einrichtung" };
        for (int i = 0; i < 2; i++)
        {
            string z = seiten[i];
            RectangleF r = new RectangleF(16 + i * 216, 84, 212, 34);
            Taste("seite" + z, r, Seite == z ? Rand : Karte, () => { Seite = z; }, null, null);
            Schrift(T("seite_" + z), Fett(15), Seite == z ? Color.White : Grau, r, StringAlignment.Center, StringAlignment.Center);
        }
        if (Seite == "kills") Kills(); else if (Seite == "einrichtung") Einrichtung(); else Rechte();

        RectangleF tw = new RectangleF(16, 680, 428, 40);
        Taste("twitch", tw, Color.FromArgb(145, 70, 255), () => { try { Process.Start("https://www.twitch.tv/paviku019"); } catch (Exception) { } }, null, "https://www.twitch.tv/paviku019");
        Schrift(T("twitch") + "  •  twitch.tv/paviku019", Fett(15), Color.White, tw, StringAlignment.Center, StringAlignment.Center);
        RectangleF cr = new RectangleF(334, 724, 110, 22);
        felder.Add(new Feld { Id = "rechte", R = cr, Links = () => { Seite = Seite == "rechte" ? "kills" : "rechte"; }, Tipp = T("rechte_tipp") });
        Schrift("© 2026 PaViKu", F("Segoe UI", 13, FontStyle.Underline), Tuerkis, cr, StringAlignment.Far, StringAlignment.Center);
        g.ResetTransform();
    }

    static float Skala(Size p) { return Math.Max(.1f, Math.Min(p.Width / (float)Breite, p.Height / (float)Hoehe)); }

    void Kills()
    {
        RectangleF oben = new RectangleF(16, 124, 428, 44);
        if (kern.Heute.offen)
        {
            Flaeche(oben, Tuerkis, Color.Empty);
            Schrift(T("vorbei"), Fett(14.5f), Dunkel, new RectangleF(28, 124, 300, 44), StringAlignment.Near, StringAlignment.Center);
            RectangleF k = new RectangleF(334, 130, 104, 32);
            Taste("fertig", k, Grund, () => kern.Fertig(), null, T("fertig_i"));
            Schrift(T("fertig"), Fett(14), Color.White, k, StringAlignment.Center, StringAlignment.Center);
        }
        else if (kern.Spiel == "" || !File.Exists(kern.Log))
        {
            Flaeche(oben, Color.FromArgb(124, 36, 54), Color.Empty);
            Schrift(T("keinlog"), Ui(13), Color.White, new RectangleF(26, 124, 410, 44), StringAlignment.Near, StringAlignment.Center);
        }
        else Schrift(T("anleitung"), Ui(13.5f), Grau, new RectangleF(14, 124, 434, 44), StringAlignment.Near, StringAlignment.Center);

        for (int i = 0; i < Kern.Waffen.Length; i++)
        {
            string w = Kern.Waffen[i];
            float y = 174 + i * 55;
            bool kopf = i < 5;
            Zaehler(w, 16, y, kopf ? 318 : 428, T(w), T(w + "_i"), i);
            if (!kopf) continue;
            string id = w + "+";
            RectangleF r = new RectangleF(340, y, 104, 50);
            Taste(id, r, Knopf, () => Zaehle(id, true), () => Zaehle(id, false), T("headshot_i"));
            Symbol(7, new RectangleF(350, y + 6, 22, 22));
            Schrift(T("headshot"), Ui(12), Grau, new RectangleF(340, y + 29, 104, 18), StringAlignment.Center, StringAlignment.Near);
            Schrift(kern.Zahl(id).ToString(), Fett(19), geklickt == id ? Tuerkis : Color.White, new RectangleF(340, y + 3, 94, 27), StringAlignment.Far, StringAlignment.Center);
        }
        Zaehler("boss", 16, 563, 211, T("boss"), T("boss_i"), -1);
        Zaehler("extract", 233, 563, 211, T("extract"), T("extract_i"), -1);
        using (Pen p = new Pen(Tuerkis, 3)) g.DrawLine(p, 16, 622, 444, 622);
        Schrift(T("gesamt"), Titel(21), Color.White, new RectangleF(13, 626, 300, 32), StringAlignment.Near, StringAlignment.Center);
        Schrift(kern.Gesamt.ToString(), Fett(29), Color.White, new RectangleF(300, 624, 146, 36), StringAlignment.Far, StringAlignment.Center);
        Schrift(T("runden") + ": " + kern.Heute.runden + "  ·  " + T("neuertag"), Ui(12), Grau, new RectangleF(14, 656, 430, 18), StringAlignment.Near, StringAlignment.Near);
    }

    float Absatz(string t, Font f, Color c, float y)
    {
        float h = g.MeasureString(t, f, 400).Height;
        Schrift(t, f, c, new RectangleF(28, y, 404, h + 4), StringAlignment.Near, StringAlignment.Near);
        return y + h + 5;
    }

    void Einrichtung()
    {
        Flaeche(new RectangleF(16, 126, 428, 232), Karte, Color.Empty);
        float y = Absatz("1. " + T("s1"), Titel(17), Color.White, 134);
        y = Absatz(hinweis != "" ? T(hinweis) : T(kern.Spiel != "" ? "s1_ok" : "s1_nein"), Fett(13.5f),
            hinweis == "s1_falsch" || kern.Spiel == "" ? Color.FromArgb(255, 154, 168) : Color.FromArgb(111, 227, 176), y);
        y = Absatz(T("s1_i"), Ui(13), Weiss, y);
        Absatz(kern.Spiel != "" ? kern.Spiel : T("s1_bsp"), F("Consolas", 12, FontStyle.Regular), Tuerkis, y);
        RectangleF k = new RectangleF(30, 316, 230, 32);
        Taste("ordner", k, Knopf, WaehleSpiel, null, T("s1_tipp"));
        Schrift(T("s1_k"), Fett(13.5f), Color.White, k, StringAlignment.Center, StringAlignment.Center);

        Flaeche(new RectangleF(16, 366, 428, 208), Karte, Color.Empty);
        y = Absatz("2. " + T("s2"), Titel(17), Color.White, 374);
        y = Absatz(T("s2_i"), Ui(13), Weiss, y);
        Absatz(BlattDatei, F("Consolas", 12, FontStyle.Regular), Tuerkis, y);
        k = new RectangleF(30, 532, 230, 32);
        Taste("kopie", k, Knopf, () => { try { Clipboard.SetText(BlattDatei); geklickt = "kopie"; glanz.Stop(); glanz.Start(); } catch (ExternalException) { } }, null, T("kopie_i"));
        Schrift(T(geklickt == "kopie" ? "kopiert" : "kopie"), Fett(13.5f), Color.White, k, StringAlignment.Center, StringAlignment.Center);

        Flaeche(new RectangleF(16, 582, 428, 88), Karte, Color.Empty);
        y = Absatz("3. " + T("s3"), Titel(17), Color.White, 590);
        Absatz(T("s3_i"), Ui(13), Weiss, y);
    }

    void Rechte()
    {
        Flaeche(new RectangleF(16, 126, 428, 300), Karte, Color.Empty);
        float y = Absatz(T("rechte"), Titel(17), Color.White, 138);
        y = Absatz(T("rechte_i"), Ui(14), Weiss, y + 6);
        Absatz(T("crytek"), Ui(12.5f), Grau, y + 8);
        RectangleF k = new RectangleF(30, 380, 140, 34);
        Taste("zu", k, Knopf, () => { Seite = "kills"; }, null, null);
        Schrift(T("schliessen"), Fett(14), Color.White, k, StringAlignment.Center, StringAlignment.Center);
    }

    public string BlattDatei { get { return Path.Combine(kern.Daten, "blatt.html"); } }

    void WaehleSpiel()
    {
        using (OpenFileDialog d = new OpenFileDialog { Title = T("s1_dialog"), Filter = "hunt.exe|hunt.exe", CheckFileExists = true })
        {
            if (kern.Spiel != "") d.InitialDirectory = kern.Spiel;
            if (d.ShowDialog(this) != DialogResult.OK) return;
            string ordner = Path.GetDirectoryName(d.FileName);
            if (Kern.IstSpiel(ordner)) { kern.SetzeSpiel(ordner); hinweis = "s1_ok"; } else hinweis = "s1_falsch";
        }
    }

    // ---------- Maus ----------
    Feld Unter(Point p)
    {
        float s = Skala(ClientSize);
        PointF q = new PointF((p.X - (ClientSize.Width - Breite * s) / 2) / s, p.Y / s);
        return felder.LastOrDefault(f => f.R.Contains(q));
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Feld f = Unter(e.Location);
        if (f == null) return;
        Action a = e.Button == MouseButtons.Left ? f.Links : e.Button == MouseButtons.Right ? f.Rechts : null;
        if (a == null) return;
        try { a(); }
        catch (IOException x) { MessageBox.Show(this, T("speicherfehler") + "\n\n" + x.Message, Text); }
        catch (UnauthorizedAccessException x) { MessageBox.Show(this, T("speicherfehler") + "\n\n" + x.Message, Text); }
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Feld f = Unter(e.Location);
        string id = f == null ? "" : f.Id;
        if (id == unterMaus) return;
        unterMaus = id;
        Cursor = f == null ? Cursors.Default : Cursors.Hand;
        tipp.SetToolTip(this, f == null ? null : f.Tipp);
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); unterMaus = ""; Invalidate(); }
}

public static class Programm
{
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int n);

    // Das Blatt fuer OBS neben den Daten ablegen (nur wenn es fehlt oder neuer ist)
    public static void LegeBlattAb(string datei)
    {
        using (StreamReader r = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("blatt.html"), Encoding.UTF8))
        {
            string neu = r.ReadToEnd();
            if (!File.Exists(datei) || File.ReadAllText(datei) != neu) File.WriteAllText(datei, neu, new UTF8Encoding(false));
        }
    }

    [STAThread]
    static void Main()
    {
        bool erstes;
        using (Mutex m = new Mutex(true, "PaViKu.HuntShowdownStreamingOverlay", out erstes))
        {
            if (!erstes)   // laeuft schon: vorhandenes Fenster nach vorne holen
            {
                Process ich = Process.GetCurrentProcess();
                foreach (Process p in Process.GetProcessesByName(ich.ProcessName))
                    if (p.Id != ich.Id && p.MainWindowHandle != IntPtr.Zero) { ShowWindow(p.MainWindowHandle, 9); SetForegroundWindow(p.MainWindowHandle); }
                return;
            }
            Application.EnableVisualStyles();
            try
            {
                Kern kern = new Kern(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Hunt Showdown Streaming Overlay"), null);
                using (Fenster f = new Fenster(kern))
                {
                    LegeBlattAb(f.BlattDatei);
                    Sender sender = new Sender(kern);
                    Application.Run(f);
                    sender.Stopp();
                }
            }
            catch (Exception x)
            {
                MessageBox.Show("Hunt Showdown Streaming Overlay konnte nicht starten.\nCould not start. / No se pudo iniciar.\n\n" + x.Message, "Hunt Showdown Streaming Overlay");
            }
        }
    }
}
