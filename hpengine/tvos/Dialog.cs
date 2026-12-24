// NOT ORIGINAL (Apple TV): the start menu's questions as SDL's native dialog (UIAlertController on tvOS).
using System.Runtime.InteropServices;
using SDL;

namespace HPEngine.Tvos
{
    static unsafe class Dialog
    {
        public static int Ask(string title, string message, IReadOnlyList<string> buttons)
        {
            var text = new List<nint>();
            byte* Utf8(string s) { nint p = Marshal.StringToCoTaskMemUTF8(s); text.Add(p); return (byte*)p; }
            try
            {
                var b = stackalloc SDL_MessageBoxButtonData[buttons.Count];
                for (int i = 0; i < buttons.Count; i++)
                    b[i] = new SDL_MessageBoxButtonData
                    {
                        buttonID = i,
                        text = Utf8(buttons[i]),
                        flags = i == 0 ? SDL_MessageBoxButtonFlags.SDL_MESSAGEBOX_BUTTON_RETURNKEY_DEFAULT
                            : i == buttons.Count - 1 ? SDL_MessageBoxButtonFlags.SDL_MESSAGEBOX_BUTTON_ESCAPEKEY_DEFAULT : 0,
                    };
                var box = new SDL_MessageBoxData { title = Utf8(title), message = Utf8(message), numbuttons = buttons.Count, buttons = b };
                int chosen = -1;
                if (!SDL3.SDL_ShowMessageBox(&box, &chosen)) throw new InvalidOperationException("the menu could not be shown: " + SDL3.SDL_GetError());
                return chosen;
            }
            finally { foreach (nint p in text) Marshal.FreeCoTaskMem(p); }
        }
    }
}
