using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

// Crisp 24x24 Lucide icon paths rendered natively as WPF vectors.
static class Icons
{
    static readonly Dictionary<string, string> Paths = new Dictionary<string, string>
    {
        { "plus", "M5 12h14 M12 5v14" },
        { "writing", "M4 20l4.5-1L21 6.5 17.5 3 5 15.5z M15 5.5l3.5 3.5" },
        { "keys", "M2 5h20v14H2z M6 9h.2 M10 9h.2 M14 9h.2 M18 9h.2 M6 12h.2 M10 12h.2 M14 12h.2 M18 12h.2 M8 15h8" },
        { "templates", "M3 3h7v8H3z M14 3h7v5h-7z M3 15h7v6H3z M14 12h7v9h-7z" },
        { "library", "M4 4v16 M8 4v16 M12 4v16 M16 5l4 15" },
        { "cloud", "M7 18h11a4.5 4.5 0 0 0 0-9A7 7 0 0 0 4.5 10 4.2 4.2 0 0 0 7 18z" },
        { "plug", "M8 3v5 M16 3v5 M5 8h14v2a7 7 0 0 1-14 0z M12 17v4" },
        { "info", "M12 2a10 10 0 1 0 0 20a10 10 0 1 0 0-20 M12 11v5 M12 7h.01" },
        { "page", "M5 3h10l4 4v14H5z M14 3v5h5" },
        { "calendar", "M3 5h18v16H3z M3 10h18 M8 3v4 M16 3v4" },
        { "code", "M8 6l-6 6 6 6 M16 6l6 6-6 6" },
        { "x", "M18 6 6 18 M6 6l12 12" },
        { "list", "M3 6h.01 M3 12h.01 M3 18h.01 M8 6h13 M8 12h13 M8 18h13" },
        { "list-checks", "M3 17l2 2 4-4 M3 7l2 2 4-4 M13 6h8 M13 12h8 M13 18h8" },
        { "pin", "M12 17v5 M9 10.76a2 2 0 0 1-1.11 1.79l-1.78.9A2 2 0 0 0 5 15.24V16a1 1 0 0 0 1 1h12a1 1 0 0 0 1-1v-.76a2 2 0 0 0-1.11-1.79l-1.78-.9A2 2 0 0 1 15 10.76V7a1 1 0 0 1 1-1 2 2 0 0 0 0-4H8a2 2 0 0 0 0 4 1 1 0 0 1 1 1z" },
        { "trash", "M3 6h18 M19 6v14c0 1-1 2-2 2H7c-1 0-2-1-2-2V6 M8 6V4c0-1 1-2 2-2h4c1 0 2 1 2 2v2 M10 11v6 M14 11v6" },
        { "search", "M11 3a8 8 0 1 0 0 16 8 8 0 1 0 0-16z M21 21l-4.3-4.3" },
        { "chevron-up", "M18 15l-6-6-6 6" },
        { "chevron-down", "M6 9l6 6 6-6" },
        { "undo", "M9 14L4 9l5-5 M4 9h10.5a5.5 5.5 0 0 1 5.5 5.5a5.5 5.5 0 0 1-5.5 5.5H11" },
        { "settings", "M12.22 2h-.44a2 2 0 0 0-2 2v.18a2 2 0 0 1-1 1.73l-.43.25a2 2 0 0 1-2 0l-.15-.08a2 2 0 0 0-2.73.73l-.22.38a2 2 0 0 0 .73 2.73l.15.1a2 2 0 0 1 1 1.72v.51a2 2 0 0 1-1 1.74l-.15.09a2 2 0 0 0-.73 2.73l.22.38a2 2 0 0 0 2.73.73l.15-.08a2 2 0 0 1 2 0l.43.25a2 2 0 0 1 1 1.73V20a2 2 0 0 0 2 2h.44a2 2 0 0 0 2-2v-.18a2 2 0 0 1 1-1.73l.43-.25a2 2 0 0 1 2 0l.15.08a2 2 0 0 0 2.73-.73l.22-.39a2 2 0 0 0-.73-2.73l-.15-.08a2 2 0 0 1-1-1.74v-.5a2 2 0 0 1 1-1.74l.15-.09a2 2 0 0 0 .73-2.73l-.22-.38a2 2 0 0 0-2.73-.73l-.15.08a2 2 0 0 1-2 0l-.43-.25a2 2 0 0 1-1-1.73V4a2 2 0 0 0-2-2z M12 9a3 3 0 1 0 0 6 3 3 0 1 0 0-6z" },
        { "download", "M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4 M7 10l5 5 5-5 M12 15V3" },
        { "upload", "M21 15v4a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-4 M17 8l-5-5-5 5 M12 3v12" },
        { "more", "M12 12m-1 0a1 1 0 1 0 2 0a1 1 0 1 0 -2 0 M19 12m-1 0a1 1 0 1 0 2 0a1 1 0 1 0 -2 0 M5 12m-1 0a1 1 0 1 0 2 0a1 1 0 1 0 -2 0" },
        { "minus", "M5 12h14" },
        { "square", "M5 5h14v14H5z" },
        { "minimize-2", "M4 14h6v6 M20 10h-6V4 M14 10l7-7 M3 21l7-7" },
        { "corner-down-right", "M15 10l5 5-5 5 M4 4v7a4 4 0 0 0 4 4h12" },
        { "copy", "M8 8h10a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H8a2 2 0 0 1-2-2V10a2 2 0 0 1 2-2z M4 16c-1.1 0-2-.9-2-2V4c0-1.1.9-2 2-2h10c1.1 0 2 .9 2 2" },
        { "lock", "M7 11V7a5 5 0 0 1 10 0v4 M5 11h14a2 2 0 0 1 2 2v7a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-7a2 2 0 0 1 2-2z" }
    };

    public static UIElement Glyph(string name, double size, Brush stroke, double thickness = 1.85, Brush fill = null)
    {
        var path = new Path
        {
            Data = Geometry.Parse(Paths[name]),
            Stroke = stroke,
            Fill = fill ?? Brushes.Transparent,
            StrokeThickness = thickness,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round
        };
        var canvas = new Canvas { Width = 24, Height = 24 };
        canvas.Children.Add(path);
        return new Viewbox
        {
            Width = size,
            Height = size,
            Child = canvas,
            IsHitTestVisible = false,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center
        };
    }

    public static Border Button(string name, double size, string tip, Action click, Brush stroke, double box = 24)
    {
        var b = new Border
        {
            Width = box,
            Height = box,
            CornerRadius = new CornerRadius(6),
            Margin = new Thickness(1, 0, 1, 0),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand,
            ToolTip = tip,
            Child = Glyph(name, size, stroke)
        };
        b.MouseEnter += delegate { b.Background = (Brush)new BrushConverter().ConvertFromString("#15000000"); };
        b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
        b.MouseLeftButtonDown += (s, e) => { e.Handled = true; };
        b.MouseLeftButtonUp += (s, e) => { e.Handled = true; click(); };
        return b;
    }

    public static void SetStroke(Border button, Brush stroke, Brush fill = null)
    {
        var vb = button.Child as Viewbox;
        if (vb == null) return;
        var canvas = vb.Child as Canvas;
        if (canvas == null || canvas.Children.Count == 0) return;
        var path = canvas.Children[0] as Path;
        if (path == null) return;
        path.Stroke = stroke;
        if (fill != null) path.Fill = fill;
    }

    public static ImageSource AgentLogo(string name)
    {
        using (var stream = typeof(Icons).Assembly.GetManifestResourceStream("agent-" + name + ".png"))
        {
            if (stream == null)
                return null;
            var image = new System.Windows.Media.Imaging.BitmapImage();
            image.BeginInit();
            image.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
            image.StreamSource = stream;
            image.EndInit();
            image.Freeze();
            return image;
        }
    }
}
