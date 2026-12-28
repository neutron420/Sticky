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
    static void Capture(Window w, string name)
    {
        w.UpdateLayout();
        var root = (FrameworkElement)w.Content;
        var img = new System.Windows.Media.Imaging.RenderTargetBitmap((int)root.ActualWidth, (int)root.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        img.Render(root);
        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(img));
        using (var file = File.Create(name + ".png"))
            encoder.Save(file);
    }

    static void CaptureMenu(ContextMenu menu,string name)
    {
        menu.UpdateLayout();
        if(menu.ActualWidth<160 || menu.ActualHeight<100) throw new Exception("Menu not rendered: "+name);
        var img=new System.Windows.Media.Imaging.RenderTargetBitmap((int)menu.ActualWidth,(int)menu.ActualHeight,96,96,PixelFormats.Pbgra32);
        img.Render(menu);
        var png=new System.Windows.Media.Imaging.PngBitmapEncoder();
        png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(img));
        using(var file=File.Create(name+".png"))png.Save(file);
        menu.IsOpen=false;
    }
    static void Test()
    {
        if (new Data().McpAllowWrite) throw new Exception("MCP must default to read-only");
        if (!Allowed())
        {
            Create();
            if (data.Notes.Count != 0)
                throw new Exception("Creation unlocked");
            var old = new Note
            {
                Body = "Existing"
            };
            data.Notes.Add(old);
            OpenAtLaunch(false, false);
            if (preferences == null || !preferences.IsVisible)
                throw new Exception("Settings Licence did not open on launch when unactivated");
            preferences.Close();
            Open(old);
            body.Text = "Edited";
            if (old.Body != "Edited")
                throw new Exception("Existing locked");
            data.McpEnabled = true;
            data.McpAllowWrite = true;
            string paidMcp = HandleMcpJsonRpc("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/call\",\"params\":{\"name\":\"create_note\",\"arguments\":{\"title\":\"Blocked\",\"body\":\"Hi\"}}}", false);
            if (!paidMcp.Contains("\"isError\":true"))
                throw new Exception("Paid MCP create_note was not gated: " + paidMcp);
            var calls = new List<string>();
            testPolar = (method,payload) => {
                calls.Add(method);
                if (method == "validate")
                    return new Dictionary<string, object> { {"status", payload["key"]=="sample" ? "granted" : "revoked"} };
                if (method == "activate")
                    return new Dictionary<string, object> { {"id", "test-pc"} };
                if (method != "deactivate" || payload["activation_id"]!="test-pc")
                    throw new Exception("Incorrect deactivation request");
                return null;
            };
            try { ChangeActivation("invalid").GetAwaiter().GetResult(); throw new Exception("Bad key accepted"); }
            catch (InvalidOperationException) { }
            ChangeActivation("sample").GetAwaiter().GetResult();
            license = null;
            LoadLicense();
            if (!Allowed() || license.Id!="test-pc") throw new Exception("Activation was not restored");
            ChangeActivation("").GetAwaiter().GetResult();
            if (Allowed() || File.Exists(file) || string.Join(",",calls)!="validate,validate,activate,deactivate")
                throw new Exception("Paid activation sequence");
            File.WriteAllText("paid-test.txt", "Passed " + DateTime.Now);
            return;
        }

        foreach (var title in new[]
        {
            "System",
            "Write",
            "Topics",
            "Build",
            "Read",
            "Today"
        }

        )
            data.Notes.Insert(0, new Note { Title = title, Tint = new[] { 7, 5, 7, 2, 0, 7 }[data.Notes.Count] });
        showStrip();
        var stripDeck = decks[0];
        stripDeck.UpdateLayout();
        var stripCanvas = (Canvas)stripDeck.Content;
        var backdrop = new DrawingVisual();
        using (var dc = backdrop.RenderOpen())
        {
            dc.DrawRectangle(B("#9DA2F4"), null, new Rect(0, 0, stripDeck.Width, stripDeck.Height));
        }
        var stripBmp = new System.Windows.Media.Imaging.RenderTargetBitmap((int)stripDeck.Width, (int)stripDeck.Height, 96, 96, PixelFormats.Pbgra32);
        stripBmp.Render(backdrop);
        stripBmp.Render(stripCanvas);
        var stripEnc = new System.Windows.Media.Imaging.PngBitmapEncoder();
        stripEnc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(stripBmp));
        using (var output = File.Create("strip.png"))
            stripEnc.Save(output);
        showFan();
        var deck = decks[0];
        deck.UpdateLayout();
        var cv = (Canvas)deck.Content;
        foreach (UIElement el in cv.Children)
            el.RenderTransform = Transform.Identity;
        var shot = new System.Windows.Media.Imaging.RenderTargetBitmap((int)deck.Width, (int)deck.Height, 96, 96, PixelFormats.Pbgra32);
        shot.Render(deck);
        var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
        enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(shot));
        using (var output = File.Create("tabs.png"))
            enc.Save(output);
        data.Notes.Clear();
        Create();
        body.Text = "Pick up the prints\r\nSend final artwork";
        body.CaretIndex = 0;
        Checklist(false);
        if (!active.Body.StartsWith("☐") || !Save() || json.Deserialize<Data>(File.ReadAllText(db)).Notes.First().Body != active.Body)
            throw new Exception("Save failed");
        editor.UpdateLayout();
        var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap((int)editor.Width, (int)editor.Height, 96, 96, PixelFormats.Pbgra32);
        ((Border)editor.Content).BeginAnimation(UIElement.OpacityProperty, null);
        ((Border)editor.Content).RenderTransform = Transform.Identity;
        editor.UpdateLayout();
        var overlay = (TaskOverlay)((Grid)body.Parent).Children[1];
        Action renderTask = delegate { editor.UpdateLayout(); bmp.Render(editor); };
        Checklist(true);
        renderTask();
        if (overlay.StrikeCount != 1) throw new Exception("Checked task missing strike: "+overlay.StrikeCount);
        Checklist(true);
        renderTask();
        if (overlay.StrikeCount != 0) throw new Exception("Unchecked task still crossed out");
        body.Text = "☑ dxgdfd\r\n☑ hjjgvjg";
        body.CaretIndex = body.Text.Length;
        body.SelectedText = "\r\n☐ jkkghh";
        renderTask();
        if (overlay.BoxCount != 3 || overlay.StrikeCount != 2)
            throw new Exception("Checklist lost box or strike after Enter: boxes=" + overlay.BoxCount + " strikes=" + overlay.StrikeCount);
        body.Text = "☑ " + string.Concat(Enumerable.Repeat("finish the artwork ", 5)) + "\r\n☐ Next";
        renderTask();
        if (overlay.StrikeCount < 2) throw new Exception("Missing wrapped strike");
        body.Text = "☑ Pick up the prints\r\n☐ Send final artwork";
        body.CaretIndex = body.Text.Length;
        renderTask();
        var headerStatus = (Border)((DockPanel)((DockPanel)((Border)editor.Content).Child).Children[0]).Children[3];
        if (!(headerStatus.Child is TextBlock) || ((TextBlock)headerStatus.Child).Text != "1/2")
            throw new Exception("Editor task counter mismatch");
        if (active.Label() != "Pick up the prints")
            throw new Exception("Checkbox prefix leaked into label: " + active.Label());
        var titled = new Note { Title = "☐ Keep explicit", Body = "Body" };
        if (titled.Label() != "☐ Keep explicit")
            throw new Exception("Explicit title altered");
        if (NormalizeImportedTasks("- [ ] a\n- [x] b\n- [X] c") != "☐ a\n☑ b\n☑ c")
            throw new Exception("Import task normalization failed");
        var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
        png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
        using (var stream = File.Create("preview.png"))
            png.Save(stream);
        var demo = new[] {
            new Note{Title="Friday errands", Body="☑ Pick up the prints\r\n☐ Drop off the parcel\r\n☐ Buy coffee beans", Stamp="27 Dec 2026 · 10:32", Tint=2},
            new Note{Title="Reading list", Stamp="26 Dec 2026 · 19:15", Tint=4},
            new Note{Title="Ideas for the studio", Stamp="25 Dec 2026 · 14:05", Tint=0},
            new Note{Stamp="24 Dec 2026 · 09:40", Tint=7},
            new Note{Title="Meeting notes", Archived=true, Stamp="23 Dec 2026 · 16:20", Tint=3}
        };
        data.Notes.InsertRange(0,demo);
        Library();
        Settings();
        Capture(library, "library");
        var view=(Grid)library.Content;
        var more=(Button)view.FindName("More");
        more.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        CaptureMenu(more.ContextMenu,"menu-actions");
        var chooser=TemplateMenu((Button)view.FindName("NewNote"),library);
        chooser.IsOpen=true;
        CaptureMenu(chooser,"menu-templates");
        var search=(TextBox)view.FindName("Search");
        var rows=(ListBox)view.FindName("Notes");
        search.Text="parcel";
        if(rows.Items.Count!=1)throw new Exception("Search failed");
        search.Text="unmatched-query";
        if(rows.Items.Count!=0)throw new Exception("Empty search failed");
        search.Clear();
        rows.SelectedIndex=3;
        Capture(library,"library-blank");
        rows.SelectAll();
        if(rows.SelectedItems.Count!=6)throw new Exception("Selection failed");
        library.Close();
        foreach(var n in demo)data.Notes.Remove(n);
        var nav = (StackPanel)((DockPanel)preferences.Content).Children[0];
        foreach (var button in nav.Children.OfType<Button>())
        {
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Capture(preferences, "settings-" + button.Tag);
        }
        navigateSettings("Templates");
        var scroll=(ScrollViewer)((DockPanel)preferences.Content).Children[2];
        var templatePage=(StackPanel)((StackPanel)scroll.Content).Children[1];
        var pickerRow=(DockPanel)templatePage.Children[0];
        ((Button)pickerRow.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var fields=templatePage.Children.OfType<Border>().Select(x=>(TextBox)x.Child).ToArray();
        fields[0].Text="Project check";
        fields[1].Text="Review {iso}";
        fields[2].Text="- [ ] Validate";
        templatePage.Children.OfType<CheckBox>().Single().IsChecked=true;
        var actions=templatePage.Children.OfType<DockPanel>().Last();
        ((Button)actions.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var persisted=ReadLibrary(db);
        if(persisted.Templates.Count!=1 || persisted.Templates[0].Name!="Project check" ||
            persisted.DefaultTemplate!=persisted.Templates[0].Id)throw new Exception("Template editor save failed");
        templatePage.Children.OfType<CheckBox>().Single().IsChecked=false;
        ((Button)actions.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        data.Templates.Clear();

        Archive();
        if (Live().Any())
            throw new Exception("Archive failed");
        for (int i = 0; i < 3; i++)
        {
            data.Edge = i;
            Refresh();
        }

        var item = data.Notes.First();
        item.Removed = DateTime.UtcNow.AddSeconds(10).Ticks;
        dirty = true;
        Save();
        data = ReadLibrary(db);
        Expire();
        if (data.Notes.Count != 1)
            throw new Exception("Undo interval lost");
        data.Notes.First().Removed = DateTime.UtcNow.AddSeconds(-1).Ticks;
        Expire();
        if (data.Notes.Count != 0)
            throw new Exception("Delete did not expire");
        var peerA = data = new Data
        {
            Sync = true,
            SyncPath = folder
        };
        data.Notes.Add(new Note { Body = "Base" });
        SyncNow();
        var peerB = data = new Data
        {
            Sync = true,
            SyncPath = folder
        };
        SyncNow();
        if (data.Notes.Count != 1 || data.Notes[0].Body != "Base")
            throw new Exception("Initial sync failed");
        data.Notes[0].Body = "B";
        SyncNow();
        data = peerA;
        data.Notes[0].Body = "A";
        SyncNow();
        if (!data.Notes.Any(x => x.Body == "A") || !data.Notes.Any(x => x.Body == "B"))
            throw new Exception("Conflict lost");
        SyncNow();
        data = peerB;
        SyncNow();
        SyncNow();
        if (data.Notes.Count != 2)
            throw new Exception("Conflict duplicated: " + data.Notes.Count);
        // Exercise the actual dispatch table without reserving the user's system hotkeys.
        data = new Data();
        if (Keys() != "NLAHO" || !data.Hotkeys) throw new Exception("Shortcut defaults");
        commands[0]();
        var original = active;
        if (original == null || !editor.IsVisible) throw new Exception("New shortcut");
        body.Text = "First task\r\n☑ Second task";
        body.CaretIndex = 0;
        Checklist(false);
        if (body.Text != "☐ First task\r\n☑ Second task") throw new Exception("Checklist insertion");
        Checklist(true);
        if (body.Text != "☑ First task\r\n☑ Second task") throw new Exception("Checkbox toggle");
        commands[1]();
        if (library == null || !library.IsVisible) throw new Exception("Library shortcut");
        library.Close();
        commands[3]();
        if (!hidden || editor.IsVisible || decks.Any(d => d.IsVisible))
            throw new Exception("Hide shortcut: hidden=" + hidden + " editorVis=" + (editor != null && editor.IsVisible) + " inOpen=" + openEditors.ContainsValue(editor) + " openCount=" + openEditors.Count + " deckVis=" + decks.Count(d => d.IsVisible));
        commands[3]();
        if (hidden || !editor.IsVisible || decks.Any(d => !d.IsVisible)) throw new Exception("Show shortcut");
        commands[0]();
        Open(original);
        CloseNote();
        commands[4]();
        if (active != original) throw new Exception("Reopen shortcut");
        commands[2]();
        if (!original.Archived || active != null) throw new Exception("Archive shortcut");
        if (LocalShortcut(ModifierKeys.Control,Key.Q)!=(Action)Quit ||
            LocalShortcut(ModifierKeys.Control,Key.OemComma)!=(Action)Settings ||
            LocalShortcut(ModifierKeys.Alt,Key.Q)!=null) throw new Exception("Local commands");
        var one=new Note{Title="One",Modified=100};
        var two=new Note{Title="Two",Modified=100};
        var three=new Note{Title="Three",Modified=100};
        data=new Data{Notes=new List<Note>{one,original,two,three}};
        if(!MoveTab(three,0) || !Live().SequenceEqual(new[]{three,one,two}) ||
            data.Notes[1]!=original || MoveTab(original,1)) throw new Exception("Tab order");
        if(!Save() || ReadLibrary(db).Notes[0].Id!=three.Id)throw new Exception("Saved order");
        MergeNotes(new Data{Notes=new List<Note>{
            new Note{Id=two.Id,Title="Newer",Modified=200},
            new Note{Id=one.Id,Title="Older",Modified=50}
        }});
        if(data.Notes.Count!=4||data.Notes[0]!=two||two.Title!="Newer"||one.Title!="One")
            throw new Exception("Library merge");
        Refresh();
        Remove(three);
        if(toast==null||!toast.IsVisible)throw new Exception("Missing undo");
        three.Removed=0;
        one.Body=string.Concat(Enumerable.Repeat("☐ A long note with a line of text\r\n",1500))+"Last line";
        Open(one,true);
        editor.UpdateLayout();
        if(body.CaretIndex!=body.Text.Length || !body.IsKeyboardFocusWithin && !body.IsFocused)
            throw new Exception("Long note focus or caret");
        body.AppendText(" edited");
        if(!Save()||ReadLibrary(db).Notes.First(x=>x.Id==one.Id).Body!=one.Body)
            throw new Exception("Long note round trip");
        data.Sync = false;
        data.SyncPath = @"C:\Temp\Sticky";
        if (SyncStatusText() != @"Off · C:\Temp\Sticky")
            throw new Exception("Sync status label wrong when disabled: " + SyncStatusText());
        data.SyncPath = "";
        if (SyncStatusText() != "Off")
            throw new Exception("Empty sync status wrong");
        data.Hotkeys = true;
        hotkeyBound[3] = false;
        if (!HotkeyLabel("Hide notes", 3).EndsWith("(busy)"))
            throw new Exception("Busy hotkey label lost");
        data.Notes.Clear();
        hidden = true;
        RebuildDecks();
        if (decks.Count != Forms.Screen.AllScreens.Length || decks.Any(d => d.IsVisible))
            throw new Exception("RebuildDecks failed while hidden");
        hidden = false;
        RebuildDecks();
        showFan();
        decks[0].UpdateLayout();
        if (decks[0].Width < 108 && decks[0].Height < 108)
            throw new Exception("Empty deck fan too narrow");
        // Test v0.4.0 additions
        foreach (var ag in new[] { "claude", "codex", "antigravity", "grok", "devin" }) if (Icons.AgentLogo(ag) == null) throw new Exception("Missing logo: " + ag);
        if (Icons.Glyph("pin", 14, Brushes.Black) == null)
            throw new Exception("Lucide icon failed");
        var linkText = "Visit https://example.com/docs. Thanks!";
        if (TaskOverlay.UrlAtIndex(linkText, 8) != "https://example.com/docs")
            throw new Exception("URL detection failed");
        if (TaskOverlay.UrlAtIndex("file:///C:/secret.txt", 3) != null)
            throw new Exception("Unsafe URL scheme accepted");
        if (IsValidationSuccess(new Dictionary<string, object> { { "valid", false }, { "status", "granted" } }))
            throw new Exception("Invalid key accepted");
        if (IsValidationSuccess(new Dictionary<string, object> { { "valid", true }, { "status", "revoked" } }))
            throw new Exception("Revoked key accepted");
        if (!IsValidationSuccess(new Dictionary<string, object> { { "valid", true }, { "status", "granted" } }))
            throw new Exception("Valid key rejected");
        if (!DeviceLabel().StartsWith("Windows"))
            throw new Exception("Device label unexpected: " + DeviceLabel());
        string cipher = EncryptSyncPayload("secret-note", "hunter2-pass");
        if (!cipher.StartsWith(SyncEncPrefix) || DecryptSyncPayload(cipher, "hunter2-pass") != "secret-note")
            throw new Exception("Sync encryption round-trip failed");
        bool badPassRejected = false;
        try { DecryptSyncPayload(cipher, "wrong-pass"); } catch (IOException) { badPassRejected = true; }
        if (!badPassRejected)
            throw new Exception("Wrong sync passphrase accepted");
        string pruneRoot = Path.Combine(folder, "prune-test");
        Directory.CreateDirectory(pruneRoot);
        var keptNote = new Note { Version = "currentver" };
        data.Notes.Add(keptNote);
        data.SyncRetentionDays = 7;
        string keepFile = Path.Combine(pruneRoot, "currentver.sticky");
        string oldFile = Path.Combine(pruneRoot, "oldver.sticky");
        File.WriteAllText(keepFile, "{}");
        File.WriteAllText(oldFile, "{}");
        File.SetLastWriteTimeUtc(keepFile, DateTime.UtcNow.AddDays(-20));
        File.SetLastWriteTimeUtc(oldFile, DateTime.UtcNow.AddDays(-20));
        if (PruneSyncHistory(pruneRoot) != 1 || !File.Exists(keepFile) || File.Exists(oldFile))
            throw new Exception("Sync pruning failed");
        data.Notes.Clear();
        foreach (var openN in openNotes.Values.ToList()) CloseSpecificNote(openN, false);
        var dayNote = CreateNote("Monday", "☑ Done task\r\n☐ Open task 1\r\n☐ Open task 2");
        dayNote.Pinned = true;
        Open(dayNote);
        var carried = CarryOverTasks(dayNote);
        if (carried == null || !dayNote.Archived || carried.Body != "☐ Open task 1\r\n☐ Open task 2")
            throw new Exception("CarryOverTasks failed");
        carried.Pinned = true;
        var tmpl = CreateFromTemplateCheck();
        if (openEditors.Count < 2)
            throw new Exception("Pinned note did not stay open beside new note: " + openEditors.Count);
        foreach (var openN in openNotes.Values.ToList()) CloseSpecificNote(openN, false);
        data.HideFromCapture = true;
        ApplyAllCapturePrivacy();
        data.HideFromCapture = false;
        ApplyAllCapturePrivacy();
        if (tmpl == null)
            throw new Exception("Template creation failed");
        // Test v0.5.1 MCP server, guardrails, and Named Pipe round-trip
        data = new Data();
        foreach (var openN in openNotes.Values.ToList()) CloseSpecificNote(openN, false);
        string initRes = HandleMcpJsonRpc("{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"initialize\"}", false);
        if (!initRes.Contains("2024-11-05") || !initRes.Contains("0.5.1"))
            throw new Exception("MCP initialize failed: " + initRes);
        string listToolsRes = HandleMcpJsonRpc("{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"tools/list\"}", false);
        foreach (var toolName in new[] { "list_notes", "search_notes", "get_note", "create_note", "append_note", "toggle_task", "archive_note" })
            if (!listToolsRes.Contains(toolName))
                throw new Exception("MCP missing tool: " + toolName);
        string disabledRes = HandleMcpJsonRpc("{\"jsonrpc\":\"2.0\",\"id\":3,\"method\":\"tools/call\",\"params\":{\"name\":\"list_notes\",\"arguments\":{}}}", false);
        if (!disabledRes.Contains("\"isError\":true"))
            throw new Exception("MCP allowed call while disabled");
        data.McpEnabled = true;
        data.McpAllowWrite = false;
        string roRes = HandleMcpJsonRpc("{\"jsonrpc\":\"2.0\",\"id\":4,\"method\":\"tools/call\",\"params\":{\"name\":\"create_note\",\"arguments\":{\"body\":\"Blocked\"}}}", false);
        if (!roRes.Contains("\"isError\":true"))
            throw new Exception("MCP allowed write in read-only mode");
        data.McpAllowWrite = true;
        data.McpAnimate = false;
        data.McpFocusOnCreate = false;
        string createRes = HandleMcpJsonRpc("{\"jsonrpc\":\"2.0\",\"id\":5,\"method\":\"tools/call\",\"params\":{\"name\":\"create_note\",\"arguments\":{\"title\":\"Landing page final review\",\"due\":\"Tomorrow 10:00 AM\",\"color\":\"lavender\",\"pin\":true,\"body\":\"☐ Check pricing copy\"}}}", true);
        if (createRes.Contains("\"isError\":true") || data.Notes.Count != 1 || openEditors.Count != 0)
            throw new Exception("MCP create_note failed or stole focus: " + createRes);
        var createdMcp = data.Notes[0];
        if (!createdMcp.Pinned || createdMcp.Tint != 4 || !createdMcp.Body.StartsWith("Due: Tomorrow 10:00 AM"))
            throw new Exception("MCP create_note metadata mismatch");
        string appendRes = HandleMcpJsonRpc("{\"jsonrpc\":\"2.0\",\"id\":6,\"method\":\"tools/call\",\"params\":{\"name\":\"append_note\",\"arguments\":{\"id\":\"" + createdMcp.Id + "\",\"text\":\"Test mobile spacing\",\"as_tasks\":true}}}", true);
        if (appendRes.Contains("\"isError\":true") || !createdMcp.Body.Contains("☐ Test mobile spacing"))
            throw new Exception("MCP append_note failed: " + appendRes);
        string toggleRes = HandleMcpJsonRpc("{\"jsonrpc\":\"2.0\",\"id\":7,\"method\":\"tools/call\",\"params\":{\"name\":\"toggle_task\",\"arguments\":{\"id\":\"" + createdMcp.Id + "\",\"task_text\":\"pricing\",\"done\":true}}}", true);
        if (toggleRes.Contains("\"isError\":true") || !createdMcp.Body.Contains("☑ Check pricing copy"))
            throw new Exception("MCP toggle_task failed: " + toggleRes);
        string searchRes = HandleMcpJsonRpc("{\"jsonrpc\":\"2.0\",\"id\":8,\"method\":\"tools/call\",\"params\":{\"name\":\"search_notes\",\"arguments\":{\"query\":\"landing page\"}}}", true);
        if (!searchRes.Contains(createdMcp.Id))
            throw new Exception("MCP search_notes failed");
        string getRes = HandleMcpJsonRpc("{\"jsonrpc\":\"2.0\",\"id\":9,\"method\":\"tools/call\",\"params\":{\"name\":\"get_note\",\"arguments\":{\"title\":\"Landing page\"}}}", true);
        if (!getRes.Contains("Test mobile spacing"))
            throw new Exception("MCP get_note failed");
        StartMcpServer();
        string pipeRes;
        try
        {
            var task = System.Threading.Tasks.Task.Run(() => CallMcpPipe("{\"jsonrpc\":\"2.0\",\"id\":10,\"method\":\"tools/call\",\"params\":{\"name\":\"list_notes\",\"arguments\":{\"scope\":\"active\"}}}", 3000));
            var frame = new DispatcherFrame();
            var deadline = DateTime.UtcNow.AddSeconds(7);
            var timer = Timer(25, () => { if (task.IsCompleted || DateTime.UtcNow >= deadline) frame.Continue = false; });
            try { Dispatcher.PushFrame(frame); }
            finally { timer.Stop(); }
            if (!task.IsCompleted) throw new Exception("MCP pipe deadline exceeded");
            pipeRes = task.GetAwaiter().GetResult();
        }
        finally { StopMcpServer(); }
        if (!pipeRes.Contains(createdMcp.Id))
            throw new Exception("MCP Named Pipe round-trip failed: " + pipeRes);
        string archRes = HandleMcpJsonRpc("{\"jsonrpc\":\"2.0\",\"id\":11,\"method\":\"tools/call\",\"params\":{\"name\":\"archive_note\",\"arguments\":{\"id\":\"" + createdMcp.Id + "\"}}}", true);
        if (archRes.Contains("\"isError\":true") || !createdMcp.Archived)
            throw new Exception("MCP archive_note failed");
        data.McpAnimate = true;
        data.Reduced = false;
        string animCreate = HandleMcpJsonRpc("{\"jsonrpc\":\"2.0\",\"id\":12,\"method\":\"tools/call\",\"params\":{\"name\":\"create_note\",\"arguments\":{\"title\":\"Live stream test\",\"body\":\"☐ First step\"}}}", true);
        if (animCreate.Contains("\"isError\":true") || openEditors.Count != 1)
            throw new Exception("MCP animated create_note did not open smoothly");
        var animNote = data.Notes[0];
        if (!animatingNotes.Contains(animNote.Id))
            throw new Exception("MCP live stream did not start");
        FinishStream(animNote.Id);
        if (animatingNotes.Contains(animNote.Id) || openBodies[animNote.Id].Text != animNote.Body)
            throw new Exception("MCP FinishStream failed");
        using (var hk = new HwndSource(MakeHotkeyParameters()))
        {
            if (IsWindowVisible(hk.Handle))
                throw new Exception("StickyHotkeys window is visible!");
        }
        CloseSpecificNote(animNote, false);
        using (AcquireStoreLock())
        {
            var contended = System.Threading.Tasks.Task.Run(() => {
                try { using (AcquireStoreLock(75)) return false; }
                catch (TimeoutException) { return true; }
            });
            if (!contended.Result) throw new Exception("Storage lock timeout ignored");
        }
        string savedPath = db;
        string savedBody = animNote.Body;
        int savedCount = data.Notes.Count;
        try
        {
            db = Path.Combine(savedPath,"invalid-child.json");
            foreach (var op in new[] { "create_note", "append_note", "toggle_task", "archive_note" })
            {
                string request = json.Serialize(new { jsonrpc="2.0", id=15, method="tools/call",
                    @params=new { name=op, arguments=new { id=animNote.Id, title="Unwritable", body="Test", text="extra", task_text="First step" } } });
                var reply = HandleMcpJsonRpc(request,false);
                if (!reply.Contains("could not save") || data.Notes.Count!=savedCount ||
                    animNote.Body!=savedBody || animNote.Archived) throw new Exception("Failed MCP rollback: "+op+" "+reply);
            }
        }
        finally { db = savedPath; }
        data = new Data();
        data.Notes.Add(new Note { Archived=true });
        OpenAtLaunch(false,false);
        if (library==null || !library.IsVisible || data.Notes.Count!=1) throw new Exception("Archived-only startup");
        library.Close();
        data.Resume=false;
        OpenAtLaunch(false,false);
        if (library!=null) throw new Exception("Startup preference ignored");
        RevealLibrary();
        if (library==null || !library.IsVisible) throw new Exception("Second launch visibility");
        library.Close();
        data=new Data();
        var custom=new NoteTemplate{Name="Review",Title="Review {iso}",Body="- [ ] Read the plan"};
        data.Templates.Add(custom);
        data.DefaultTemplate=custom.Id;
        dirty=true;
        if(!Save())throw new Exception("Template save");
        data=ReadLibrary(db);
        Create();
        if(active.Title!="Review "+DateTime.Now.ToString("yyyy-MM-dd") || active.Body!="☐ Read the plan")
            throw new Exception("Template default or checkbox expansion");
        CloseSpecificNote(active,false);
        FromTemplate(null);
        if(active.Body!="" || active.Title!="")throw new Exception("Blank override");
        var asm = System.Reflection.Assembly.GetExecutingAssembly();
        foreach (var res in new[] { "PatrickHand-Regular.ttf", "OFL.txt", "User-Guide.md" })
            if (asm.GetManifestResourceStream(res) == null) throw new Exception("Missing embedded resource: " + res);
        var guidePath = EnsureEmbeddedAsset("User-Guide.md", Path.Combine(folder, "User-Guide.md"), true);
        if (guidePath == null || !File.Exists(guidePath) || new FileInfo(guidePath).Length < 100)
            throw new Exception("Embedded user guide extraction failed");
        data.Font = 0;
        cachedHandFont = null;
        if (!Face().Source.Contains("Patrick Hand")) throw new Exception("Embedded font resolution failed: " + Face().Source);
        if (Directory.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets")))
            throw new Exception("Test directory should not contain external assets folder");
        File.WriteAllText("test-result.txt", "Passed " + DateTime.Now);
    }
    static Note CreateFromTemplateCheck()
    {
        CreateFromTemplate(0);
        var n0 = active;
        if (n0 == null || !n0.Body.Contains("☐")) throw new Exception("Template 0 failed");
        CreateFromTemplate(1);
        var n1 = active;
        if (n1 == null || !n1.Body.Contains("Agenda")) throw new Exception("Template 1 failed");
        CreateFromTemplate(2);
        var n2 = active;
        if (n2 == null || !n2.Body.Contains("Symptom")) throw new Exception("Template 2 failed");
        return n2;
    }
}
