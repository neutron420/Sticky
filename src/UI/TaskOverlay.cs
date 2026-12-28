using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

// Keep plain-text editing, IME and undo in the TextBox. Decorate its visible lines only.
sealed class TaskOverlay : FrameworkElement
{
    readonly TextBox input;
    readonly Border paper;
    static readonly Regex UrlPattern = new Regex(@"https?://[^\s<>""'`]+", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    readonly Dictionary<int, long> checkAnimStart = new Dictionary<int, long>();
    readonly DispatcherTimer animTimer;
    bool needsRetry;
    bool retryQueued;
    const double AnimDurationMs = 240.0;
    public Func<bool> ReducedMotion;
    public int StrikeCount { get; private set; }
    public int BoxCount { get; private set; }

    public void AnimateLineCheck(int logicalStart)
    {
        if (ReducedMotion != null && ReducedMotion())
            return;
        checkAnimStart[logicalStart] = DateTime.UtcNow.Ticks;
        if (!animTimer.IsEnabled)
            animTimer.Start();
        InvalidateVisual();
    }

    public static string TrimUrl(string raw)
    {
        return raw.TrimEnd('.', ',', ';', ':', ')', ']', '>', '!', '?');
    }

    public static string UrlAtIndex(string text, int index)
    {
        if (string.IsNullOrEmpty(text) || index < 0 || index >= text.Length)
            return null;
        int start = index == 0 ? 0 : text.LastIndexOf('\n', index - 1) + 1;
        int end = text.IndexOf('\n', index);
        if (end < 0)
            end = text.Length;
        string line = text.Substring(start, end - start);
        int local = index - start;
        foreach (Match match in UrlPattern.Matches(line))
        {
            string url = TrimUrl(match.Value);
            if (local >= match.Index && local < match.Index + url.Length)
            {
                Uri uri;
                if (Uri.TryCreate(url, UriKind.Absolute, out uri) && (uri.Scheme == "http" || uri.Scheme == "https"))
                    return url;
            }
        }
        return null;
    }

    public TaskOverlay(TextBox input, Border paper)
    {
        this.input = input;
        this.paper = paper;
        animTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        animTimer.Tick += delegate
        {
            long now = DateTime.UtcNow.Ticks;
            var doneKeys = new List<int>();
            foreach (var pair in checkAnimStart)
                if ((now - pair.Value) / 10000.0 >= AnimDurationMs)
                    doneKeys.Add(pair.Key);
            foreach (var k in doneKeys)
                checkAnimStart.Remove(k);
            InvalidateVisual();
            if (checkAnimStart.Count == 0)
                animTimer.Stop();
        };
        IsHitTestVisible = false;
        ClipToBounds = true;
        input.TextChanged += Refresh;
        input.SizeChanged += Refresh;
        input.LayoutUpdated += OnLayoutUpdated;
        input.AddHandler(ScrollViewer.ScrollChangedEvent,
            new ScrollChangedEventHandler(delegate { ScheduleRefresh(); }));
        foreach (var property in new[] { Control.FontFamilyProperty, Control.FontSizeProperty, Control.ForegroundProperty })
            System.ComponentModel.DependencyPropertyDescriptor.FromProperty(property, typeof(TextBox))
                .AddValueChanged(input, Refresh);
        input.Unloaded += delegate
        {
            animTimer.Stop();
            checkAnimStart.Clear();
            input.TextChanged -= Refresh;
            input.SizeChanged -= Refresh;
            input.LayoutUpdated -= OnLayoutUpdated;
            foreach (var property in new[] { Control.FontFamilyProperty, Control.FontSizeProperty, Control.ForegroundProperty })
                System.ComponentModel.DependencyPropertyDescriptor.FromProperty(property, typeof(TextBox))
                    .RemoveValueChanged(input, Refresh);
        };
    }

    void Refresh(object sender, EventArgs args) { ScheduleRefresh(); }

    void ScheduleRefresh()
    {
        needsRetry = true;
        InvalidateVisual();
        if (retryQueued)
            return;
        retryQueued = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate
        {
            retryQueued = false;
            if (needsRetry || input.Text.Length > 0)
                InvalidateVisual();
        }));
    }

    void OnLayoutUpdated(object sender, EventArgs args)
    {
        if (!needsRetry)
            return;
        if (!input.IsArrangeValid || input.LineCount <= 0 || input.GetLastVisibleLineIndex() < 0)
            return;
        needsRetry = false;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        StrikeCount = 0;
        BoxCount = 0;
        string s = input.Text;
        if (s.Length == 0)
        {
            needsRetry = false;
            return;
        }
        // WPF TextBox can briefly expose LineCount == 0 or last == -1 right after TextChanged/Enter.
        // Mark needsRetry so LayoutUpdated/Background immediately repaints once layout settles.
        if (!input.IsArrangeValid || input.LineCount <= 0)
        {
            needsRetry = true;
            QueueRetry();
            return;
        }
        int first = input.GetFirstVisibleLineIndex(), last = input.GetLastVisibleLineIndex();
        if (first < 0 || last < first || first >= input.LineCount)
        {
            needsRetry = true;
            QueueRetry();
            return;
        }
        if (last >= input.LineCount) last = input.LineCount - 1;
        needsRetry = false;
        var ink = input.Foreground;
        int logical = -1;
        for (int line = first; line <= last; line++)
        {
            int start = input.GetCharacterIndexFromLineIndex(line);
            if (start < 0 || start >= s.Length) continue;
            if (logical < 0 || start == 0 || s[start - 1] == '\n' || s[start - 1] == '\r')
                logical = start == 0 ? 0 : s.LastIndexOfAny(new[] { '\r', '\n' }, start - 1) + 1;
            int lineLen = input.GetLineLength(line);
            int end = Math.Min(s.Length, start + lineLen);
            bool done = s[logical] == '☑';
            bool task = done || s[logical] == '☐';
            if (task && start == logical)
            {
                Rect a = input.GetRectFromCharacterIndex(start);
                Rect b = input.GetRectFromCharacterIndex(start, true);
                if (a.IsEmpty || b.IsEmpty)
                {
                    needsRetry = true;
                    QueueRetry();
                }
                else
                {
                    double width = b.Left - a.Left;
                    if (width > 4)
                    {
                        double side = Math.Min(width - 1, input.FontSize * .69);
                        double x = a.Left + (width - side) / 2, y = a.Top + (a.Height - side) / 2;
                        dc.DrawRectangle(paper.Background, null, new Rect(a.Left, a.Top, width, a.Height));
                        dc.DrawRoundedRectangle(done ? ink : null, new Pen(ink, 1.1), new Rect(x, y, side, side), 3, 3);
                        if (done)
                        {
                            var pen = new Pen(paper.Background, 1.55) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                            var mid = new Point(x + side * .42, y + side * .69);
                            dc.DrawLine(pen, new Point(x + side * .21, y + side * .48), mid);
                            dc.DrawLine(pen, mid, new Point(x + side * .79, y + side * .30));
                        }
                        BoxCount++;
                    }
                }
                start++;
            }
            if (done)
            {
                int ts = start, te = end;
                while (ts < te && char.IsWhiteSpace(s[ts])) ts++;
                while (te > ts && char.IsWhiteSpace(s[te - 1])) te--;
                if (ts < te)
                {
                    Rect left = input.GetRectFromCharacterIndex(ts);
                    Rect right = input.GetRectFromCharacterIndex(te - 1, true);
                    if (left.IsEmpty || right.IsEmpty)
                    {
                        needsRetry = true;
                        QueueRetry();
                    }
                    else
                    {
                        double progress = 1.0;
                        long started;
                        if (checkAnimStart.TryGetValue(logical, out started))
                        {
                            double tNorm = Math.Max(0, Math.Min(1, (DateTime.UtcNow.Ticks - started) / 10000.0 / AnimDurationMs));
                            progress = 1.0 - Math.Pow(1.0 - tNorm, 3);
                        }
                        double center = left.Top + left.Height * .54;
                        dc.PushOpacity(.42 * progress);
                        dc.DrawRectangle(paper.Background, null, new Rect(Math.Min(left.Left, right.Left), left.Top,
                            Math.Abs(right.Left - left.Left), left.Height));
                        dc.Pop();
                        double strikeEnd = left.Left + (right.Left - left.Left) * progress;
                        dc.PushOpacity(.82);
                        dc.DrawLine(new Pen(ink, 1.35), new Point(left.Left, center), new Point(strikeEnd, center));
                        dc.Pop();
                        StrikeCount++;
                    }
                }
            }
            string visibleSlice = s.Substring(Math.Min(s.Length, start), Math.Max(0, end - start));
            if (visibleSlice.IndexOf("://", StringComparison.Ordinal) >= 0)
            {
                foreach (Match m in UrlPattern.Matches(visibleSlice))
                {
                    string url = TrimUrl(m.Value);
                    if (url.Length == 0) continue;
                    int us = start + m.Index;
                    int ue = us + url.Length - 1;
                    if (ue < us || ue >= s.Length) continue;
                    Rect la = input.GetRectFromCharacterIndex(us);
                    Rect ra = input.GetRectFromCharacterIndex(ue, true);
                    if (la.IsEmpty || ra.IsEmpty || Math.Abs(la.Top - ra.Top) > 4) continue;
                    dc.PushOpacity(.32);
                    double uy = la.Bottom - 2.5;
                    dc.DrawLine(new Pen(ink, 1.05), new Point(la.Left, uy), new Point(ra.Left, uy));
                    dc.Pop();
                }
            }
        }
    }

    void QueueRetry()
    {
        if (retryQueued)
            return;
        retryQueued = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate
        {
            retryQueued = false;
            if (needsRetry)
                InvalidateVisual();
        }));
    }
}
