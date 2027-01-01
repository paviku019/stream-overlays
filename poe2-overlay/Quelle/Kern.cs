// Path of Exile 2 Streaming Overlay - (c) 2026 PaViKu. Alle Rechte vorbehalten. twitch.tv/paviku019
// Nutzen und unverändert weitergeben erlaubt. Verändern oder nachbauen, auch mit KI, nur mit Erlaubnis von PaViKu.
// Free to use and share unmodified. Modifying or rebuilding it, including with AI tools, requires PaViKu's permission.
//
// Liest das Log von Path of Exile 2 mit und rechnet daraus Level, Tode und Spielzeit jedes Charakters aus.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

public class Character
{
    public string Cls = "", Act = "Act 1", Zone = "", Area = "", Town = "";
    public int Level = 1, Far = 1, Deaths;
    public bool Endgame;      // has been in a map
    public int Tier;          // highest map tier, 0 = unknown
    public double Secs;       // shown time, without AFK
    public double Played;     // same as /played, with AFK
    public double Last;
    // Hardcore: values at the first death
    public bool Fallen;
    public int FallenLevel;
    public double FallenSecs;
    public string FallenAct = "", FallenZone = "";
    // Set by clicks in the window, the log doesn't contain them
    public string Mode = "";  // "sc" or "hc" (created in hardcore)
    public bool Ssf, Hidden;
    public bool Whole;        // the log contains this character from level 1 on

    public Character Copy() { return (Character)MemberwiseClone(); }

    // Furthest progress: "Act 3", "T7" or "Maps" if the tier is unknown
    public string Progress() { return !Endgame ? "Act " + Far : Tier > 0 ? "T" + Tier : "Maps"; }

    public void Reach(int far, bool endgame, int tier)
    {
        Far = Math.Max(Far, far); Endgame |= endgame; Tier = Math.Max(Tier, tier);
    }

    // A fallen hardcore character lives on in softcore, so it is shown in both
    public bool In(bool hardcore) { return hardcore ? Mode == "hc" : Mode != "hc" || Fallen; }
    public bool Dead(bool hardcore) { return hardcore && Mode == "hc" && Fallen; }
}

public class State
{
    public Dictionary<string, Character> Chars = new Dictionary<string, Character>();
    public List<string> Others = new List<string>();   // other players seen in the log
    public string Active = "", LogPath = "", Lang = "de", Look = "lila";
    public Character Before;                            // active character when this session began
    public int Sure;                                    // 0 guessed, 1 matched by /played, 2 named in the log
    public double Ts;
    public int SeenFar = 1, SeenTier;                  // reached in this session, whoever is being played
    public bool SeenEndgame;
    public bool InGame, Afk, Waiting = true, Hardcore;
}

public class Tracker
{
    public const string New = "Neuer Charakter";        // internal name until a level-up reveals the name
    public State S = new State();
    public bool Running;
    public int Test;                                    // counts clicks on the effect test
    public int Hundred;                                 // counts living hardcore characters reaching level 100, live only
    public int Edit;                                    // counts changes in the window, they must not play effects

    const RegexOptions Opt = RegexOptions.Compiled | RegexOptions.CultureInvariant;
    const string Pre = @"^\S+ \S+ \d+ \S+ \[INFO Client \d+\] ";   // system lines only, so chat can't fake them
    static readonly Regex Level = new Regex(Pre + @": (\S+) \(([^)]+)\) (?:is now level (\d+)|hat Stufe (\d+) erreicht)", Opt);
    static readonly Regex Death = new Regex(Pre + @": (\S+) (?:has been slain|wurde getötet)\.", Opt);
    static readonly Regex AfkOn = new Regex(Pre + @": (?:AFK mode is now ON|AFK-Modus ist nun AN)\b", Opt);
    static readonly Regex AfkOff = new Regex(Pre + @": (?:AFK mode is now OFF|AFK-Modus ist nun AUS)\b", Opt);
    static readonly Regex Played = new Regex(Pre + @": You have played for (.+)\.", Opt);
    static readonly Regex Died = new Regex(Pre + @": You have died (\d+) times?\.", Opt);
    static readonly Regex Joined = new Regex(Pre + @": (\S+) (?:has (?:joined|left) the area|hat das Gebiet (?:betreten|verlassen))\.", Opt);
    static readonly Regex Zone = new Regex(Pre + @"\[SCENE\] Set Source \[(.+)\]\s*$", Opt);
    static readonly Regex Area = new Regex(@"\[\w+ Client \d+\] Generating level (\d+) area ""([^""]+)""", Opt);
    static readonly Regex Login = new Regex(Pre + @"Async connecting to \S*login", Opt);
    static readonly Regex Unit = new Regex(@"(\d+) (day|hour|minute|second)", Opt);
    static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public static double Now() { return (DateTime.UtcNow - Epoch).TotalSeconds; }

    static bool Stamp(string line, out double ts)
    {
        ts = 0;
        DateTime t;
        if (line.Length < 20 || line[4] != '/' || !DateTime.TryParseExact(line.Substring(0, 19),
            "yyyy/MM/dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out t)) return false;
        ts = (t.ToUniversalTime() - Epoch).TotalSeconds;
        return true;
    }

    Character Current()
    {
        Character c;
        return S.Chars.TryGetValue(S.Active, out c) ? c : null;
    }

    public void Advance(double now)
    {
        double step = now - S.Ts;
        if (step <= 0) return;
        S.Ts = now;
        Character c = Current();
        if (c == null || !S.InGame) return;
        c.Last = now;
        c.Played += step;
        if (!S.Afk) c.Secs += step;
    }

    void Activate(string name)
    {
        S.Active = name;
        S.Sure = 0;
        S.Before = S.Chars[name].Copy();
        Follow();
    }

    // Softcore/hardcore switches along with the character being played
    public void Follow()
    {
        Character c = Current();
        if (c != null && !c.In(S.Hardcore)) S.Hardcore = !S.Hardcore;
    }

    Character Create(string area) { return new Character { Area = area, Mode = S.Hardcore ? "hc" : "sc" }; }

    // Data from version 2.0 has no mode yet: whoever kept playing after a death is softcore
    public void Upgrade()
    {
        foreach (Character c in S.Chars.Values) if (c.Act == "Maps") c.Endgame = true;
        foreach (Character c in S.Chars.Values)
            if (string.IsNullOrEmpty(c.Mode)) c.Mode = S.Hardcore && (c.Fallen || c.Deaths == 0) ? "hc" : "sc";
    }

    static string Group(string area) { return area.Split('_')[0]; }

    // First area after character selection: work out who is being played.
    void Enter(int level, string area)
    {
        S.InGame = true; S.Waiting = false; S.Afk = false;
        S.SeenFar = 1; S.SeenTier = 0; S.SeenEndgame = false;
        if (level == 1 && area == "G1_1")
        {
            Character c;
            if (!S.Chars.TryGetValue(New, out c) || c.Area != area)
            {
                S.Chars[New] = Create(area);
                S.Chars[New].Whole = true;
            }
            Activate(New);
            return;
        }
        // The game puts a character in the town of its act: compare the furthest act first,
        // then the last places visited. Ties go to visible, living characters of the chosen mode, then to the most recent one.
        string group = Group(area);
        List<string> recent = S.Chars.Keys.OrderBy(n => S.Chars[n].Hidden)
            .ThenBy(n => !S.Chars[n].In(S.Hardcore) || S.Chars[n].Dead(S.Hardcore)).ThenByDescending(n => S.Chars[n].Last).ToList();
        if (recent.Count == 0)
        {
            S.Chars[New] = Create(area);
            recent.Add(New);
        }
        string pick = recent.FirstOrDefault(n => group == "G" + S.Chars[n].Far)
            ?? recent.FirstOrDefault(n => S.Chars[n].Town == area || S.Chars[n].Area == area)
            ?? recent.FirstOrDefault(n => Group(S.Chars[n].Town) == group || Group(S.Chars[n].Area) == group)
            ?? recent[0];
        Activate(pick);
    }

    // The log revealed the character: move this session's time if the guess was wrong.
    bool Identify(string name, int sure)
    {
        if (S.Active == "" || S.Others.Contains(name)) return false;
        if (name != S.Active)
        {
            if (S.Sure == 2) return false;               // another player nearby
            Character c = Current(), before = S.Before, target;
            if (!S.Chars.TryGetValue(name, out target)) 
            {
                S.Chars[name] = target = Create("");
                if (S.Active == New) { target.Mode = c.Mode; target.Ssf = c.Ssf; target.Whole = c.Whole; }
            }
            target.Secs += c.Secs - before.Secs;
            target.Played += c.Played - before.Played;
            target.Act = c.Act; target.Zone = c.Zone; target.Area = c.Area; target.Town = c.Town; target.Last = c.Last;
            target.Reach(S.SeenFar, S.SeenEndgame, S.SeenTier);
            if (S.Active == New) target.Reach(c.Far, c.Endgame, c.Tier);
            if (S.Active == New)
            {
                target.Secs += before.Secs;
                target.Played += before.Played;
                target.Deaths += before.Deaths;
                S.Chars.Remove(New);
            }
            else
            {
                before.Mode = c.Mode; before.Ssf = c.Ssf; before.Hidden = c.Hidden;   // keep what was clicked
                S.Chars[S.Active] = before;
            }
            S.Active = name;
            S.Before = target.Copy();
            S.Before.Secs -= c.Secs - before.Secs;       // still movable if only /played matched
            S.Before.Played -= c.Played - before.Played;
            Follow();
        }
        if (sure == 2) S.Chars[name].Hidden = false;     // played again
        S.Sure = Math.Max(S.Sure, sure);
        return true;
    }

    static double Seconds(string text)
    {
        double sum = 0;
        foreach (Match m in Unit.Matches(text))
            sum += int.Parse(m.Groups[1].Value) * (m.Groups[2].Value == "day" ? 86400
                : m.Groups[2].Value == "hour" ? 3600 : m.Groups[2].Value == "minute" ? 60 : 1);
        return sum;
    }

    public void Handle(string line)
    {
        double ts;
        if (!Stamp(line, out ts)) return;
        if (line.Contains("LOG FILE OPENING"))           // game restarted: the gap before it wasn't played
        {
            S.InGame = false; S.Waiting = true; S.Afk = false;
        }
        Advance(ts);
        Character c = Current();
        Match m;
        if ((m = Area.Match(line)).Success)
        {
            string area = m.Groups[2].Value;
            if (S.Waiting) { Enter(int.Parse(m.Groups[1].Value), area); c = Current(); }
            if (c == null) return;
            c.Area = area;
            if (area.EndsWith("_town", StringComparison.OrdinalIgnoreCase)) c.Town = area;
            if (area.Length > 3 && area[0] == 'G' && char.IsDigit(area[1]) && area[2] == '_')
            {
                c.Act = "Act " + area[1];
                S.SeenFar = Math.Max(S.SeenFar, area[1] - '0');
            }
            else if (area.StartsWith("Map"))
            {
                // tier 1 is area level 65; anything outside the known range is only shown as "Maps"
                int tier = int.Parse(m.Groups[1].Value) - 64;
                c.Act = "Maps";
                S.SeenEndgame = true;
                if (tier >= 1 && tier <= 20) S.SeenTier = Math.Max(S.SeenTier, Math.Min(tier, 16));
            }
            c.Reach(S.SeenFar, S.SeenEndgame, S.SeenTier);
            return;
        }
        if (line.IndexOf("[INFO Client", StringComparison.Ordinal) < 0) return;
        if (Login.IsMatch(line)) { S.InGame = false; S.Waiting = true; S.Afk = false; }
        else if ((m = Zone.Match(line)).Success)
        {
            string zone = m.Groups[1].Value;
            if (c != null && zone[0] != '(' && !Regex.IsMatch(zone, @"^(Act|Akt) \d+$")) c.Zone = zone;
        }
        else if ((m = Level.Match(line)).Success)
        {
            if (!Identify(m.Groups[1].Value, 2)) return;
            c = Current();
            c.Cls = m.Groups[2].Value;
            int reached = int.Parse(m.Groups[3].Success ? m.Groups[3].Value : m.Groups[4].Value);
            // only while the game is running and at this moment, never when old lines are read
            if (reached == 100 && c.Level == 99 && c.Mode == "hc" && !c.Fallen && Running && Math.Abs(Now() - ts) < 60) Hundred++;
            c.Level = reached;
        }
        else if ((m = Death.Match(line)).Success)
        {
            if (!Identify(m.Groups[1].Value, 2)) return;
            c = Current();
            c.Deaths++;
            if (!c.Fallen)
            {
                c.Fallen = true;
                c.FallenLevel = c.Level; c.FallenSecs = c.Secs; c.FallenAct = c.Progress(); c.FallenZone = c.Zone;
            }
        }
        else if ((m = Joined.Match(line)).Success)
        {
            string name = m.Groups[1].Value;
            if (!S.Others.Contains(name)) S.Others.Add(name);
            if (name == S.Active)                        // mistaken for the player before
            {
                S.Chars.Remove(name);
                S.Chars[New] = c;
                S.Active = New; S.Sure = 0;
                S.Before = new Character();
            }
        }
        else if ((m = Died.Match(line)).Success)
        {
            if (c != null) c.Deaths = int.Parse(m.Groups[1].Value);
        }
        else if ((m = Played.Match(line)).Success)       // /played also reveals the character
        {
            if (c == null) return;
            double played = Seconds(m.Groups[1].Value);
            if (S.Sure == 0)
            {
                double session = c.Played - S.Before.Played;
                Func<string, double> off = n =>
                    Math.Abs((n == S.Active ? S.Before.Played : S.Chars[n].Played) + session - played);
                string closest = S.Chars.Keys.OrderBy(off).First();
                if (off(closest) <= Math.Max(300, played * 0.02)) { if (closest != New) Identify(closest, 1); }
                else if (S.Active != New) return;        // can't tell whose time this is
                else if (played > c.Played) c.Secs += played - c.Played;   // started before the log did
            }
            Current().Played = played;
        }
        else if (AfkOn.IsMatch(line)) S.Afk = true;
        else if (AfkOff.IsMatch(line)) S.Afk = false;
    }

    public static string ActText(string act, string lang)
    {
        Dictionary<string, string> t = Texte.Alle[lang];
        return act == "Maps" ? t["maps"] : act.StartsWith("T") ? "Map " + act : act.Replace("Act", t["akt"]);
    }

    // What the page shows. Softcore and hardcore only differ here, so switching is instant.
    public Dictionary<string, object> View()
    {
        bool hc = S.Hardcore;
        Func<Character, int> level = c => c.Dead(hc) ? c.FallenLevel : c.Level;
        Func<Character, double> secs = c => c.Dead(hc) ? c.FallenSecs : c.Secs;
        Func<Character, string> act = c => ActText(c.Dead(hc) ? c.FallenAct : c.Progress(), S.Lang);
        Character cur = Current() ?? new Character();
        bool dead = cur.Dead(hc);
        // The record is the best other character that hasn't been beaten yet.
        string best = S.Chars.Keys.Where(n => n != S.Active && n != New && !S.Chars[n].Hidden && S.Chars[n].In(hc) && level(S.Chars[n]) >= level(cur))
            .OrderByDescending(n => level(S.Chars[n])).FirstOrDefault();
        Dictionary<string, object> record = null;
        if (best != null)
        {
            Character b = S.Chars[best];
            record = new Dictionary<string, object> { {"name", best}, {"level", level(b)}, {"act", act(b)},
                {"secs", secs(b)}, {"killer", b.Dead(hc) ? b.FallenZone : ""} };
        }
        return new Dictionary<string, object> {
            {"lang", S.Lang}, {"look", S.Look}, {"test", Test}, {"edit", Edit}, {"hundred", Hundred}, {"ssf", cur.Ssf}, {"fresh", S.Active == New},
            {"name", S.Active == "" ? "-" : S.Active == New ? Texte.Alle[S.Lang]["neu"] : S.Active}, {"cls", cur.Cls}, {"level", level(cur)}, {"act", act(cur)},
            {"secs", secs(cur)}, {"dead", dead}, {"paused", !dead && !(Running && S.InGame && !S.Afk)},
            {"deaths", hc ? S.Chars.Values.Count(c => c.Dead(true) && !c.Hidden) : cur.Deaths}, {"best", record} };
    }
}

// Calculates all characters again from the whole log, next to the running tracker.
// Nothing is changed until Apply. Only characters that start at level 1 in the log are replaced.
public class Recalc
{
    public class Row { public string Name; public Character Old, New; public bool Changed; }

    public readonly string Path;
    public List<Row> Rows = new List<Row>();
    Tracker fresh;
    LogReader reader;

    public Recalc(string path) { Path = path; }

    // known: characters whose beginning is missing in the log. They only help to tell sessions apart.
    void Run(Dictionary<string, Character> known)
    {
        fresh = new Tracker();
        foreach (KeyValuePair<string, Character> p in known)
        {
            Character c = p.Value.Copy();
            c.Last = 0; c.Whole = false; c.Mode = "sc"; c.Hidden = false;
            fresh.S.Chars[p.Key] = c;
        }
        reader = new LogReader(Path);
        foreach (string line in reader.Lines()) fresh.Handle(line);
    }

    public void Read(Dictionary<string, Character> chars)
    {
        Run(new Dictionary<string, Character>());
        Dictionary<string, Character> part = chars.Where(p => p.Key != Tracker.New && !Whole(p.Key)).ToDictionary(p => p.Key, p => p.Value);
        if (part.Count > 0) Run(part);
    }

    bool Whole(string name)
    {
        Character c;
        return fresh.S.Chars.TryGetValue(name, out c) && c.Whole;
    }

    // Brings the new result up to the same moment as the running tracker
    void Sync(Tracker t)
    {
        foreach (string line in reader.Lines()) fresh.Handle(line);
        if (t.Running) fresh.Advance(t.S.Ts);
    }

    static bool Same(Character a, Character b)
    {
        return Math.Abs(a.Secs - b.Secs) < 1 && a.Level == b.Level && a.Deaths == b.Deaths && a.Progress() == b.Progress()
            && (a.Mode != "hc" || a.Fallen == b.Fallen && (!a.Fallen || a.FallenLevel == b.FallenLevel && Math.Abs(a.FallenSecs - b.FallenSecs) < 1));
    }

    public void Compare(Tracker t)
    {
        Sync(t);
        List<Row> rows = new List<Row>();
        foreach (string name in t.S.Chars.Keys.Union(fresh.S.Chars.Keys).Where(n => n != Tracker.New))
        {
            Character old;
            t.S.Chars.TryGetValue(name, out old);
            Row r = new Row { Name = name, Old = old == null ? null : old.Copy(), New = Whole(name) ? fresh.S.Chars[name].Copy() : null };
            if (old == null && r.New == null) continue;
            r.Changed = r.New != null && (old == null || !Same(old, r.New));
            rows.Add(r);
        }
        Rows = rows.OrderByDescending(r => r.Changed).ThenByDescending(r => (r.Old ?? r.New).Last).ToList();
    }

    public void Apply(Tracker t)
    {
        Sync(t);
        State s = t.S, f = fresh.S;
        foreach (KeyValuePair<string, Character> p in f.Chars.Where(p => p.Value.Whole).ToList())
        {
            Character c = p.Value.Copy(), old;
            if (s.Chars.TryGetValue(p.Key, out old))     // keep everything that was set by hand
            {
                c.Mode = old.Mode; c.Ssf = old.Ssf; c.Hidden = old.Hidden;
                if (c.Fallen && old.FallenZone != "") c.FallenZone = old.FallenZone;
            }
            else c.Mode = s.Hardcore ? "hc" : "sc";
            s.Chars[p.Key] = c;
        }
        Character now, start, shown;
        if (f.Active != "" && f.Chars.TryGetValue(f.Active, out now) && s.Chars.TryGetValue(f.Active, out shown))
        {
            start = shown.Copy();                        // so that a wrong guess can still be moved later
            start.Secs -= now.Secs - f.Before.Secs;
            start.Played -= now.Played - f.Before.Played;
            s.Active = f.Active; s.Before = start; s.Sure = f.Sure;
            s.InGame = f.InGame; s.Afk = f.Afk; s.Waiting = f.Waiting;
        }
        s.Others = s.Others.Union(f.Others).ToList();
    }
}

// Reads new lines while the game keeps writing, in blocks so that huge logs work too.
public class LogReader
{
    readonly string path;
    long pos;
    byte[] rest = new byte[0];

    public LogReader(string path) { this.path = path; }

    public IEnumerable<string> Lines()
    {
        while (true)
        {
            byte[] data;
            using (FileStream f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                if (f.Length < pos) { pos = 0; rest = new byte[0]; }   // log was cleared
                if (f.Length == pos) yield break;
                byte[] block = new byte[Math.Min(8 << 20, f.Length - pos)];
                f.Seek(pos, SeekOrigin.Begin);
                int n = f.Read(block, 0, block.Length);
                pos += n;
                data = new byte[rest.Length + n];
                Buffer.BlockCopy(rest, 0, data, 0, rest.Length);
                Buffer.BlockCopy(block, 0, data, rest.Length, n);
            }
            int start = 0;
            for (int i; (i = Array.IndexOf(data, (byte)'\n', start)) >= 0; start = i + 1)
                yield return Encoding.UTF8.GetString(data, start, i - start).TrimEnd('\r');
            rest = new byte[data.Length - start];
            Buffer.BlockCopy(data, start, rest, 0, rest.Length);
        }
    }
}

public static class Finder
{
    const string Sub = @"logs\Client.txt";

    public static string FromFolder(string folder)
    {
        try
        {
            if (string.IsNullOrEmpty(folder)) return null;
            string file = Path.Combine(folder, Sub);
            return File.Exists(file) ? file : null;
        }
        catch (ArgumentException) { return null; }
    }

    static IEnumerable<string> Folders()
    {
        foreach (Process p in Program.Games())
        {
            string exe = null;
            try { exe = p.MainModule.FileName; } catch (Exception) { }
            if (exe != null) yield return Path.GetDirectoryName(exe);
        }
        string steam = Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) as string;
        if (steam != null)
        {
            const string game = @"steamapps\common\Path of Exile 2";
            yield return Path.Combine(steam, game);
            string vdf = Path.Combine(steam, @"steamapps\libraryfolders.vdf");
            if (File.Exists(vdf))
                foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                    yield return Path.Combine(m.Groups[1].Value.Replace(@"\\", @"\"), game);
        }
        yield return Registry.GetValue(@"HKEY_CURRENT_USER\Software\GrindingGearGames\Path of Exile 2", "InstallLocation", null) as string;
        yield return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), @"Grinding Gear Games\Path of Exile 2");
        string epic = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Epic\EpicGamesLauncher\Data\Manifests");
        if (Directory.Exists(epic))
            foreach (string item in Directory.GetFiles(epic, "*.item"))
            {
                Match m = Regex.Match(File.ReadAllText(item), "\"InstallLocation\"\\s*:\\s*\"([^\"]+)\"");
                if (m.Success && m.Groups[1].Value.Contains("Exile")) yield return m.Groups[1].Value.Replace(@"\\", @"\");
            }
    }

    public static string Find()
    {
        return Folders().Select(FromFolder).Where(f => f != null)
            .OrderByDescending(f => File.GetLastWriteTimeUtc(f)).FirstOrDefault();
    }
}
