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
        page.Children.Add(new TextBlock { Text = db, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 15, 0, 10) });
        page.Children.Add(Btn("Change local folder…", "Keep a backup at the previous location", () => ChooseStorage(false)));
        page.Children.Add(Btn("Return to default folder", "Copies this library back", () => ChooseStorage(true)));
        page.Children.Add(Btn("Save backup…", "All notes and settings", () =>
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
        }));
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

    static void GeneralOptions(StackPanel page)
    {
        Option(page, "Start Sticky with Windows", IsStartupEnabled(), b => SetStartup(b));
        Option(page, "Hide notes from screen sharing & screenshots", data.HideFromCapture, b =>
        {
            data.HideFromCapture = b;
            ApplyAllCapturePrivacy();
        });
        Option(page, "Reopen the last note at launch", data.Resume, b => data.Resume = b);
        Option(page, "Reduce motion", data.Reduced, b => data.Reduced = b);
        Pick(page, "Collapse tabs after", new[] { "0.2 seconds", "0.4 seconds", "0.7 seconds", "1 second" }, data.Delay, i => data.Delay = i);
        page.Children.Add(Btn("Reset note size and position", "Restore the default paper and centre the tabs", () =>
        {
            data.X = data.Y = -99999;
            data.W = 420;
            data.H = 302;
            data.Offset = .5;
            dirty = true;
            if (active != null)
                Open(active);
            Refresh();
        }));
        page.Children.Add(Btn("All notes", "Open the library", Library));
        page.Children.Add(Btn("Quit Sticky", "Save and quit", Quit));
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
