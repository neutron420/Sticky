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
    static Window preferences;
    static string StoragePointer
    {
        get
        {
            return Path.Combine(folder, "location.txt");
        }
    }

    static void ResolveStorage()
    {
        if (!File.Exists(StoragePointer))
            return;
        string target = File.ReadAllText(StoragePointer);
        if (File.Exists(target))
        {
            db = target;
            return;
        }

        if (MessageBox.Show("Your custom library is unavailable. Use the default library instead? Cancel to quit and reconnect the folder.", "Sticky", MessageBoxButton.OKCancel) != MessageBoxResult.OK)
            throw new IOException("Reconnect your notes folder to continue.");
        File.Delete(StoragePointer);
    }

    static void ChooseStorage(bool reset)
    {
        try
        {
            string dest = folder;
            if (!reset)
                using (var picker = new Forms.FolderBrowserDialog
                {
                    Description = "Choose a local, private folder. For shared folders use Sync."
                }

                )
                {
                    if (picker.ShowDialog() != Forms.DialogResult.OK)
                        return;
                    dest = picker.SelectedPath;
                    if (dest.StartsWith(@"\\") || new[]
                    {
                        "OneDrive",
                        "Dropbox",
                        "iCloudDrive",
                        "Google Drive"
                    }.Any(part => dest.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0))
                    {
                        MessageBox.Show("Choose a local folder. Use the Sync tab for cloud storage.");
                        return;
                    }
                }

            string path = Path.Combine(dest, "notes.json");
            if (string.Equals(path, db, StringComparison.OrdinalIgnoreCase) || !Save())
                return;
            Directory.CreateDirectory(folder);
            if (File.Exists(path))
            {
                if (!reset)
                {
                    MessageBox.Show("A library already exists here. Merge it or choose an empty folder.");
                    return;
                }

                File.Move(path, path + ".previous-" + DateTime.UtcNow.Ticks);
            }

            File.Copy(db, path, false);
            ReadLibrary(path);
            if (reset)
                File.Delete(StoragePointer);
            else
                File.WriteAllText(StoragePointer, path);
            db = path;
            preferences.Close();
            Settings();
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "Library location");
        }
    }

    static void LibraryOptions(StackPanel page)
    {
        Action<string,string,string,Action> row=(name,description,label,click)=>{
            var line=new DockPanel{Margin=new Thickness(0,7,0,12)};
            var button=Soft(label,click);
            button.VerticalAlignment=VerticalAlignment.Center;
            DockPanel.SetDock(button,Dock.Right);
            line.Children.Add(button);
            var detail=new StackPanel{Margin=new Thickness(0,0,14,0)};
            detail.Children.Add(new TextBlock{Text=name,FontWeight=FontWeights.SemiBold});
            detail.Children.Add(new TextBlock{Text=description,FontSize=12,Foreground=B("#746D81"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,3,0,0)});
            line.Children.Add(detail);page.Children.Add(line);
        };
        row("Notes folder",isTestMode ? @"%LOCALAPPDATA%\Sticky" : Path.GetDirectoryName(db),"Show folder",()=>{
            Directory.CreateDirectory(Path.GetDirectoryName(db));
            System.Diagnostics.Process.Start("explorer.exe", "\"" + Path.GetDirectoryName(db) + "\"");
        });
        var folderActions=new StackPanel{Orientation=Orientation.Horizontal};
        folderActions.Children.Add(Soft("Change folder…",()=>ChooseStorage(false)));
        var reset=Soft("Restore default",()=>ChooseStorage(true));
        reset.Margin=new Thickness(8,0,0,0);
        reset.IsEnabled=File.Exists(StoragePointer);
        folderActions.Children.Add(reset);
        page.Children.Add(folderActions);
        page.Children.Add(new Border{Height=1,Background=B("#EBE9EF"),Margin=new Thickness(0,22,0,14)});
        row("Import notes","Add Markdown or plain text files.","Import…",ImportFiles);
        row("Export all notes","Save each note as a Markdown file.","Export…",()=>Export(data.Notes.Where(n=>n.Removed==0)));
        row("Merge a library","Combine an existing Sticky library with this one.","Merge…",MergeLibrary);
        row("Back up Sticky","Save notes, templates and preferences in a JSON file.","Save backup…",() =>
        {
            var d = new Microsoft.Win32.SaveFileDialog
            {
                FileName = "Sticky-" + DateTime.Now.ToString("yyyy-MM-dd"),
                Filter = "Sticky JSON backup|*.json"
            };
            if (d.ShowDialog() == true && Save())
                try
                {
                    File.Copy(db, d.FileName, false);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message);
                }
        });
    }

    static void Option(StackPanel page, string label, bool enabled, Action<bool> setter)
    {
        var option = new CheckBox
        {
            Content = label,
            IsChecked = enabled,
            Margin = new Thickness(0, 12, 0, 0)
        };
        option.Click += delegate
        {
            setter(option.IsChecked == true);
            dirty = true;
        };
        page.Children.Add(option);
    }

    static void Pick(StackPanel page, string title, string[] values, int initial, Action<int> changed)
    {
        page.Children.Add(new TextBlock { Text = title, Margin = new Thickness(0, 13, 0, 5), FontWeight = FontWeights.SemiBold });
        var select = new ComboBox
        {
            ItemsSource = values,
            SelectedIndex = initial,
            Padding = new Thickness(6)
        };
        select.SelectionChanged += delegate
        {
            changed(select.SelectedIndex);
            dirty = true;
        };
        page.Children.Add(select);
    }

    static void WritingOptions(StackPanel page, TextBlock sample)
    {
        sample.FontSize = data.Size;
        Pick(page, "Text size", new[] { "16", "18", "20", "22", "24", "26", "28" }, (data.Size - 16) / 2, i =>
        {
            sample.FontSize = data.Size = 16 + 2 * i;
            PaintPaper();
        });
        Pick(page, "New note colour", new[] { "Random", "Lemon", "Coral", "Mint", "Sky", "Lavender", "Peach", "Sage", "Rose" }, data.ColorChoice, i => data.ColorChoice = i);
        Pick(page, "Date and time", new[] { DateTime.Now.ToString("g"), DateTime.Now.ToString("dd MMM yyyy · HH:mm"), DateTime.Now.ToString("MMM d · h:mm tt"), DateTime.Now.ToString("yyyy-MM-dd HH:mm") }, data.DateStyle, i => data.DateStyle = i);
        Option(page, "Continue checklists on Enter", data.ContinueTasks, b => data.ContinueTasks = b);
    }

    static void Section(StackPanel page,string name)
    {
        page.Children.Add(new TextBlock{ Text=name, FontSize=13, FontWeight=FontWeights.SemiBold,
            Foreground=B("#352F3F"), Margin=new Thickness(0,0,0,8) });
    }

    static void GeneralOptions(StackPanel page)
    {
        Option(page, "Hide notes from screenshots and screen sharing", data.HideFromCapture, b =>
        {
            data.HideFromCapture = b;
            ApplyAllCapturePrivacy();
        });
        Option(page,"Reduce motion",data.Reduced,b=>data.Reduced=b);
        var delay=new DockPanel{Margin=new Thickness(0,12,0,0)};
        var value=new ComboBox{ItemsSource=new[]{"0.2 seconds","0.4 seconds","0.7 seconds","1 second"},SelectedIndex=data.Delay,Width=143};
        value.SelectionChanged+=delegate{data.Delay=value.SelectedIndex;dirty=true;};
        DockPanel.SetDock(value,Dock.Right);delay.Children.Add(value);
        delay.Children.Add(new TextBlock{Text="Collapse tabs after",VerticalAlignment=VerticalAlignment.Center});
        page.Children.Add(delay);
        page.Children.Add(new Border{Height=1,Background=B("#EAE7ED"),Margin=new Thickness(0,18,0,16)});
        Section(page,"Startup");
        Option(page,"Start Sticky with Windows",IsStartupEnabled(),b=>SetStartup(b));
        Option(page,"Reopen the last note at launch",data.Resume,b=>data.Resume=b);
        var actions=new DockPanel{Margin=new Thickness(0,23,0,0)};
        var reset=Soft("Reset layout",()=>{
            data.X=data.Y=-99999;data.W=420;data.H=302;data.Offset=.5;dirty=true;
            if(active!=null)Open(active);Refresh();
        });
        reset.ToolTip="Restore the note size and position and centre the tabs";
        var quit=Soft("Quit Sticky",Quit);quit.Foreground=B("#A0353E");quit.Background=Brushes.Transparent;
        DockPanel.SetDock(quit,Dock.Right);actions.Children.Add(quit);actions.Children.Add(reset);
        var libraryButton=Soft("All notes",Library);libraryButton.HorizontalAlignment=HorizontalAlignment.Left;
        libraryButton.Margin=new Thickness(8,0,0,0);actions.Children.Add(libraryButton);page.Children.Add(actions);
    }

    static void Duplicate(Note n)
    {
        if (!Allowed())
        {
            Settings();
            return;
        }

        var copy = new Note
        {
            Body = n.Body,
            Title = n.Label() + " (copy)",
            Tint = n.Tint
        };
        data.Notes.Insert(0, copy);
        dirty = true;
        reload();
        Refresh();
        Open(copy);
    }

    static void EditorMenu(TextBox t, Note n, Action openFind)
    {
        var popup = new ContextMenu();
        Action<string, bool, Action> add = (title, enabled, click) =>
        {
            var item = new MenuItem
            {
                Header = title,
                IsEnabled = enabled
            };
            item.Click += delegate
            {
                click();
            };
            popup.Items.Add(item);
        };
        add("Undo", true, () => t.Undo());
        add("Redo", true, () => t.Redo());
        add("Cut", true, t.Cut);
        add("Copy", true, t.Copy);
        add("Paste", true, t.Paste);
        add("Select all", true, t.SelectAll);
        popup.Items.Add(new Separator());
        add("Find…     Ctrl+F", true, openFind);
        add("Toggle checkbox", true, () => { body = t; Checklist(true); });
        add("Carry over unchecked tasks", n.Body.Contains("☐"), () => CarryOverTasks(n));
        add("Copy note text", true, () => { try { Clipboard.SetText(n.Body); } catch { } });
        add(n.Pinned ? "Unpin note" : "Pin note", true, () =>
        {
            n.Pinned = !n.Pinned;
            n.Touch();
            dirty = true;
            if (openEditors.ContainsKey(n.Id))
                PaintNotePaper(openEditors[n.Id], n, t);
            Refresh();
        });
        add("Duplicate", true, () => Duplicate(n));
        add("Export Markdown…", true, () => Export(new[] { n }));
        add(n.Archived ? "Restore" : "Archive", true, () =>
        {
            n.Archived = !n.Archived;
            n.Pinned = false;
            n.Touch();
            dirty = true;
            CloseSpecificNote(n, true);
            reload();
        });
        popup.Items.Add(new Separator());
        add("All notes", true, Library);
        add("Settings", true, Settings);
        popup.Opened += delegate
        {
            foreach (var item in popup.Items.OfType<MenuItem>())
            {
                if ((item.Header as string) == "Carry over unchecked tasks")
                    item.IsEnabled = n.Body.Contains("☐");
                else if ((item.Header as string) == "Pin note" || (item.Header as string) == "Unpin note")
                    item.Header = n.Pinned ? "Unpin note" : "Pin note";
            }
        };
        t.ContextMenu = popup;
    }
}
