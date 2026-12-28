using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

partial class Sticky
{
    static string[] fonts =
    {
        "Patrick Hand",
        "Segoe UI",
        "Georgia",
        "Consolas",
        "Calibri",
        "Verdana"
    };
    static readonly Style ThinScrollBar = CreateThinScrollBar();

    static Style CreateThinScrollBar()
    {
        const string xaml =
            "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' TargetType='ScrollBar'>" +
            "<Setter Property='Width' Value='6'/>" +
            "<Setter Property='Background' Value='Transparent'/>" +
            "<Setter Property='Template'><Setter.Value>" +
            "<ControlTemplate TargetType='ScrollBar'>" +
            "<Track Name='PART_Track' Orientation='Vertical' IsDirectionReversed='True'>" +
            "<Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0'/></Track.DecreaseRepeatButton>" +
            "<Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'>" +
            "<Border Background='#3626232E' CornerRadius='3' Margin='1,2'/>" +
            "</ControlTemplate></Thumb.Template></Thumb></Track.Thumb>" +
            "<Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0'/></Track.IncreaseRepeatButton>" +
            "</Track></ControlTemplate></Setter.Value></Setter></Style>";
        return (Style)XamlReader.Parse(xaml);
    }

    static FontFamily cachedHandFont;

    static string EnsureEmbeddedAsset(string resourceName, string targetPath, bool alwaysRefresh = false)
    {
        var asm = System.Reflection.Assembly.GetExecutingAssembly();
        using (var stream = asm.GetManifestResourceStream(resourceName))
        {
            if (stream == null) return null;
            if (!alwaysRefresh && File.Exists(targetPath) && new FileInfo(targetPath).Length == stream.Length)
                return targetPath;
            string dir = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string tmp = targetPath + "." + Process.GetCurrentProcess().Id + ".tmp";
            try
            {
                using (var file = File.Create(tmp)) stream.CopyTo(file);
                if (File.Exists(targetPath))
                {
                    if (alwaysRefresh && File.ReadAllBytes(targetPath).SequenceEqual(File.ReadAllBytes(tmp)))
                        return targetPath;
                    File.Delete(targetPath);
                }
                File.Move(tmp, targetPath);
            }
            catch
            {
                if (!File.Exists(targetPath)) throw;
            }
            finally
            {
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
            }
            return targetPath;
        }
    }

    static FontFamily Face()
    {
        if (data.Font != 0) return new FontFamily(fonts[data.Font]);
        if (cachedHandFont != null) return cachedHandFont;
        try
        {
            string fontDir = Path.Combine(folder, "assets");
            string fontPath = EnsureEmbeddedAsset("PatrickHand-Regular.ttf", Path.Combine(fontDir, "PatrickHand-Regular.ttf"));
            EnsureEmbeddedAsset("OFL.txt", Path.Combine(fontDir, "OFL.txt"));
            if (fontPath != null && File.Exists(fontPath))
            {
                string baseUri = fontDir.EndsWith("\\") ? fontDir : fontDir + "\\";
                cachedHandFont = new FontFamily(new Uri(baseUri, UriKind.Absolute), "./#Patrick Hand");
                return cachedHandFont;
            }
        }
        catch { }
        string localAssets = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets");
        if (File.Exists(Path.Combine(localAssets, "PatrickHand-Regular.ttf")))
            return cachedHandFont = new FontFamily(new Uri(AppDomain.CurrentDomain.BaseDirectory), "./assets/#Patrick Hand");
        return new FontFamily("Segoe UI");
    }

    static void SyncPrimaryEditor()
    {
        var last = openEditors.LastOrDefault();
        if (last.Value == null)
        {
            editor = null;
            active = null;
            body = null;
        }
        else
        {
            editor = last.Value;
            active = openNotes[last.Key];
            body = openBodies[last.Key];
        }
    }

    static readonly Dictionary<string, DispatcherTimer> streamTimers = new Dictionary<string, DispatcherTimer>();
    static readonly Dictionary<string, string> streamTargets = new Dictionary<string, string>();
    static readonly HashSet<string> animatingNotes = new HashSet<string>();

    static void FinishStream(string noteId)
    {
        if (noteId == null || !streamTimers.ContainsKey(noteId))
            return;
        var timer = streamTimers[noteId];
        string full = streamTargets[noteId];
        streamTimers.Remove(noteId);
        streamTargets.Remove(noteId);
        timer.Stop();
        if (openBodies.ContainsKey(noteId) && openNotes.ContainsKey(noteId))
        {
            var tb = openBodies[noteId];
            var note = openNotes[noteId];
            tb.Text = full;
            tb.CaretIndex = tb.Text.Length;
            tb.ScrollToEnd();
            UpdateEditorHeader(openEditors[noteId], note, tb);
        }
        animatingNotes.Remove(noteId);
    }

    static void StreamNoteBody(Note n, string startText, string fullText)
    {
        if (n == null || !openBodies.ContainsKey(n.Id))
            return;
        FinishStream(n.Id);
        if (data.Reduced || startText.Length >= fullText.Length || !fullText.StartsWith(startText, StringComparison.Ordinal))
        {
            var doneBox = openBodies[n.Id];
            doneBox.Text = fullText;
            doneBox.CaretIndex = doneBox.Text.Length;
            doneBox.ScrollToEnd();
            UpdateEditorHeader(openEditors[n.Id], n, doneBox);
            return;
        }
        animatingNotes.Add(n.Id);
        streamTargets[n.Id] = fullText;
        var tb = openBodies[n.Id];
        int pos = startText.Length;
        tb.Text = startText;
        tb.CaretIndex = pos;
        tb.ScrollToEnd();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(18) };
        streamTimers[n.Id] = timer;
        timer.Tick += delegate
        {
            if (!openBodies.ContainsKey(n.Id))
            {
                FinishStream(n.Id);
                return;
            }
            int step = Math.Min(3, fullText.Length - pos);
            int next = pos + step;
            if (next < fullText.Length && fullText[next - 1] == '\r' && fullText[next] == '\n')
                next++;
            pos = next;
            tb.Text = fullText.Substring(0, pos);
            tb.CaretIndex = pos;
            tb.ScrollToEnd();
            UpdateEditorHeader(openEditors[n.Id], n, tb);
            if (pos >= fullText.Length)
                FinishStream(n.Id);
        };
        timer.Start();
    }

    static int CheckboxIndexAtPoint(TextBox t, Point point)
    {
        if (t == null || t.Text.Length == 0)
            return -1;
        int k = t.GetCharacterIndexFromPoint(point, false);
        if (k > 0 && "☐☑".Contains(t.Text[k - 1]))
        {
            Rect prev = t.GetRectFromCharacterIndex(k - 1, true);
            if (!prev.IsEmpty && point.Y >= prev.Top && point.Y <= prev.Bottom && point.X <= prev.Right + 2)
                k--;
        }
        if (k >= 0 && k < t.Text.Length && "☐☑".Contains(t.Text[k]))
        {
            Rect a = t.GetRectFromCharacterIndex(k, false);
            Rect b = t.GetRectFromCharacterIndex(k, true);
            if (!a.IsEmpty && !b.IsEmpty && point.Y >= a.Top && point.Y <= a.Bottom && point.X >= a.Left - 2 && point.X <= b.Right + 2)
                return k;
        }
        return -1;
    }

    static void AnimateTaskLineAt(Note n, int lineStartCharIndex)
    {
        if (n == null || !openBodies.ContainsKey(n.Id))
            return;
        var grid = openBodies[n.Id].Parent as Grid;
        if (grid != null && grid.Children.Count > 1 && grid.Children[1] is TaskOverlay)
            ((TaskOverlay)grid.Children[1]).AnimateLineCheck(lineStartCharIndex);
    }

    static void CloseSpecificNote(Note n, bool animate = false)
    {
        if (n == null || !openEditors.ContainsKey(n.Id))
            return;
        FinishStream(n.Id);
        var old = openEditors[n.Id];
        openEditors.Remove(n.Id);
        openNotes.Remove(n.Id);
        openBodies.Remove(n.Id);
        if (editor == old)
            SyncPrimaryEditor();
        if (animate && !data.Reduced)
        {
            Animate(old, UIElement.OpacityProperty, 1, 0, 125);
            var tr = new TranslateTransform();
            old.RenderTransformOrigin = new Point(.5, .5);
            ((Border)old.Content).RenderTransform = tr;
            Animate(tr, data.Edge == 2 ? TranslateTransform.YProperty : TranslateTransform.XProperty, 0, data.Edge == 1 ? -52 : 52, 130);
            var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(140) };
            timer.Tick += delegate { timer.Stop(); old.Close(); };
            timer.Start();
        }
        else
        {
            old.Close();
        }
        Refresh();
    }

    static void CloseNote()
    {
        if (active != null)
            CloseSpecificNote(active, true);
    }

    static void Archive()
    {
        if (active != null)
        {
            var target = active;
            target.Archived = true;
            target.Pinned = false;
            target.Touch();
            dirty = true;
            CloseSpecificNote(target, true);
            reload();
        }
    }

    static Note CarryOverTasks(Note source)
    {
        if (source == null)
            return null;
        var uncheckedLines = source.Body.Replace("\r\n", "\n").Split('\n')
            .Where(line => line.TrimStart().StartsWith("☐"))
            .Select(line => line.TrimEnd())
            .ToList();
        if (uncheckedLines.Count == 0)
            return null;
        if (!Allowed())
        {
            Settings();
            return null;
        }
        string baseTitle = source.Title != "" ? source.Title : source.Label();
        if (baseTitle == source.Stamp)
            baseTitle = "";
        string nextTitle = baseTitle != "" ? baseTitle + " · " + DateTime.Now.ToString("MMM d") : "";
        string nextBody = string.Join("\r\n", uncheckedLines);
        source.Archived = true;
        source.Pinned = false;
        source.Touch();
        CloseSpecificNote(source, false);
        var created = CreateNote(nextTitle, nextBody, source.Tint);
        reload();
        return created;
    }

    static void UpdateEditorHeader(Window w, Note n, TextBox noteBody)
    {
        if (w == null || n == null || noteBody == null) return;
        var panel = (DockPanel)((Border)w.Content).Child;
        var top = (DockPanel)panel.Children[0];
        if (top.Children.Count < 4) return;
        var status = (Border)top.Children[3];
        if (failed)
        {
            status.Child = new TextBlock
            {
                Text = "Not saved · retrying",
                FontSize = 11,
                Foreground = B("#AE2525"),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            return;
        }
        int total = n.Body.Count(c => c == '☐' || c == '☑');
        if (total == 0)
        {
            status.Child = null;
            return;
        }
        int done = n.Body.Count(c => c == '☑');
        status.Child = new TextBlock
        {
            Text = done + "/" + total,
            FontSize = 11,
            Foreground = noteBody.Foreground,
            Opacity = .6,
            Margin = new Thickness(0, 0, 4, 0),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false
        };
    }

    static void ShowSaveWarning(bool visible)
    {
        foreach (var pair in openEditors)
            UpdateEditorHeader(pair.Value, openNotes[pair.Key], openBodies[pair.Key]);
    }

    static void PaintNotePaper(Window w, Note n, TextBox noteBody)
    {
        if (w == null || n == null || noteBody == null)
            return;
        bool dark = data.Adaptive && Convert.ToInt32(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) ?? 1) == 0;
        var paper = (Border)w.Content;
        var rgb = ((SolidColorBrush)B(colors[n.Tint])).Color;
        paper.Background = dark ? new SolidColorBrush(Color.FromRgb((byte)(rgb.R / 4), (byte)(rgb.G / 4), (byte)(rgb.B / 4))) : B(colors[n.Tint]);
        noteBody.Foreground = dark ? Brushes.White : B("#1E2424");
        var panel = (DockPanel)paper.Child;
        var top = (DockPanel)panel.Children[0];
        Icons.SetStroke((Border)top.Children[0], noteBody.Foreground);
        ((TextBox)top.Children[1]).Foreground = noteBody.Foreground;
        if (top.Children.Count > 2 && top.Children[2] is Border)
        {
            var pinBtn = (Border)top.Children[2];
            pinBtn.Opacity = n.Pinned ? 1 : .42;
            pinBtn.ToolTip = n.Pinned ? "Unpin note (replaces on tab switch)" : "Pin note (keep open alongside others)";
            Icons.SetStroke(pinBtn, noteBody.Foreground, n.Pinned ? noteBody.Foreground : Brushes.Transparent);
        }
        var foot = (DockPanel)panel.Children[1];
        var dots = (StackPanel)foot.Children[0];
        var checklist = (Border)dots.Children[8];
        Icons.SetStroke(checklist, noteBody.Foreground);
        checklist.Background = B(dark ? "#19FFFFFF" : "#0D000000");
        if (foot.Children.Count > 2)
        {
            var trash = foot.Children[2] as Border;
            if (trash != null)
                Icons.SetStroke(trash, B(dark ? "#E39286" : "#94493F"));
        }
        if (panel.Children.Count > 2 && panel.Children[2] is Border)
        {
            var findBar = (Border)panel.Children[2];
            findBar.Background = B(dark ? "#20FFFFFF" : "#12000000");
            var findRow = findBar.Child as DockPanel;
            if (findRow != null)
            {
                if (findRow.Children.Count > 0 && findRow.Children[0] is Viewbox)
                {
                    var vb = (Viewbox)findRow.Children[0];
                    var c = (Canvas)vb.Child;
                    ((System.Windows.Shapes.Path)c.Children[0]).Stroke = noteBody.Foreground;
                }
                foreach (var child in findRow.Children.OfType<Border>())
                    Icons.SetStroke(child, noteBody.Foreground);
                foreach (var child in findRow.Children.OfType<TextBlock>())
                    child.Foreground = noteBody.Foreground;
                foreach (var child in findRow.Children.OfType<TextBox>())
                    child.Foreground = noteBody.Foreground;
            }
        }
        UpdateEditorHeader(w, n, noteBody);
        if (noteBody.Parent is Grid && ((Grid)noteBody.Parent).Children.Count > 1)
            ((UIElement)((Grid)noteBody.Parent).Children[1]).InvalidateVisual();
    }

    static void PaintPaper()
    {
        foreach (var pair in openEditors)
        {
            openBodies[pair.Key].FontFamily = Face();
            openBodies[pair.Key].FontSize = data.Size;
            PaintNotePaper(pair.Value, openNotes[pair.Key], openBodies[pair.Key]);
        }
    }

    static void Checklist(bool toggle)
    {
        if (body == null)
            return;
        int at = body.CaretIndex;
        string s = body.Text;
        int line = at == 0 ? 0 : s.LastIndexOf('\n', at - 1) + 1;
        bool box = line < s.Length && "☐☑".Contains(s[line]);
        body.Select(line, box ? 1 : 0);
        body.SelectedText = box ? (s[line] == '☐' ? "☑" : "☐") : "☐ ";
        body.CaretIndex = box ? at : at + 2;
        body.Focus();
    }

    static void Open(Note n, bool fromTab = false, bool anchorToEdge = false)
    {
        if (n == null)
            return;
        if (hidden)
            Toggle();
        if (openEditors.ContainsKey(n.Id))
        {
            var existingWin = openEditors[n.Id];
            var existingBody = openBodies[n.Id];
            editor = existingWin;
            active = n;
            body = existingBody;
            existingWin.Show();
            if (!anchorToEdge)
            {
                existingWin.Activate();
                existingBody.Focus();
            }
            return;
        }
        bool hadAny = openEditors.Count > 0;
        var toReplace = openNotes.Where(pair => !pair.Value.Pinned).Select(pair => pair.Value).ToList();
        bool switching = toReplace.Count > 0;
        foreach (var oldNote in toReplace)
            CloseSpecificNote(oldNote, false);
        int pinnedCount = openEditors.Count;

        var w = editor = Float(data.W, data.H);
        active = n;
        data.LastId = n.Id;
        dirty = true;
        w.Topmost = data.Above;
        w.MinWidth = 338;
        w.MinHeight = 186;
        var panel = new DockPanel { Margin = new Thickness(10, 6, 10, 7) };
        var card = new Border
        {
            Margin = new Thickness(13),
            CornerRadius = new CornerRadius(13),
            BorderBrush = B("#40242A30"),
            BorderThickness = new Thickness(1),
            Background = B(colors[n.Tint]),
            Effect = Shadow(15),
            Child = panel
        };
        w.Content = card;

        TextBox t = null;
        var top = new DockPanel { Height = 31, Background = Brushes.Transparent };
        top.Children.Add(Icons.Button("x", 13, "Close · Esc", () => CloseSpecificNote(n, true), B("#1E2424"), 24));
        var title = new TextBox
        {
            Text = n.Title == "" ? n.Stamp : n.Title,
            FontWeight = FontWeights.SemiBold,
            FontSize = 12,
            Width = 154,
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        title.TextChanged += delegate
        {
            n.Title = title.Text;
            n.Touch();
            dirty = true;
            Refresh();
        };
        title.PreviewKeyDown += (s, e) =>
        {
            if (e.Key == Key.Enter && t != null)
            {
                e.Handled = true;
                t.Focus();
            }
        };
        top.Children.Add(title);
        var pinButton = Icons.Button("pin", 12.5, "Pin note", delegate
        {
            n.Pinned = !n.Pinned;
            n.Touch();
            dirty = true;
            PaintNotePaper(w, n, t);
            Refresh();
        }, B("#1E2424"), 22);
        DockPanel.SetDock(pinButton, Dock.Right);
        top.Children.Add(pinButton);
        top.Children.Add(new Border { Background = Brushes.Transparent, Cursor = Cursors.SizeAll });
        top.MouseLeftButtonDown += delegate
        {
            if (Mouse.LeftButton == MouseButtonState.Pressed)
                w.DragMove();
        };
        DockPanel.SetDock(top, Dock.Top);
        panel.Children.Add(top);

        var foot = new DockPanel();
        DockPanel.SetDock(foot, Dock.Bottom);
        panel.Children.Add(foot);
        var palette = new StackPanel { Orientation = Orientation.Horizontal };
        foot.Children.Add(palette);
        var checklistBtn = Icons.Button("list-checks", 14, "Toggle checklist (Ctrl+Enter)", () => { body = t; Checklist(false); }, B("#1E2424"), 23);
        checklistBtn.Margin = new Thickness(6, 0, 0, 0);
        Action recolor = null;
        recolor = delegate
        {
            palette.Children.Clear();
            card.Background = B(colors[n.Tint]);
            for (int i = 0; i < 8; i++)
            {
                int index = i;
                var dot = new Border
                {
                    Background = B(colors[i]),
                    CornerRadius = new CornerRadius(4),
                    Width = 15,
                    Height = 15,
                    Margin = new Thickness(3),
                    BorderBrush = B(i == n.Tint ? "#85252A27" : "#12000000"),
                    BorderThickness = new Thickness(i == n.Tint ? 1.4 : .6),
                    Cursor = Cursors.Hand
                };
                dot.MouseLeftButtonDown += (s, e) =>
                {
                    e.Handled = true;
                    n.Tint = index;
                    n.Touch();
                    dirty = true;
                    recolor();
                    PaintNotePaper(w, n, t);
                    Refresh();
                };
                palette.Children.Add(dot);
            }
            palette.Children.Add(checklistBtn);
        };

        var grip = new Thumb
        {
            Width = 10,
            Height = 12,
            Opacity = .08,
            Cursor = Cursors.SizeNWSE,
            VerticalAlignment = VerticalAlignment.Bottom
        };
        grip.DragDelta += (s, e) =>
        {
            w.Width = data.W = Math.Max(w.MinWidth, w.ActualWidth + e.HorizontalChange);
            w.Height = data.H = Math.Max(w.MinHeight, w.ActualHeight + e.VerticalChange);
            dirty = true;
        };
        DockPanel.SetDock(grip, Dock.Right);
        foot.Children.Add(grip);
        var del = Icons.Button("trash", 14, "Delete", () => Remove(n), B("#94493F"), 24);
        DockPanel.SetDock(del, Dock.Right);
        foot.Children.Add(del);
        foot.Children.Add(new Border());

        // Inline Find Bar (Ctrl+F), hidden until invoked.
        var findInput = new TextBox
        {
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
            FontSize = 12,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        var findCount = new TextBlock
        {
            FontSize = 11,
            Opacity = .65,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 0, 4, 0)
        };
        List<int> matches = new List<int>();
        int matchIdx = -1;
        Action<int> jumpMatch = delta =>
        {
            if (matches.Count == 0 || t == null) return;
            matchIdx = (matchIdx + delta + matches.Count) % matches.Count;
            int pos = matches[matchIdx];
            t.Select(pos, findInput.Text.Length);
            int lineIdx = t.GetLineIndexFromCharacterIndex(pos);
            if (lineIdx >= 0) t.ScrollToLine(lineIdx);
            findCount.Text = (matchIdx + 1) + "/" + matches.Count;
        };
        Action runFind = () =>
        {
            matches.Clear();
            matchIdx = -1;
            string q = findInput.Text;
            if (q.Length == 0 || t == null) { findCount.Text = ""; return; }
            int at = 0;
            while ((at = t.Text.IndexOf(q, at, StringComparison.OrdinalIgnoreCase)) >= 0)
            {
                matches.Add(at);
                at += Math.Max(1, q.Length);
            }
            if (matches.Count == 0) { findCount.Text = "0/0"; return; }
            jumpMatch(1);
        };
        var findBar = new Border
        {
            Visibility = Visibility.Collapsed,
            CornerRadius = new CornerRadius(7),
            Margin = new Thickness(2, 2, 2, 4),
            Padding = new Thickness(8, 3, 4, 3)
        };
        var findRow = new DockPanel();
        var searchGlyph = Icons.Glyph("search", 12, B("#1E2424"));
        ((FrameworkElement)searchGlyph).Margin = new Thickness(0, 0, 6, 0);
        DockPanel.SetDock(searchGlyph, Dock.Left);
        findRow.Children.Add(searchGlyph);
        var findClose = Icons.Button("x", 11, "Close find · Esc", () => { findBar.Visibility = Visibility.Collapsed; t.Focus(); }, B("#1E2424"), 20);
        var findDown = Icons.Button("chevron-down", 12, "Next · Enter", () => jumpMatch(1), B("#1E2424"), 20);
        var findUp = Icons.Button("chevron-up", 12, "Previous · Shift+Enter", () => jumpMatch(-1), B("#1E2424"), 20);
        DockPanel.SetDock(findClose, Dock.Right);
        DockPanel.SetDock(findDown, Dock.Right);
        DockPanel.SetDock(findUp, Dock.Right);
        DockPanel.SetDock(findCount, Dock.Right);
        findRow.Children.Add(findClose);
        findRow.Children.Add(findDown);
        findRow.Children.Add(findUp);
        findRow.Children.Add(findCount);
        findRow.Children.Add(findInput);
        findBar.Child = findRow;
        findInput.TextChanged += delegate { runFind(); };
        findInput.PreviewKeyDown += (s, e) =>
        {
            if (e.Key == Key.Enter || e.Key == Key.F3)
            {
                e.Handled = true;
                jumpMatch((Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? -1 : 1);
            }
            else if (e.Key == Key.Escape)
            {
                e.Handled = true;
                findBar.Visibility = Visibility.Collapsed;
                t.Focus();
            }
        };
        DockPanel.SetDock(findBar, Dock.Top);
        panel.Children.Add(findBar);

        t = body = new TextBox
        {
            Text = n.Body,
            FontFamily = Face(),
            FontSize = data.Size,
            Foreground = B("#1E2424"),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0),
            Padding = new Thickness(3, 6, 6, 5),
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        t.Resources.Add(typeof(ScrollBar), ThinScrollBar);
        var writing = new Grid();
        writing.Children.Add(t);
        var overlay = new TaskOverlay(t, card) { ReducedMotion = () => data.Reduced };
        writing.Children.Add(overlay);
        panel.Children.Add(writing);
        Action openFind = () =>
        {
            findBar.Visibility = Visibility.Visible;
            if (t.SelectionLength > 0 && t.SelectedText.IndexOf('\n') < 0)
                findInput.Text = t.SelectedText;
            findInput.Focus();
            findInput.SelectAll();
            runFind();
        };
        EditorMenu(t, n, openFind);
        recolor();

        openEditors[n.Id] = w;
        openNotes[n.Id] = n;
        openBodies[n.Id] = t;

        string shownLabel = n.Label();
        t.TextChanged += delegate
        {
            if (animatingNotes.Contains(n.Id))
                return;
            n.Body = t.Text;
            n.Touch();
            dirty = true;
            UpdateEditorHeader(w, n, t);
            if (n.Title == "")
            {
                string next = n.Label();
                if (next != shownLabel)
                {
                    shownLabel = next;
                    Refresh();
                }
            }
        };
        t.MouseMove += (s, e) =>
        {
            var point = e.GetPosition(t);
            if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
            {
                int idx = t.GetCharacterIndexFromPoint(point, false);
                if (TaskOverlay.UrlAtIndex(t.Text, idx) != null)
                {
                    t.Cursor = Cursors.Hand;
                    return;
                }
            }
            t.Cursor = CheckboxIndexAtPoint(t, point) >= 0 ? Cursors.Arrow : Cursors.IBeam;
        };
        t.PreviewMouseLeftButtonDown += (s, e) =>
        {
            FinishStream(n.Id);
            var point = e.GetPosition(t);
            if ((Keyboard.Modifiers & ModifierKeys.Control) != 0)
            {
                int urlIdx = t.GetCharacterIndexFromPoint(point, false);
                string url = TaskOverlay.UrlAtIndex(t.Text, urlIdx);
                if (url != null)
                {
                    e.Handled = true;
                    try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
                    catch (Exception ex) { MessageBox.Show(ex.Message, "Could not open link"); }
                    return;
                }
            }
            int k = CheckboxIndexAtPoint(t, point);
            if (k >= 0)
            {
                e.Handled = true;
                bool checking = t.Text[k] == '☐';
                t.Focus();
                t.Select(k, 1);
                t.SelectedText = checking ? "☑" : "☐";
                t.CaretIndex = k + (k + 1 < t.Text.Length && t.Text[k + 1] == ' ' ? 2 : 1);
                if (checking)
                    overlay.AnimateLineCheck(k);
            }
        };
        t.SelectionChanged += delegate
        {
            int index = t.CaretIndex;
            if (t.SelectionLength != 0 || index < 1 || index >= t.Text.Length || t.Text[index] != ' ') return;
            if ((index == 1 || t.Text[index - 2] == '\n') && "☐☑".Contains(t.Text[index - 1]))
                t.CaretIndex = Keyboard.IsKeyDown(Key.Left) ? index - 1 : index + 1;
        };
        t.PreviewKeyDown += (s, e) =>
        {
            FinishStream(n.Id);
            if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
            {
                openFind();
                e.Handled = true;
                return;
            }
            if (e.Key == Key.F3 && findBar.Visibility == Visibility.Visible)
            {
                jumpMatch((Keyboard.Modifiers & ModifierKeys.Shift) != 0 ? -1 : 1);
                e.Handled = true;
                return;
            }
            if ((e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.Control) || (e.Key == Key.T && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift)))
            {
                body = t;
                Checklist(true);
                e.Handled = true;
                return;
            }

            int k = t.CaretIndex;
            if (e.Key == Key.Enter && Keyboard.Modifiers == ModifierKeys.None && data.ContinueTasks && t.SelectionLength == 0 && k >= 2)
            {
                int start = t.Text.LastIndexOf('\n', k - 1) + 1;
                if (k - start >= 2 && "☐☑".Contains(t.Text[start]) && t.Text[start + 1] == ' ')
                {
                    if (k == start + 2)
                    {
                        t.Select(start, 2);
                        t.SelectedText = "";
                    }
                    else
                    {
                        t.SelectedText = "\r\n☐ ";
                        t.CaretIndex = k + 4;
                    }

                    e.Handled = true;
                    return;
                }
            }

            if (e.Key == Key.Delete && t.SelectionLength == 0 && k < t.Text.Length && "☐☑".Contains(t.Text[k]))
            {
                t.Select(k, k + 1 < t.Text.Length && t.Text[k + 1] == ' ' ? 2 : 1);
                t.SelectedText = "";
                e.Handled = true;
                return;
            }
            if (e.Key == Key.Back && t.SelectionLength == 0 && k >= 2 && "☐☑".Contains(t.Text[k - 2]) && t.Text[k - 1] == ' ')
            {
                t.Select(k - 2, 2);
                t.SelectedText = "";
                e.Handled = true;
                return;
            }

            if (e.Key == Key.Space && k >= 2 && (k == 2 || t.Text[k - 3] == '\n') && t.Text.Substring(k - 2, 2) == "[]")
            {
                t.Select(k - 2, 2);
                t.SelectedText = "☐ ";
                t.CaretIndex = k;
                e.Handled = true;
            }
        };
        w.PreviewKeyDown += (s, e) =>
        {
            if (e.Key == Key.Escape)
            {
                if (findBar.Visibility == Visibility.Visible)
                    findBar.Visibility = Visibility.Collapsed;
                else
                    CloseSpecificNote(n, true);
                e.Handled = true;
            }
        };
        w.Activated += delegate
        {
            if (!openEditors.ContainsKey(n.Id) || openEditors[n.Id] != w)
                return;
            editor = w;
            active = n;
            body = t;
            data.LastId = n.Id;
        };
        w.SourceInitialized += delegate
        {
            ApplyCapturePrivacy(w);
            var r = Area(Forms.Screen.FromPoint(Forms.Cursor.Position), w);
            var p = PresentationSource.FromVisual(w).CompositionTarget.TransformFromDevice.Transform(new Point(Forms.Cursor.Position.X, Forms.Cursor.Position.Y));
            if (anchorToEdge)
            {
                // Predictable placement right beside the edge strip for AI/MCP notes.
                double targetX = data.Edge == 2 ? r.Left + (r.Width - w.Width) * data.Offset : data.Edge == 1 ? r.Left + 44 : r.Right - w.Width - 44;
                double targetY = data.Edge == 2 ? r.Bottom - w.Height - 44 : r.Top + (r.Height - w.Height) * data.Offset;
                w.Left = Math.Max(r.Left, Math.Min(r.Right - w.Width, targetX));
                w.Top = Math.Max(r.Top, Math.Min(r.Bottom - w.Height, targetY));
            }
            else
            {
                w.Left = Math.Max(r.Left, Math.Min(r.Right - w.Width, data.Edge == 2 ? p.X - w.Width / 2 : data.Edge == 1 ? r.Left + 50 : r.Right - w.Width - 50));
                w.Top = Math.Max(r.Top, Math.Min(r.Bottom - w.Height, data.Edge == 2 ? r.Bottom - w.Height - 50 : p.Y - 44));
                if (!fromTab && r.Contains(new Point(data.X + 25, data.Y + 25)))
                {
                    w.Left = Math.Min(data.X, r.Right - w.Width);
                    w.Top = Math.Min(data.Y, r.Bottom - w.Height);
                }
            }
            if (pinnedCount > 0 && hadAny)
            {
                double shift = 28 * Math.Min(pinnedCount, 5);
                w.Left = Math.Max(r.Left, w.Left - shift);
                w.Top = Math.Max(r.Top, Math.Min(r.Bottom - w.Height, w.Top + shift));
            }
        };
        var slide = new TranslateTransform();
        card.RenderTransform = slide;
        if (!switching) Animate(slide, data.Edge == 2 ? TranslateTransform.YProperty : TranslateTransform.XProperty, data.Edge == 1 ? -90 : 90, 0, 215);
        if (!switching) Animate(card, UIElement.OpacityProperty, 0, 1, 150);
        w.LocationChanged += delegate
        {
            if (w.IsVisible && pinnedCount == 0)
            {
                data.X = w.Left;
                data.Y = w.Top;
                dirty = true;
            }
        };
        w.Closed += delegate
        {
            FinishStream(n.Id);
            openEditors.Remove(n.Id);
            openNotes.Remove(n.Id);
            openBodies.Remove(n.Id);
            if (editor == w)
                SyncPrimaryEditor();
            Refresh();
        };
        PaintNotePaper(w, n, t);
        w.Show();
        if (!anchorToEdge)
        {
            w.Activate();
            t.Focus();
        }
        t.CaretIndex = t.Text.Length;
        t.ScrollToEnd();
    }
}
