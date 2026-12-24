using HP1.Core;
using HP1.UEScript;
using HP1.UEScript.Render;
using HPEngine.Hp3;
using HPEngine.Packaging;
using HPEngine.Tvos;

int bad = 0;
void Eq<T>(string what, T want, T got)
{
    bool ok = EqualityComparer<T>.Default.Equals(want, got);
    if (!ok) { bad++; Console.WriteLine($"FAIL {what}: want {want}, got {got}"); } else Console.WriteLine($"ok   {what}");
}
string tmp = Directory.CreateTempSubdirectory("tvostests_").FullName;
void Put(string path, string text = "x") { Directory.CreateDirectory(Path.GetDirectoryName(path)); File.WriteAllText(path, text); }

// ---- the start menu ----
string games = Path.Combine(tmp, "bundle1", "games"), data = Path.Combine(tmp, "Caches", "HPEngine");
Put(Path.Combine(games, "HP1", "System", "Default.ini"), "[Engine.Engine]\nLanguage=int\n");
Put(Path.Combine(games, "HP1", "System", "HPBase.u"));
Put(Path.Combine(games, "HP1", "System", "7", "Default.ini"), "[Engine.Engine]\nLanguage=cze\n");
Put(Path.Combine(games, "HP1", "System", "7", "HPMenu.cze"), "cz");
Put(Path.Combine(games, "HP1", "Maps", "Startup.unr"));
Put(Path.Combine(games, "HP1", "Save", "DefaultGameSnap.bmp"), "bundle");
Put(Path.Combine(games, "HP1", "HPEngineData", "Default.ini"), "pc settings");
Put(Path.Combine(games, "HP3", "system", "hppoa.exe"));
Put(Path.Combine(games, "HP3", "system", "Default.ini"), "[Engine.Engine]\nLanguage=int\n");
Put(Path.Combine(games, "HP3", "maps", "Entry.unr"));
Directory.CreateDirectory(Path.Combine(games, "junk"));

var answers = new Queue<string>();
var asked = new List<string>();
int Ask(string title, string message, IReadOnlyList<string> buttons)
{
    asked.Add(title + "|" + message + "|" + string.Join(",", buttons));
    string a = answers.Dequeue();
    for (int i = 0; i < buttons.Count; i++) if (buttons[i].StartsWith(a, StringComparison.Ordinal)) return i;
    throw new Exception($"no button \"{a}\" in: {string.Join(", ", buttons)}");
}
StartMenu Menu(string g) => new(g, data, Ask);

Eq("two games found, the junk folder is not one", "HP1,HP3", string.Join(",", Menu(games).Games().Select(g => g.Game)));

answers.Enqueue("Kámen"); answers.Enqueue("Zpět"); answers.Enqueue("Zavřít");
Eq("HP1 -> language -> back -> close", null, Menu(games).Choose());

answers.Enqueue("Kámen"); answers.Enqueue("Čeština");
var run = Menu(games).Choose();
string hp1 = Path.Combine(data, "HP1");
Eq("HP1 arguments", $"--root {hp1}", string.Join(" ", run));
Eq("HP1 root is an install", null, InstallRoot.Missing(hp1));
Eq("HP1 language kept", "cze", GameLanguage.Selected(hp1));
Eq("HP1 slot picture copied", "bundle", File.ReadAllText(Path.Combine(hp1, "Save", "DefaultGameSnap.bmp")));
Eq("the PC's settings are not taken", false, File.ReadAllText(Path.Combine(hp1, "HPEngineData", "Default.ini")).Contains("pc settings"));
var overlay = ModOverlay.Prepare(hp1, InstallRoot.DataDir(hp1));
Eq("the language's working copy holds the linked maps", true, File.Exists(Path.Combine(overlay.GameRoot, "Maps", "Startup.unr")));
Eq("... and the Czech texts", "cz", File.ReadAllText(Path.Combine(overlay.GameRoot, "System", "HPMenu.cze")));

// A new install of the app: the bundle has another path, the old links are dead, the saves stay.
File.WriteAllText(Path.Combine(hp1, "Save", "save0.hp1sav"), "mine");
File.WriteAllText(Path.Combine(hp1, "Save", "DefaultGameSnap.bmp"), "mine");
Directory.Move(Path.Combine(tmp, "bundle1"), Path.Combine(tmp, "bundle2"));
games = Path.Combine(tmp, "bundle2", "games");
answers.Enqueue("Kámen");
run = Menu(games).Choose();
Eq("after a reinstall no language question", 0, answers.Count);
Eq("after a reinstall the maps are found again", true, File.Exists(Path.Combine(hp1, "Maps", "Startup.unr")));
Eq("after a reinstall the save stays", "mine", File.ReadAllText(Path.Combine(hp1, "Save", "save0.hp1sav")));
Eq("a file already in Save/ is not overwritten", "mine", File.ReadAllText(Path.Combine(hp1, "Save", "DefaultGameSnap.bmp")));

answers.Enqueue("Vězeň");
run = Menu(games).Choose();
Eq("HP3 arguments", $"--root {Path.Combine(games, "HP3")} --hp3-data {Path.Combine(data, "HP3Data")}", string.Join(" ", run));
Eq("HP3 starts fullscreen", true, File.ReadAllText(Path.Combine(data, "HP3Data", "HPEngineData", "Default.ini")).Contains("[WinDrv.WindowsClient]\nStartupFullscreen=True"));

// HP2's front end
string saves = Path.Combine(data, "HP2Data", "Save");
void Save(int n) => Put(Path.Combine(saves, "Slot" + n, "save0.hp1sav"));
answers.Enqueue("Nová");
Eq("HP2 first new game: slot 1", "PrivetDr.unr  -SAVESLOT=1", Menu(games).Hp2CommandLine(saves));
Save(1); Save(3);
answers.Enqueue("Pokračovat: pozice 3");
Eq("HP2 load slot 3", " -LOADGAME=0  -SAVESLOT=3", Menu(games).Hp2CommandLine(saves));
answers.Enqueue("Nová");
Eq("HP2 new game takes the first free slot", "PrivetDr.unr  -SAVESLOT=2", Menu(games).Hp2CommandLine(saves));
Eq("... and leaves the used ones", true, File.Exists(Path.Combine(saves, "Slot1", "save0.hp1sav")));
for (int n = 1; n <= 6; n++) Save(n);
answers.Enqueue("Nová"); answers.Enqueue("Zpět"); answers.Enqueue("Zpět");
Eq("HP2 all slots used: back deletes nothing", null, Menu(games).Hp2CommandLine(saves));
Eq("... six saves", 6, Directory.GetFiles(saves, "save0.hp1sav", SearchOption.AllDirectories).Length);
answers.Enqueue("Nová"); answers.Enqueue("Přepsat pozici 4");
Eq("HP2 overwrite slot 4", "PrivetDr.unr  -SAVESLOT=4", Menu(games).Hp2CommandLine(saves));
Eq("... only slot 4 is cleared", 5, Directory.GetFiles(saves, "save0.hp1sav", SearchOption.AllDirectories).Length);

// The log on the screen
Put(Path.Combine(data, "HP3Data", "HPEngineData", "logs", "run_1.log"), "a\n[HP3] STOP: boom\n" + string.Concat(Enumerable.Range(0, 30).Select(i => $"line {i}\n")));
answers.Enqueue("Záznam"); answers.Enqueue("Zpět"); answers.Enqueue("Zavřít");
Menu(games).Choose();
Eq("the log shows the failure and the last line", true, asked.Any(a => a.Contains("STOP: boom") && a.Contains("line 29") && !a.Contains("line 5\n")));

answers.Enqueue("Zavřít");
Eq("no games: a message, then nothing", null, Menu(Path.Combine(tmp, "nothing")).Choose());
Directory.Delete(tmp, true);

// ---- the DXT decoder ----
string Px(UE2TextureImage i, int mip, int n) => Convert.ToHexString(i.Mips[mip], n * 4, 4);
UE2TextureImage Img(int f, int w, int h, params byte[][] mips) => new() { D3DFormat = f, Width = w, Height = h, Mips = mips };
// red 0xF800 > blue 0x001F: four colours; indices 0,1,2,3 in the first row
var d1 = DxtDecode.ToBgra(Img(UE2TextureData.D3DFMT_DXT1, 4, 4, [0x00, 0xF8, 0x1F, 0x00, 0b11100100, 0, 0, 0]));
Eq("DXT1 four colours", "0000FFFF FF0000FF 5500AAFF AA0055FF", string.Join(" ", Enumerable.Range(0, 4).Select(i => Px(d1, 0, i))));
// blue, red: three colours and transparent black
var d3c = DxtDecode.ToBgra(Img(UE2TextureData.D3DFMT_DXT1, 4, 4, [0x1F, 0x00, 0x00, 0xF8, 0b11100100, 0, 0, 0]));
Eq("DXT1 three colours + transparent", "FF0000FF 0000FFFF 7F007FFF 00000000", string.Join(" ", Enumerable.Range(0, 4).Select(i => Px(d3c, 0, i))));
var dx3 = DxtDecode.ToBgra(Img(UE2TextureData.D3DFMT_DXT3, 4, 4, [0xF0, 0x08, 0, 0, 0, 0, 0, 0, 0xFF, 0xFF, 0xFF, 0xFF, 0, 0, 0, 0]));
Eq("DXT3 alpha", "FFFFFF00 FFFFFFFF FFFFFF88 FFFFFF00", string.Join(" ", Enumerable.Range(0, 4).Select(i => Px(dx3, 0, i))));
// alpha 255, 0 (eight steps); texels 0..3 take codes 0, 1, 2, 7 = 255, 0, 218, 36
ulong codes = 0ul | 1ul << 3 | 2ul << 6 | 7ul << 9;
var a5 = new byte[16]; a5[0] = 255; a5[1] = 0; for (int i = 0; i < 6; i++) a5[2 + i] = (byte)(codes >> 8 * i); a5[8] = a5[9] = a5[10] = a5[11] = 0xFF;
var dx5 = DxtDecode.ToBgra(Img(UE2TextureData.D3DFMT_DXT5, 4, 4, a5));
Eq("DXT5 alpha", "FFFFFFFF FFFFFF00 FFFFFFDA FFFFFF24", string.Join(" ", Enumerable.Range(0, 4).Select(i => Px(dx5, 0, i))));
byte[] Block() => [0x00, 0xF8, 0x1F, 0x00, 0, 0, 0, 0];
var chain = DxtDecode.ToBgra(Img(UE2TextureData.D3DFMT_DXT1, 8, 4, [.. Block(), .. Block()], Block(), Block(), Block()));
Eq("mip sizes 8x4, 4x2, 2x1, 1x1", "128,32,8,4", string.Join(",", chain.Mips.Select(m => m.Length)));
var cube = new UE2TextureImage { D3DFormat = UE2TextureData.D3DFMT_DXT1, Width = 4, Height = 4, Faces = 6, Mips = Enumerable.Range(0, 12).Select(_ => Block()).ToArray() };
Eq("cube faces with two mips", "64,16,64,16,64,16,64,16,64,16,64,16", string.Join(",", DxtDecode.ToBgra(cube).Mips.Select(m => m.Length)));
var plain = Img(UE2TextureData.D3DFMT_A8R8G8B8, 1, 1, new byte[4]);
Eq("an uncompressed image is returned as it is", true, ReferenceEquals(plain, DxtDecode.ToBgra(plain)));

Console.WriteLine(bad == 0 ? "TVOS TESTS PASS" : $"TVOS TESTS FAIL ({bad})");
return bad == 0 ? 0 : 1;
