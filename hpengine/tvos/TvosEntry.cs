// NOT ORIGINAL (Apple TV): the app's start. The three games are folders inside the app bundle (games/<name>, put there by
// tools/tvos/Pridat-hry.ps1 from the player's own installs); this file finds them, asks which one to play and starts the
// engine with the arguments the desktop launcher would give it. tvOS lets an app write only to its Caches directory, so
// settings, saves and logs live there; the bundle is read-only. The menu is the system's own dialog
// (SDL_ShowMessageBox -> UIAlertController): the Siri Remote and a gamepad both move in it.
#if TVOS
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Foundation;

namespace HPEngine
{
    static unsafe partial class Program
    {
        static string[] tvosArgs;

        static int RunTvos(string[] args)
        {
            string framework = Path.Combine(NSBundle.MainBundle.BundlePath, "Frameworks", "SDL3.framework", "SDL3");
            nint sdl = NativeLibrary.Load(framework);
            NativeLibrary.SetDllImportResolver(typeof(SDL.SDL3).Assembly, (name, _, _) => name == "SDL3" ? sdl : 0);
            tvosArgs = args.Length > 0 ? args : NSProcessInfo.ProcessInfo.Arguments.Skip(1).ToArray();
            // The Siri Remote is not a gamepad: it would take the place of the real one (one pad is read).
            SDL.SDL3.SDL_SetHint("SDL_TV_REMOTE_AS_JOYSTICK", "0");
            SDL.SDL3.SDL_SetHint("SDL_TOUCH_MOUSE_EVENTS", "0");
            // SDL owns UIApplicationMain and calls the engine on UIKit's main thread.
            var runApp = (delegate* unmanaged[Cdecl]<int, byte**, delegate* unmanaged[Cdecl]<int, byte**, int>, void*, int>)
                NativeLibrary.GetExport(sdl, "SDL_RunApp");
            return runApp(0, null, &TvosMain, null);
        }

        [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvCdecl) })]
        static int TvosMain(int argc, byte** argv)
        {
            int code = 1;
            try
            {
                if (tvosArgs.Contains("--root") || tvosArgs.Contains("--selftest-gpu")) code = Run(tvosArgs);
                else
                {
                    string data = NSFileManager.DefaultManager.GetUrls(NSSearchPathDirectory.CachesDirectory, NSSearchPathDomain.User)[0].Path;
                    var menu = new Tvos.StartMenu(Path.Combine(NSBundle.MainBundle.BundlePath, "games"), Path.Combine(data, "HPEngine"), Tvos.Dialog.Ask);
                    code = menu.Choose() is { } run ? Run([.. run, .. tvosArgs]) : 0;
                }
            }
            catch (Exception error)
            {
                // Managed exceptions cannot cross the native SDL_main callback.
                Console.Error.WriteLine(error);
                FatalBox($"{error.GetType().Name}: {error.Message}");
            }
            // SDL keeps a UIKit app running after main returns (a black screen): the game is over, so the app is.
            Environment.Exit(code);
            return code;
        }
    }
}
#endif
