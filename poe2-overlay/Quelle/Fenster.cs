// Path of Exile 2 Streaming Overlay - (c) 2026 PaViKu. Alle Rechte vorbehalten. twitch.tv/paviku019
// Nutzen und unverändert weitergeben erlaubt. Verändern oder nachbauen, auch mit KI, nur mit Erlaubnis von PaViKu.
// Free to use and share unmodified. Modifying or rebuilding it, including with AI tools, requires PaViKu's permission.
//
// Programmstart, Verbindung zu OBS und das Fenster.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

[assembly: AssemblyTitle("Path of Exile 2 Streaming Overlay")]
[assembly: AssemblyProduct("Path of Exile 2 Streaming Overlay")]
[assembly: AssemblyCompany("PaViKu")]
[assembly: AssemblyCopyright("© 2026 PaViKu. Alle Rechte vorbehalten.")]
[assembly: AssemblyDescription("Verändern nur mit Erlaubnis von PaViKu, auch mit KI.")]
[assembly: AssemblyVersion("2.3.1.0")]

// What the window draws, copied so that it never waits for the log reader
public class Snapshot
{
    public string Status = "liest", Lang = "de", LogPath = "", Look = "lila", Active = "";
    public bool Hardcore;
    public Dictionary<string, object> View;
    public List<KeyValuePair<string, Character>> Chars = new List<KeyValuePair<string, Character>>();
}

public static class Program
{
    static readonly object Gate = new object();
    static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };
    static readonly Tracker tracker = new Tracker();
    static LogReader reader;
    static string dataFile, page, status = "liest";
    const int port = 8737;
    static Snapshot last = new Snapshot();

    public static string Url { get { return "http://localhost:" + port; } }

    public static List<Process> Games()
    {
        return Process.GetProcesses().Where(p => p.ProcessName.StartsWith("PathOfExile")).ToList();
    }

    static void Save()
    {
        string tmp = dataFile + ".tmp";
        File.WriteAllText(tmp, Json.Serialize(tracker.S), new UTF8Encoding(false));
        if (File.Exists(dataFile)) File.Replace(tmp, dataFile, null); else File.Move(tmp, dataFile);
    }

    // Everything except the window
    public static void Start(string folder)
    {
        Directory.CreateDirectory(folder);
        dataFile = Path.Combine(folder, "daten.json");
        if (File.Exists(dataFile))
        {
            try { tracker.S = Json.Deserialize<State>(File.ReadAllText(dataFile)) ?? new State(); }
            catch (Exception) { File.Copy(dataFile, dataFile + ".defekt", true); }
        }
        State s = tracker.S;
        if (!Texte.Alle.ContainsKey(s.Lang ?? "")) s.Lang = "de";
        if (!Farben.Alle.Any(f => f.Id == s.Look)) s.Look = "lila";
        tracker.Upgrade();
        if (!File.Exists(s.LogPath)) s.LogPath = Finder.Find() ?? "";
        Thread t = new Thread(Work) { IsBackground = true };
        t.Start();
    }

    static void Work()
    {
        for (int n = 0; ; n++)
        {
            try
            {
                lock (Gate)
                {
                    State s = tracker.S;
                    if (s.LogPath == "") status = "fehlt";
                    else
                    {
                        if (n % 20 == 0 || reader == null) tracker.Running = Games().Count > 0;
                        if (reader == null)              // start: add everything logged since the last run
                        {
                            status = "liest";
                            LogReader r = new LogReader(s.LogPath);
                            DateTime since = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(s.Ts).ToLocalTime();
                            string cut = since.ToString("yyyy/MM/dd HH:mm:ss", CultureInfo.InvariantCulture);
                            foreach (string line in r.Lines())
                                if (line.Length > 19 && string.CompareOrdinal(line, 0, cut, 0, 19) > 0) tracker.Handle(line);
                            reader = r;
                        }
                        foreach (string line in reader.Lines()) tracker.Handle(line);
                        if (tracker.Running) tracker.Advance(Tracker.Now());
                        else s.Ts = Math.Max(s.Ts, Tracker.Now());
                        status = tracker.Running ? "laeuft" : "wartet";
                        if (n % 20 == 0) Save();
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            Thread.Sleep(500);
        }
    }

    public static Snapshot Look()
    {
        if (!Monitor.TryEnter(Gate)) return last;        // still reading: show the previous state
        try
        {
            State s = tracker.S;
            last = new Snapshot { Status = status, Lang = s.Lang, LogPath = s.LogPath, Look = s.Look, Active = s.Active, Hardcore = s.Hardcore, View = tracker.View(),
                Chars = s.Chars.OrderByDescending(p => p.Value.Last)
                    .Select(p => new KeyValuePair<string, Character>(p.Key, p.Value.Copy())).ToList() };
        }
        finally { Monitor.Exit(Gate); }
        return last;
    }

    public static void Change(Action<State> change)
    {
        lock (Gate) { change(tracker.S); tracker.Edit++; Save(); }
    }

    public static void Mark(string name, Action<Character> change)
    {
        Change(s =>
        {
            Character c;
            if (!s.Chars.TryGetValue(name, out c)) return;
            string mode = c.Mode;
            change(c);
            if (name == s.Active && c.Mode != mode) tracker.Follow();
        });
    }

    public static void TestEffects() { lock (Gate) tracker.Test++; }

    public static void UseLog(string file)               // keeps all characters, only adds newer lines
    {
        Change(s => { if (s.LogPath != file) { s.LogPath = file; reader = null; } });
    }

    // Zeiten neu berechnen: "" nothing, "rechnet", "fertig" (waits for the click), "uebernommen", "fehler"
    public static volatile string RecalcState = "";
    public static volatile Recalc Result;

    public static void StartRecalc()
    {
        if (RecalcState == "rechnet") return;
        RecalcState = "rechnet";
        new Thread(() =>
        {
            try
            {
                Recalc r;
                Dictionary<string, Character> chars;
                lock (Gate)
                {
                    r = new Recalc(tracker.S.LogPath);
                    chars = tracker.S.Chars.ToDictionary(p => p.Key, p => p.Value.Copy());
                }
                r.Read(chars);                           // takes the longest, the overlay keeps running meanwhile
                lock (Gate) { CatchUp(); r.Compare(tracker); }
                Result = r;
                RecalcState = "fertig";
            }
            catch (Exception) { RecalcState = "fehler"; }
        }) { IsBackground = true }.Start();
    }

    static void CatchUp()
    {
        if (reader == null) throw new IOException();     // still reading for the first time
        foreach (string line in reader.Lines()) tracker.Handle(line);
        if (tracker.Running) tracker.Advance(Tracker.Now());
    }

    public static void ApplyRecalc()
    {
        try
        {
            lock (Gate)
            {
                if (Result.Path != tracker.S.LogPath) throw new IOException();
                CatchUp();
                Save();
                string folder = Path.GetDirectoryName(dataFile);
                File.Copy(dataFile, Path.Combine(folder, "sicherung-" + DateTime.Now.ToString("yyyy-MM-dd-HHmmss") + ".json"), true);
                foreach (string old in Directory.GetFiles(folder, "sicherung-*.json").OrderByDescending(x => x).Skip(5)) File.Delete(old);
                Result.Apply(tracker);
                tracker.Edit++;
                Save();
            }
            RecalcState = "uebernommen";
        }
        catch (IOException) { RecalcState = "fehler"; }
        catch (UnauthorizedAccessException) { RecalcState = "fehler"; }
    }

    static void Serve(HttpListener server)
    {
        while (true)
        {
            try
            {
                HttpListenerContext ctx = server.GetContext();
                bool data = ctx.Request.Url.AbsolutePath == "/data";
                string body = page;
                if (data) lock (Gate) body = Json.Serialize(tracker.View());
                byte[] bytes = Encoding.UTF8.GetBytes(body);
                ctx.Response.ContentType = (data ? "application/json" : "text/html") + "; charset=utf-8";
                ctx.Response.Headers["Cache-Control"] = "no-store";
                ctx.Response.ContentLength64 = bytes.Length;
                ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
                ctx.Response.Close();
            }
            catch (HttpListenerException) { if (!server.IsListening) return; }
            catch (InvalidOperationException) { if (!server.IsListening) return; }
        }
    }

    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int n);

    [STAThread]
    static void Main()
    {
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PoE2-Overlay");
        bool first;
        using (Mutex m = new Mutex(true, "PaViKu.PoE2Overlay." + port, out first))
        {
            if (!first)                                  // already running: bring its window to the front
            {
                Process me = Process.GetCurrentProcess();
                foreach (Process p in Process.GetProcessesByName(me.ProcessName))
                    if (p.Id != me.Id && p.MainWindowHandle != IntPtr.Zero) { ShowWindow(p.MainWindowHandle, 9); SetForegroundWindow(p.MainWindowHandle); }
                return;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            HttpListener server = new HttpListener();
            server.Prefixes.Add(Url + "/");
            try { server.Start(); }
            catch (HttpListenerException)
            {
                MessageBox.Show(string.Join("\n\n", Texte.Alle.Values.Select(t => string.Format(t["belegt"], port))), "Path of Exile 2 Streaming Overlay");
                return;
            }
            using (StreamReader r = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("overlay.html"), Encoding.UTF8))
                page = r.ReadToEnd();
            Start(folder);
            new Thread(() => Serve(server)) { IsBackground = true }.Start();
            using (Fenster f = new Fenster()) Application.Run(f);
            lock (Gate) { if (reader != null) Save(); }
        }
    }
}

// Farbkombis für das Overlay. Dieselben Werte stehen in overlay.html.
public class Farben
{
    public string Id;
    public Color Grund, Welle1, Welle2, Rand, Text, Grau, Level;

    static Farben Neu(string id, params int[] c)
    {
        Color[] f = c.Select(x => Color.FromArgb(255, Color.FromArgb(x))).ToArray();
        return new Farben { Id = id, Grund = f[0], Welle1 = f[1], Welle2 = f[2], Rand = f[3], Text = f[4], Grau = f[5], Level = f[6] };
    }

    public static readonly Farben[] Alle = {
        Neu("lila", 0x120b1c, 0x4b2a80, 0x12626e, 0x7a56b8, 0xefe8f7, 0xb3a3cc, 0x4fd6df),
        Neu("gold", 0x0e0b09, 0x4a3214, 0x2e1c10, 0x8a6a34, 0xf3e7cb, 0xa89877, 0xf0c66a),
        Neu("blau", 0x0a111c, 0x1d3f6b, 0x35506b, 0x5b83b0, 0xe8eef5, 0x9fb2c6, 0x8cc4f5),
        Neu("gruen", 0x0b130f, 0x1f4f3a, 0x3a4f2a, 0x5c8f6f, 0xedf3e8, 0xa6b8a6, 0x9ad9a0) };
}

public class Fenster : Form
{
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int w, int n);

    class Feld { public RectangleF R; public Action Klick; public string Id, Tipp; }

    const int Breite = 460, Hoehe = 752, Zeilen = 5;
    static readonly Color Grund = Color.FromArgb(23, 16, 31), Karte = Color.FromArgb(200, 38, 24, 54), Knopf = Color.FromArgb(51, 33, 74),
        Hell = Color.FromArgb(70, 46, 102), Rand = Color.FromArgb(86, 57, 122), Tuerkis = Color.FromArgb(47, 211, 220),
        Weiss = Color.FromArgb(239, 232, 247), Grau = Color.FromArgb(190, 175, 208), Dunkel = Color.FromArgb(13, 26, 28),
        Rot = Color.FromArgb(255, 154, 168), Gruen = Color.FromArgb(111, 227, 176);

    public string Seite = "chars";
    public Snapshot S = new Snapshot();
    readonly List<Feld> felder = new List<Feld>();
    readonly ToolTip tipp = new ToolTip { InitialDelay = 400, AutoPopDelay = 15000 };
    readonly System.Windows.Forms.Timer takt = new System.Windows.Forms.Timer { Interval = 500 };
    readonly System.Windows.Forms.Timer glanz = new System.Windows.Forms.Timer { Interval = 1200 };
    readonly Dictionary<string, Font> schriften = new Dictionary<string, Font>();
    readonly Bitmap logo;
    readonly System.Windows.Forms.Timer welle = new System.Windows.Forms.Timer { Interval = 80 };
    string unterMaus = "", geklickt = "", hinweis = "";
    bool versteckte;                                     // list shows the hidden characters
    int obenNeu;                                         // first row in the comparison
    int oben;                                            // first character in the list
    Graphics g;

    string T(string k) { return Texte.Alle[S.Lang][k]; }

    public Fenster()
    {
        Text = "Path of Exile 2 Streaming Overlay";
        BackColor = Grund;
        AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.CenterScreen;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.ico")) Icon = new Icon(s, 48, 48);
        logo = Icon.ToBitmap();
        float k;
        using (Graphics x = CreateGraphics()) k = x.DpiX / 96f;
        k = Math.Min(k, (Screen.PrimaryScreen.WorkingArea.Height - 60) / (float)Hoehe);
        ClientSize = new Size((int)(Breite * k), (int)(Hoehe * k));
        MinimumSize = new Size(300, 480);
        takt.Tick += delegate { S = Program.Look(); Invalidate(); };
        glanz.Tick += delegate { glanz.Stop(); geklickt = ""; Invalidate(); };
        welle.Tick += delegate { if (Form.ActiveForm == this) Invalidate(); };   // stands still while playing, costs nothing then
        S = Program.Look();
        takt.Start(); welle.Start();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        int an = 1;
        try { DwmSetWindowAttribute(Handle, 20, ref an, 4); } catch (Exception) { }   // dark title bar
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
        using (StringFormat sf = new StringFormat { Alignment = x, LineAlignment = y, Trimming = StringTrimming.EllipsisCharacter })
        using (SolidBrush b = new SolidBrush(c)) g.DrawString(t, f, b, r, sf);
    }

    void Links(string t, Font f, Color c, float x, float y, float b)   // one line
    {
        using (StringFormat sf = new StringFormat(StringFormatFlags.NoWrap) { Trimming = StringTrimming.EllipsisCharacter })
        using (SolidBrush p = new SolidBrush(c)) g.DrawString(t, f, p, new RectangleF(x, y, b, f.Height + 3), sf);
    }

    static Color Misch(Color a, Color b, double t)
    {
        return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
    }

    // Weicher Farbverlauf, der langsam hin und her schwingt
    void Welle(RectangleF r, Color grund, Color eins, Color zwei, double staerke, float winkel)
    {
        const int n = 16;
        double t = Environment.TickCount / 1000.0;
        ColorBlend b = new ColorBlend(n + 1);
        for (int i = 0; i <= n; i++)
        {
            double x = i / (double)n * 7;
            double a = (1 + Math.Sin(x + t * .35)) / 2, c = (1 + Math.Sin(x * .8 - t * .25 + 2)) / 2;
            b.Positions[i] = i / (float)n;
            b.Colors[i] = Misch(Misch(grund, eins, a * staerke), zwei, c * c * staerke * .6);
        }
        using (LinearGradientBrush p = new LinearGradientBrush(r, grund, grund, winkel) { InterpolationColors = b }) g.FillRectangle(p, r);
    }

    void Taste(string id, RectangleF r, Color farbe, Action klick, string tippText)
    {
        bool lila = farbe == Knopf;
        Flaeche(r, unterMaus == id && klick != null ? (lila ? Hell : ControlPaint.Light(farbe, .3f)) : farbe,
            geklickt == id ? Tuerkis : lila ? Rand : Color.Empty);
        felder.Add(new Feld { Id = id, R = r, Klick = klick, Tipp = tippText });
    }

    void Glanz(string id) { geklickt = id; glanz.Stop(); glanz.Start(); }

    float Absatz(string t, Font f, Color c, float y)
    {
        float h = g.MeasureString(t, f, 400).Height;
        Schrift(t, f, c, new RectangleF(28, y, 404, h + 4), StringAlignment.Near, StringAlignment.Near);
        return y + h + 4;
    }

    protected override void OnPaint(PaintEventArgs e) { Zeichne(e.Graphics, ClientSize); }

    static float Skala(Size p) { return Math.Max(.1f, Math.Min(p.Width / (float)Breite, p.Height / (float)Hoehe)); }

    public void Zeichne(Graphics ziel, Size platz)
    {
        if (platz.Width < 1 || platz.Height < 1) return;   // minimized
        g = ziel;
        felder.Clear();
        float s = Skala(platz);
        g.TranslateTransform((platz.Width - Breite * s) / 2, 0);
        g.ScaleTransform(s, s);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = TextRenderingHint.AntiAlias;

        Welle(new RectangleF(-(platz.Width / s), 0, platz.Width / s * 3, Hoehe + 400), Grund, Color.FromArgb(74, 36, 128), Color.FromArgb(14, 86, 100), .5, 62);
        g.DrawImage(logo, new RectangleF(16, 9, 32, 32));
        Schrift("Path of Exile 2 Streaming Overlay", Titel(17.5f), Color.White, new RectangleF(54, 8, 390, 34), StringAlignment.Near, StringAlignment.Center);
        string[] sprachen = { "de", "en", "es" }, namen = { "Deutsch", "English", "Español" };
        for (int i = 0; i < 3; i++)
        {
            string l = sprachen[i];
            bool an = S.Lang == l;
            RectangleF r = new RectangleF(16 + i * 144, 48, 140, 30);
            Taste("sprache" + l, r, an ? Tuerkis : Karte, () => Program.Change(x => x.Lang = l), T("sprache_i"));
            Schrift(namen[i], Fett(14), an ? Dunkel : Grau, r, StringAlignment.Center, StringAlignment.Center);
        }
        string[] seiten = { "chars", "look", "setup" };
        for (int i = 0; i < 3; i++)
        {
            string z = seiten[i];
            RectangleF r = new RectangleF(16 + i * 144, 84, 140, 34);
            Taste("seite" + z, r, Seite == z ? Rand : Karte, () => { Seite = z; }, null);
            Schrift(T("seite_" + z), Fett(15), Seite == z ? Color.White : Grau, r, StringAlignment.Center, StringAlignment.Center);
        }
        if (Seite == "chars") Charaktere(); else if (Seite == "look") Aussehen(); else if (Seite == "setup") Einrichtung(); else if (Seite == "neu") Neuberechnen(); else Rechte();

        RectangleF tw = new RectangleF(16, 680, 428, 40);
        Taste("twitch", tw, Color.FromArgb(145, 70, 255), () => { try { Process.Start("https://www.twitch.tv/paviku019"); } catch (Exception) { } }, "https://www.twitch.tv/paviku019");
        Schrift(T("twitch") + "  •  twitch.tv/paviku019", Fett(15), Color.White, tw, StringAlignment.Center, StringAlignment.Center);
        RectangleF cr = new RectangleF(334, 724, 110, 22);
        felder.Add(new Feld { Id = "rechte", R = cr, Klick = () => { Seite = Seite == "rechte" ? "chars" : "rechte"; }, Tipp = T("rechte_t") });
        Schrift("© 2026 PaViKu", F("Segoe UI", 13, FontStyle.Underline), Tuerkis, cr, StringAlignment.Far, StringAlignment.Center);
        g.ResetTransform();
    }

    static string Zeit(double s)
    {
        int n = (int)s;
        return string.Format("{0}:{1:00}:{2:00}", n / 3600, n / 60 % 60, n % 60);
    }

    void Charaktere()
    {
        RectangleF o = new RectangleF(16, 124, 428, 36);
        bool fehlt = S.Status == "fehlt";
        Flaeche(o, fehlt ? Color.FromArgb(124, 36, 54) : Karte, Color.Empty);
        if (!fehlt) using (SolidBrush b = new SolidBrush(S.Status == "laeuft" ? Gruen : Grau)) g.FillEllipse(b, 28, 137, 10, 10);
        Schrift(T(S.Status), Ui(fehlt ? 12.5f : 13.5f), Color.White, new RectangleF(fehlt ? 24 : 44, 124, fehlt ? 412 : 392, 36), StringAlignment.Near, StringAlignment.Center);

        // Vorschau: dieselben Werte wie im Overlay
        Farben f = Farben.Alle.First(x => x.Id == S.Look);
        Muster(new RectangleF(16, 166, 428, 92), f, f.Rand);
        Links(T("stream"), Ui(11.5f), f.Grau, 26, 171, 400);
        Dictionary<string, object> v = S.View;
        if (v != null)
        {
            Zeile(T("jetzt"), v, 188, 15.5f, f.Text, f, (bool)v["dead"], (bool)v["paused"]);
            Links("☠ " + v["deaths"], F("Segoe UI Symbol", 14, FontStyle.Regular), Color.FromArgb(224, 80, 60), 398, 190, 44);
            Dictionary<string, object> r = v["best"] as Dictionary<string, object>;
            if (r != null)
            {
                float teil = Math.Min(1f, (int)v["level"] / (float)Math.Max(1, (int)r["level"]));
                using (SolidBrush b = new SolidBrush(Color.FromArgb(120, 0, 0, 0))) g.FillRectangle(b, 28, 217, 404, 4);
                using (SolidBrush b = new SolidBrush(f.Level)) g.FillRectangle(b, 28, 217, 404 * teil, 4);
                Zeile(T("rekord"), r, 228, 13, f.Grau, f, false, false);
            }
        }

        string[] arten = { "sc", "hc" }, artNamen = { "Softcore", "Hardcore" };
        for (int i = 0; i < 2; i++)
        {
            bool hc = i == 1, an = S.Hardcore == hc;
            RectangleF r = new RectangleF(16 + i * 216, 266, 212, 48);
            Taste(arten[i], r, an ? Tuerkis : Knopf, () => Program.Change(x => x.Hardcore = hc), T(arten[i] + "_t"));
            Links(artNamen[i], Fett(16), an ? Dunkel : Color.White, r.X + 10, 269, 192);
            Links(T(arten[i] + "_i"), Ui(12), an ? Dunkel : Grau, r.X + 11, 290, 196);
        }

        List<KeyValuePair<string, Character>> modus = S.Chars.Where(p => p.Value.In(S.Hardcore)).ToList();
        int weg = modus.Count(p => p.Value.Hidden);
        if (weg == 0) versteckte = false;
        List<KeyValuePair<string, Character>> liste = modus.Where(p => p.Value.Hidden == versteckte).ToList();
        oben = Math.Max(0, Math.Min(oben, liste.Count - Zeilen));
        Links(T(versteckte ? "versteckt" : "liste"), Titel(17), Color.White, 14, 321, 180);
        if (liste.Count > Zeilen)
            Schrift((oben + 1) + "–" + (oben + Zeilen) + " / " + liste.Count + "  ↕", Ui(12), Grau, new RectangleF(190, 321, 96, 22), StringAlignment.Far, StringAlignment.Center);
        if (weg > 0)
        {
            RectangleF r = new RectangleF(290, 321, 154, 22);
            felder.Add(new Feld { Id = "versteckte", R = r, Klick = () => { versteckte = !versteckte; oben = 0; }, Tipp = T("versteckt_t") });
            Schrift(versteckte ? T("zurueck") : T("versteckt") + ": " + weg, F("Segoe UI", 12.5f, FontStyle.Underline), Tuerkis, r, StringAlignment.Far, StringAlignment.Center);
        }
        if (liste.Count == 0)
            Schrift(T(fehlt ? "fehlt" : S.Chars.Count == 0 ? "leer" : weg > 0 ? "alle_weg" : S.Hardcore ? "leer_hc" : "leer_sc"), Ui(13.5f), Grau, new RectangleF(14, 348, 430, 64), StringAlignment.Near, StringAlignment.Near);
        for (int i = 0; i < Math.Min(Zeilen, liste.Count); i++)
        {
            string name = liste[oben + i].Key;
            Character c = liste[oben + i].Value;
            float y = 346 + i * 58;
            bool tot = c.Dead(S.Hardcore);
            Taste("char" + name, new RectangleF(16, y, 428, 54), Knopf, tot ? () => FrageKiller(name, c) : (Action)null, tot ? T("killer_t") : null);
            Links(name == Tracker.New ? T("neu") : name, Fett(15), tot ? Rot : Color.White, 26, y + 5, 268);
            Schalter("sc" + name, "SC", 300, y + 6, 32, c.Mode != "hc", () => Program.Mark(name, x => x.Mode = "sc"), T("m_sc"));
            Schalter("hc" + name, "HC", 334, y + 6, 32, c.Mode == "hc", () => Program.Mark(name, x => x.Mode = "hc"), T("m_hc"));
            Schalter("ssf" + name, "SSF", 372, y + 6, 38, c.Ssf, () => Program.Mark(name, x => x.Ssf = !x.Ssf), T("m_ssf"));
            Schalter("weg" + name, versteckte ? "+" : "×", 416, y + 6, 22, false, () => Program.Mark(name, x => x.Hidden = !x.Hidden), T(versteckte ? "m_her" : "m_weg"));
            string info = (c.Cls == "" ? "" : c.Cls + "  ·  ") + T("lvl") + " " + (tot ? c.FallenLevel : c.Level) + "  ·  " + Akt(tot ? c.FallenAct : c.Progress());
            info += tot ? "  ·  † " + (c.FallenZone == "" ? T("gefallen") : c.FallenZone) : S.Hardcore ? "" : "  ·  " + T("tode") + ": " + c.Deaths;
            Links(info, Ui(12.5f), Grau, 27, y + 31, 325);
            Schrift(Zeit(tot ? c.FallenSecs : c.Secs), Fett(14), Color.White, new RectangleF(350, y + 30, 89, 20), StringAlignment.Far, StringAlignment.Near);
        }
        Schrift(T("falsch"), Ui(12), Grau, new RectangleF(14, 638, 432, 38), StringAlignment.Near, StringAlignment.Center);
    }

    string Akt(string akt) { return Tracker.ActText(akt, S.Lang); }

    void Zeile(string kopf, Dictionary<string, object> w, float y, float px, Color farbe, Farben f, bool tot, bool pause)
    {
        Links(kopf, Ui(10.5f), f.Grau, 26, y + 5, 56);
        Links((string)w["name"], Fett(px), tot ? Rot : farbe, 78, y, 124);
        Links(T("lvl") + " " + w["level"], Fett(px), f.Level, 202, y, 62);
        Links((string)w["act"], Fett(px), farbe, 261, y, 68);
        Links(pause ? T("pause") : Zeit(Convert.ToDouble(w["secs"])), Fett(px), pause ? f.Grau : farbe, 326, y, 78);
    }

    void Schalter(string id, string text, float x, float y, float b, bool an, Action klick, string tippText)
    {
        RectangleF r = new RectangleF(x, y, b, 21);
        bool maus = unterMaus == id;
        using (GraphicsPath p = Rund(r, 9))
        {
            using (SolidBrush f = new SolidBrush(an ? Tuerkis : maus ? Hell : Color.FromArgb(34, 21, 50))) g.FillPath(f, p);
            if (!an) using (Pen s = new Pen(maus ? Tuerkis : Rand)) g.DrawPath(s, p);
        }
        Schrift(text, Fett(text.Length == 1 ? 14 : 11.5f), an ? Dunkel : Grau, new RectangleF(x - 4, y, b + 8, 21), StringAlignment.Center, StringAlignment.Center);
        felder.Add(new Feld { Id = id, R = r, Klick = klick, Tipp = tippText });
    }

    // Hintergrund wie im Overlay
    void Muster(RectangleF r, Farben f, Color rand)
    {
        using (GraphicsPath p = Rund(r, 16))
        {
            GraphicsState vorher = g.Save();
            g.SetClip(p, CombineMode.Intersect);
            Welle(r, f.Grund, f.Welle1, f.Welle2, .8, 15);
            g.Restore(vorher);
            using (Pen s = new Pen(rand, rand == Tuerkis ? 2.5f : 1)) g.DrawPath(s, p);
        }
    }

    void Aussehen()
    {
        float y = Absatz(T("look_i"), Ui(13), Weiss, 126);
        for (int i = 0; i < Farben.Alle.Length; i++)
        {
            Farben f = Farben.Alle[i];
            bool an = S.Look == f.Id;
            RectangleF r = new RectangleF(16, 172 + i * 124, 428, 116);
            Muster(r, f, an ? Tuerkis : unterMaus == "look" + f.Id ? Color.White : f.Rand);
            felder.Add(new Feld { Id = "look" + f.Id, R = r, Klick = () => Program.Change(x => x.Look = f.Id), Tipp = T("look_t") });
            Links(T("look_" + f.Id), Titel(16), f.Text, 28, r.Y + 9, 280);
            if (an) Schrift("✓ " + T("look_an"), F("Segoe UI Symbol", 12.5f, FontStyle.Bold), Tuerkis, new RectangleF(290, r.Y + 9, 142, 22), StringAlignment.Far, StringAlignment.Center);
            Links(T("look_n"), Fett(15.5f), f.Text, 28, r.Y + 41, 150);
            Links(T("lvl") + " 46", Fett(15.5f), f.Level, 180, r.Y + 41, 70);
            Links(T("akt") + " 3", Fett(15.5f), f.Text, 254, r.Y + 41, 70);
            Links("23:55:00", Fett(15.5f), f.Text, 330, r.Y + 41, 90);
            using (SolidBrush b = new SolidBrush(Color.FromArgb(120, 0, 0, 0))) g.FillRectangle(b, 30, r.Y + 71, 400, 4);
            using (SolidBrush b = new SolidBrush(f.Level)) g.FillRectangle(b, 30, r.Y + 71, 270, 4);
            Links(T("look_" + f.Id + "_i"), Ui(12.5f), f.Grau, 28, r.Y + 84, 400);
        }
    }

    void Einrichtung()
    {
        bool da = S.LogPath != "";
        Flaeche(new RectangleF(16, 124, 428, 252), Karte, Color.Empty);
        float y = Absatz("1. " + T("s1"), Titel(17), Color.White, 131);
        bool falsch = hinweis == "s1_falsch";
        y = Absatz(T(falsch ? hinweis : da ? "s1_ok" : "s1_nein"), Fett(13.5f), falsch || !da ? Rot : Gruen, y);
        y = Absatz(T("s1_i"), Ui(13), Weiss, y);
        y = Absatz(da ? S.LogPath : T("s1_bsp"), F("Consolas", 12, FontStyle.Regular), Tuerkis, y);
        if (da) Absatz(T("neu_kurz"), Ui(12), Grau, y);
        RectangleF k = new RectangleF(30, 336, 196, 32);
        Taste("datei", k, Knopf, WaehleLog, T("s1_t"));
        Schrift(T("s1_k"), Fett(13), Color.White, k, StringAlignment.Center, StringAlignment.Center);
        if (da && S.Status != "liest")
        {
            k = new RectangleF(234, 336, 196, 32);
            Taste("neu", k, Knopf, () => { Program.StartRecalc(); obenNeu = 0; Seite = "neu"; }, T("neu_t"));
            Schrift(T("neu_k"), Fett(13), Color.White, k, StringAlignment.Center, StringAlignment.Center);
        }

        Flaeche(new RectangleF(16, 384, 428, 212), Karte, Color.Empty);
        y = Absatz("2. " + T("s2"), Titel(17), Color.White, 391);
        y = Absatz(T("s2_i"), Ui(13), Weiss, y);
        y = Absatz(Program.Url, F("Consolas", 15, FontStyle.Bold), Tuerkis, y);
        Absatz(T("s2_ton"), Ui(12), Grau, y);
        k = new RectangleF(30, 556, 196, 32);
        Taste("kopie", k, Knopf, () => { try { Clipboard.SetText(Program.Url); Glanz("kopie"); } catch (ExternalException) { } }, T("kopie_i"));
        Schrift(T(geklickt == "kopie" ? "kopiert" : "kopie"), Fett(13.5f), Color.White, k, StringAlignment.Center, StringAlignment.Center);
        k = new RectangleF(234, 556, 196, 32);
        Taste("test", k, Knopf, () => { Program.TestEffects(); Glanz("test"); }, T("test_i"));
        Schrift(T("test"), Fett(13.5f), Color.White, k, StringAlignment.Center, StringAlignment.Center);

        Flaeche(new RectangleF(16, 603, 428, 70), Karte, Color.Empty);
        y = Absatz("3. " + T("s3"), Titel(17), Color.White, 605);
        Absatz(T("s3_i"), Ui(13), Weiss, y);
    }

    static string Pfeil(string a, string b) { return a == b ? a : a + "  →  " + b; }

    void Neuberechnen()
    {
        const int n = 6;
        string stand = Program.RecalcState;
        Recalc r = Program.Result;
        Flaeche(new RectangleF(16, 124, 428, 548), Karte, Color.Empty);
        float y = Absatz(T("neu_k"), Titel(17), Color.White, 131);
        bool fertig = stand == "fertig" && r != null, aendert = fertig && r.Rows.Any(x => x.Changed);
        string text = fertig ? (aendert ? "neu_da" : "neu_gleich") : "neu_" + stand;
        Absatz(T(text), Ui(13), stand == "fehler" ? Rot : stand == "uebernommen" || fertig && !aendert ? Gruen : Weiss, y);
        if (fertig)
        {
            obenNeu = Math.Max(0, Math.Min(obenNeu, r.Rows.Count - n));
            for (int i = 0; i < Math.Min(n, r.Rows.Count); i++)
            {
                Recalc.Row z = r.Rows[obenNeu + i];
                Character a = z.Old ?? z.New, b = z.New ?? z.Old;
                float o = 210 + i * 67;
                Flaeche(new RectangleF(26, o, 408, 62), Knopf, z.Changed ? Tuerkis : Rand);
                Links(z.Name, Fett(14), Color.White, 34, o + 4, 230);
                Schrift(T(z.New == null ? "neu_bleibt" : z.Old == null ? "neu_dazu" : z.Changed ? "neu_anders" : "neu_stimmt"), Ui(12), z.Changed ? Tuerkis : z.New == null ? Grau : Gruen,
                    new RectangleF(226, o + 4, 202, 20), StringAlignment.Far, StringAlignment.Center);
                Links(T("neu_zeit") + ": " + Pfeil(Zeit(a.Secs), Zeit(b.Secs)), Ui(12.5f), Weiss, 35, o + 23, 392);
                List<string> mehr = new List<string>();
                if (z.New == null) mehr.Add(T("neu_warum"));
                else
                {
                    if (a.Mode == "hc" && b.Fallen) mehr.Add(T("neu_tod") + ": " + Pfeil(Zeit(a.FallenSecs), Zeit(b.FallenSecs)));
                    if (a.Level != b.Level) mehr.Add(T("lvl") + " " + Pfeil(a.Level.ToString(), b.Level.ToString()));
                    if (a.Progress() != b.Progress()) mehr.Add(Pfeil(Akt(a.Progress()), Akt(b.Progress())));
                    if (a.Deaths != b.Deaths) mehr.Add(T("tode") + ": " + Pfeil(a.Deaths.ToString(), b.Deaths.ToString()));
                }
                Links(string.Join("  ·  ", mehr), Ui(12.5f), z.New == null ? Grau : Weiss, 35, o + 41, 392);
            }
            if (r.Rows.Count > n)
                Schrift((obenNeu + 1) + "–" + (obenNeu + n) + " / " + r.Rows.Count + "  ↕", Ui(12), Grau, new RectangleF(330, 133, 102, 22), StringAlignment.Far, StringAlignment.Center);
        }
        RectangleF k = new RectangleF(30, 628, 196, 34);
        if (aendert)
        {
            Taste("neu_ja", k, Tuerkis, () => Program.ApplyRecalc(), T("neu_ja_t"));
            Schrift(T("neu_ja"), Fett(14), Dunkel, k, StringAlignment.Center, StringAlignment.Center);
            k = new RectangleF(234, 628, 196, 34);
        }
        Taste("neu_nein", k, Knopf, () => { Seite = "setup"; }, T(aendert ? "neu_nein_t" : "schliessen"));
        Schrift(T(aendert ? "abbruch" : "schliessen"), Fett(14), Color.White, k, StringAlignment.Center, StringAlignment.Center);
    }

    void Rechte()
    {
        Flaeche(new RectangleF(16, 126, 428, 420), Karte, Color.Empty);
        float y = Absatz(T("rechte"), Titel(17), Color.White, 138);
        y = Absatz("Deutsch", Fett(13), Tuerkis, y + 8);
        y = Absatz(Texte.RechteDe, Ui(13.5f), Weiss, y);
        y = Absatz("English", Fett(13), Tuerkis, y + 8);
        y = Absatz(Texte.RechteEn, Ui(13.5f), Weiss, y);
        Absatz(T("ggg"), Ui(12.5f), Grau, y + 8);
        RectangleF k = new RectangleF(30, 502, 140, 34);
        Taste("zu", k, Knopf, () => { Seite = "chars"; }, null);
        Schrift(T("schliessen"), Fett(14), Color.White, k, StringAlignment.Center, StringAlignment.Center);
    }

    void WaehleLog()
    {
        using (OpenFileDialog d = new OpenFileDialog { Title = T("s1_d"), Filter = "Client.txt|Client.txt", CheckFileExists = true })
        {
            if (S.LogPath != "") d.InitialDirectory = Path.GetDirectoryName(S.LogPath);
            if (d.ShowDialog(this) != DialogResult.OK) return;
            bool gut = Path.GetFileName(d.FileName).Equals("Client.txt", StringComparison.OrdinalIgnoreCase);
            hinweis = gut ? "" : "s1_falsch";
            if (gut) Program.UseLog(d.FileName);
        }
    }

    // The log doesn't name the killer, so the zone is used until something is entered here.
    void FrageKiller(string name, Character c)
    {
        using (Form f = new Form { Text = name, ClientSize = new Size(380, 136), FormBorderStyle = FormBorderStyle.FixedDialog, BackColor = Color.FromArgb(38, 24, 54), ForeColor = Weiss,
            StartPosition = FormStartPosition.CenterParent, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false, Font = new Font("Segoe UI", 9.5f) })
        {
            Label l = new Label { Text = string.Format(T("killer_f"), name), Bounds = new Rectangle(14, 10, 352, 42) };
            TextBox t = new TextBox { Text = c.FallenZone, Bounds = new Rectangle(16, 56, 348, 26), MaxLength = 40, BackColor = Knopf, ForeColor = Color.White };
            Button ok = new Button { Text = T("ok"), Bounds = new Rectangle(16, 94, 120, 30), DialogResult = DialogResult.OK, FlatStyle = FlatStyle.Flat, BackColor = Tuerkis, ForeColor = Dunkel };
            Button nein = new Button { Text = T("abbruch"), Bounds = new Rectangle(144, 94, 120, 30), DialogResult = DialogResult.Cancel, FlatStyle = FlatStyle.Flat, BackColor = Knopf };
            f.Controls.AddRange(new Control[] { l, t, ok, nein });
            f.AcceptButton = ok; f.CancelButton = nein;
            if (f.ShowDialog(this) != DialogResult.OK) return;
            string neu = t.Text.Trim();
            Program.Change(s => { Character x; if (s.Chars.TryGetValue(name, out x)) x.FallenZone = neu; });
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
        if (f == null || f.Klick == null || e.Button != MouseButtons.Left) return;
        try { f.Klick(); }
        catch (IOException x) { MessageBox.Show(this, x.Message, Text); }
        catch (UnauthorizedAccessException x) { MessageBox.Show(this, x.Message, Text); }
        S = Program.Look();
        Invalidate();
    }

    protected override void OnMouseWheel(MouseEventArgs e) { base.OnMouseWheel(e); if (Seite == "neu") obenNeu -= Math.Sign(e.Delta); else oben -= Math.Sign(e.Delta); Invalidate(); }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Feld f = Unter(e.Location);
        string id = f == null ? "" : f.Id;
        if (id == unterMaus) return;
        unterMaus = id;
        Cursor = f == null || f.Klick == null ? Cursors.Default : Cursors.Hand;
        tipp.SetToolTip(this, f == null ? null : f.Tipp);
        Invalidate();
    }

    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); unterMaus = ""; Invalidate(); }
}
