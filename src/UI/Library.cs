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
        Action position=delegate{
            if (!Forms.Screen.AllScreens.Any(s=>s.DeviceName==screen.DeviceName))
                screen = Forms.Screen.FromPoint(Forms.Cursor.Position);
            var anchor=decks.FirstOrDefault(d=>d.IsVisible && PresentationSource.FromVisual(d)!=null &&
                Area(screen,d).Contains(new Point(d.Left+1,d.Top+1)));
            if(anchor==null) return;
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

        var w = preferences = Dialog("Sticky   /   Settings", 748, 648);
        w.FontSize=13;
        w.Foreground=B("#282630");
        w.Background=Brushes.White;
        w.UseLayoutRounding=true;
        TextOptions.SetTextFormattingMode(w,TextFormattingMode.Display);
        w.Closed += delegate
        {
            preferences = null;
            navigateSettings=null;
            editTemplate=null;
            refreshSyncStatus = delegate { };
            refreshMcpStatus = delegate { };
        };
        var shell = new DockPanel();
        shell.Background = w.Background;
        w.Content = shell;
        var side = new StackPanel
        {
            Width = 188,
            Background = B("#F7F6F8")
        };
        var brand=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(20,22,0,24)};
        brand.Children.Add(new Image{Source=w.Icon,Width=26,Height=26,Margin=new Thickness(0,0,10,0)});
        brand.Children.Add(new TextBlock{Text="Settings",FontSize=19,FontWeight=FontWeights.SemiBold});
        side.Children.Add(brand);
        shell.Children.Add(side);
        shell.Children.Add(new Border{Width=1,Background=B("#EBE9EF")});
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
            Margin = new Thickness(30, 21, 30, 22)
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
                pair.Value.Background = pair.Key == key ? B("#E9E4F2") : Brushes.Transparent;
                pair.Value.FontWeight = pair.Key == key ? FontWeights.SemiBold : FontWeights.Normal;
            }

            view.ScrollToTop();
        };
        navigateSettings=select;
        string[] glyphs={"settings","writing","templates","keys","library","cloud","plug","lock","download","info"};
        foreach (string name in new[]
        {
            "General",
            "Writing",
            "Templates",
            "Shortcuts",
            "Library",
            "Sync",
            "MCP",
            "Licence",
            "Updates",
            "About"
        }

        )
        {
            pages[name] = new StackPanel();
            if(name=="Sync"||name=="Licence") side.Children.Add(new Border{Height=1,Margin=new Thickness(20,12,20,12),Background=B("#E4E1E8")});
            var icon=glyphs[links.Count];
            var link = links[name] = new Button
            {
                Style=(Style)app.Resources["SoftButton"],
                Tag=name,
                Content = new StackPanel{Orientation=Orientation.Horizontal,Children={
                    Icons.Glyph(icon,16,B("#575161")),new TextBlock{Text=name,Margin=new Thickness(11,0,0,0),VerticalAlignment=VerticalAlignment.Center}}},
                HorizontalContentAlignment = HorizontalAlignment.Left,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(13, 8, 0, 8),
                Margin = new Thickness(8, 1, 8, 1),
                Cursor = Cursors.Hand
            };
            System.Windows.Automation.AutomationProperties.SetName(link,name);
            link.Click += delegate
            {
                select(name);
            };
            side.Children.Add(link);
        }

        var p = pages["General"];
        TemplateSettings(pages["Templates"]);
        Section(p,"Edge placement");
        var edge=new UniformGrid{Columns=3,Margin=new Thickness(0,2,0,16)};
        Action markEdge=delegate{
            foreach(Button b in edge.Children){
                bool on=(int)b.Tag==data.Edge;
                b.Background=on?B("#F4F0FC"):Brushes.White;
                b.BorderBrush=B(on?"#8F73CD":"#E4E1E8");
                b.Foreground=B(on?"#604394":"#55505B");
            }
        };
        foreach(var i in new[]{1,0,2}){
            var diagram=new Grid{Width=38,Height=25,Margin=new Thickness(0,0,0,5)};
            diagram.Children.Add(new Border{BorderBrush=B("#90899A"),BorderThickness=new Thickness(1.3),CornerRadius=new CornerRadius(3)});
            diagram.Children.Add(new Border{Width=i==2?18:4,Height=i==2?4:13,
                HorizontalAlignment=i==1?HorizontalAlignment.Left:i==0?HorizontalAlignment.Right:HorizontalAlignment.Center,
                VerticalAlignment=i==2?VerticalAlignment.Bottom:VerticalAlignment.Center,Background=B("#7751B5"),CornerRadius=new CornerRadius(2)});
            var b=Soft("",()=>{data.Edge=i;dirty=true;markEdge();Refresh();});
            b.Tag=i;b.Margin=new Thickness(i==1?0:4,0,i==2?0:4,0);b.BorderThickness=new Thickness(1);
            b.Content=new StackPanel{Children={diagram,new TextBlock{Text=new[]{"Right","Left","Bottom"}[i],TextAlignment=TextAlignment.Center}}};
            edge.Children.Add(b);
        }
        markEdge();p.Children.Add(edge);
        Section(p,"Window behaviour");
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
            Margin=new Thickness(0,3,0,0),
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
        BuildMcpSettingsPage(pages["MCP"]);
        LicensePanel(pages["Licence"]);
        p = pages["Updates"];
        p.Children.Add(new TextBlock
        {
            Text = Config.Feed.Length == 0 ? "Automatic updates are not configured in this build." : "Checks once a day for signed updates.",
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
        p.Children.Add(new TextBlock { Text = "Sticky   ·   0.5.1 for Windows", Margin = new Thickness(0, 20, 0, 0) });
        p.Children.Add(new TextBlock { Text = "Personal notes for Windows\nPatrick Hand by Patrick Wagesreiter · OFL 1.1", Margin = new Thickness(0, 14, 0, 16) });
        if (Config.Support.Length > 0)
            p.Children.Add(new TextBlock {Text="Support   " + Config.Support, TextWrapping=TextWrapping.Wrap});
        p.Children.Add(Btn("Open user guide", "Read shortcuts and storage details", () =>
        {
            try
            {
                string path = EnsureEmbeddedAsset("User-Guide.md", Path.Combine(folder, "User-Guide.md"), true);
                if (path != null && File.Exists(path))
                    System.Diagnostics.Process.Start("notepad.exe", "\"" + path + "\"");
            }
            catch { }
        }));
        foreach(var group in pages.Values)
            foreach(var action in group.Children.OfType<Border>().Where(x=>x.Child is TextBlock && x.Cursor==Cursors.Hand)){
                action.HorizontalAlignment=HorizontalAlignment.Left;
                action.BorderBrush=B("#E4E1E8");action.BorderThickness=new Thickness(1);
                action.Margin=new Thickness(0,4,0,4);action.Padding=new Thickness(10,6,10,6);
                ((TextBlock)action.Child).FontSize=13;
            }
        select(Allowed() ? "General" : "Licence");
        w.Show();
    }

    static void BuildMcpSettingsPage(StackPanel p)
    {
        var masterCard = new Border
        {
            Background = Brushes.White,
            BorderBrush = B("#DFDCD8"),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(11),
            Padding = new Thickness(16, 14, 16, 14),
            Margin = new Thickness(0, 4, 0, 12)
        };
        var masterRow = new DockPanel();
        var bigSwitch = new CheckBox
        {
            Style = (Style)app.Resources["LargeToggle"],
            IsChecked = data.McpEnabled,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(14, 0, 0, 0)
        };
        DockPanel.SetDock(bigSwitch, Dock.Right);
        masterRow.Children.Add(bigSwitch);
        var masterText = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        masterText.Children.Add(new TextBlock { Text = "Enable local MCP server", FontSize = 15, FontWeight = FontWeights.SemiBold });
        masterText.Children.Add(new TextBlock
        {
            Text = "Connect Claude Code, Codex, Antigravity, Grok Build, or Devin locally.",
            FontSize = 12,
            Foreground = B("#6A6475"),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 3, 0, 0)
        });
        masterRow.Children.Add(masterText);
        masterCard.Child = masterRow;
        p.Children.Add(masterCard);

        var statusRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(2, 0, 0, 14) };
        var dot = new System.Windows.Shapes.Ellipse { Width = 8, Height = 8, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
        var statusText = new TextBlock { FontSize = 12, Foreground = B("#5A5466"), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        statusRow.Children.Add(dot);
        statusRow.Children.Add(statusText);
        p.Children.Add(statusRow);

        var allowWrite = new CheckBox
        {
            Content = "Allow agents to create and edit notes",
            IsChecked = data.McpAllowWrite,
            Margin = new Thickness(0, 0, 0, 10)
        };
        allowWrite.Click += delegate
        {
            data.McpAllowWrite = allowWrite.IsChecked == true;
            data.McpWriteConsent = data.McpAllowWrite;
            dirty = true;
            Save();
        };
        p.Children.Add(allowWrite);

        var animateWrite = new CheckBox
        {
            Content = "Animate AI writing live",
            IsChecked = data.McpAnimate,
            Margin = new Thickness(0, 0, 0, 10)
        };
        animateWrite.Click += delegate
        {
            data.McpAnimate = animateWrite.IsChecked == true;
            dirty = true;
            Save();
        };
        p.Children.Add(animateWrite);

        var focusNew = new CheckBox
        {
            Content = "Pop open new agent notes immediately",
            IsChecked = data.McpFocusOnCreate,
            Margin = new Thickness(0, 0, 0, 16)
        };
        focusNew.Click += delegate
        {
            data.McpFocusOnCreate = focusNew.IsChecked == true;
            dirty = true;
            Save();
        };
        p.Children.Add(focusNew);

        refreshMcpStatus = delegate
        {
            dot.Fill = B(data.McpEnabled ? "#22C55E" : "#B9B4C2");
            statusText.Text = McpStatusText();
            allowWrite.IsEnabled = animateWrite.IsEnabled = focusNew.IsEnabled = data.McpEnabled;
        };
        bigSwitch.Click += delegate
        {
            data.McpEnabled = bigSwitch.IsChecked == true;
            dirty = true;
            Save();
            if (data.McpEnabled)
                StartMcpServer();
            else
                StopMcpServer();
            refreshMcpStatus();
        };
        refreshMcpStatus();

        string exePath = System.Windows.Forms.Application.ExecutablePath;
        string escapedExe = exePath.Replace("\\", "\\\\");
        string claudeCmd = "claude mcp add sticky -- \"" + exePath + "\" --mcp";
        string jsonCfg = "{\r\n  \"mcpServers\": {\r\n    \"sticky\": {\r\n      \"command\": \"" + escapedExe + "\",\r\n      \"args\": [\"--mcp\"]\r\n    }\r\n  }\r\n}";
        string codexToml = "[mcp_servers.sticky]\r\ncommand = \"" + escapedExe + "\"\r\nargs = [\"--mcp\"]";
        string ruleText = "When wrapping up or running low on usage, save a short handoff note in Sticky via MCP (title, optional due time, and ☐ checklist items for remaining steps).";

        p.Children.Add(new TextBlock { Text = "Supported agents", FontSize = 13, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 2, 0, 8) });

        var agents = new[]
        {
            new[] { "claude", "Claude Code", "Run in terminal (CLI)", claudeCmd },
            new[] { "codex", "Codex", "~/.codex/config.toml (TOML)", codexToml },
            new[] { "antigravity", "Antigravity", "~/.gemini/config/mcp_config.json", jsonCfg },
            new[] { "grok", "Grok Build", "MCP settings JSON", jsonCfg },
            new[] { "devin", "Devin", "MCP settings JSON", jsonCfg }
        };

        foreach (var agent in agents)
        {
            string iconKey = agent[0], agentName = agent[1], hint = agent[2], snippet = agent[3];
            var card = new Border
            {
                Background = Brushes.White,
                BorderBrush = B("#E6E3EC"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(11, 9, 11, 9),
                Margin = new Thickness(0, 0, 0, 7)
            };
            var container = new StackPanel();
            var row = new DockPanel { Cursor = Cursors.Hand };
            var copyBtn = new Border
            {
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10, 4, 10, 4),
                Background = B("#EBE5F6"),
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand
            };
            var copyLabel = new TextBlock { Text = "Copy", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = B("#593493") };
            copyBtn.Child = copyLabel;
            copyBtn.MouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                try { Clipboard.SetText(snippet); } catch { }
                copyLabel.Text = "Copied";
                var reset = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1400) };
                reset.Tick += delegate { reset.Stop(); copyLabel.Text = "Copy"; };
                reset.Start();
            };
            DockPanel.SetDock(copyBtn, Dock.Right);
            row.Children.Add(copyBtn);

            var logoTile = new Border
            {
                Width = 30,
                Height = 30,
                CornerRadius = new CornerRadius(7),
                Background = B("#F6F5F9"),
                BorderBrush = B("#EBE9F0"),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(0, 0, 11, 0),
                Child = new Image
                {
                    Source = Icons.AgentLogo(iconKey),
                    Width = 20,
                    Height = 20,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center
                }
            };
            RenderOptions.SetBitmapScalingMode(logoTile.Child, BitmapScalingMode.HighQuality);
            DockPanel.SetDock(logoTile, Dock.Left);
            row.Children.Add(logoTile);

            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            info.Children.Add(new TextBlock { Text = agentName, FontSize = 13.5, FontWeight = FontWeights.SemiBold, Foreground = B("#26232E") });
            info.Children.Add(new TextBlock { Text = hint, FontSize = 11.5, Foreground = B("#787283"), Margin = new Thickness(0, 1, 0, 0) });
            row.Children.Add(info);

            var codeBox = new Border
            {
                Visibility = Visibility.Collapsed,
                Background = B("#F3F1F7"),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(10, 7, 10, 7),
                Margin = new Thickness(0, 8, 0, 0),
                Child = new TextBlock
                {
                    Text = snippet,
                    FontFamily = new FontFamily("Consolas"),
                    FontSize = 11,
                    Foreground = B("#2E2938"),
                    TextWrapping = TextWrapping.Wrap
                }
            };
            row.MouseLeftButtonUp += delegate
            {
                codeBox.Visibility = codeBox.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
            };
            container.Children.Add(row);
            container.Children.Add(codeBox);
            card.Child = container;
            p.Children.Add(card);
        }

        var ruleHeader = new DockPanel { Margin = new Thickness(0, 10, 0, 4) };
        var ruleCopy = new Border
        {
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(10, 4, 10, 4),
            Background = B("#EBE5F6"),
            Cursor = Cursors.Hand
        };
        var ruleCopyLabel = new TextBlock { Text = "Copy", FontSize = 11.5, FontWeight = FontWeights.SemiBold, Foreground = B("#593493") };
        ruleCopy.Child = ruleCopyLabel;
        ruleCopy.MouseLeftButtonUp += delegate
        {
            try { Clipboard.SetText(ruleText); } catch { }
            ruleCopyLabel.Text = "Copied";
            var reset = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1400) };
            reset.Tick += delegate { reset.Stop(); ruleCopyLabel.Text = "Copy"; };
            reset.Start();
        };
        DockPanel.SetDock(ruleCopy, Dock.Right);
        ruleHeader.Children.Add(ruleCopy);
        ruleHeader.Children.Add(new TextBlock { Text = "Agent handoff rule (CLAUDE.md / AGENTS.md)", FontSize = 12, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
        p.Children.Add(ruleHeader);
        p.Children.Add(new Border
        {
            Background = B("#F1EFF5"),
            CornerRadius = new CornerRadius(7),
            Padding = new Thickness(10, 7, 10, 7),
            Child = new TextBlock
            {
                Text = ruleText,
                FontFamily = new FontFamily("Consolas"),
                FontSize = 11,
                Foreground = B("#2E2938"),
                TextWrapping = TextWrapping.Wrap
            }
        });

        p.Children.Add(new TextBlock
        {
            Text = "Click any agent row to preview its snippet. Local Windows Named Pipe only — no TCP port, no cloud, no permanent delete.",
            FontSize = 11.5,
            Foreground = B("#787283"),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 12, 0, 4)
        });
    }
}

