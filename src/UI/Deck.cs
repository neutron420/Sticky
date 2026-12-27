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
    [DllImport("user32.dll")]
    static extern int GetWindowLong(IntPtr h, int n);
    [DllImport("user32.dll")]
    static extern int SetWindowLong(IntPtr h, int n, int v);
    static Action showFan, showStrip;
    static List<Action> redraw = new List<Action>();
    static void Refresh()
    {
        foreach (var a in redraw)
            a();
    }

    static Rect Area(Forms.Screen screen, Window w)
    {
        var m = PresentationSource.FromVisual(w).CompositionTarget.TransformFromDevice;
        var r = screen.WorkingArea;
        return new Rect(m.Transform(new Point(r.Left, r.Top)), m.Transform(new Point(r.Right, r.Bottom)));
    }

    // Move only the active slots, leaving archived and pending-deletion entries intact.
    static bool MoveTab(Note moving, int target)
    {
        var items = Live().ToList();
        int source = items.IndexOf(moving);
        if (source < 0 || target < 0 || target >= items.Count || source == target) return false;
        var slots = data.Notes.Select((n,i) => new { n,i })
            .Where(x => !x.n.Archived && x.n.Removed == 0).Select(x => x.i).ToArray();
        items.RemoveAt(source);
        items.Insert(target, moving);
        for (int i=0;i<slots.Length;i++) data.Notes[slots[i]]=items[i];
        dirty=true;
        return true;
    }

    static void Deck(Forms.Screen screen)
    {
        var w = Float(14, 70);
        w.ShowActivated = false;
        w.Focusable = false;
        w.AllowDrop = true;
        decks.Add(w);
        w.SourceInitialized += delegate
        {
            var h = new WindowInteropHelper(w).Handle;
            SetWindowLong(h, -20, GetWindowLong(h, -20) | 0x08000080);
            ApplyCapturePrivacy(w);
        };
        w.DragOver += (s, e) =>
        {
            bool valid = e.Data.GetDataPresent(DataFormats.FileDrop) || e.Data.GetDataPresent(DataFormats.UnicodeText) || e.Data.GetDataPresent(DataFormats.Text);
            e.Effects = valid ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        };
        w.Drop += (s, e) =>
        {
            e.Handled = true;
            if (!Allowed())
            {
                Settings();
                return;
            }
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                var files = (string[])e.Data.GetData(DataFormats.FileDrop);
                Note first = null;
                foreach (var f in files.Where(x => x.EndsWith(".txt", StringComparison.OrdinalIgnoreCase) || x.EndsWith(".md", StringComparison.OrdinalIgnoreCase)))
                {
                    try
                    {
                        var created = new Note
                        {
                            Modified = File.GetLastWriteTimeUtc(f).Ticks,
                            Title = Path.GetFileNameWithoutExtension(f),
                            Body = NormalizeImportedTasks(File.ReadAllText(f)),
                            Tint = data.ColorChoice == 0 ? rng.Next(8) : data.ColorChoice - 1
                        };
                        data.Notes.Insert(0, created);
                        if (first == null) first = created;
                        dirty = true;
                    }
                    catch { }
                }
                if (first != null) Open(first);
                Refresh();
                reload();
                return;
            }
            string text = (e.Data.GetData(DataFormats.UnicodeText) as string) ?? (e.Data.GetData(DataFormats.Text) as string);
            if (!string.IsNullOrWhiteSpace(text))
                CreateNote("", NormalizeImportedTasks(text.Trim()));
        };
        w.Show();
        bool fan = false, drag = false, entering = false, docking = false, pressed = false, emptyStrip = false;
        Note moving = null;
        int slot = -1;
        var fold = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(128) };
        int skip = 0;
        var guides = new List<Window>();
        Action clearGuides = delegate
        {
            foreach (var g in guides)
                g.Close();
            guides.Clear();
        };
        Action highlight = delegate
        {
            var zone = Area(screen, w);
            for (int side = 0; side < 3; side++)
            {
                if (guides.Count <= side)
                {
                    var g = Float(side == 2 ? zone.Width - 32 : 5, side == 2 ? 5 : zone.Height - 32);
                    g.ShowActivated = false;
                    g.IsHitTestVisible = false;
                    g.Left = side == 0 ? zone.Right - 9 : zone.Left + (side == 2 ? 16 : 4);
                    g.Top = side == 2 ? zone.Bottom - 9 : zone.Top + 16;
                    g.Content = new Border
                    {
                        CornerRadius = new CornerRadius(3)
                    };
                    guides.Add(g);
                    g.Show();
                }

                ((Border)guides[side].Content).Background = B(side == data.Edge ? "#F0AD79FA" : "#85FFFFFF");
            }
        };
        Action paint = delegate
        {
            fold.Stop();
            var r = Area(screen, w);
            bool bottom = data.Edge == 2, left = data.Edge == 1;
            double length = bottom ? r.Width : r.Height;
            int cap = Math.Max(1, (int)((length - 145) / 72));
            var all = Live().ToList();
            skip = Math.Max(0, Math.Min(skip, all.Count - cap));
            var notes = all.Skip(skip).Take(cap).ToList();
            emptyStrip = notes.Count == 0;
            const double pad = 13;
            double span = fan ? Math.Max(108, notes.Count * 72 + 92) : (notes.Count == 0 ? 48 : notes.Count * 28 + 8);
            double thick = fan ? 88 : 11;
            double pos = Math.Max(0, Math.Min(length - span, length * data.Offset - span / 2));
            double winThick = fan ? thick : thick + pad;
            double winSpan = fan ? span : span + pad * 2;
            w.Width = bottom ? winSpan : winThick;
            w.Height = bottom ? winThick : winSpan;
            w.Left = bottom ? r.Left + pos - (fan ? 0 : pad) : left ? r.Left : r.Right - winThick;
            w.Top = bottom ? r.Bottom - winThick : r.Top + pos - (fan ? 0 : pad);
            var canvas = new Canvas
            {
                Background = fan ? B("#01000000") : Brushes.Transparent
            };
            w.Content = canvas;
            Action<UIElement, double, double> put = (el, a, b) =>
            {
                canvas.Children.Add(el);
                Canvas.SetLeft(el, bottom ? a : b);
                Canvas.SetTop(el, bottom ? b : a);
            };
            if (!fan)
            {
                var strip = new StackPanel
                {
                    Orientation = bottom ? Orientation.Horizontal : Orientation.Vertical,
                    VerticalAlignment = VerticalAlignment.Center,
                    HorizontalAlignment = HorizontalAlignment.Center
                };
                foreach (var n in notes)
                    strip.Children.Add(new Border
                    {
                        Background = B(colors[n.Tint]),
                        Width = bottom ? 22 : 5,
                        Height = bottom ? 5 : 22,
                        CornerRadius = new CornerRadius(2.5),
                        Margin = bottom ? new Thickness(3, 0, 3, 0) : new Thickness(0, 3, 0, 3)
                    });
                if (notes.Count == 0)
                    strip.Children.Add(Icons.Glyph("plus", 10, Brushes.White, 2.2));
                var pill = new Border
                {
                    Background = B("#78212746"),
                    Width = bottom ? span : thick,
                    Height = bottom ? thick : span,
                    Padding = bottom ? new Thickness(4, 0, 4, 0) : new Thickness(0, 4, 0, 4),
                    CornerRadius = bottom ? new CornerRadius(5, 5, 0, 0) : left ? new CornerRadius(0, 5, 5, 0) : new CornerRadius(5, 0, 0, 5),
                    Effect = new DropShadowEffect
                    {
                        ShadowDepth = 0,
                        BlurRadius = 13,
                        Opacity = .58,
                        Color = Color.FromRgb(16, 20, 42)
                    },
                    Child = strip
                };
                put(pill, pad, (left || bottom) ? (bottom ? pad : 0) : pad);
                return;
            }

            int i = 0;
            foreach (var n in notes)
            {
                string title = n.Label().ToUpperInvariant();
                var label = new TextBlock
                {
                    Text = title,
                    FontSize = 10,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = B("#AC251F2D"),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Width = 57,
                    TextAlignment = TextAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(9, 9, 0, 0),
                    HorizontalAlignment = HorizontalAlignment.Left
                };
                var grid = new Grid();
                grid.Children.Add(label);
                if (n.Pinned)
                {
                    grid.Children.Add(new System.Windows.Shapes.Ellipse
                    {
                        Width = 5,
                        Height = 5,
                        Fill = B("#C03B2E4E"),
                        HorizontalAlignment = HorizontalAlignment.Right,
                        VerticalAlignment = VerticalAlignment.Top,
                        Margin = new Thickness(0, 12, 10, 0)
                    });
                }
                grid.Children.Add(new System.Windows.Shapes.Line { X1 = 0, X2 = 110, Y1 = 31, Y2 = 31, Stroke = B("#442F2535"), StrokeDashArray = new DoubleCollection { 3, 3 } });
                if (!bottom)
                    grid.LayoutTransform = new RotateTransform(left ? 90 : -90);
                if (!bottom && !left)
                {
                    label.HorizontalAlignment = HorizontalAlignment.Right;
                    label.Margin = new Thickness(0, 9, 9, 0);
                }

                var tab = new Border
                {
                    Tag = n,
                    Background = B(colors[n.Tint]),
                    Width = bottom ? 105 : 80,
                    Height = bottom ? 80 : 105,
                    Child = grid,
                    CornerRadius = new CornerRadius(10),
                    Effect = Shadow(7),
                    Cursor = Cursors.Hand,
                    ToolTip = n.Label()
                };
                var tr = new TranslateTransform();
                var group = new TransformGroup();
                group.Children.Add(new RotateTransform(new[] { -1.4, 1.8, -.7, 1.1 }[i % 4]));
                group.Children.Add(tr);
                tab.RenderTransform = group;
                tab.RenderTransformOrigin = new Point(.5, .5);
                put(tab, 5 + i * 72, left ? -23 : 31);
                var axis = bottom ? TranslateTransform.YProperty : TranslateTransform.XProperty;
                if (entering && !drag) Animate(tr, axis, left ? -55 : 55, 0, 155 + Math.Min(i,7) * 10);
                if (drag && !docking && moving==n) {
                    tab.Opacity=.92;
                    Panel.SetZIndex(tab,20);
                    Animate(tr,axis,0,left?18:-18,85);
                }
                tab.MouseEnter += delegate
                {
                    Animate(tr, axis, bottom ? tr.Y : tr.X, left ? 14 : -14, 120);
                };
                tab.MouseLeave += delegate
                {
                    Animate(tr, axis, bottom ? tr.Y : tr.X, 0, 135);
                };
                tab.MouseLeftButtonUp += delegate
                {
                    if (!drag && moving == n) Open(n, true);
                };
                i++;
            }

            var tools = new StackPanel
            {
                Orientation = bottom ? Orientation.Vertical : Orientation.Horizontal
            };
            var addBtn = Icons.Button("plus", 15, "New note (right-click for templates)", Create, B("#36383B"), 26);
            addBtn.Margin = new Thickness(2);
            addBtn.MouseRightButtonUp += (s, e) =>
            {
                e.Handled = true;
                var tm = new ContextMenu();
                Action<string, Action> addItem = (caption, action) =>
                {
                    var mi = new MenuItem { Header = caption, Padding = new Thickness(10, 6, 12, 6) };
                    mi.Click += delegate { action(); };
                    tm.Items.Add(mi);
                };
                addItem("Blank note", Create);
                tm.Items.Add(new Separator());
                addItem("Daily priorities", () => CreateFromTemplate(0));
                addItem("Meeting notes", () => CreateFromTemplate(1));
                addItem("Debug scratchpad", () => CreateFromTemplate(2));
                tm.PlacementTarget = addBtn;
                tm.IsOpen = true;
            };
            var libBtn = Icons.Button("list", 15, "All notes", Library, B("#36383B"), 26);
            libBtn.Margin = new Thickness(2);
            tools.Children.Add(addBtn);
            tools.Children.Add(libBtn);
            double toolsPos = notes.Count == 0 ? 20 : i * 72 + 44;
            put(new Border { Tag = "tool", Child = tools, Background = B("#FFFDF9"), CornerRadius = new CornerRadius(9), Padding = new Thickness(2), Effect = Shadow(6) }, toolsPos, left ? 1 : 26);
        };
        redraw.Add(paint);
        paint();
        fold.Tick += delegate {
            fold.Stop();
            if(!w.IsMouseOver && !drag){fan=false;paint();}
            else paint();
        };
        if (showFan == null)
        {
            showFan = () =>
            {
                fan = true;
                paint();
            };
            showStrip = () =>
            {
                fan = false;
                paint();
            };
        }
        w.MouseEnter += delegate
        {
            if(fold.IsEnabled){paint();return;}
            if (!fan)
            {
                entering=true;
                fan = true;
                paint();
                entering=false;
            }
        };
        w.MouseWheel += (s, e) =>
        {
            if(drag)return;
            skip -= Math.Sign(e.Delta);
            paint();
        };
        Point start = new Point();
        w.PreviewMouseLeftButtonDown += (s, e) =>
        {
            start = e.GetPosition(w);
            pressed = true;
            moving = null;
            slot = -1;
            var source = e.OriginalSource as DependencyObject;
            while (source != null && source != w)
            {
                var border = source as Border;
                if (border != null && (border.Tag as string) == "tool")
                {
                    pressed = false;
                    return;
                }
                if (border != null && border.Tag is Note) { moving = (Note)border.Tag; break; }
                source = source is Visual ? VisualTreeHelper.GetParent(source) : LogicalTreeHelper.GetParent(source);
            }
            docking = moving == null || (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
        };
        w.MouseMove += (s, e) =>
        {
            if (!pressed || e.LeftButton != MouseButtonState.Pressed || (!drag && (e.GetPosition(w) - start).Length < 7))
                return;
            if(!drag){drag=true;w.CaptureMouse();}
            var p = e.GetPosition(w);
            var r = Area(screen, w);
            double x = w.Left + p.X - r.Left, y = w.Top + p.Y - r.Top;
            double across = data.Edge==2 ? p.Y-start.Y : p.X-start.X;
            if(slot<0 && Math.Abs(across)>42) docking=true;
            if(!docking){
                double along=data.Edge==2?p.X:p.Y;
                var next=Math.Max(0,Math.Min(Live().Count()-1,skip+(int)Math.Floor((along-5)/72)));
                if(next!=slot){
                    slot=next;
                    MoveTab(moving,slot);
                    int capacity=Math.Max(1,(int)(((data.Edge==2?r.Width:r.Height)-145)/72));
                    skip=Math.Max(slot-capacity+1,Math.Min(skip,slot));
                    Refresh();
                }
                return;
            }
            data.Edge = r.Height - y < Math.Min(x, r.Width - x) ? 2 : x < r.Width / 2 ? 1 : 0;
            data.Offset = Math.Max(0, Math.Min(1, data.Edge == 2 ? x / r.Width : y / r.Height));
            dirty = true;
            highlight();
            Refresh();
        };
        w.PreviewMouseLeftButtonUp += (s, e) =>
        {
            bool wasPressed = pressed;
            pressed = false;
            if (drag)
            {
                drag = false;
                clearGuides();
                e.Handled = true;
                w.ReleaseMouseCapture();
                fan = !docking;
                Refresh(); reload(); Save();
            }
            else if (wasPressed && emptyStrip && !fan)
            {
                e.Handled = true;
                Create();
            }
        };
        w.LostMouseCapture += delegate
        {
            pressed=false;
            if (drag)
            {
                drag = false;
                clearGuides();
                fan = false;
                Refresh();
            }
        };
        w.MouseRightButtonUp += delegate
        {
            Settings();
        };
        int away = 0;
        var collapseTimer = Timer(100, () =>
        {
            if (!fan || w.IsMouseOver || drag || fold.IsEnabled || (toast != null && toast.IsMouseOver))
                away = 0;
            else if (++away >= new[]
            {
                2,
                4,
                7,
                10
            }[data.Delay])
            {
                if (data.Reduced) { fan = false; paint(); return; }
                var current = (Canvas)w.Content;
                foreach (Border tab in current.Children.OfType<Border>())
                {
                    var group = tab.RenderTransform as TransformGroup;
                    if (group == null) { Animate(tab, UIElement.OpacityProperty, 1, 0, 90); continue; }
                    var tr = (TranslateTransform)group.Children[1];
                    bool horizontal = data.Edge == 2;
                    Animate(tr, horizontal ? TranslateTransform.YProperty : TranslateTransform.XProperty,
                        horizontal ? tr.Y : tr.X, data.Edge == 1 ? -65 : 65, 125);
                }
                fold.Start();
            }
        });
        w.Closed += delegate
        {
            collapseTimer.Stop();
            fold.Stop();
            clearGuides();
        };
    }
}
