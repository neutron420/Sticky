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

partial class Sticky
{
    static Action reload = delegate
    {
    };
    static Action refreshSyncStatus = delegate
    {
    };
    static string SyncStatusText()
    {
        if (data.Sync)
            return syncStatus + " · " + data.SyncPath;
        return data.SyncPath != "" ? "Off · " + data.SyncPath : "Off";
    }
    static string NormalizeImportedTasks(string content)
    {
        return content.Replace("- [ ] ", "☐ ").Replace("- [x] ", "☑ ").Replace("- [X] ", "☑ ");
    }
    static Window toast;
    static void Remove(Note n)
    {
        CloseSpecificNote(n, true);
        n.Pinned = false;
        n.Touch();
        n.Removed = DateTime.UtcNow.AddSeconds(10).Ticks;
        dirty = true;
        Refresh();
        reload();
        Undo();
    }

    static void Undo()
    {
        var n = data.Notes.OrderByDescending(x => x.Removed).FirstOrDefault();
        if (n == null || n.Removed <= DateTime.UtcNow.Ticks || toast != null)
            return;
        var w = toast = Float(78, 45);
        var screen=Forms.Screen.FromPoint(Forms.Cursor.Position);
        var anchor=decks.FirstOrDefault(d=>d.IsVisible && Area(screen,d).Contains(new Point(d.Left+1,d.Top+1))) ?? decks[0];
        Action position=delegate{
            var r=Area(screen,anchor);
            double x=anchor.Left+(anchor.Width-w.Width)/2;
            double y=anchor.Top+anchor.Height+3;
            if(data.Edge==2){
                x=anchor.Left+anchor.Width+3;
                if(x+w.Width>r.Right)x=anchor.Left-w.Width-3;
                y=r.Bottom-w.Height;
            }else if(y+w.Height>r.Bottom){
                y=anchor.Top-w.Height-3;
                if(y<r.Top){
                    y=anchor.Top+anchor.Height/2;
                    x=data.Edge==0?anchor.Left-w.Width:anchor.Left+anchor.Width;
                }
            }
            w.Left=Math.Max(r.Left,Math.Min(r.Right-w.Width,x));
            w.Top=Math.Max(r.Top,Math.Min(r.Bottom-w.Height,y));
        };
        w.ShowActivated = false;
        position();
        var undoRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var undoGlyph = Icons.Glyph("undo", 13, B("#36383B"), 2.0);
        ((FrameworkElement)undoGlyph).Margin = new Thickness(0, 0, 6, 0);
        var undoSeconds = new TextBlock { Text = "10", FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = B("#36383B"), VerticalAlignment = VerticalAlignment.Center };
        undoRow.Children.Add(undoGlyph);
        undoRow.Children.Add(undoSeconds);
        var btn = new Border
        {
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(8, 3, 8, 3),
            Margin = new Thickness(2),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            ToolTip = "Undo recent deletions",
            Child = undoRow
        };
        btn.MouseEnter += delegate { btn.Background = B("#14000000"); };
        btn.MouseLeave += delegate { btn.Background = Brushes.Transparent; };
        btn.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
        btn.MouseLeftButtonUp += (s, e) =>
        {
            e.Handled = true;
            foreach (var item in data.Notes.Where(x => x.Removed > DateTime.UtcNow.Ticks))
            {
                item.Removed = 0;
                item.Touch();
            }
            dirty = true;
            Refresh();
            reload();
        };
        w.Content = new Border
        {
            Child = btn,
            Background = B("#FFFAF4"),
            CornerRadius = new CornerRadius(10),
            Margin = new Thickness(8),
            Effect = Shadow(8)
        };
        w.Show();
        DispatcherTimer timer = null;
        timer = Timer(100, () =>
        {
            int left = (int)Math.Ceiling((data.Notes.Select(x => x.Removed).DefaultIfEmpty(0L).Max() - DateTime.UtcNow.Ticks) / 10000000.0);
            position();
            undoSeconds.Text = left.ToString();
            if (left <= 0)
            {
                timer.Stop();
                w.Close();
                toast = null;
                Undo();
            }
        });
    }

    static void Expire()
    {
        if (data.Notes.RemoveAll(n => n.Removed > 0 && n.Removed <= DateTime.UtcNow.Ticks && (!data.Sync || n.Snapshot == Fingerprint(n))) > 0)
            dirty = true;
    }

    static Window Dialog(string title, int width, int height)
    {
        var window = new Window
        {
            Title = title,
            Width = width,
            Height = height,
            MinWidth = width,
            MinHeight = height,
            Background = B("#FAF9F6"),
            WindowStartupLocation = WindowStartupLocation.CenterScreen,
            Topmost = true,
            FontFamily = new FontFamily("Segoe UI"),
            FontSize = 14
        };
        try
        {
            using (var icon = System.Drawing.Icon.ExtractAssociatedIcon(Forms.Application.ExecutablePath))
            {
                var image = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
                image.Freeze();
                window.Icon = image;
            }
        }
        catch { }
        window.SourceInitialized += delegate { ApplyCapturePrivacy(window); };
        return window;
    }

    static void ImportFiles()
    {
        if (!Allowed())
        {
            Settings();
            return;
        }

        var d = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "Notes|*.txt;*.md",
            Multiselect = true
        };
        if (d.ShowDialog() == true)
            foreach (string file in d.FileNames)
                try
                {
                    data.Notes.Insert(0, new Note { Modified = File.GetLastWriteTimeUtc(file).Ticks, Title = Path.GetFileNameWithoutExtension(file), Body = NormalizeImportedTasks(File.ReadAllText(file)), Tint = rng.Next(8) });
                    dirty = true;
                }
                catch (Exception e)
                {
                    MessageBox.Show(e.Message);
                }

        Refresh();
        reload();
    }

    static void Settings()
    {
        if (preferences != null)
        {
            preferences.WindowState = WindowState.Normal;
            preferences.Activate();
            return;
        }

        var w = preferences = Dialog("Sticky   /   Settings", 665, 625);
        w.Closed += delegate
        {
            preferences = null;
            refreshSyncStatus = delegate { };
        };
        var shell = new DockPanel();
        shell.Background = w.Background;
        w.Content = shell;
        var side = new StackPanel
        {
            Width = 167,
            Background = B("#F0EEE9")
        };
        side.Children.Add(new TextBlock { Text = "Sticky", FontSize = 23, FontWeight = FontWeights.SemiBold, Margin = new Thickness(20, 20, 0, 23) });
        shell.Children.Add(side);
        var view = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        shell.Children.Add(view);
        var heading = new TextBlock
        {
            FontSize = 23,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 20)
        };
        var content = new StackPanel
        {
            Margin = new Thickness(28, 23, 28, 24)
        };
        view.Content = content;
        content.Children.Add(heading);
        var pages = new Dictionary<string, StackPanel>();
        var links = new Dictionary<string, Button>();
        Action<string> select = key =>
        {
            if (content.Children.Count > 1)
                content.Children.RemoveAt(1);
            heading.Text = key;
            content.Children.Add(pages[key]);
            foreach (var pair in links)
            {
                pair.Value.Background = pair.Key == key ? B("#E1DBF6") : Brushes.Transparent;
                pair.Value.FontWeight = pair.Key == key ? FontWeights.SemiBold : FontWeights.Normal;
            }

            view.ScrollToTop();
        };
        foreach (string name in new[]
        {
            "General",
            "Writing",
            "Shortcuts",
            "Library",
            "Sync",
            "Licence",
            "Updates",
            "About"
        }

        )
        {
            pages[name] = new StackPanel();
            var link = links[name] = new Button
            {
                Content = name,
                HorizontalContentAlignment = HorizontalAlignment.Left,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(13, 8, 0, 8),
                Margin = new Thickness(8, 1, 8, 1),
                Cursor = Cursors.Hand
            };
            link.Click += delegate
            {
                select(name);
            };
            side.Children.Add(link);
        }

        var p = pages["General"];
        p.Children.Add(new TextBlock { Text = "Screen edge", FontWeight = FontWeights.SemiBold });
        var edge = new ComboBox
        {
            ItemsSource = new[]
            {
                "Right",
                "Left",
                "Bottom"
            },
            SelectedIndex = data.Edge,
            Margin = new Thickness(0, 8, 0, 16)
        };
        edge.SelectionChanged += delegate
        {
            data.Edge = edge.SelectedIndex;
            dirty = true;
            Refresh();
        };
        p.Children.Add(edge);
        p = pages["Writing"];
        p.Children.Add(new TextBlock { Text = "Writing font", FontWeight = FontWeights.SemiBold });
        var font = new ComboBox
        {
            ItemsSource = fonts,
            SelectedIndex = data.Font,
            Margin = new Thickness(0, 8, 0, 16)
        };
        font.SelectionChanged += delegate
        {
            data.Font = font.SelectedIndex;
            PaintPaper();
            dirty = true;
        };
        p.Children.Add(font);
        var pin = new CheckBox
        {
            Content = "Keep notes above other apps",
            IsChecked = data.Above
        };
        pin.Click += delegate
        {
            data.Above = pin.IsChecked == true;
            foreach (var openWin in openEditors.Values)
                openWin.Topmost = data.Above;
            dirty = true;
        };
        pages["General"].Children.Add(pin);
        var sample = new TextBlock
        {
            Text = "Pick up the prints",
            Background = B("#FFEBB8"),
            Padding = new Thickness(12, 6, 12, 6),
            FontFamily = Face(),
            FontSize = 20,
            Margin = new Thickness(0, 0, 0, 10)
        };
        font.SelectionChanged += delegate
        {
            sample.FontFamily = Face();
        };
        p.Children.Add(sample);
        var adaptive = new CheckBox
        {
            Content = "Match paper to Windows dark mode",
            IsChecked = data.Adaptive,
            Margin = new Thickness(0, 10, 0, 10)
        };
        adaptive.Click += delegate
        {
            data.Adaptive = adaptive.IsChecked == true;
            dirty = true;
            PaintPaper();
        };
        p.Children.Add(adaptive);
        WritingOptions(p, sample);
        GeneralOptions(pages["General"]);
        p = pages["Shortcuts"];
        var keys = new CheckBox
        {
            Content = "Enable global shortcuts",
            IsChecked = data.Hotkeys
        };
        keys.Click += delegate
        {
            data.Hotkeys = keys.IsChecked == true;
            dirty = true;
            Bind();
        };
        p.Children.Add(keys);
        string[] labels =
        {
            "New note",
            "All notes",
            "Archive current",
            "Hide or show",
            "Reopen last note"
        };
        for (int i = 0; i < 5; i++)
        {
            int index = i;
            var row = new DockPanel
            {
                Margin = new Thickness(0, 10, 0, 0)
            };
            var letter = new ComboBox
            {
                ItemsSource = "ABCDEFGHIJKLMNOPQRSTUVWXYZ".Select(c => c.ToString()).ToArray(),
                SelectedItem = Keys()[i].ToString(),
                Width = 76
            };
            letter.SelectionChanged += delegate
            {
                if (letter.SelectedItem == null)
                    return;
                string value = letter.SelectedItem.ToString();
                if (Keys()[index].ToString() == value)
                    return;
                if (Keys().Contains(value))
                {
                    letter.SelectedItem = Keys()[index].ToString();
                    MessageBox.Show("That letter is already in use by Sticky.");
                    return;
                }

                if (index == 4)
                    data.Reopen = value;
                else
                    data.KeyLetters = data.KeyLetters.Remove(index, 1).Insert(index, value);
                dirty = true;
                Bind();
            };
            DockPanel.SetDock(letter, Dock.Right);
            row.Children.Add(letter);
            var prefix = new TextBlock
            {
                Text = "Ctrl + Alt +   ",
                VerticalAlignment = VerticalAlignment.Center
            };
            DockPanel.SetDock(prefix, Dock.Right);
            row.Children.Add(prefix);
            row.Children.Add(new TextBlock { Text = labels[i], VerticalAlignment = VerticalAlignment.Center });
            p.Children.Add(row);
        }

        var shortcutList = new Grid { Margin = new Thickness(0, 16, 0, 0) };
        shortcutList.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(145) });
        shortcutList.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var localShortcuts = new[]
        {
            new[] { "Ctrl + Enter", "Toggle checkbox" },
            new[] { "Ctrl + Shift + T", "Add or toggle checkbox" },
            new[] { "Ctrl + F", "Find inside note or library" },
            new[] { "Ctrl + Click", "Open link in browser" },
            new[] { "Esc", "Close find, note, or library" },
            new[] { "Ctrl + ,", "Settings" },
            new[] { "Ctrl + Q", "Quit Sticky" }
        };
        for (int r = 0; r < localShortcuts.Length; r++)
        {
            shortcutList.RowDefinitions.Add(new RowDefinition { Height = new GridLength(28) });
            var keyText = new TextBlock { Text = localShortcuts[r][0], VerticalAlignment = VerticalAlignment.Center };
            var descText = new TextBlock { Text = localShortcuts[r][1], VerticalAlignment = VerticalAlignment.Center };
            Grid.SetRow(keyText, r);
            Grid.SetColumn(keyText, 0);
            Grid.SetRow(descText, r);
            Grid.SetColumn(descText, 1);
            shortcutList.Children.Add(keyText);
            shortcutList.Children.Add(descText);
        }
        p.Children.Add(shortcutList);
        p = pages["Library"];
        p.Children.Add(Btn("Import notes…", "Markdown or plain text", ImportFiles));
        p.Children.Add(Btn("Export all notes…", "Markdown", () => Export(data.Notes.Where(n => n.Removed == 0))));
        p.Children.Add(Btn("Merge existing library…", "Open JSON or backup", MergeLibrary));
        p.Children.Add(Btn("Show local notes folder", "Open in File Explorer", () =>
        {
            Directory.CreateDirectory(Path.GetDirectoryName(db));
            System.Diagnostics.Process.Start("explorer.exe", "\"" + Path.GetDirectoryName(db) + "\"");
        }));
        LibraryOptions(p);
        p = pages["Sync"];
        p.Children.Add(new TextBlock { Text = "Folder sync", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 14, 0, 5) });
        var syncDesc = new TextBlock
        {
            Text = data.SyncEncrypted
                ? "Passphrase encryption is on for new sync records. Old snapshots are pruned based on your retention setting."
                : "Use a private OneDrive folder across PCs. Without a passphrase, sync records are plaintext. Enable encryption below for extra privacy.",
            TextWrapping = TextWrapping.Wrap
        };
        p.Children.Add(syncDesc);
        var status = new TextBlock
        {
            Text = SyncStatusText(),
            TextWrapping = TextWrapping.Wrap
        };
        var syncNow = Btn("Sync now", "Check the sync folder immediately", () =>
        {
            if (!data.Sync)
                return;
            SyncNow();
            refreshSyncStatus();
        });
        refreshSyncStatus = delegate
        {
            status.Text = SyncStatusText();
            syncNow.IsEnabled = data.Sync;
            syncNow.Opacity = data.Sync ? 1 : .42;
            syncDesc.Text = data.SyncEncrypted
                ? "Passphrase encryption is on for new sync records. Old snapshots are pruned based on your retention setting."
                : "Use a private OneDrive folder across PCs. Without a passphrase, sync records are plaintext. Enable encryption below for extra privacy.";
        };
        refreshSyncStatus();
        var sync = new CheckBox
        {
            Content = "Enable folder sync",
            IsChecked = data.Sync,
            Margin = new Thickness(0, 10, 0, 8)
        };
        Action choose = delegate
        {
            using (var picker = new Forms.FolderBrowserDialog
            {
                Description = "Choose a private sync folder"
            })
            {
                if (picker.ShowDialog() == Forms.DialogResult.OK)
                {
                    data.SyncPath = picker.SelectedPath;
                    data.Seen.Clear();
                    foreach (var n in data.Notes)
                        n.Snapshot = "";
                    dirty = true;
                }
            }
        };
        sync.Click += delegate
        {
            if (sync.IsChecked == true && data.SyncPath == "")
                choose();
            data.Sync = sync.IsChecked == true && data.SyncPath != "";
            sync.IsChecked = data.Sync;
            dirty = true;
            SyncNow();
            refreshSyncStatus();
        };
        p.Children.Add(sync);
        p.Children.Add(status);
        p.Children.Add(Btn("Choose folder", "Change folder", () =>
        {
            choose();
            if (data.Sync)
                SyncNow();
            refreshSyncStatus();
        }));
        p.Children.Add(syncNow);
        int[] retentionValues = { 7, 30, 90, 0 };
        int retIdx = Array.IndexOf(retentionValues, data.SyncRetentionDays);
        if (retIdx < 0) retIdx = 1;
        Pick(p, "History retention", new[] { "Keep 7 days", "Keep 30 days", "Keep 90 days", "Keep all history" }, retIdx, i =>
        {
            data.SyncRetentionDays = retentionValues[i];
        });
        p.Children.Add(Btn("Prune old history now", "Delete superseded sync snapshots older than retention", () =>
        {
            if (string.IsNullOrEmpty(data.SyncPath)) return;
            int removed = PruneSyncHistory(Path.Combine(data.SyncPath, "Sticky Sync"));
            MessageBox.Show(removed == 0 ? "No old snapshots needed pruning." : "Removed " + removed + " old sync snapshot" + (removed == 1 ? "" : "s") + ".", "Sticky Sync");
        }));
        p.Children.Add(new TextBlock { Text = "Optional sync passphrase", FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 14, 0, 4) });
        var passBox = new TextBox { BorderThickness = new Thickness(0), Background = Brushes.Transparent, Padding = new Thickness(4, 2, 4, 2), FontSize = 13 };
        passBox.ToolTip = "Use the same passphrase on every PC. Leave blank to disable encryption for new records.";
        string currentPass = LoadSyncPassphrase();
        if (!string.IsNullOrEmpty(currentPass))
            passBox.Text = currentPass;
        p.Children.Add(new Border
        {
            Background = Brushes.White,
            BorderBrush = B("#DFDCD8"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(6, 4, 6, 4),
            Margin = new Thickness(0, 0, 0, 6),
            Child = passBox
        });
        p.Children.Add(Btn("Save passphrase", "Encrypt future sync records with AES-256 + HMAC", () =>
        {
            SaveSyncPassphrase(passBox.Text.Trim());
            foreach (var n in data.Notes) n.Snapshot = "";
            refreshSyncStatus();
            if (data.Sync) SyncNow();
        }));
        LicensePanel(pages["Licence"]);
        p = pages["Updates"];
        p.Children.Add(new TextBlock
        {
            Text = Config.Feed.Length == 0 ? "Updates are not configured in this preview build." : "Checks once a day for signed updates.",
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 14, 0, 0)
        });
        var automatic = new CheckBox
        {
            Content = "Check for updates daily",
            IsEnabled = Config.Feed.Length > 0,
            IsChecked = data.Updates && Config.Feed.Length > 0,
            Margin = new Thickness(0, 12, 0, 4)
        };
        automatic.Click += delegate
        {
            data.Updates = automatic.IsChecked == true;
            dirty = true;
        };
        p.Children.Add(automatic);
        p.Children.Add(Btn("Check for updates…", "Check now", () => Updates(true)));
        p = pages["About"];
        p.Children.Add(new TextBlock { Text = "Sticky   ·   0.4.0 for Windows", Margin = new Thickness(0, 20, 0, 0) });
        p.Children.Add(new TextBlock { Text = "Personal notes for Windows\nPatrick Hand by Patrick Wagesreiter · OFL 1.1", Margin = new Thickness(0, 14, 0, 16) });
        if (Config.Support.Length > 0)
            p.Children.Add(new TextBlock {Text="Support   " + Config.Support, TextWrapping=TextWrapping.Wrap});
        p.Children.Add(Btn("Open user guide", "Read shortcuts and storage details", () =>
        {
            var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "User-Guide.md");
            if (File.Exists(path))
                System.Diagnostics.Process.Start("notepad.exe", "\"" + path + "\"");
        }));
        select(Allowed() ? "General" : "Licence");
        w.Show();
    }
}

