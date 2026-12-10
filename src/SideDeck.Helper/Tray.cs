using SideDeck;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

/// <summary>
/// L'icona di SideDeck nell'area di notifica di Windows (accanto all'orologio): dice che il programma di supporto
/// è in funzione e se è collegato al servizio, apre editor e dashboard, e permette di chiuderlo.
/// Solo chiamate a Windows: niente WinForms o WPF, che porterebbero un altro runtime.
/// </summary>
static class Tray
{
    private const string ClassName = "SideDeck.Helper.Tray";
    private const uint IconId = 1;
    private const uint Callback = 0x8000 + 1; // WM_APP + 1: il messaggio con cui Windows ci riferisce clic e tasti sull'icona
    private static readonly IntPtr TimerId = 1;
    private const uint RefreshMs = 5000;
    private const uint IdEditor = 1, IdDashboard = 2, IdQuit = 3;

    private const uint WM_NULL = 0x0000, WM_CLOSE = 0x0010, WM_CONTEXTMENU = 0x007B, WM_TIMER = 0x0113, WM_LBUTTONDBLCLK = 0x0203, WM_RBUTTONUP = 0x0205;
    private const uint NIM_ADD = 0, NIM_MODIFY = 1, NIM_DELETE = 2;
    private const uint NIF_MESSAGE = 0x1, NIF_ICON = 0x2, NIF_TIP = 0x4;
    private const uint MF_STRING = 0x0, MF_GRAYED = 0x1, MF_SEPARATOR = 0x800;
    private const uint TPM_LEFTALIGN = 0x0, TPM_RIGHTBUTTON = 0x2, TPM_RIGHTALIGN = 0x8, TPM_NONOTIFY = 0x80, TPM_RETURNCMD = 0x100;
    private const int SM_MENUDROPALIGNMENT = 40;

    /// <summary>L'icona è nell'area di notifica (Windows l'ha accettata).</summary>
    internal static volatile bool Shown;

    /// <summary>Il testo sotto il puntatore che Windows ha accettato per ultimo.</summary>
    internal static volatile string? Tip;

    // Windows chiama la finestra attraverso questo delegato: va tenuto in un campo, o il GC lo raccoglie.
    private static readonly WndProc Proc = OnMessage;

    private static int _started;
    private static volatile bool _closing;
    private static int _port;
    private static Func<bool> _connected = () => false;
    private static IntPtr _window;
    private static IntPtr _icon;
    private static uint _taskbarCreated;
    private static bool _menuOpen;

    /// <summary>
    /// Mostra l'icona di SideDeck nell'area di notifica e ne gestisce il menu, su un thread suo. Ritorna subito.
    /// <paramref name="port"/>: la porta del servizio (8750 quello installato), per gli indirizzi di editor e dashboard.
    /// <paramref name="connected"/>: dice se in questo momento il programma è collegato al servizio; viene chiesto
    /// quando si apre il menu e, ogni pochi secondi, per il testo sotto il puntatore.
    /// </summary>
    public static void Start(int port, Func<bool> connected)
    {
        if (Interlocked.Exchange(ref _started, 1) != 0) return;
        _port = port;
        _connected = connected;

        // Comunque finisca il programma (tranne quando viene terminato a forza), l'icona non resta lì orfana.
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Remove();

        var thread = new Thread(Run) { IsBackground = true, Name = "SideDeck.Tray" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    /// <summary>Il thread dell'icona: crea la finestra che riceve i messaggi e li smista finché il programma vive.</summary>
    private static void Run()
    {
        try
        {
            // Solo per questo thread: menu e icona nitidi anche sugli schermi ingranditi, senza toccare il resto del programma.
            try { SetThreadDpiAwarenessContext(PerMonitorAwareV2); }
            catch (EntryPointNotFoundException) { }

            var instance = GetModuleHandleW(null);
            var cls = new WNDCLASSEXW
            {
                cbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>(),
                lpfnWndProc = Marshal.GetFunctionPointerForDelegate(Proc),
                hInstance = instance,
                lpszClassName = ClassName,
            };
            if (RegisterClassExW(ref cls) == 0) return;

            // Esplora risorse lo manda a tutte le finestre quando riparte: l'area di notifica è nuova e vuota.
            _taskbarCreated = RegisterWindowMessageW("TaskbarCreated");
            _icon = OwnIcon();

            // Una finestra normale, mai mostrata: a quelle di soli messaggi (HWND_MESSAGE) «TaskbarCreated» non arriva.
            _window = CreateWindowExW(0, ClassName, "SideDeck", 0, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, instance, IntPtr.Zero);
            if (_window == IntPtr.Zero) return;

            Show();
            // Lo stesso timer aggiorna il testo sotto il puntatore e riprova a mettere l'icona se non c'è ancora.
            SetTimer(_window, TimerId, RefreshMs, IntPtr.Zero);

            while (GetMessageW(out var message, IntPtr.Zero, 0, 0) > 0)
            {
                TranslateMessage(ref message);
                DispatchMessageW(ref message);
            }
        }
        catch
        {
            // Senza icona il programma di supporto fa comunque il suo lavoro: da qui non deve uscire niente.
        }
    }

    private static IntPtr OnMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam)
    {
        try
        {
            if (message == Callback)
            {
                switch ((uint)(lParam.ToInt64() & 0xFFFF))
                {
                    case WM_LBUTTONDBLCLK: Open(EditorUrl); break;
                    case WM_RBUTTONUP or WM_CONTEXTMENU: Menu(); break;
                }
                return IntPtr.Zero;
            }
            if (message == WM_TIMER && wParam == TimerId)
            {
                Refresh();
                return IntPtr.Zero;
            }
            if (_taskbarCreated != 0 && message == _taskbarCreated)
            {
                Shown = false;
                Show();
                return IntPtr.Zero;
            }
            if (message == WM_CLOSE)
            {
                // Qualcuno chiede con garbo al programma di chiudersi (per esempio «taskkill» senza /F): come «Esci».
                Quit();
                return IntPtr.Zero;
            }
        }
        catch
        {
            // Un'eccezione che esce da qui attraverserebbe Windows e farebbe cadere il programma.
        }
        return DefWindowProcW(window, message, wParam, lParam);
    }

    private static string EditorUrl => $"http://localhost:{_port}/editor";
    private static string DashboardUrl => $"http://localhost:{_port}/";

    private static string TipFor(bool connected) => connected ? "SideDeck" : Texts.T("helper.tray.unreachable");

    private static bool Connected()
    {
        try { return _connected(); }
        catch { return false; }
    }

    /// <summary>L'icona del programma stesso, piccola; se l'eseguibile non ne ha, quella standard di Windows.</summary>
    private static IntPtr OwnIcon()
    {
        if (Environment.ProcessPath is { } exe)
        {
            var small = new IntPtr[1];
            ExtractIconExW(exe, 0, null, small, 1);
            if (small[0] != IntPtr.Zero) return small[0];
        }
        return LoadIconW(IntPtr.Zero, IDI_APPLICATION);
    }

    /// <summary>
    /// Mette l'icona nell'area di notifica. All'avvio di Windows l'area può non esserci ancora: allora non riesce, e
    /// il timer riprova. Se Windows dice di no perché l'icona c'è già (all'accesso capita che la aggiunga ma risponda
    /// in ritardo), la si aggiorna.
    /// </summary>
    private static void Show()
    {
        if (_closing || _window == IntPtr.Zero) return;
        var tip = TipFor(Connected());
        var data = Data(NIF_MESSAGE | NIF_ICON | NIF_TIP, tip);
        var shown = Shell_NotifyIconW(NIM_ADD, ref data) || Shell_NotifyIconW(NIM_MODIFY, ref data);
        if (shown) Tip = tip;
        Shown = shown;
    }

    /// <summary>Ogni pochi secondi: il testo sotto il puntatore segue lo stato del collegamento (solo se è cambiato).</summary>
    private static void Refresh()
    {
        if (_closing) return;
        if (!Shown)
        {
            Show();
            return;
        }
        var tip = TipFor(Connected());
        if (tip == Tip) return;
        var data = Data(NIF_TIP, tip);
        if (Shell_NotifyIconW(NIM_MODIFY, ref data)) Tip = tip;
        else Shown = false; // l'icona non c'è più: al prossimo giro la si rimette
    }

    private static void Remove()
    {
        _closing = true;
        if (_window == IntPtr.Zero) return;
        var data = Data(0, "");
        Shell_NotifyIconW(NIM_DELETE, ref data);
        Shown = false;
    }

    private static void Quit()
    {
        Remove();
        Environment.Exit(0);
    }

    private static void Menu()
    {
        if (_menuOpen) return; // un secondo clic destro mentre il menu è aperto
        var menu = CreatePopupMenu();
        if (menu == IntPtr.Zero) return;
        _menuOpen = true;
        try
        {
            AppendMenuW(menu, MF_STRING, IdEditor, Texts.T("helper.tray.editor"));
            AppendMenuW(menu, MF_STRING, IdDashboard, Texts.T("helper.tray.dashboard"));
            AppendMenuW(menu, MF_SEPARATOR, 0, null);
            AppendMenuW(menu, MF_STRING | MF_GRAYED, 0, Connected() ? Texts.T("helper.tray.connected") : Texts.T("helper.tray.disconnected"));
            AppendMenuW(menu, MF_SEPARATOR, 0, null);
            AppendMenuW(menu, MF_STRING, IdQuit, Texts.T("helper.tray.quit"));
            SetMenuDefaultItem(menu, IdEditor, 0); // in grassetto: è quello che fa il doppio clic

            GetCursorPos(out var at);
            // Senza la finestra in primo piano prima, e un messaggio qualunque dopo, il menu non si chiude cliccando fuori.
            SetForegroundWindow(_window);
            var align = GetSystemMetrics(SM_MENUDROPALIGNMENT) != 0 ? TPM_RIGHTALIGN : TPM_LEFTALIGN;
            var chosen = (uint)TrackPopupMenuEx(menu, align | TPM_RIGHTBUTTON | TPM_NONOTIFY | TPM_RETURNCMD, at.x, at.y, _window, IntPtr.Zero);
            PostMessageW(_window, WM_NULL, IntPtr.Zero, IntPtr.Zero);

            switch (chosen)
            {
                case IdEditor: Open(EditorUrl); break;
                case IdDashboard: Open(DashboardUrl); break;
                case IdQuit: Quit(); break;
            }
        }
        finally
        {
            DestroyMenu(menu);
            _menuOpen = false;
        }
    }

    /// <summary>Apre l'indirizzo nel browser predefinito, come un doppio clic su un collegamento.</summary>
    private static void Open(string url)
    {
        try
        {
            using var started = Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
        {
            // Nessun browser predefinito, o Windows non lo avvia: non c'è dove dirlo, e l'icona resta al suo posto.
        }
    }

    private static NOTIFYICONDATAW Data(uint flags, string tip) => new()
    {
        cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATAW>(),
        hWnd = _window,
        uID = IconId,
        uFlags = flags,
        uCallbackMessage = Callback,
        hIcon = _icon,
        szTip = tip,
        szInfo = "",
        szInfoTitle = "",
    };

    private static readonly IntPtr PerMonitorAwareV2 = -4; // DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2
    private static readonly IntPtr IDI_APPLICATION = 32512;

    private delegate IntPtr WndProc(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WNDCLASSEXW
    {
        public uint cbSize;
        public uint style;
        public IntPtr lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        public string? lpszMenuName;
        public string lpszClassName;
        public IntPtr hIconSm;
    }

    /// <summary>La struttura intera, come la vuole Windows oggi: con una misura più corta ne userebbe una versione vecchia.</summary>
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct NOTIFYICONDATAW
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szTip;
        public uint dwState;
        public uint dwStateMask;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string szInfo;
        public uint uVersion; // in unione con uTimeout
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string szInfoTitle;
        public uint dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct POINT
    {
        public int x;
        public int y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MSG
    {
        public IntPtr hwnd;
        public uint message;
        public IntPtr wParam;
        public IntPtr lParam;
        public uint time;
        public POINT pt;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern IntPtr GetModuleHandleW(string? name);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern bool Shell_NotifyIconW(uint message, ref NOTIFYICONDATAW data);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint ExtractIconExW(string file, int index, IntPtr[]? large, IntPtr[]? small, uint count);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern ushort RegisterClassExW(ref WNDCLASSEXW cls);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern IntPtr CreateWindowExW(uint exStyle, string className, string title, uint style, int x, int y, int width, int height, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern IntPtr DefWindowProcW(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern uint RegisterWindowMessageW(string name);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern int GetMessageW(out MSG message, IntPtr window, uint min, uint max);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool TranslateMessage(ref MSG message);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern IntPtr DispatchMessageW(ref MSG message);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool PostMessageW(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern IntPtr SetTimer(IntPtr window, IntPtr id, uint milliseconds, IntPtr callback);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern IntPtr LoadIconW(IntPtr instance, IntPtr name);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern IntPtr CreatePopupMenu();

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern bool AppendMenuW(IntPtr menu, uint flags, nuint id, string? text);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool SetMenuDefaultItem(IntPtr menu, uint item, uint byPosition);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern int TrackPopupMenuEx(IntPtr menu, uint flags, int x, int y, IntPtr window, IntPtr exclude);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool DestroyMenu(IntPtr menu);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool GetCursorPos(out POINT point);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool SetForegroundWindow(IntPtr window);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern int GetSystemMetrics(int index);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
}
