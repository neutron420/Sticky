using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Input;

public class NoteTemplate
{
    public string Id = Guid.NewGuid().ToString("N");
    public string Name = "", Title = "", Body = "";
    public override string ToString() { return Name; }
}

partial class Sticky
{
    static Action<string> navigateSettings;
    static Action<Note> editTemplate;
    static readonly NoteTemplate[] originals = {
        new NoteTemplate { Id="daily", Name="Daily priorities", Title="Today · {date}",
            Body="Top 3 priorities\r\n☐ \r\n☐ \r\n☐ \r\n\r\nQuick notes\r\n" },
        new NoteTemplate { Id="meeting", Name="Meeting notes", Title="Meeting · {date}",
            Body="Agenda\r\n- \r\n\r\nNotes\r\n- \r\n\r\nFollow-ups\r\n☐ " },
        new NoteTemplate { Id="debug", Name="Debug scratchpad", Title="Debug · {iso}",
            Body="Symptom\r\n\r\nSteps to reproduce\r\n1. \r\n\r\nHypothesis\r\n\r\nNext step\r\n☐ " }
    };

    static IEnumerable<NoteTemplate> Templates()
    {
        foreach(var item in originals)
            yield return data.Templates.FirstOrDefault(t=>t.Id==item.Id) ?? item;
        foreach(var item in data.Templates.Where(t=>!originals.Any(x=>x.Id==t.Id))) yield return item;
    }

    static void FromTemplate(NoteTemplate item)
    {
        if(item==null){ CreateNote("",""); return; }
        var now=DateTime.Now;
        Func<string,string> expand=s=>s.Replace("{date}",now.ToString("MMM d")).Replace("{iso}",now.ToString("yyyy-MM-dd"));
        CreateNote(expand(item.Title), NormalizeImportedTasks(expand(item.Body)));
    }

    static void ManageTemplates(Note note=null)
    {
        Settings();
        if(navigateSettings!=null) navigateSettings("Templates");
        if(note!=null && editTemplate!=null) editTemplate(note);
    }

    static ContextMenu Flyout(FrameworkElement target)
    {
        return new ContextMenu { Style=(Style)app.Resources["Flyout"], PlacementTarget=target,
            Placement=PlacementMode.Bottom, HorizontalOffset=-10, VerticalOffset=-4 };
    }

    static void MenuAction(ContextMenu m,string label,string glyph,Action click,bool enabled=true,string hint="",bool danger=false)
    {
        var color=B(danger?"#AF353D":"#514D5C");
        var item=new MenuItem { Header=label, Style=(Style)app.Resources["FlyoutItem"], Foreground=color,
            Icon=Icons.Glyph(glyph,15,color), IsEnabled=enabled, InputGestureText=hint };
        item.Click+=delegate { m.IsOpen=false; click(); };
        m.Items.Add(item);
    }

    static void Rule(ContextMenu m)
    {
        m.Items.Add(new MenuItem { IsEnabled=false, Height=1, Margin=new Thickness(6,4,6,4),
            Template=(ControlTemplate)app.Resources["MenuRule"] });
    }

    static ContextMenu TemplateMenu(FrameworkElement target,Window owner)
    {
        var m=Flyout(target);
        Action<NoteTemplate> use=t=>{ if(owner!=null)owner.Close(); FromTemplate(t); };
        MenuAction(m,"Blank note","page",()=>use(null));
        Rule(m);
        foreach(var t in Templates())
            MenuAction(m,t.Name,t.Id=="daily"?"list-checks":t.Id=="meeting"?"calendar":t.Id=="debug"?"code":"page",
                ()=>use(t),true,t.Id==data.DefaultTemplate?"Default":"");
        Rule(m);
        MenuAction(m,"Manage templates","settings",()=>ManageTemplates());
        return m;
    }

    static Button Soft(string label, Action click, bool primary=false)
    {
        var b=new Button {Content=label, Style=(Style)app.Resources["SoftButton"]};
        if(primary){ b.Background=B("#302C37"); b.Foreground=Brushes.White; }
        b.Click+=delegate{click();};
        return b;
    }

    static Border InputBox(Control input)
    {
        input.BorderThickness=new Thickness(0);
        input.Background=Brushes.Transparent;
        input.Padding=new Thickness(5,4,5,4);
        var border=new Border { Child=input, BorderBrush=B("#DFDCE4"), BorderThickness=new Thickness(1),
            CornerRadius=new CornerRadius(7), Background=Brushes.White, Padding=new Thickness(4,2,4,2) };
        input.IsKeyboardFocusWithinChanged+=delegate{border.BorderBrush=B(input.IsKeyboardFocusWithin?"#9673CC":"#DFDCE4");};
        return border;
    }

    static void TemplateSettings(StackPanel page)
    {
        var choose=new ComboBox {MinWidth=180};
        var name=new TextBox {MaxLength=40};
        var title=new TextBox {MaxLength=140};
        var body=new TextBox {AcceptsReturn=true, TextWrapping=TextWrapping.Wrap, Height=168,
            VerticalScrollBarVisibility=ScrollBarVisibility.Auto,FontSize=15};
        var status=new TextBlock {Foreground=B("#736D80"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,9,0,0),FontSize=12};
        var makeDefault=new CheckBox{Content="Use for new notes",Margin=new Thickness(0,12,0,12)};
        var top=new DockPanel();
        NoteTemplate current=null;
        bool loading=false;
        Func<bool> changed=()=>name.Text!=(current==null?"":current.Name) || title.Text!=(current==null?"":current.Title)
            || body.Text!=(current==null?"":current.Body) || makeDefault.IsChecked!=(current!=null && current.Id==data.DefaultTemplate);
        Func<bool> discard=()=>!changed() || MessageBox.Show(preferences,"Discard unsaved template changes?","Sticky",
            MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes;
        var remove=Soft("Delete",delegate{});
        var use=Soft("Use template",delegate{});
        Action<NoteTemplate> load=t=>{
            loading=true;
            var items=Templates().ToList();
            choose.ItemsSource=items;
            current=t==null?null:items.FirstOrDefault(x=>x.Id==t.Id);
            choose.SelectedItem=current;
            name.Text=current==null?"":current.Name;
            title.Text=current==null?"":current.Title;
            body.Text=current==null?"":current.Body;
            makeDefault.IsChecked=current!=null && data.DefaultTemplate==current.Id;
            var builtin=current!=null && originals.Any(x=>x.Id==current.Id);
            remove.Content=builtin?"Reset":"Delete";
            remove.IsEnabled=current!=null && data.Templates.Any(x=>x.Id==current.Id);
            use.IsEnabled=current!=null;
            status.Text="";
            loading=false;
        };
        var add=Soft("+  New",()=>{if(discard()){load(null);name.Focus();}});
        DockPanel.SetDock(add,Dock.Right);add.Margin=new Thickness(10,0,0,0);
        top.Children.Add(add);top.Children.Add(choose);page.Children.Add(top);
        choose.SelectionChanged+=delegate{
            if(loading)return;
            var item=choose.SelectedItem as NoteTemplate;
            if(!discard()){loading=true;choose.SelectedItem=current;loading=false;return;}
            load(item);
        };
        Action<string,Control> field=(caption,c)=>{
            page.Children.Add(new TextBlock{Text=caption,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,12,0,5)});
            page.Children.Add(InputBox(c));
        };
        field("Template name",name);field("Note title",title);field("Note text",body);
        page.Children.Add(new TextBlock{Text="Use {date} for Dec 28, {iso} for 2026-12-28, or - [ ] for a task.",
            TextWrapping=TextWrapping.Wrap,FontSize=12,Foreground=B("#726D7B"),Margin=new Thickness(0,6,0,0)});
        page.Children.Add(makeDefault);
        var actions=new DockPanel();
        var save=Soft("Save template",()=>{
            var label=name.Text.Trim();
            if(label.Length==0 || Templates().Any(x=>(current==null||x.Id!=current.Id)&&string.Equals(x.Name,label,StringComparison.OrdinalIgnoreCase))){
                status.Text="Choose a unique template name.";name.Focus();return;
            }
            var t=new NoteTemplate {Name=label,Title=title.Text,Body=body.Text};
            if(current!=null)t.Id=current.Id;
            var index=data.Templates.FindIndex(x=>x.Id==t.Id);
            if(index<0)data.Templates.Add(t);else data.Templates[index]=t;
            if(makeDefault.IsChecked==true)data.DefaultTemplate=t.Id;
            else if(data.DefaultTemplate==t.Id)data.DefaultTemplate="";
            dirty=true;
            if(Save()){load(t);status.Text="Saved.";}
        },true);
        remove.Click+=delegate{
            if(current==null || MessageBox.Show(preferences,remove.Content+" this template? Existing notes will stay as they are.",
                "Sticky",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
            data.Templates.RemoveAll(t=>t.Id==current.Id);
            if(data.DefaultTemplate==current.Id)data.DefaultTemplate="";
            dirty=true;Save();load(originals.FirstOrDefault(x=>x.Id==current.Id)??originals[0]);
        };
        use.Click+=delegate{
            if(changed()){status.Text="Save your changes first.";return;}
            preferences.Close();if(library!=null)library.Close();FromTemplate(current);
        };
        DockPanel.SetDock(save,Dock.Right);DockPanel.SetDock(remove,Dock.Left);
        actions.Children.Add(save);actions.Children.Add(remove);
        use.HorizontalAlignment=HorizontalAlignment.Right;use.Margin=new Thickness(0,0,8,0);
        actions.Children.Add(use);page.Children.Add(actions);page.Children.Add(status);
        editTemplate=n=>{if(!discard())return;load(null);name.Text=n.Label().Substring(0,Math.Min(40,n.Label().Length));
            title.Text=n.Title;body.Text=n.Body;name.Focus();name.SelectAll();};
        preferences.Closing+=(s,e)=>{
            if(!app.Dispatcher.HasShutdownStarted && !discard())e.Cancel=true;
        };
        load(Templates().FirstOrDefault(t=>t.Id==data.DefaultTemplate)??originals[0]);
    }
}
