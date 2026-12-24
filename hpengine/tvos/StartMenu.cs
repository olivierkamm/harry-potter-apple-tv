// NOT ORIGINAL (Apple TV): which game to play, and the engine's arguments for it (TvosEntry.cs). No Apple API here, so it is
// compiled and tested on any system (hpengine/tests/TvosTests). Texts are Czech: this build's player reads Czech.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using HP1.UEScript;
using HPEngine.Packaging;

namespace HPEngine.Tvos
{
    // title, message, buttons -> the chosen button's index; the last button is the way back (Menu / B).
    public delegate int Ask(string title, string message, IReadOnlyList<string> buttons);

    public sealed class StartMenu
    {
        const string Title = "Harry Potter";
        const int Hp2Slots = 6;                      // HP2's front end has six (launcher Hp2FrontEnd.Slots)
        const string Hp2Save = "save0.hp1sav";       // the port's save file in a slot (launcher Hp2FrontEnd.PortSave)

        readonly string _games, _data;
        readonly Ask _ask;
        public StartMenu(string games, string data, Ask ask) { _games = games; _data = data; _ask = ask; }

        public static string Name(UEEdition.Game g) => g switch
        {
            UEEdition.Game.HP1 => "Kámen mudrců",
            UEEdition.Game.HP2 => "Tajemná komnata",
            _ => "Vězeň z Azkabanu",
        };

        // The installs in the bundle, one per game; the game is read from the files, not from the folder's name.
        public List<(UEEdition.Game Game, string Root)> Games()
        {
            var found = new List<(UEEdition.Game Game, string Root)>();
            if (!Directory.Exists(_games)) return found;
            foreach (string dir in Directory.GetDirectories(_games).Order(StringComparer.Ordinal))
            {
                if (InstallRoot.Missing(dir) is not null) continue;
                var game = InstallRoot.IsHp3(dir) ? UEEdition.Game.HP3 : UEEdition.Of(dir).Game;
                if (!found.Any(f => f.Game == game)) found.Add((game, dir));
            }
            return found.OrderBy(f => f.Game).ToList();
        }

        // The arguments of the run the player chose; null: none (closed, or nothing to play).
        public List<string> Choose()
        {
            var games = Games();
            if (games.Count == 0)
            {
                _ask(Title, "V aplikaci nejsou žádné hry. Přidej je do ní na počítači skriptem Pridat-hry.ps1 a nainstaluj ji znovu.", new[] { "Zavřít" });
                return null;
            }
            while (true)
            {
                bool log = LastLog() is not null;
                var buttons = games.Select(g => Name(g.Game)).ToList();
                if (log) buttons.Add("Záznam posledního běhu");
                buttons.Add("Zavřít");
                int n = _ask(Title, "Co si zahrajeme?", buttons);
                if (n >= 0 && n < games.Count)
                {
                    if (Start(games[n].Game, games[n].Root) is { } args) return args;
                }
                else if (log && n == games.Count) _ask("Záznam posledního běhu", LogTail(LastLog()), new[] { "Zpět" });
                else return null;
            }
        }

        List<string> Start(UEEdition.Game game, string root)
        {
            switch (game)
            {
                case UEEdition.Game.HP1:
                    string hp1 = Hp1Root(root);
                    return Language(hp1, null, game) ? new() { "--root", hp1 } : null;
                case UEEdition.Game.HP2:
                    string saves = Path.Combine(_data, "HP2Data", "Save");
                    Directory.CreateDirectory(saves);
                    if (!Language(root, InstallRoot.Hp2DataDir(saves), game)) return null;
                    return Hp2CommandLine(saves) is { } cmd ? new() { "--root", root, "--hp2-savedir", saves, "--hp2-cmdline", cmd } : null;
                default:
                    string hp3 = Path.Combine(_data, "HP3Data");
                    Directory.CreateDirectory(hp3);
                    string settings = InstallRoot.DataDir(hp3);
                    if (!Language(root, settings, game)) return null;
                    Set(Path.Combine(settings, "Default.ini"), "WinDrv.WindowsClient", "StartupFullscreen", "True");   // a TV has no windows
                    return new() { "--root", root, "--hp3-data", hp3 };
            }
        }

        // HP1 keeps its saves and settings in its own folder, and the bundle is read-only: a folder in Caches with links to the
        // bundle's folders and real Save/ and HPEngineData/. Links are made again at every start: the bundle's path changes
        // with each install. Save/ also holds the installer's slot pictures; what is already there is never overwritten.
        public string Hp1Root(string install)
        {
            string root = Path.Combine(_data, "HP1");
            Directory.CreateDirectory(root);
            foreach (string e in Directory.GetFileSystemEntries(root))
                if (new FileInfo(e).LinkTarget is not null) File.Delete(e);
            string saves = Path.Combine(root, "Save");
            Directory.CreateDirectory(saves);
            foreach (string e in Directory.GetFileSystemEntries(install))
            {
                string name = Path.GetFileName(e);
                if (name.Equals(InstallRoot.DataDirName, StringComparison.OrdinalIgnoreCase)) continue;
                if (name.Equals("Save", StringComparison.OrdinalIgnoreCase))
                {
                    foreach (string f in Directory.GetFiles(e))
                    {
                        string to = Path.Combine(saves, Path.GetFileName(f));
                        if (File.Exists(to)) continue;
                        File.Copy(f, to);
                        InstallRoot.MakeWritable(to);
                    }
                    continue;
                }
                string link = Path.Combine(root, name);
                if (Directory.Exists(e)) Directory.CreateSymbolicLink(link, e); else File.CreateSymbolicLink(link, e);
            }
            return root;
        }

        // An install with more than one language asks once and remembers (GameLanguage, as the desktop launcher's Language row).
        bool Language(string root, string dataDir, UEEdition.Game game)
        {
            var languages = GameLanguage.Available(root);
            string chosen = GameLanguage.Selected(root, dataDir);
            if (languages.Count < 2 || languages.Any(l => l.Code == chosen)) return true;
            var buttons = languages.Select(l => Czech(l.Code) ?? l.Label).ToList();
            buttons.Add("Zpět");
            int n = _ask(Name(game), "V jakém jazyce?", buttons);
            if (n < 0 || n >= languages.Count) return false;
            GameLanguage.Save(root, languages[n].Code, dataDir);
            return true;
        }
        static string Czech(string code) => code switch
        {
            "cze" => "Čeština",
            "int" or "eng" or "usa" => "Angličtina",
            "pol" => "Polština",
            "deu" or "ger" => "Němčina",
            "hun" => "Maďarština",
            _ => null,
        };

        // HP2 starts from a front end outside the engine: a new game or a load, in one of six slots. The command lines are HP2
        // Game.exe's (launcher Hp2FrontEnd.CommandLine). Null: back.
        public string Hp2CommandLine(string saves)
        {
            string Slot(int n) => Path.Combine(saves, "Slot" + n);
            bool Used(int n) => new FileInfo(Path.Combine(Slot(n), Hp2Save)) is { Exists: true, Length: > 0 };
            string When(int n) => File.GetLastWriteTime(Path.Combine(Slot(n), Hp2Save)).ToString("d. M. yyyy H:mm", System.Globalization.CultureInfo.InvariantCulture);
            for (int n = 1; n <= Hp2Slots; n++) Directory.CreateDirectory(Slot(n));
            string name = Name(UEEdition.Game.HP2);
            while (true)
            {
                var used = Enumerable.Range(1, Hp2Slots).Where(Used).ToList();
                var buttons = used.Select(n => $"Pokračovat: pozice {n} ({When(n)})").ToList();
                buttons.Add("Nová hra");
                buttons.Add("Zpět");
                int c = _ask(name, "", buttons);
                if (c >= 0 && c < used.Count) return " -LOADGAME=0  -SAVESLOT=" + used[c];
                if (c != used.Count) return null;

                int slot = Enumerable.Range(1, Hp2Slots).FirstOrDefault(n => !Used(n));
                if (slot == 0)
                {
                    var all = used.Select(n => $"Přepsat pozici {n} ({When(n)})").Append("Zpět").ToList();
                    int r = _ask(name, "Všech šest pozic je obsazených. Kterou přepsat?", all);
                    if (r < 0 || r >= used.Count) continue;
                    slot = used[r];
                }
                Directory.Delete(Slot(slot), true);
                Directory.CreateDirectory(Slot(slot));
                return "PrivetDr.unr  -SAVESLOT=" + slot;
            }
        }

        static void Set(string ini, string section, string key, string value)
        {
            string text = File.Exists(ini) ? GameLanguage.Load(ini) : "";
            if (GameLanguage.Read(text, section, key) == value) return;
            File.WriteAllText(ini, GameLanguage.Set(text, section, key, value), Encoding.Latin1);
        }

        // A TV has no file browser: the last run's log is read on the screen when something went wrong.
        string LastLog() => !Directory.Exists(_data) ? null : new[] { "HP1", "HP2Data", "HP3Data" }
            .Select(d => Path.Combine(_data, d, InstallRoot.DataDirName, "logs")).Where(Directory.Exists)
            .SelectMany(d => Directory.GetFiles(d, "run_*.log")).OrderByDescending(File.GetLastWriteTimeUtc).FirstOrDefault();

        public static string LogTail(string file)
        {
            static string Cut(string l) => l.Length > 160 ? l[..160] + "…" : l;
            string[] lines;
            using (var r = new StreamReader(new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))) lines = r.ReadToEnd().Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Length > 0).ToArray();
            string[] words = { "STOP", "[Crash]", "Exception", "refused", "ERROR", "not created" };
            var bad = lines.Where(l => words.Any(w => l.Contains(w, StringComparison.Ordinal))).TakeLast(6);
            return Path.GetFileName(file) + "\n\n" + string.Join("\n", bad.Concat(lines.TakeLast(8)).Distinct().Select(Cut));
        }
    }
}
