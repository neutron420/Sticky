using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Markup;
using System.Windows.Documents;
using System.Windows.Media.Imaging;

partial class Sticky
{
    public sealed class LibraryRow
    {
        public Note Item {get;set;}
        public string Name {get;set;}
        public string Detail {get;set;}
        public Brush Swatch {get;set;}
    }

    static LibraryRow RowFor(Note n)
    {
        string name = n.Label().Trim();
        if (name == n.Stamp && string.IsNullOrWhiteSpace(n.Body) && n.Title == "")
            name = "Untitled note";
        return new LibraryRow {
            Item = n, Name = name, Swatch = B(colors[n.Tint]),
            Detail = (n.Archived ? "Archived  ·  " : "") + n.Stamp
        };
    }

    static void RenderPreview(TextBlock body, Note note)
    {
        body.Inlines.Clear();
        body.FontFamily = Face();
        body.FontSize = data.Size;
        body.LineHeight = data.Size * 1.52;
        if (note == null) return;
        if (string.IsNullOrWhiteSpace(note.Body))
        {
            body.Inlines.Add(new Run("Start writing…") { Foreground = B("#75272332") });
            return;
        }
        if (note.Body.Length > 48000 || note.Body.IndexOfAny(new[]{'☑','☐'}) < 0)
        {
            body.Text = note.Body;
            return;
        }
        bool first = true;
        foreach (var line in note.Body.Replace("\r\n","\n").Split('\n'))
        {
            if (!first) body.Inlines.Add(new LineBreak());
            first = false;
            bool done = line.StartsWith("☑");
            if (!done && !line.StartsWith("☐"))
            {
                body.Inlines.Add(new Run(line));
                continue;
            }
            var ink = B(done ? "#80362F3B" : "#B02D2834");
            var box = new Border {
                Width=14, Height=14, CornerRadius=new CornerRadius(4), BorderThickness=new Thickness(1.25),
                BorderBrush=ink, Margin=new Thickness(1,0,10,0)
            };
            if (done) box.Child = new System.Windows.Shapes.Path {
                Data=Geometry.Parse("M 1,4 L 3.5,6.5 L 9,1"), Stroke=B("#AC302636"), StrokeThickness=1.4,
                StrokeLineJoin=PenLineJoin.Round, VerticalAlignment=VerticalAlignment.Center,
                HorizontalAlignment=HorizontalAlignment.Center
            };
            body.Inlines.Add(new InlineUIContainer(box) { BaselineAlignment=BaselineAlignment.Center });
            var task = new Run(line.Substring(1).TrimStart());
            if (done) { task.Foreground=ink; task.TextDecorations=TextDecorations.Strikethrough; }
            body.Inlines.Add(task);
        }
    }

    static void Library()
    {
        if (library != null)
        {
            reload();
            if (library.WindowState == WindowState.Minimized) library.WindowState = WindowState.Normal;
            library.Activate();
            return;
        }
        var w = library = Dialog("Sticky  ·  Notes", 770, 465);
        w.Width = Math.Min(920, SystemParameters.WorkArea.Width);
        w.Height = Math.Min(610, SystemParameters.WorkArea.Height);
        WindowChrome.SetWindowChrome(w, new WindowChrome {
            CaptionHeight = 0, ResizeBorderThickness = new Thickness(5),
            GlassFrameThickness = new Thickness(0), CornerRadius = new CornerRadius(0),
            UseAeroCaptionButtons = false
        });
        Grid root;
        using (var stream = typeof(Sticky).Assembly.GetManifestResourceStream("Library.xaml"))
            root = (Grid)XamlReader.Load(stream);
        w.Content = root;
        Func<string,Button> button = id => (Button)root.FindName(id);
        Func<string,TextBlock> text = id => (TextBlock)root.FindName(id);
        var search = (TextBox)root.FindName("Search");
        var list = (ListBox)root.FindName("Notes");
        var paper = (Border)root.FindName("Paper");
        var filters = ((Panel)root.FindName("Filters")).Children.Cast<Button>().ToArray();
        using(var icon = System.Drawing.Icon.ExtractAssociatedIcon(System.Windows.Forms.Application.ExecutablePath))
        {
            var image = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
            image.Freeze();
            w.Icon = image;
            ((Image)root.FindName("Logo")).Source = image;
        }
        Action maximize = () => w.WindowState = w.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        button("Minimize").Content = Icons.Glyph("minus", 13, B("#514D5B"));
        button("Maximize").Content = Icons.Glyph("square", 11, B("#514D5B"));
        button("Dismiss").Content = Icons.Glyph("x", 13, B("#514D5B"));
        button("Minimize").Click += delegate { w.WindowState = WindowState.Minimized; };
        button("Maximize").Click += delegate { maximize(); };
        button("Dismiss").Click += delegate { w.Close(); };
        w.StateChanged += delegate
        {
            bool large = w.WindowState == WindowState.Maximized;
            button("Maximize").Content = Icons.Glyph(large ? "minimize-2" : "square", 11, B("#514D5B"));
            button("Maximize").ToolTip = large ? "Restore" : "Maximize";
        };
        button("NewNote").Content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children = { Icons.Glyph("plus", 13, Brushes.White, 2.2), new TextBlock { Text = "New note", Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center } }
        };
        button("NewNote").MouseRightButtonUp += (s, e) =>
        {
            e.Handled = true;
            var tm = new ContextMenu();
            Action<string, Action> addItem = (caption, action) =>
            {
                var mi = new MenuItem { Header = caption, Padding = new Thickness(10, 6, 12, 6) };
                mi.Click += delegate { w.Close(); action(); };
                tm.Items.Add(mi);
            };
            addItem("Blank note", Create);
            tm.Items.Add(new Separator());
            addItem("Daily priorities", () => CreateFromTemplate(0));
            addItem("Meeting notes", () => CreateFromTemplate(1));
            addItem("Debug scratchpad", () => CreateFromTemplate(2));
            tm.PlacementTarget = button("NewNote");
            tm.IsOpen = true;
        };
        ((Border)root.FindName("SearchIconHost")).Child = Icons.Glyph("search", 13, B("#797483"));
        button("Clear").Content = Icons.Glyph("x", 11, B("#797483"));
        button("Settings").Content = Icons.Glyph("settings", 15, B("#514D5B"));
        button("Import").Content = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Children = { Icons.Glyph("upload", 14, B("#514D5B")), new TextBlock { Text = "Import notes", Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center } }
        };
        button("Export").Content = Icons.Glyph("download", 15, B("#514D5B"));
        button("More").Content = Icons.Glyph("more", 15, B("#514D5B"));
        ((DockPanel)root.FindName("Caption")).MouseLeftButtonDown += (s,e) => {
            if (e.ClickCount == 2) maximize();
            else if(e.LeftButton == MouseButtonState.Pressed) w.DragMove();
        };
        int scope = 0;
        Func<Note[]> selected = () => list.SelectedItems.Cast<LibraryRow>().Select(x => x.Item).ToArray();
        Action open = () => {
            var n = selected().LastOrDefault();
            if (n == null) return;
            w.Close();
            Open(n);
        };
        Action create = () => { w.Close(); Create(); };
        Action update = () => {
            var rows = selected();
            var n = rows.LastOrDefault();
            bool has = n != null, blank = !has || string.IsNullOrWhiteSpace(n.Body);
            text("Title").Text = rows.Length > 1 ? rows.Length + " selected" : has ? RowFor(n).Name : "Notes";
            text("Stamp").Text = has ? RowFor(n).Detail : "Sticky";
            RenderPreview(text("Body"), n);
            ((ScrollViewer)root.FindName("Scroll")).ScrollToTop();
            paper.Background = has ? B(colors[n.Tint]) : B("#F7F5FA");
            ((StackPanel)root.FindName("Empty")).Visibility = !has ? Visibility.Visible : Visibility.Collapsed;
            text("EmptyTitle").Text = has ? "Blank note" : list.Items.Count > 0 ? "Select a note" : search.Text.Length > 0 ? "No results" : "No notes here";
            text("EmptyHint").Text = has ? "Open this note to start writing." : search.Text.Length > 0 ? "Try another search or filter." : "Choose a note or create one.";
            button("Edit").Content = blank ? "Start writing" : "Open note";
            button("Edit").IsEnabled = rows.Length == 1;
            button("Archive").IsEnabled = button("Export").IsEnabled = has;
            button("Archive").Content = has && rows.All(x => x.Archived) ? "Restore" : "Archive";
            button("Archive").ToolTip = button("Archive").Content + " selected notes";
            int words = has ? n.Body.Split((char[])null,StringSplitOptions.RemoveEmptyEntries).Count(token => token.Any(char.IsLetterOrDigit)) : 0;
            int tasks = has ? n.Body.Count(c=>c=='☐'||c=='☑') : 0;
            text("Progress").Text = tasks>0 ? n.Body.Count(c=>c=='☑')+" / "+tasks : "";
            text("Stats").Text = !has ? "" : rows.Length>1 ? "Previewing the last selection" :
                blank ? "" : words + (words == 1 ? " word" : " words");
        };
        reload = delegate {
            var previous = selected().LastOrDefault();
            for (int i=0;i<filters.Length;i++) {
                filters[i].Background = i==scope ? B("#E9E1FA") : Brushes.Transparent;
                filters[i].Foreground = i==scope ? B("#593493") : B("#625D6D");
                filters[i].FontWeight = i==scope ? FontWeights.SemiBold : FontWeights.Normal;
            }
            var matches = data.Notes.Where(n=> n.Removed == 0 &&
                (scope==0 || scope==1&&!n.Archived || scope==2&&n.Archived || scope==3&&n.Body.IndexOfAny(new[]{'☐','☑'})>=0) &&
                (n.Label()+" "+n.Stamp+" "+n.Body).IndexOf(search.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0)
                .OrderBy(n=>n.Archived).Select(RowFor).ToArray();
            list.ItemsSource = matches;
            list.SelectedItem = matches.FirstOrDefault(x=>x.Item==previous) ?? matches.FirstOrDefault();
            text("Count").Text = matches.Length + (matches.Length==1 ? " note" : " notes");
            button("SelectAll").IsEnabled = matches.Length>0;
            update();
        };
        foreach(var filter in filters)
            filter.Click += delegate { scope = Array.IndexOf(filters,filter); reload(); };
        list.SelectionChanged += delegate { update(); };
        list.MouseDoubleClick += (s,e) => {
            if (ItemsControl.ContainerFromElement(list,e.OriginalSource as DependencyObject) is ListBoxItem) open();
        };
        paper.MouseLeftButtonDown += (s,e) => { if(e.ClickCount==2 && selected().Length==1)open(); };
        button("Edit").Click += delegate { open(); };
        button("NewNote").Click += delegate { create(); };
        button("Settings").Click += delegate { Settings(); };
        button("Import").Click += delegate { ImportFiles(); };
        button("SelectAll").Click += delegate { list.SelectAll(); };
        button("Export").Click += delegate { Export(selected()); };
        button("Archive").Click += delegate {
            Note[] notes = selected();
            bool archive = !notes.All(x=>x.Archived);
            foreach(var n in notes) {
                if (archive) { n.Pinned = false; CloseSpecificNote(n, false); }
                n.Archived=archive;
                n.Touch();
            }
            dirty=true;
            Refresh();
            reload();
        };
        button("More").Click += delegate {
            var popup = new ContextMenu { PlacementTarget=button("More"), Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom };
            var notes = selected();
            Action<string,bool,Action> add = (caption,enabled,action) => {
                var item=new MenuItem{Header=caption,IsEnabled=enabled,Padding=new Thickness(10,6,12,6)};
                if (caption.StartsWith("Delete"))item.Foreground=B("#AC343B");
                item.Click+=delegate{action();};
                popup.Items.Add(item);
            };
            add("Duplicate",notes.Length==1,()=>Duplicate(notes[0]));
            add("Carry over unchecked tasks",notes.Length==1 && notes[0].Body.Contains("☐"),()=>{var next=CarryOverTasks(notes[0]); if(next!=null)w.Close();});
            var tmpl = new MenuItem { Header = "New from template", Padding = new Thickness(10, 6, 12, 6) };
            Action<string, int> addT = (label, kind) =>
            {
                var mi = new MenuItem { Header = label, Padding = new Thickness(10, 6, 12, 6) };
                mi.Click += delegate { w.Close(); CreateFromTemplate(kind); };
                tmpl.Items.Add(mi);
            };
            addT("Daily priorities", 0);
            addT("Meeting notes", 1);
            addT("Debug scratchpad", 2);
            popup.Items.Add(tmpl);
            add("Export all notes…",true,()=>Export(data.Notes.Where(n=>n.Removed==0)));
            popup.Items.Add(new Separator());
            add(notes.Length>1?"Delete selected notes":"Delete note",notes.Length>0,()=>{foreach(var note in notes)Remove(note);});
            popup.IsOpen=true;
        };
        search.TextChanged += delegate {
            text("Hint").Visibility=search.Text.Length==0?Visibility.Visible:Visibility.Hidden;
            button("Clear").Visibility=search.Text.Length==0?Visibility.Collapsed:Visibility.Visible;
            reload();
        };
        button("Clear").Visibility=Visibility.Collapsed;
        button("Clear").Click+=delegate{search.Clear();search.Focus();};
        search.IsKeyboardFocusedChanged+=delegate{((Border)root.FindName("Field")).BorderBrush=B(search.IsKeyboardFocused?"#AD95DF":"#E1DEE8");};
        w.PreviewKeyDown+=(s,e)=>{
            if(e.Key==Key.Escape){if(search.Text.Length>0)search.Clear();else w.Close();}
            else if(e.Key==Key.Enter&&(search.IsKeyboardFocused||list.IsKeyboardFocusWithin)&&selected().Length==1)open();
            else if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.F){search.Focus();search.SelectAll();}
            else if(Keyboard.Modifiers==ModifierKeys.Control&&e.Key==Key.N)create();
            else return;
            e.Handled=true;
        };
        w.Closed+=delegate{library=null;reload=delegate{};};
        reload();
        w.Show();
        search.Focus();
    }
}
