using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using Forms = System.Windows.Forms;
using Json = System.Web.Script.Serialization.JavaScriptSerializer;

public class Note
{
    public string Id = Guid.NewGuid().ToString("N"), Version = "", Snapshot = "";
    public string Body = "", Title = "", Stamp = DateTime.Now.ToString("dd MMM yyyy · HH:mm");
    public int Tint;
    public bool Archived, Pinned;
    public long Removed;
    public long Modified;
    public void Touch() { Modified = DateTime.UtcNow.Ticks; }
    public string Label()
    {
        if (Title != "")
            return Title;
        string first = Body.Split('\r', '\n')[0].Trim();
        if (first.Length >= 2 && "☐☑".Contains(first[0]) && first[1] == ' ')
            first = first.Substring(2).Trim();
        else if (first == "☐" || first == "☑")
            first = "";
        return first == "" ? Stamp : first;
    }

    public override string ToString()
    {
        return (Archived ? "○   " : "") + Label();
    }
}

public class Data
{
    public List<NoteTemplate> Templates=new List<NoteTemplate>();
    public string DefaultTemplate="";
    public bool Resume = true, Reduced, ContinueTasks = true, HideFromCapture;
    public int Size = 20, DateStyle, ColorChoice, Delay = 1, SyncRetentionDays = 30;
    public string KeyLetters = "NLAH";
    public bool Updates = true, SyncEncrypted;
    public bool McpEnabled, McpAllowWrite, McpWriteConsent, McpFocusOnCreate, McpAnimate = true;
    public long LastCheck;
    public List<Note> Notes = new List<Note>();
    public int Edge, Font;
    public bool Above = true, Adaptive, Hotkeys = true, Sync;
    public string SyncPath = "", LastId = "", Reopen = "O";
    public double X = -99999, Y = -99999;
    public List<string> Seen = new List<string>();
    public double W = 420, H = 302, Offset = .5;
}

partial class Sticky
{
    static string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Sticky");
    static string db;
    static Data data = new Data();
    static Json json = new Json
    {
        MaxJsonLength = int.MaxValue
    };
    static string[] colors =
    {
        "#FFE38C",
        "#FFB4A3",
        "#B3EAD5",
        "#BFD9FF",
        "#D7C4FF",
        "#FFCFAC",
        "#D4E7BB",
        "#FFCADA"
    };
    static Random rng = new Random();
    static Dictionary<string, Window> openEditors = new Dictionary<string, Window>();
    static Dictionary<string, Note> openNotes = new Dictionary<string, Note>();
    static Dictionary<string, TextBox> openBodies = new Dictionary<string, TextBox>();
    static Window editor, library;
    static Note active;
    static TextBox body;
    static Forms.NotifyIcon tray;
    static Application app;
    static bool dirty, failed, hidden;
    static List<Window> decks = new List<Window>();
    static DispatcherTimer Timer(int ms, Action action)
    {
        var t = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(ms)
        };
        t.Tick += delegate
        {
            action();
        };
        t.Start();
        return t;
    }

    static Data ReadLibrary(string path)
    {
        var result = json.Deserialize<Data>(File.ReadAllText(path));
        if (result == null || result.Notes == null || result.KeyLetters == null || result.KeyLetters.Length != 4 || result.Reopen == null || result.Reopen.Length != 1 || result.DateStyle < 0 || result.DateStyle > 3 || result.Size < 12 || result.Size > 50 || result.Delay < 0 || result.Delay > 3 || result.ColorChoice < 0 || result.ColorChoice > 8 || result.Font < 0 || result.Font >= fonts.Length || result.Edge < 0 || result.Edge > 2 || result.SyncRetentionDays < 0 || result.Notes.Any(n => n == null || n.Body == null || n.Title == null || n.Tint < 0 || n.Tint >= colors.Length))
            throw new InvalidDataException("Invalid Sticky library.");
        if(result.Templates==null || result.Templates.Any(t=>t==null || string.IsNullOrWhiteSpace(t.Id) ||
            string.IsNullOrWhiteSpace(t.Name) || t.Title==null || t.Body==null))
            throw new InvalidDataException("Invalid templates in this library.");
        // Earlier builds saved true even when write access was never explicitly selected.
        if (!result.McpWriteConsent && result.McpAllowWrite)
        {
            result.McpAllowWrite = false;
            if (path == db && app != null && !isTestMode) dirty = true;
        }
        return result;
    }

    static bool Save(bool interactive = true)
    {
        if (!dirty)
            return true;
        try
        {
            using (AcquireStoreLock())
            {
                Directory.CreateDirectory(Path.GetDirectoryName(db));
                File.WriteAllText(db + ".tmp", json.Serialize(data));
                if (File.Exists(db))
                    File.Replace(db + ".tmp", db, db + ".bak");
                else
                    File.Move(db + ".tmp", db);
            }
            if (failed) ShowSaveWarning(false);
            dirty = failed = false;
            return true;
        }
        catch (Exception e)
        {
            if (interactive && !failed)
            {
                failed = true;
                ShowSaveWarning(true);
                MessageBox.Show("Could not save. Sticky will retry.\n" + e.Message);
            }

            return false;
        }
    }

    static Brush B(string hex)
    {
        return (Brush)new BrushConverter().ConvertFromString(hex);
    }

    static DropShadowEffect Shadow(double blur)
    {
        return new DropShadowEffect
        {
            ShadowDepth = 2,
            BlurRadius = blur,
            Opacity = .2
        };
    }

    static Window Float(double w, double h)
    {
        return new Window
        {
            Title = "Sticky",
            Width = w,
            Height = h,
            WindowStyle = WindowStyle.None,
            AllowsTransparency = true,
            Background = Brushes.Transparent,
            ShowInTaskbar = false,
            Topmost = true,
            ResizeMode = ResizeMode.NoResize
        };
    }

    static Border Btn(string label, string tip, Action click)
    {
        var b = new Border
        {
            CornerRadius = new CornerRadius(5),
            Padding = new Thickness(6, 3, 6, 3),
            Margin = new Thickness(2),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            ToolTip = tip,
            Child = new TextBlock
            {
                Text = label,
                FontSize = 14,
                Foreground = B("#36383B"),
                VerticalAlignment = VerticalAlignment.Center
            }
        };
        b.MouseEnter += delegate
        {
            b.Background = B("#14000000");
        };
        b.MouseLeave += delegate
        {
            b.Background = Brushes.Transparent;
        };
        b.MouseLeftButtonDown += (s, e) =>
        {
            e.Handled = true;
        };
        b.MouseLeftButtonUp += (s, e) =>
        {
            e.Handled = true;
            click();
        };
        return b;
    }

    static void Animate(IAnimatable el, DependencyProperty key, double from, double to, int ms)
    {
        el.BeginAnimation(key, new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(data.Reduced ? 0 : ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
    }

    static IEnumerable<Note> Live()
    {
        return data.Notes.Where(n => !n.Archived && n.Removed == 0);
    }

    [DllImport("user32.dll")]
    static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint dwAffinity);
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static bool isTestMode;

    static void ApplyCapturePrivacy(Window w)
    {
        if (w == null)
            return;
        try
        {
            var hwnd = new WindowInteropHelper(w).Handle;
            if (hwnd != IntPtr.Zero)
                SetWindowDisplayAffinity(hwnd, data.HideFromCapture ? 0x00000011u : 0x00000000u);
        }
        catch { }
    }

    static void ApplyAllCapturePrivacy()
    {
        foreach (var d in decks)
            ApplyCapturePrivacy(d);
        foreach (var w in openEditors.Values)
            ApplyCapturePrivacy(w);
        ApplyCapturePrivacy(library);
        ApplyCapturePrivacy(preferences);
    }

    static bool IsStartupEnabled()
    {
        if (isTestMode)
            return false;
        try
        {
            using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(RunKey, false))
                return key != null && string.Equals((key.GetValue("Sticky") as string ?? "").Trim().Trim('"'),
                    Forms.Application.ExecutablePath, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    static void SetStartup(bool enabled)
    {
        if (isTestMode)
            return;
        try
        {
            using (var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (key == null)
                    return;
                if (enabled)
                    key.SetValue("Sticky", "\"" + Forms.Application.ExecutablePath + "\"");
                else
                    key.DeleteValue("Sticky", false);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show("Could not update startup setting.\n" + ex.Message, "Sticky");
        }
    }

    static void CreateFromTemplate(int kind)
    {
        FromTemplate(Templates().ElementAt(kind));
    }

    static Note CreateNote(string title, string content, int? tintOverride = null)
    {
        if (!Allowed())
        {
            Settings();
            return null;
        }

        int i = rng.Next(8);
        if (data.Notes.Count > 0 && i == data.Notes[0].Tint)
            i = (i + 1) % 8;
        var n = new Note
        {
            Modified = DateTime.UtcNow.Ticks,
            Title = title ?? "",
            Body = content ?? "",
            Tint = tintOverride.HasValue ? tintOverride.Value : (data.ColorChoice == 0 ? i : data.ColorChoice - 1),
            Stamp = DateTime.Now.ToString(new[] { "g", "dd MMM yyyy · HH:mm", "MMM d · h:mm tt", "yyyy-MM-dd HH:mm" }[data.DateStyle])
        };
        data.Notes.Insert(0, n);
        dirty = true;
        Open(n);
        Refresh();
        return n;
    }

    static void Create()
    {
        FromTemplate(Templates().FirstOrDefault(t=>t.Id==data.DefaultTemplate));
    }

    static void Last()
    {
        var n = Live().FirstOrDefault(x => x.Id == data.LastId) ?? Live().FirstOrDefault();
        if (n == null)
            Create();
        else
            Open(n);
    }

    static void Toggle()
    {
        hidden = !hidden;
        foreach (var d in decks)
            if (hidden)
                d.Hide();
            else
                d.Show();
        foreach (var w in openEditors.Values.ToList())
            if (hidden)
                w.Hide();
            else
                w.Show();
    }

    static void Quit()
    {
        SyncNow();
        while (!Save())
        {
            var choice = MessageBox.Show("Saving failed. Retry? Choose No to quit and lose unsaved changes, or Cancel to keep working.", "Sticky", MessageBoxButton.YesNoCancel);
            if (choice == MessageBoxResult.Cancel)
                return;
            if (choice == MessageBoxResult.No)
                break;
        }

        Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        Microsoft.Win32.SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        StopMcpServer();
        if (hotkeyWindow != null)
            hotkeyWindow.Dispose();
        if (tray != null)
            tray.Dispose();
        app.Shutdown();
    }

    static void OnDisplaySettingsChanged(object sender, EventArgs e)
    {
        if (app == null)
            return;
        app.Dispatcher.BeginInvoke((Action)RebuildDecks);
    }

    static void OnUserPreferenceChanged(object sender, Microsoft.Win32.UserPreferenceChangedEventArgs e)
    {
        if (app == null || !data.Adaptive)
            return;
        app.Dispatcher.BeginInvoke((Action)PaintPaper);
    }

    static void RebuildDecks()
    {
        foreach (var old in decks.ToList())
            old.Close();
        decks.Clear();
        redraw.Clear();
        showFan = null;
        showStrip = null;
        foreach (var screen in Forms.Screen.AllScreens)
            Deck(screen);
        if (hidden)
            foreach (var d in decks)
                d.Hide();
    }

    [DllImport("user32.dll")]
    static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint key);
    static Action[] commands =
    {
        Create,
        Library,
        Archive,
        Toggle,
        Last
    };
    [DllImport("user32.dll")]
    static extern bool UnregisterHotKey(IntPtr h, int id);
    static HwndSource hotkeyWindow;
    static HwndSourceParameters MakeHotkeyParameters()
    {
        return new HwndSourceParameters("StickyHotkeys")
        {
            Width = 0,
            Height = 0,
            PositionX = 0,
            PositionY = 0,
            ParentWindow = new IntPtr(-3), // HWND_MESSAGE: truly invisible, never in taskbar or Alt+Tab.
            WindowStyle = 0
        };
    }

    [DllImport("user32.dll")]
    static extern bool IsWindowVisible(IntPtr hWnd);
    static IntPtr handle;
    static bool[] hotkeyBound = new bool[5];
    static Forms.ContextMenuStrip menu;
    static string Keys()
    {
        return data.KeyLetters + data.Reopen;
    }

    static string HotkeyLabel(string title, int index)
    {
        return title + (data.Hotkeys ? (hotkeyBound[index] ? "     Ctrl+Alt+" + Keys()[index] : "     (busy)") : "");
    }

    static void Bind()
    {
        if (handle == IntPtr.Zero)
            return;
        for (int i = 0; i < 5; i++)
        {
            UnregisterHotKey(handle, i);
            hotkeyBound[i] = data.Hotkeys && RegisterHotKey(handle, i, 0x4003, Keys()[i]);
            string title = menu.Items[i].Text.Split(new[] { "     " }, StringSplitOptions.None)[0];
            menu.Items[i].Text = HotkeyLabel(title, i);
        }
    }

    static void Setup()
    {
        menu = new Forms.ContextMenuStrip();
        int i = 0;
        foreach (var title in new[]
        {
            "New note",
            "All notes",
            "Archive current",
            "Hide / show",
            "Reopen last note"
        }

        )
        {
            Action a = commands[i];
            menu.Items.Add(title + "     Ctrl+Alt+" + "NLAHO"[i++], null, delegate
            {
                a();
            });
        }

        var above = new Forms.ToolStripMenuItem("Keep notes above other apps")
        {
            Checked = data.Above
        };
        above.Click += delegate
        {
            data.Above = !data.Above;
            dirty = true;
            foreach (var w in openEditors.Values)
                w.Topmost = data.Above;
        };
        menu.Opening += delegate
        {
            above.Checked = data.Above;
            menu.Items[3].Text = HotkeyLabel(hidden ? "Show notes" : "Hide notes", 3);
        };
        menu.Items.Add(above);
        var templates = new Forms.ToolStripMenuItem("New from template");
        menu.Opening+=delegate {
            templates.DropDownItems.Clear();
            templates.DropDownItems.Add("Blank note",null,delegate{FromTemplate(null);});
            foreach(var t in Templates())
                templates.DropDownItems.Add(t.Name.Replace("&","&&"),null,delegate{FromTemplate(t);});
            templates.DropDownItems.Add(new Forms.ToolStripSeparator());
            templates.DropDownItems.Add("Manage templates",null,delegate{ManageTemplates();});
        };
        menu.Items.Add(templates);
        menu.Items.Add("Import notes…", null, delegate
        {
            ImportFiles();
        });
        menu.Items.Add("Merge existing library…", null, delegate
        {
            MergeLibrary();
        });
        menu.Items.Add("Export all as Markdown", null, delegate
        {
            Export(data.Notes.Where(n => n.Removed == 0));
        });
        menu.Items.Add("Settings & lifetime licence     Ctrl+,", null, delegate
        {
            Settings();
        });
        menu.Items.Add("Check for updates…", null, delegate
        {
            Updates(true);
        });
        menu.Items.Add("Quit Sticky     Ctrl+Q", null, delegate
        {
            Quit();
        });
        tray = new Forms.NotifyIcon
        {
            Icon = System.Drawing.Icon.ExtractAssociatedIcon(Forms.Application.ExecutablePath),
            Text = "Sticky",
            Visible = true,
            ContextMenuStrip = menu
        };
        tray.DoubleClick += delegate
        {
            Library();
        };
        hotkeyWindow = new HwndSource(MakeHotkeyParameters());
        hotkeyWindow.AddHook(delegate (IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled)
        {
            if (msg == 0x312 && (int)w >= 0 && (int)w < 5)
                commands[(int)w]();
            return IntPtr.Zero;
        });
        handle = hotkeyWindow.Handle;
        Bind();
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
    }

    static Action LocalShortcut(ModifierKeys modifiers, Key key)
    {
        if (modifiers != ModifierKeys.Control) return null;
        if (key == Key.OemComma) return Settings;
        if (key == Key.Q) return Quit;
        return null;
    }

    static void OnLocalKey(object sender, KeyEventArgs e)
    {
        var action = LocalShortcut(Keyboard.Modifiers, e.Key);
        if (action == null || e.IsRepeat) return;
        e.Handled = true;
        action();
    }

    static void RevealLibrary()
    {
        if (hidden) Toggle();
        Library();
    }

    static void OpenAtLaunch(bool libraryRequested, bool firstRun)
    {
        if (!Allowed()) { Settings(); return; }
        if (libraryRequested) { RevealLibrary(); return; }
        if (firstRun) { Create(); return; }
        if (!data.Resume) return;
        if (!Live().Any()) { RevealLibrary(); return; }
        var last = Live().FirstOrDefault(x => x.Id == data.LastId) ?? Live().First();
        foreach (var pinned in Live().Where(x => x.Pinned && x != last).ToList())
            Open(pinned);
        Open(last);
    }

    [STAThread]
    static int Main(string[] args)
    {
        bool test = false, first;
#if TEST
 test=true;
#endif
        isTestMode = test;
        if (!test && args.Contains("--mcp"))
        {
            folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Sticky");
            db = Path.Combine(folder, "notes.json");
            return RunMcpStdio();
        }
        using (var reveal = new System.Threading.EventWaitHandle(false, System.Threading.EventResetMode.AutoReset,
            test ? null : @"Local\StickyReveal-" + System.Security.Principal.WindowsIdentity.GetCurrent().User.Value))
        using (var mutex = new System.Threading.Mutex(true, "StickyDesktop" + test, out first))
        {
            if (!first)
            {
                if (test) return 2;
                reveal.Set();
                return 0;
            }
            if (test)
                folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
            db = Path.Combine(folder, "notes.json");
            app = new Application
            {
                ShutdownMode = ShutdownMode.OnExplicitShutdown
            };
            try
            {
                if (!test)
                {
                    System.Threading.Mutex previous;
                    if (System.Threading.Mutex.TryOpenExisting("PurrNotesDesktopFalse", out previous))
                    {
                        previous.Dispose();
                        while (System.Diagnostics.Process.GetProcessesByName("Purr").Any())
                        {
                            if (MessageBox.Show("Choose Quit Purr from the old cat tray icon to finish saving your notes. Then click OK to start Sticky.", "Sticky · Import notes", MessageBoxButton.OKCancel) != MessageBoxResult.OK)
                                return 0;
                        }
                    }
                }

                if (!test)
                    ResolveStorage();
                if (!test && !File.Exists(db))
                {
                    string old = Path.Combine(Path.GetDirectoryName(folder), "PurrNotes", "notes.json");
                    if (File.Exists(old))
                    {
                        Directory.CreateDirectory(folder);
                        File.Copy(old, db);
                    }
                }

                if (File.Exists(db))
                {
                    try
                    {
                        data = ReadLibrary(db);
                    }
                    catch
                    {
                        if (!File.Exists(db + ".bak") || MessageBox.Show("Cannot read your library. Restore the previous backup? The original file will be kept.", "Sticky", MessageBoxButton.YesNo) != MessageBoxResult.Yes)
                            throw;
                        data = ReadLibrary(db + ".bak");
                        File.Move(db, db + ".damaged-" + DateTime.UtcNow.Ticks);
                        dirty = true;
                        if (!Save())
                            return 1;
                    }
                }

                using (var resource = typeof(Sticky).Assembly.GetManifestResourceStream("Controls.xaml"))
                    app.Resources.MergedDictionaries.Add((ResourceDictionary)System.Windows.Markup.XamlReader.Load(resource));
                EventManager.RegisterClassHandler(typeof(Window), Keyboard.PreviewKeyDownEvent, new KeyEventHandler(OnLocalKey));
                LoadLicense();
                foreach (var screen in Forms.Screen.AllScreens)
                    Deck(screen);
#if TEST
 Test();return 0;
#else
                Setup();
                Expire();
                Undo();
                Timer(450, () =>
                {
                    Save();
                    Expire();
                });
                Timer(3600000, Check);
                Check();
                app.SessionEnding += delegate
                {
                    Save();
                };
                var listener = System.Threading.ThreadPool.RegisterWaitForSingleObject(reveal,
                    (state, timedOut) => app.Dispatcher.BeginInvoke((Action)RevealLibrary), null,
                    System.Threading.Timeout.Infinite, false);
                app.Exit += delegate { listener.Unregister(null); };
                OpenAtLaunch(args.Contains("--library"), !File.Exists(db));
                Timer(15000, SyncNow);
                Timer(3600000, () => Updates(false));
                Updates(false);
                SyncNow();
                if (data.McpEnabled)
                    StartMcpServer();
                return app.Run();
#endif
            }
            catch (Exception ex)
            {
                if (test)
                    File.WriteAllText("test-error.txt", ex.ToString());
                else
                    MessageBox.Show(ex.Message, "Sticky");
                return 1;
            }
        }
    }
}
