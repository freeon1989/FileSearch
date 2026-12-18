using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml;
using Microsoft.Win32;

[assembly: AssemblyTitle("FileSearch — Поиск файлов")]
[assembly: AssemblyDescription("Portable Windows file and document search utility")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Theme.EnableProcessDarkMode();
        Application.Run(new SearchWindow());
    }
}

internal static class NativeMethods
{
    [DllImport("dwmapi.dll")]
    public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    public static extern int SetWindowTheme(IntPtr hwnd, string subApp, string subIdList);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    public static extern IntPtr LoadLibrary(string fileName);

    [DllImport("kernel32.dll", CharSet = CharSet.Ansi, ExactSpelling = true)]
    public static extern IntPtr GetProcAddress(IntPtr module, IntPtr procedure);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    public static extern IntPtr SendMessage(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    public static extern IntPtr GetWindowDC(IntPtr hwnd);

    [DllImport("user32.dll")]
    public static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);
}

internal static class Theme
{
    public static readonly Color Canvas = Color.FromArgb(7, 11, 20);
    public static readonly Color Surface = Color.FromArgb(13, 21, 38);
    public static readonly Color SurfaceAlt = Color.FromArgb(17, 28, 51);
    public static readonly Color Input = Color.FromArgb(9, 15, 29);
    public static readonly Color RowAlt = Color.FromArgb(12, 20, 38);
    public static readonly Color Border = Color.FromArgb(30, 47, 77);
    public static readonly Color Text = Color.FromArgb(230, 241, 255);
    public static readonly Color Muted = Color.FromArgb(143, 168, 200);
    public static readonly Color DisabledText = Color.FromArgb(90, 113, 148);
    public static readonly Color Accent = Color.FromArgb(56, 189, 248);
    public static readonly Color AccentHover = Color.FromArgb(92, 203, 255);
    public static readonly Color AccentPressed = Color.FromArgb(14, 165, 233);
    public static readonly Color Cyan = Color.FromArgb(6, 182, 212);
    public static readonly Color Danger = Color.FromArgb(244, 63, 94);
    public static readonly Color DangerHover = Color.FromArgb(251, 113, 133);
    public static readonly Color Selection = Color.FromArgb(22, 50, 87);
    public static readonly Color TabActive = Color.FromArgb(19, 35, 64);
    public static readonly Color Queued = Color.FromArgb(148, 163, 184);
    public static readonly Color Scanning = Color.FromArgb(56, 189, 248);
    public static readonly Color Done = Color.FromArgb(34, 197, 94);
    public static readonly Color Error = Color.FromArgb(244, 63, 94);
    public static readonly Color Canceled = Color.FromArgb(245, 158, 11);

    public static void EnableProcessDarkMode()
    {
        try
        {
            IntPtr theme = NativeMethods.LoadLibrary("uxtheme.dll");
            if (theme == IntPtr.Zero) return;
            // Ordinal 135 is SetPreferredAppMode (AllowDark = 1) on Windows 10 1903+ and Windows 11.
            IntPtr proc = NativeMethods.GetProcAddress(theme, new IntPtr(135));
            if (proc == IntPtr.Zero) return;
            SetPreferredAppMode setMode = (SetPreferredAppMode)Marshal.GetDelegateForFunctionPointer(proc, typeof(SetPreferredAppMode));
            setMode(1);
        }
        catch (Exception)
        {
        }
    }

    private delegate int SetPreferredAppMode(int mode);

    public static void UseDarkTitle(IntPtr handle)
    {
        try
        {
            int enabled = 1;
            // 20 = DWMWA_USE_IMMERSIVE_DARK_MODE; 19 is that flag on earlier Windows 10 builds.
            NativeMethods.DwmSetWindowAttribute(handle, 20, ref enabled, 4);
            NativeMethods.DwmSetWindowAttribute(handle, 19, ref enabled, 4);
            int caption = 0x00140B07;
            int text = 0x00FFF1E6;
            int border = 0x004D2F1E;
            NativeMethods.DwmSetWindowAttribute(handle, 35, ref caption, 4);
            NativeMethods.DwmSetWindowAttribute(handle, 36, ref text, 4);
            NativeMethods.DwmSetWindowAttribute(handle, 34, ref border, 4);
        }
        catch (Exception)
        {
        }
    }

    public static void DarkScroll(IntPtr handle)
    {
        try
        {
            if (handle != IntPtr.Zero)
                NativeMethods.SetWindowTheme(handle, "DarkMode_Explorer", null);
        }
        catch (Exception)
        {
        }
    }

    public static void PaintEdge(Control control)
    {
        if (control == null || !control.IsHandleCreated || control.Width < 2 || control.Height < 2) return;
        IntPtr hdc = IntPtr.Zero;
        try
        {
            hdc = NativeMethods.GetWindowDC(control.Handle);
            if (hdc == IntPtr.Zero) return;
            using (Graphics g = Graphics.FromHdc(hdc))
            using (Pen pen = new Pen(Border))
                g.DrawRectangle(pen, 0, 0, control.Width - 1, control.Height - 1);
        }
        catch (Exception)
        {
        }
        finally
        {
            if (hdc != IntPtr.Zero) NativeMethods.ReleaseDC(control.Handle, hdc);
        }
    }

    public static void DoubleBuffer(Control control)
    {
        try
        {
            typeof(Control).InvokeMember(
                "DoubleBuffered",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.SetProperty,
                null,
                control,
                new object[] { true });
        }
        catch (Exception)
        {
        }
    }

    public static bool IsDefaultText(Color color)
    {
        if (color.IsEmpty) return true;
        int argb = color.ToArgb();
        return argb == SystemColors.WindowText.ToArgb()
            || argb == SystemColors.ControlText.ToArgb()
            || argb == Color.Black.ToArgb()
            || argb == Color.White.ToArgb()
            || argb == Text.ToArgb();
    }
}

internal enum ButtonTone { Secondary, Primary, Danger }

internal sealed class NeonButton : Button
{
    private ButtonTone tone;

    public ButtonTone Tone
    {
        get { return tone; }
        set { tone = value; Invalidate(); }
    }

    public NeonButton()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        UpdateStyles();
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        FlatAppearance.MouseOverBackColor = Color.Transparent;
        FlatAppearance.MouseDownBackColor = Color.Transparent;
        UseVisualStyleBackColor = false;
        BackColor = Theme.SurfaceAlt;
        ForeColor = Theme.Text;
        Cursor = Cursors.Hand;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        bool hover = Enabled && ClientRectangle.Contains(PointToClient(Cursor.Position));
        bool pressed = hover && (MouseButtons & MouseButtons.Left) == MouseButtons.Left;
        Color fill;
        Color border;
        Color text;
        if (!Enabled)
        {
            fill = Theme.Surface;
            border = tone == ButtonTone.Danger ? Color.FromArgb(128, 42, 58) : Theme.Border;
            text = Theme.DisabledText;
        }
        else if (tone == ButtonTone.Primary)
        {
            fill = pressed ? Theme.AccentPressed : hover ? Theme.AccentHover : Theme.Accent;
            border = hover ? Theme.AccentHover : Theme.Accent;
            text = Theme.Canvas;
        }
        else if (tone == ButtonTone.Danger)
        {
            fill = pressed ? Theme.Danger : hover ? Theme.DangerHover : Theme.Danger;
            border = fill;
            text = Color.White;
        }
        else
        {
            fill = pressed ? Theme.Surface : hover ? Theme.Selection : Theme.SurfaceAlt;
            border = hover || Focused ? Theme.Accent : Theme.Border;
            text = Theme.Text;
        }
        Graphics g = e.Graphics;
        using (SolidBrush brush = new SolidBrush(fill))
            g.FillRectangle(brush, 0, 0, Width, Height);
        using (Pen pen = new Pen(border))
            g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        if (Focused && Enabled)
        {
            Color ring = tone == ButtonTone.Secondary ? Theme.Accent : Theme.Canvas;
            using (Pen pen = new Pen(ring))
                g.DrawRectangle(pen, 2, 2, Width - 5, Height - 5);
        }
        TextRenderer.DrawText(g, Text, Font, ClientRectangle, text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Invalidate(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Invalidate(); }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); Invalidate(); }
    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Cursor = Enabled ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }
}

internal sealed class ArtToggle : Button
{
    public bool ArtVisible;

    public ArtToggle()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        UpdateStyles();
        Size = new Size(36, 36);
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseVisualStyleBackColor = false;
        BackColor = Theme.Canvas;
        ForeColor = Theme.Accent;
        TabStop = false;
        Cursor = Cursors.Hand;
        AccessibleName = "Показать или скрыть иллюстрацию";
        Text = "";
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Theme.Canvas);
        Color tone = !Enabled ? Theme.Border : ArtVisible ? Theme.Accent : Theme.Muted;
        using (Pen pen = new Pen(tone, ArtVisible && Enabled ? 1.7f : 1.25f))
        {
            g.DrawRectangle(pen, 9, 7, 17, 21);
            g.DrawEllipse(pen, 13, 10, 9, 7);
            g.DrawLine(pen, 12, 22, 23, 22);
        }
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Cursor = Enabled ? Cursors.Hand : Cursors.Default;
        Invalidate();
    }
}

internal sealed class NeonTabControl : TabControl
{
    private const int TcmAdjustRect = 0x1328;

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    public NeonTabControl()
    {
        DrawMode = TabDrawMode.OwnerDrawFixed;
        SizeMode = TabSizeMode.Normal;
        ItemSize = new Size(0, 32);
        Padding = new Point(14, 4);
        BackColor = Theme.Canvas;
        ForeColor = Theme.Text;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        UpdateStyles();
        Theme.DoubleBuffer(this);
    }

    protected override void OnControlAdded(ControlEventArgs e)
    {
        base.OnControlAdded(e);
        TabPage page = e.Control as TabPage;
        if (page == null) return;
        page.UseVisualStyleBackColor = false;
        page.BackColor = Theme.Surface;
        page.ForeColor = Theme.Text;
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        DrawTab(e.Graphics, e.Index);
    }

    private void DrawTab(Graphics g, int index)
    {
        if (index < 0 || index >= TabCount) return;
        bool selected = index == SelectedIndex;
        Rectangle bounds = GetTabRect(index);
        using (SolidBrush brush = new SolidBrush(selected ? Theme.TabActive : Theme.Surface))
            g.FillRectangle(brush, bounds);
        if (selected)
        {
            using (Pen pen = new Pen(Theme.Accent, 2f))
            {
                int y = bounds.Bottom - 2;
                g.DrawLine(pen, bounds.Left + 10, y, bounds.Right - 10, y);
            }
        }
        TextRenderer.DrawText(
            g,
            TabPages[index].Text,
            Font,
            bounds,
            selected ? Theme.Text : Theme.Muted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
    }

    protected override void OnSelectedIndexChanged(EventArgs e)
    {
        base.OnSelectedIndexChanged(e);
        Invalidate();
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == TcmAdjustRect)
        {
            base.WndProc(ref m);
            try
            {
                NativeRect rc = (NativeRect)m.GetLParam(typeof(NativeRect));
                rc.Left -= 3;
                rc.Right += 3;
                rc.Top -= 1;
                rc.Bottom += 3;
                Marshal.StructureToPtr(rc, m.LParam, true);
            }
            catch (Exception)
            {
            }
            return;
        }
        base.WndProc(ref m);
        if (m.Msg == 0x000F)
            PaintHeader();
    }

    private void PaintHeader()
    {
        if (!IsHandleCreated || TabCount == 0) return;
        try
        {
            using (Graphics g = Graphics.FromHwnd(Handle))
            {
                int top = Math.Max(0, DisplayRectangle.Top);
                using (SolidBrush canvas = new SolidBrush(Theme.Canvas))
                    g.FillRectangle(canvas, 0, 0, Width, top);
                for (int index = 0; index < TabCount; index++)
                    DrawTab(g, index);
                Rectangle page = DisplayRectangle;
                using (SolidBrush canvas = new SolidBrush(Theme.Canvas))
                {
                    if (page.Left > 0)
                        g.FillRectangle(canvas, 0, page.Top, page.Left, Math.Max(0, Height - page.Top));
                    if (page.Right < Width)
                        g.FillRectangle(canvas, page.Right, page.Top, Width - page.Right, Math.Max(0, Height - page.Top));
                    if (page.Bottom < Height)
                        g.FillRectangle(canvas, 0, page.Bottom, Width, Height - page.Bottom);
                }
                if (page.Width > 2 && page.Height > 2)
                {
                    using (Pen pen = new Pen(Theme.Border))
                        g.DrawRectangle(pen, page.Left, page.Top, page.Width - 1, page.Height - 1);
                }
            }
        }
        catch (Exception)
        {
        }
    }
}

internal sealed class DarkListView : ListView
{
    private const int LvmSetExtendedListViewStyle = 0x1036;
    private const int LvmGetHeader = 0x101F;
    private const int LvsExDoubleBuffer = 0x00010000;
    private readonly ImageList rowHeight;

    public DarkListView()
    {
        DoubleBuffered = true;
        OwnerDraw = true;
        View = View.Details;
        BorderStyle = BorderStyle.FixedSingle;
        BackColor = Theme.Input;
        ForeColor = Theme.Text;
        FullRowSelect = true;
        HideSelection = false;
        GridLines = false;
        rowHeight = new ImageList();
        rowHeight.ImageSize = new Size(1, 24);
        SmallImageList = rowHeight;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && rowHeight != null) rowHeight.Dispose();
        base.Dispose(disposing);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        try
        {
            IntPtr flag = new IntPtr(LvsExDoubleBuffer);
            NativeMethods.SendMessage(Handle, LvmSetExtendedListViewStyle, flag, flag);
            IntPtr header = NativeMethods.SendMessage(Handle, LvmGetHeader, IntPtr.Zero, IntPtr.Zero);
            if (header != IntPtr.Zero) NativeMethods.SetWindowTheme(header, "", "");
            Theme.DarkScroll(Handle);
        }
        catch (Exception)
        {
        }
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg == 0x0085)
            Theme.PaintEdge(this);
    }

    protected override void OnDrawColumnHeader(DrawListViewColumnHeaderEventArgs e)
    {
        e.DrawDefault = false;
        using (SolidBrush brush = new SolidBrush(Theme.SurfaceAlt))
            e.Graphics.FillRectangle(brush, e.Bounds);
        Rectangle text = new Rectangle(e.Bounds.X + 8, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 12), e.Bounds.Height);
        TextRenderer.DrawText(e.Graphics, e.Header.Text, Font, text, Theme.Text,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        using (Pen pen = new Pen(Theme.Border))
        {
            e.Graphics.DrawLine(pen, e.Bounds.Left, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);
            if (e.ColumnIndex < Columns.Count - 1)
                e.Graphics.DrawLine(pen, e.Bounds.Right - 1, e.Bounds.Top + 6, e.Bounds.Right - 1, e.Bounds.Bottom - 6);
        }
        if (e.ColumnIndex == Columns.Count - 1)
        {
            int extra = ClientSize.Width - e.Bounds.Right;
            if (extra > 0)
            {
                Rectangle rest = new Rectangle(e.Bounds.Right, e.Bounds.Top, extra + 4, e.Bounds.Height);
                using (SolidBrush brush = new SolidBrush(Theme.SurfaceAlt))
                    e.Graphics.FillRectangle(brush, rest);
                using (Pen pen = new Pen(Theme.Border))
                    e.Graphics.DrawLine(pen, rest.Left, rest.Bottom - 1, rest.Right, rest.Bottom - 1);
            }
        }
    }

    protected override void OnDrawItem(DrawListViewItemEventArgs e)
    {
        e.DrawDefault = false;
        if (View != View.Details)
            PaintCell(e.Graphics, e.Bounds, e.ItemIndex, e.Item, e.Item.Text, true);
    }

    protected override void OnDrawSubItem(DrawListViewSubItemEventArgs e)
    {
        e.DrawDefault = false;
        string text = e.SubItem == null ? string.Empty : e.SubItem.Text;
        PaintCell(e.Graphics, e.Bounds, e.ItemIndex, e.Item, text, e.ColumnIndex == 0);
        if (e.ColumnIndex == Columns.Count - 1)
        {
            int extra = ClientSize.Width - e.Bounds.Right;
            if (extra > 0)
            {
                Color back = RowBack(e.Item, e.ItemIndex);
                using (SolidBrush brush = new SolidBrush(back))
                    e.Graphics.FillRectangle(brush, e.Bounds.Right, e.Bounds.Top, extra, e.Bounds.Height);
            }
        }
    }

    private void PaintCell(Graphics g, Rectangle bounds, int index, ListViewItem item, string text, bool first)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0) return;
        Color back = RowBack(item, index);
        using (SolidBrush brush = new SolidBrush(back))
            g.FillRectangle(brush, bounds);
        if (item.Selected && first)
        {
            using (Pen pen = new Pen(Theme.Accent, 2f))
                g.DrawLine(pen, bounds.Left + 1, bounds.Top + 3, bounds.Left + 1, bounds.Bottom - 4);
        }
        Color fore = Theme.IsDefaultText(item.ForeColor) ? Theme.Text : item.ForeColor;
        Rectangle textBounds = new Rectangle(bounds.X + (first ? 10 : 8), bounds.Y, Math.Max(0, bounds.Width - 14), bounds.Height);
        TextRenderer.DrawText(g, text, Font, textBounds, fore,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    private static Color RowBack(ListViewItem item, int index)
    {
        if (item.Selected) return Theme.Selection;
        return index % 2 == 0 ? Theme.Input : Theme.RowAlt;
    }
}

internal sealed class DarkTreeView : TreeView
{
    public DarkTreeView()
    {
        DoubleBuffered = true;
        DrawMode = TreeViewDrawMode.OwnerDrawText;
        BorderStyle = BorderStyle.FixedSingle;
        BackColor = Theme.Input;
        ForeColor = Theme.Text;
        LineColor = Theme.Border;
        HideSelection = false;
        ItemHeight = 22;
        ShowLines = true;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.DarkScroll(Handle);
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg == 0x0085)
            Theme.PaintEdge(this);
    }

    protected override void OnDrawNode(DrawTreeNodeEventArgs e)
    {
        if (e.Node == null) return;
        e.DrawDefault = false;
        bool selected = (e.State & TreeNodeStates.Selected) != 0;
        using (SolidBrush brush = new SolidBrush(selected ? Theme.Selection : BackColor))
            e.Graphics.FillRectangle(brush, e.Bounds);
        Color fore = e.Node.ForeColor;
        if (Theme.IsDefaultText(fore) || fore.ToArgb() == ForeColor.ToArgb())
            fore = Theme.Text;
        TextRenderer.DrawText(e.Graphics, e.Node.Text, Font, e.Bounds, fore,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}

internal sealed class DarkTextBox : TextBox
{
    public DarkTextBox()
    {
        BorderStyle = BorderStyle.FixedSingle;
        BackColor = Theme.Input;
        ForeColor = Theme.Text;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        BackColor = Theme.Input;
        ForeColor = Theme.Text;
        Theme.DarkScroll(Handle);
    }

    protected override void OnReadOnlyChanged(EventArgs e)
    {
        base.OnReadOnlyChanged(e);
        BackColor = Theme.Input;
        ForeColor = Theme.Text;
    }

    protected override void WndProc(ref Message m)
    {
        base.WndProc(ref m);
        if (m.Msg == 0x0085 && BorderStyle != BorderStyle.None)
            Theme.PaintEdge(this);
    }
}

internal sealed class NeonNumeric : UserControl
{
    private readonly DarkTextBox edit;
    private readonly Panel side;
    private decimal minimum = 1;
    private decimal maximum = 16;
    private decimal current = 4;
    private bool editing;

    public NeonNumeric()
    {
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.UserPaint, true);
        UpdateStyles();
        BackColor = Theme.Input;
        ForeColor = Theme.Text;
        AccessibleRole = AccessibleRole.SpinButton;
        edit = new DarkTextBox();
        edit.BorderStyle = BorderStyle.None;
        edit.TextAlign = HorizontalAlignment.Center;
        edit.BackColor = Theme.Input;
        edit.ForeColor = Theme.Text;
        side = new Panel();
        side.BackColor = Theme.SurfaceAlt;
        side.Cursor = Cursors.Hand;
        side.Paint += PaintSide;
        side.MouseDown += OnSideMouseDown;
        Controls.Add(side);
        Controls.Add(edit);
        edit.KeyDown += OnEditKeyDown;
        edit.Leave += delegate { Commit(); };
        edit.TextChanged += delegate { editing = true; };
        edit.MouseWheel += OnWheel;
        MouseWheel += OnWheel;
        Height = 26;
        MinimumSize = new Size(64, 24);
        ShowValue();
    }

    public decimal Minimum
    {
        get { return minimum; }
        set { minimum = value; Clamp(); if (!editing) ShowValue(); }
    }

    public decimal Maximum
    {
        get { return maximum; }
        set { maximum = value; Clamp(); if (!editing) ShowValue(); }
    }

    public decimal Value
    {
        get
        {
            Commit();
            return current;
        }
        set
        {
            current = value;
            Clamp();
            editing = false;
            ShowValue();
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (!string.IsNullOrEmpty(AccessibleName))
            edit.AccessibleName = AccessibleName;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        using (SolidBrush brush = new SolidBrush(Theme.Input))
            e.Graphics.FillRectangle(brush, ClientRectangle);
        using (Pen pen = new Pen(Theme.Border))
            e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        if (edit == null || side == null) return;
        side.SetBounds(Math.Max(0, Width - 18), 1, 17, Math.Max(0, Height - 2));
        int editTop = Math.Max(1, (Height - edit.PreferredHeight) / 2);
        edit.SetBounds(3, editTop, Math.Max(8, side.Left - 5), edit.PreferredHeight);
    }

    private void OnSideMouseDown(object sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        Step(e.Y < side.Height / 2 ? 1 : -1);
    }

    private void OnEditKeyDown(object sender, KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Up) { Step(1); e.Handled = true; }
        else if (e.KeyCode == Keys.Down) { Step(-1); e.Handled = true; }
        else if (e.KeyCode == Keys.Enter)
        {
            Commit();
            e.Handled = true;
            e.SuppressKeyPress = true;
        }
    }

    private void OnWheel(object sender, MouseEventArgs e)
    {
        Step(e.Delta > 0 ? 1 : -1);
        HandledMouseEventArgs handled = e as HandledMouseEventArgs;
        if (handled != null) handled.Handled = true;
    }

    private void Step(int delta)
    {
        Commit();
        current += delta;
        Clamp();
        editing = false;
        ShowValue();
    }

    private void Commit()
    {
        if (!editing) return;
        decimal parsed;
        if (TryParse(edit.Text, out parsed)) current = parsed;
        editing = false;
        Clamp();
        ShowValue();
    }

    private void Clamp()
    {
        if (current < minimum) current = minimum;
        if (current > maximum) current = maximum;
    }

    private void ShowValue()
    {
        if (edit == null) return;
        string text = ((int)current).ToString(CultureInfo.CurrentCulture);
        if (edit.Text != text) edit.Text = text;
        editing = false;
    }

    private static bool TryParse(string text, out decimal parsed)
    {
        string value = text == null ? "" : text.Trim();
        if (decimal.TryParse(value, NumberStyles.Integer, CultureInfo.CurrentCulture, out parsed)) return true;
        if (decimal.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out parsed)) return true;
        parsed = 0;
        return false;
    }

    private void PaintSide(object sender, PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Theme.SurfaceAlt);
        using (Pen pen = new Pen(Theme.Border))
        {
            g.DrawLine(pen, 0, 0, 0, side.Height);
            g.DrawLine(pen, 0, side.Height / 2, side.Width, side.Height / 2);
        }
        using (Pen pen = new Pen(Theme.Accent, 1.4f))
        {
            int mid = Math.Max(4, side.Width / 2);
            int upY = Math.Max(4, side.Height / 4);
            g.DrawLines(pen, new Point[]
            {
                new Point(mid - 3, upY + 2),
                new Point(mid, upY - 2),
                new Point(mid + 3, upY + 2)
            });
            int downY = side.Height * 3 / 4;
            g.DrawLines(pen, new Point[]
            {
                new Point(mid - 3, downY - 2),
                new Point(mid, downY + 2),
                new Point(mid + 3, downY - 2)
            });
        }
    }
}

internal sealed class NeonProgress : ProgressBar
{
    private readonly System.Windows.Forms.Timer marquee = new System.Windows.Forms.Timer();
    private int phase;

    public NeonProgress()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        UpdateStyles();
        marquee.Interval = 30;
        marquee.Tick += OnMarquee;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) marquee.Dispose();
        base.Dispose(disposing);
    }

    private void OnMarquee(object sender, EventArgs e)
    {
        if (!IsHandleCreated || Style != ProgressBarStyle.Marquee || MarqueeAnimationSpeed <= 0)
        {
            if (marquee.Enabled) marquee.Enabled = false;
            return;
        }
        int span = Math.Max(1, Width + 80);
        phase = (phase + Math.Max(4, Width / 20)) % span;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        bool run = Style == ProgressBarStyle.Marquee && MarqueeAnimationSpeed > 0;
        if (marquee.Enabled != run) marquee.Enabled = run;
        Graphics g = e.Graphics;
        g.Clear(Theme.Input);
        if (Width > 1 && Height > 1)
        {
            using (Pen pen = new Pen(Theme.Border))
                g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }
        Rectangle inner = new Rectangle(1, 1, Math.Max(0, Width - 2), Math.Max(0, Height - 2));
        if (inner.Width <= 0 || inner.Height <= 0) return;
        if (run)
        {
            int chunk = Math.Max(36, inner.Width / 5);
            int span = inner.Width + chunk;
            int x = inner.X + (phase % span) - chunk;
            Rectangle bar = new Rectangle(x, inner.Y, chunk, inner.Height);
            g.SetClip(inner);
            if (bar.Width > 0 && bar.Height > 0)
            {
                using (LinearGradientBrush brush = new LinearGradientBrush(bar, Theme.Cyan, Theme.Accent, LinearGradientMode.Horizontal))
                    g.FillRectangle(brush, bar);
            }
            g.ResetClip();
        }
        else if (Maximum > Minimum && Value > Minimum)
        {
            double frac = (double)(Value - Minimum) / (double)(Maximum - Minimum);
            int width = (int)Math.Round(inner.Width * frac);
            if (width > 0)
            {
                using (SolidBrush brush = new SolidBrush(Theme.Accent))
                    g.FillRectangle(brush, inner.X, inner.Y, Math.Min(width, inner.Width), inner.Height);
            }
        }
    }
}

internal sealed class HeroineArt : Panel
{
    private readonly Stream source;
    private readonly Image image;

    public HeroineArt()
    {
        Width = 288;
        MinimumSize = new Size(270, 0);
        Dock = DockStyle.Right;
        BackColor = Theme.Canvas;
        Margin = Padding.Empty;
        TabStop = false;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        UpdateStyles();
        Image loaded = null;
        Stream stream = null;
        try
        {
            stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("FileSearch.heroine_bg.jpg");
            if (stream != null) loaded = Image.FromStream(stream);
        }
        catch (Exception)
        {
            loaded = null;
        }
        source = stream;
        image = loaded;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (image != null) image.Dispose();
            if (source != null) source.Dispose();
        }
        base.Dispose(disposing);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Theme.Canvas);
        using (Pen pen = new Pen(Theme.Border))
            g.DrawLine(pen, 0, 0, 0, Height);
        if (image == null || image.Width < 1 || image.Height < 1 || Width < 8 || Height < 8)
        {
            TextRenderer.DrawText(g, "ART", Font, ClientRectangle, Theme.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.SmoothingMode = SmoothingMode.HighQuality;
        float scale = Math.Min((Width - 2f) / image.Width, (Height - 4f) / image.Height);
        if (scale <= 0f) return;
        int w = Math.Max(1, (int)Math.Round(image.Width * scale));
        int h = Math.Max(1, (int)Math.Round(image.Height * scale));
        int x = (Width - w) / 2;
        int y = (Height - h) / 2;
        g.DrawImage(image, new Rectangle(x, y, w, h));
        int fade = Math.Min(86, Math.Max(18, Height / 8));
        Rectangle top = new Rectangle(0, 0, Width, fade);
        Rectangle bottom = new Rectangle(0, Height - fade, Width, fade);
        Color clear = Color.FromArgb(0, Theme.Canvas);
        if (top.Height > 1 && top.Width > 1)
        {
            using (LinearGradientBrush brush = new LinearGradientBrush(top, Theme.Canvas, clear, LinearGradientMode.Vertical))
                g.FillRectangle(brush, top);
        }
        if (bottom.Height > 1 && bottom.Width > 1)
        {
            using (LinearGradientBrush brush = new LinearGradientBrush(bottom, clear, Theme.Canvas, LinearGradientMode.Vertical))
                g.FillRectangle(brush, bottom);
        }
    }
}

internal sealed class SearchWindow : Form
{
    private readonly TreeView folders = new DarkTreeView();
    private readonly TabControl scopeTabs = new NeonTabControl();
    private readonly TabPage thisPcScope = new TabPage("Этот ПК");
    private readonly TabPage folderScope = new TabPage("По папкам");
    private readonly TabPage computerScope = new TabPage("По компьютерам");
    private readonly TextBox computerList = new DarkTextBox();
    private readonly NeonNumeric parallelComputers = new NeonNumeric { Minimum = 1, Maximum = 16, Value = 4, Width = 72 };
    private readonly NeonNumeric parallelFolders = new NeonNumeric { Minimum = 1, Maximum = 16, Value = 4, Width = 72 };
    private readonly ListView computerTable = new DarkListView();
    private readonly TabPage computerStatusTab = new TabPage("Состояние ПК");
    private readonly Label computerSummary = new Label();
    private readonly Button retryComputers;
    private readonly TextBox folderPath = new DarkTextBox();
    private readonly TextBox query = new DarkTextBox();
    private readonly CheckBox names = new CheckBox();
    private readonly CheckBox contents = new CheckBox();
    private readonly CheckBox exactPhrase = new CheckBox();
    private readonly CheckBox includeSubfolders = new CheckBox();
    private readonly ListView results = new DarkListView();
    private readonly Label selectionCount = new Label();
    private readonly Button selectGroups;
    private readonly Button selectAll;
    private readonly ListView errors = new DarkListView();
    private readonly TabPage resultTab = new TabPage("Результаты (0)");
    private readonly TabPage errorTab = new TabPage("Ошибки (0)");
    private readonly TabPage explorerTab = new TabPage("Проводник");
    private readonly TabControl tabs = new NeonTabControl();
    private readonly FolderExplorer explorer;
    private readonly Dictionary<FolderNode, ListViewItem> folderErrors = new Dictionary<FolderNode, ListViewItem>();
    private readonly Dictionary<string, FolderCheckState> folderChecks =
        new Dictionary<string, FolderCheckState>(StringComparer.OrdinalIgnoreCase);
    private readonly ProgressBar progress = new NeonProgress();
    private readonly Label status = new Label();
    private readonly TextBox currentPath = new DarkTextBox();
    private readonly Button start;
    private readonly Button stop;
    private readonly Button openFile;
    private readonly Button reveal;
    private readonly Button deleteFile;
    private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    private readonly HeroineArt heroine;
    private readonly ArtToggle artToggle;
    private readonly ToolTip artTip;
    private readonly Font titleFont;
    private readonly Font subtitleFont;
    private bool artWanted = true;
    private CancellationTokenSource cancellation;
    private SearchJob job;
    private SearchJob lastComputerJob;
    private Task searchTask;
    private bool deletingFile;
    private readonly Func<List<string>> readLocalProfiles;
    private readonly Func<string, List<string>> readComputerRoots;
    private TabPage resultScope;
    private bool ProfileResults { get { return resultScope == thisPcScope || resultScope == computerScope; } }

    public SearchWindow(Func<List<string>> readLocalProfiles = null, Func<string, List<string>> readComputerRoots = null)
    {
        this.readLocalProfiles = readLocalProfiles ?? ProfileTargets.FindLocalProfiles;
        this.readComputerRoots = readComputerRoots ?? ProfileTargets.ParseComputerRoots;
        titleFont = new Font("Segoe UI", 16F, FontStyle.Bold);
        subtitleFont = new Font("Segoe UI", 9F);
        artTip = new ToolTip();
        artTip.ShowAlways = true;
        artToggle = new ArtToggle();
        heroine = new HeroineArt();

        Text = "FileSearch — Поиск файлов";
        Font = new Font("Segoe UI", 10F);
        AutoScaleMode = AutoScaleMode.Font;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.Canvas;
        ForeColor = Theme.Text;
        Size = new Size(1280, 780);
        MinimumSize = new Size(960, 620);
        DoubleBuffered = true;
        SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        UpdateStyles();
        TryLoadIcon();

        var main = Grid(1, 8);
        main.BackColor = Theme.Canvas;
        main.Padding = new Padding(16, 8, 12, 10);
        main.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        main.RowStyles.Add(new RowStyle(SizeType.Absolute, 60F));
        main.RowStyles.Add(new RowStyle(SizeType.Percent, 44F));
        main.RowStyles.Add(new RowStyle(SizeType.Absolute, 92F));
        main.RowStyles.Add(new RowStyle(SizeType.Percent, 56F));
        main.RowStyles.Add(new RowStyle(SizeType.Absolute, 46F));
        main.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
        main.RowStyles.Add(new RowStyle(SizeType.Absolute, 18F));
        main.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));
        Controls.Add(main);
        Controls.Add(heroine);
        main.Controls.Add(BuildHeader(), 0, 0);

        var folderPanel = Grid(1, 4);
        folderPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 39F));
        folderPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 28F));
        folderPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        folderPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 29F));
        folderScope.Controls.Add(folderPanel);
        computerScope.Controls.Add(CreateComputerPanel());
        var thisPcInfo = Caption("Поиск по профилям этого ПК: Рабочий стол, Загрузки, Документы и Изображения.\r\n" +
            "Введите фразу и нажмите «Найти». Недоступные папки появятся во вкладке «Ошибки».");
        thisPcInfo.Dock = DockStyle.Top;
        thisPcInfo.Height = 69;
        thisPcInfo.Padding = new Padding(8, 0, 8, 0);
        thisPcInfo.ForeColor = Theme.Muted;
        thisPcScope.Controls.Add(thisPcInfo);
        scopeTabs.Dock = DockStyle.Fill;
        scopeTabs.TabPages.AddRange(new[] { thisPcScope, folderScope, computerScope });
        main.Controls.Add(scopeTabs, 0, 1);
        Label folderHint = Caption("Отметьте папки, в которых нужно искать");
        folderHint.ForeColor = Theme.Muted;
        folderPanel.Controls.Add(folderHint, 0, 1);
        folders.Dock = DockStyle.Fill;
        folders.CheckBoxes = true;
        folders.HideSelection = false;
        folders.ShowNodeToolTips = true;
        folders.AccessibleName = "Папки для поиска";
        folders.BeforeCheck += delegate(object sender, TreeViewCancelEventArgs e)
        {
            if (!(e.Node is FolderNode)) e.Cancel = true;
        };
        folders.BeforeExpand += delegate(object sender, TreeViewCancelEventArgs e)
        {
            var folder = e.Node as FolderNode;
            if (folder != null) LoadSubfolders(folder);
        };
        folderPanel.Controls.Add(folders, 0, 2);
        ConfigureOption(includeSubfolders, "Искать также во всех подпапках отмеченных папок", false);
        var folderOptions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty, BackColor = Theme.Surface, ForeColor = Theme.Text };
        folderOptions.Controls.Add(includeSubfolders);
        folderOptions.Controls.Add(new Label
        {
            AutoSize = true, Margin = new Padding(3, 5, 3, 0), Text = "Потоки для сетевых папок",
            ForeColor = Theme.Muted, BackColor = Theme.Surface
        });
        parallelFolders.Margin = new Padding(3, 2, 3, 0);
        parallelFolders.AccessibleName = "Число потоков для поиска в сетевых папках";
        folderOptions.Controls.Add(parallelFolders);
        folderPanel.Controls.Add(folderOptions, 0, 3);

        var folderActions = Grid(4, 1);
        folderActions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        for (int index = 0; index < 3; index++)
            folderActions.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        folderPanel.Controls.Add(folderActions, 0, 0);
        folderPath.Dock = DockStyle.Fill;
        folderPath.Margin = new Padding(3, 7, 6, 3);
        folderPath.AccessibleName = "Путь к папке";
        folderActions.Controls.Add(folderPath, 0, 0);
        folderActions.Controls.Add(ButtonFor("Добавить путь", delegate { AddTypedFolder(); }), 1, 0);
        folderActions.Controls.Add(ButtonFor("Обзор…", delegate { BrowseFolder(); }), 2, 0);
        var removePath = ButtonFor("Удалить путь", delegate
        {
            var selected = folders.SelectedNode as FolderNode;
            if (selected == null || selected.Parent != null) return;
            selected.Remove();
            foreach (FolderNode folder in new List<FolderNode>(folderErrors.Keys))
                if (folder.TreeView == null) ClearFolderError(folder);
            UpdateTabTitles();
        });
        removePath.Enabled = false;
        folders.AfterSelect += delegate
        {
            removePath.Enabled = folders.SelectedNode is FolderNode && folders.SelectedNode.Parent == null;
        };
        folderActions.Controls.Add(removePath, 3, 0);
        folderPath.KeyDown += delegate(object sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = true;
            AddTypedFolder();
        };

        var searchPanel = Grid(1, 3);
        searchPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 25F));
        searchPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 29F));
        searchPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        main.Controls.Add(searchPanel, 0, 2);
        searchPanel.Controls.Add(Caption("Слово или фраза"), 0, 0);
        query.Dock = DockStyle.Fill;
        query.AccessibleName = "Слово или фраза";
        searchPanel.Controls.Add(query, 0, 1);
        var options = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = Theme.Surface, ForeColor = Theme.Text };
        ConfigureOption(names, "В имени файла", true);
        ConfigureOption(contents, "В содержимом", true);
        ConfigureOption(exactPhrase, "Точная фраза", true);
        options.Controls.AddRange(new Control[] { names, contents, exactPhrase });
        searchPanel.Controls.Add(options, 0, 2);

        results.Dock = DockStyle.Fill;
        results.View = View.Details;
        results.FullRowSelect = true;
        results.MultiSelect = true;
        results.HideSelection = false;
        results.AccessibleName = "Результаты поиска";
        results.Columns.Add("Имя файла", 230);
        results.Columns.Add("Совпадение", 165);
        results.Columns.Add("Папка", 580);
        var resultPanel = Grid(1, 2);
        resultPanel.RowStyles.Add(new RowStyle(SizeType.Absolute, 39F));
        resultPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
        var selectionActions = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = Theme.Surface, ForeColor = Theme.Text };
        selectGroups = ButtonFor("Выбрать группы…", delegate { ChooseResultGroups(); });
        selectAll = ButtonFor("Выбрать все", delegate
        {
            results.BeginUpdate();
            try { foreach (ListViewItem row in results.Items) row.Selected = true; }
            finally { results.EndUpdate(); }
        });
        selectGroups.Enabled = false;
        selectAll.Enabled = false;
        selectionCount.AutoSize = true;
        selectionCount.Margin = new Padding(12, 9, 3, 0);
        selectionCount.ForeColor = Theme.Muted;
        selectionCount.BackColor = Theme.Surface;
        selectionCount.Text = "Выбрано файлов: 0";
        selectionActions.Controls.AddRange(new Control[] { selectGroups, selectAll, selectionCount });
        resultPanel.Controls.Add(selectionActions, 0, 0);
        resultPanel.Controls.Add(results, 0, 1);
        resultTab.Controls.Add(resultPanel);

        errors.Dock = DockStyle.Fill;
        errors.View = View.Details;
        errors.FullRowSelect = true;
        errors.MultiSelect = false;
        errors.HideSelection = false;
        errors.ShowItemToolTips = true;
        errors.AccessibleName = "Ошибки поиска и загрузки папок";
        errors.Columns.Add("Путь к ресурсу", 360);
        errors.Columns.Add("Операция", 150);
        errors.Columns.Add("Причина", 450);
        errors.ItemActivate += delegate
        {
            if (errors.SelectedItems.Count > 0) Tell(errors.SelectedItems[0].ToolTipText);
        };
        errorTab.Controls.Add(errors);
        explorer = new FolderExplorer(OpenFilePath, RevealInWindows);
        explorerTab.Controls.Add(explorer);
        retryComputers = ButtonFor("Повторить проверку", delegate { RetryComputers(); });
        retryComputers.Enabled = false;
        computerStatusTab.Controls.Add(CreateComputerStatusPanel());
        tabs.Dock = DockStyle.Fill;
        tabs.TabPages.AddRange(new[] { resultTab, errorTab, explorerTab });
        main.Controls.Add(tabs, 0, 3);

        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, BackColor = Theme.Canvas, ForeColor = Theme.Text };
        start = ButtonFor("Найти", delegate { StartSearch(); }, ButtonTone.Primary);
        start.MinimumSize = new Size(112, 32);
        stop = ButtonFor("Остановить", delegate
        {
            cancellation.Cancel();
            stop.Enabled = false;
            status.Text = "Остановка поиска…";
        }, ButtonTone.Danger);
        stop.Enabled = false;
        openFile = ButtonFor("Открыть файл", delegate { OpenSelectedFile(); });
        openFile.Enabled = false;
        reveal = ButtonFor("Открыть расположение", delegate { RevealSelected(); });
        reveal.Enabled = false;
        deleteFile = ButtonFor("Удалить…", delegate { DeleteSelected(); }, ButtonTone.Danger);
        deleteFile.Enabled = false;
        actions.Controls.AddRange(new Control[] { start, stop, openFile, reveal, deleteFile });
        results.SelectedIndexChanged += delegate
        {
            UpdateResultActions();
        };
        tabs.SelectedIndexChanged += delegate
        {
            openFile.Visible = reveal.Visible = deleteFile.Visible = tabs.SelectedTab == resultTab;
        };
        results.ItemActivate += delegate { OpenSelectedFile(); };
        main.Controls.Add(actions, 0, 4);
        AcceptButton = start;

        var location = Grid(2, 1);
        location.Padding = new Padding(8, 2, 8, 2);
        location.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130F));
        location.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
        location.Controls.Add(Caption("Текущая папка"), 0, 0);
        currentPath.Dock = DockStyle.Fill;
        currentPath.ReadOnly = true;
        currentPath.AccessibleName = "Путь к текущей папке";
        location.Controls.Add(currentPath, 1, 0);
        main.Controls.Add(location, 0, 5);

        progress.Dock = DockStyle.Fill;
        progress.Margin = new Padding(3, 3, 3, 2);
        progress.AccessibleName = "Ход поиска";
        main.Controls.Add(progress, 0, 6);

        var statusBar = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Canvas };
        Theme.DoubleBuffer(statusBar);
        statusBar.Paint += delegate(object sender, PaintEventArgs e)
        {
            using (Pen pen = new Pen(Theme.Border))
                e.Graphics.DrawLine(pen, 0, 0, statusBar.Width, 0);
        };
        status.Dock = DockStyle.Fill;
        status.TextAlign = ContentAlignment.MiddleLeft;
        status.AutoEllipsis = true;
        status.ForeColor = Theme.Muted;
        status.BackColor = Theme.Canvas;
        status.Padding = new Padding(2, 0, 8, 0);
        status.Text = "Выберите источник поиска и введите слово или фразу.";
        statusBar.Controls.Add(status);
        main.Controls.Add(statusBar, 0, 7);
        timer.Interval = 120;
        timer.Tick += delegate { RefreshResults(); };
        FormClosed += delegate
        {
            timer.Dispose();
            if (titleFont != null) titleFont.Dispose();
            if (subtitleFont != null) subtitleFont.Dispose();
            if (artTip != null) artTip.Dispose();
            if (cancellation != null) cancellation.Cancel();
        };
        ApplyArtVisibility();
    }

    private Control BuildHeader()
    {
        var header = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Canvas };
        Theme.DoubleBuffer(header);
        var title = new Label
        {
            Text = "FILE SEARCH",
            Font = titleFont,
            ForeColor = Theme.Accent,
            BackColor = Theme.Canvas,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft,
            Location = new Point(20, 4),
            Size = new Size(480, 30)
        };
        var subtitle = new Label
        {
            Text = "Поиск файлов и документов  ·  v1.0.0",
            Font = subtitleFont,
            ForeColor = Theme.Muted,
            BackColor = Theme.Canvas,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft,
            Location = new Point(20, 34),
            Size = new Size(560, 20)
        };
        artToggle.Location = new Point(0, 12);
        header.Controls.Add(title);
        header.Controls.Add(subtitle);
        header.Controls.Add(artToggle);
        header.Resize += delegate
        {
            artToggle.Location = new Point(Math.Max(0, header.ClientSize.Width - artToggle.Width - 2), 12);
            int limit = Math.Max(80, artToggle.Left - 16);
            title.Width = limit;
            subtitle.Width = limit;
        };
        header.Paint += delegate(object sender, PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (SolidBrush brush = new SolidBrush(Theme.Accent))
            {
                Point[] diamond = new Point[]
                {
                    new Point(4, 20),
                    new Point(10, 14),
                    new Point(16, 20),
                    new Point(10, 26)
                };
                e.Graphics.FillPolygon(brush, diamond);
            }
            e.Graphics.SmoothingMode = SmoothingMode.None;
            using (Pen pen = new Pen(Theme.Border))
                e.Graphics.DrawLine(pen, 0, header.Height - 1, header.Width, header.Height - 1);
        };
        artToggle.Click += delegate
        {
            if (Width < 860) return;
            artWanted = !artWanted;
            ApplyArtVisibility();
        };
        return header;
    }

    private void ApplyArtVisibility()
    {
        if (heroine == null || artToggle == null) return;
        bool narrow = Width < 860;
        bool show = artWanted && !narrow;
        if (heroine.Visible != show) heroine.Visible = show;
        artToggle.ArtVisible = show;
        artToggle.Enabled = !narrow;
        if (artTip != null)
        {
            string tip = narrow
                ? "Окно уже 860 px — иллюстрация скрыта"
                : (show ? "Скрыть иллюстрацию" : "Показать иллюстрацию");
            artTip.SetToolTip(artToggle, tip);
        }
        artToggle.Invalidate();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        ApplyArtVisibility();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        ApplyArtVisibility();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Theme.UseDarkTitle(Handle);
        TryLoadIcon();
    }

    private void TryLoadIcon()
    {
        if (Icon != null) return;
        try
        {
            Icon extracted = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            if (extracted != null) Icon = extracted;
        }
        catch (Exception)
        {
        }
    }

    private static TableLayoutPanel Grid(int columns, int rows)
    {
        var grid = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = columns,
            RowCount = rows,
            Margin = Padding.Empty,
            BackColor = Theme.Surface,
            ForeColor = Theme.Text
        };
        Theme.DoubleBuffer(grid);
        return grid;
    }

    private static Label Caption(string text)
    {
        return new Label
        {
            Text = text,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Theme.Text,
            BackColor = Theme.Surface,
            AutoEllipsis = true
        };
    }

    private static Button ButtonFor(string text, EventHandler handler, ButtonTone tone = ButtonTone.Secondary)
    {
        var button = new NeonButton
        {
            Text = text,
            AutoSize = true,
            MinimumSize = new Size(0, 32),
            Padding = new Padding(12, 0, 12, 0),
            Margin = new Padding(3, 4, 4, 3),
            Tone = tone
        };
        button.Click += handler;
        return button;
    }

    private static void ConfigureOption(CheckBox box, string text, bool check)
    {
        box.Text = text;
        box.AutoSize = true;
        box.Checked = check;
        box.Margin = new Padding(3, 5, 16, 3);
        ApplyChoiceChrome(box);
    }

    private static void ApplyChoiceChrome(ButtonBase box)
    {
        box.ForeColor = Theme.Text;
        box.BackColor = Theme.Surface;
        box.FlatStyle = FlatStyle.Flat;
        box.UseVisualStyleBackColor = false;
        box.FlatAppearance.BorderColor = Theme.Accent;
        box.FlatAppearance.CheckedBackColor = Color.FromArgb(12, 48, 72);
        box.FlatAppearance.MouseOverBackColor = Theme.SurfaceAlt;
        box.FlatAppearance.MouseDownBackColor = Theme.SurfaceAlt;
    }

    private static void StyleCombo(ComboBox box)
    {
        box.FlatStyle = FlatStyle.Flat;
        box.BackColor = Theme.Input;
        box.ForeColor = Theme.Text;
        box.DrawMode = DrawMode.OwnerDrawFixed;
        box.ItemHeight = 22;
        box.DrawItem += delegate(object sender, DrawItemEventArgs e)
        {
            string caption = e.Index >= 0 ? box.Items[e.Index].ToString() : box.Text;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            using (SolidBrush brush = new SolidBrush(selected ? Theme.Selection : Theme.Input))
                e.Graphics.FillRectangle(brush, e.Bounds);
            TextRenderer.DrawText(e.Graphics, caption, box.Font, e.Bounds, Theme.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.LeftAndRightPadding | TextFormatFlags.EndEllipsis);
        };
    }

    private static void StyleChecks(CheckedListBox box)
    {
        box.BackColor = Theme.Input;
        box.ForeColor = Theme.Text;
        box.BorderStyle = BorderStyle.None;
        box.DrawMode = DrawMode.OwnerDrawFixed;
        box.ItemHeight = 24;
        box.DrawItem += delegate(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            using (SolidBrush brush = new SolidBrush(selected ? Theme.Selection : Theme.Input))
                e.Graphics.FillRectangle(brush, e.Bounds);
            bool check = box.GetItemChecked(e.Index);
            Rectangle mark = new Rectangle(e.Bounds.X + 8, e.Bounds.Y + (e.Bounds.Height - 14) / 2, 14, 14);
            using (Pen pen = new Pen(check ? Theme.Accent : Theme.Muted))
                e.Graphics.DrawRectangle(pen, mark);
            if (check)
            {
                using (SolidBrush brush = new SolidBrush(Theme.Accent))
                    e.Graphics.FillRectangle(brush, mark.X + 3, mark.Y + 3, 9, 9);
            }
            Rectangle text = new Rectangle(e.Bounds.X + 30, e.Bounds.Y, Math.Max(0, e.Bounds.Width - 36), e.Bounds.Height);
            TextRenderer.DrawText(e.Graphics, box.Items[e.Index].ToString(), box.Font, text, Theme.Text,
                TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        };
    }

    private void BrowseFolder()
    {
        using (var dialog = new FolderBrowserDialog())
        {
            dialog.Description = "Выберите папку для поиска";
            dialog.ShowNewFolderButton = false;
            if (dialog.ShowDialog(this) == DialogResult.OK) AddFolder(dialog.SelectedPath);
        }
    }

    private void AddTypedFolder()
    {
        if (AddFolder(folderPath.Text)) folderPath.Clear();
    }

    private Control CreateComputerPanel()
    {
        var layout = Grid(1, 3);
        layout.Padding = new Padding(5);
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 39));
        Label intro = Caption("Введите по одному имени компьютера на строку, например N-11-00123. " +
            "В профилях будут проверены Рабочий стол, Загрузки, Документы и Изображения.");
        intro.ForeColor = Theme.Muted;
        layout.Controls.Add(intro, 0, 0);
        computerList.Dock = DockStyle.Fill;
        computerList.Multiline = true;
        computerList.ScrollBars = ScrollBars.Both;
        computerList.WordWrap = false;
        computerList.AcceptsReturn = true;
        computerList.MaxLength = 0;
        computerList.BackColor = Theme.Input;
        computerList.ForeColor = Theme.Text;
        computerList.AccessibleName = "Имена сетевых компьютеров";
        layout.Controls.Add(computerList, 0, 1);
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = Theme.Surface, ForeColor = Theme.Text };
        actions.Controls.Add(ButtonFor("Добавить из TXT/CSV…", delegate { ImportComputers(); }));
        actions.Controls.Add(new Label
        {
            AutoSize = true, Margin = new Padding(12, 9, 3, 0), Text = "Одновременно ПК",
            ForeColor = Theme.Muted, BackColor = Theme.Surface
        });
        parallelComputers.Margin = new Padding(3, 6, 3, 0);
        parallelComputers.AccessibleName = "Максимум одновременных проверок";
        actions.Controls.Add(parallelComputers);
        layout.Controls.Add(actions, 0, 2);
        return layout;
    }

    private Control CreateComputerStatusPanel()
    {
        var panel = Grid(1, 2);
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 39));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = Theme.Surface, ForeColor = Theme.Text };
        actions.Controls.Add(retryComputers);
        computerSummary.AutoSize = true;
        computerSummary.Margin = new Padding(10, 9, 3, 0);
        computerSummary.ForeColor = Theme.Muted;
        computerSummary.BackColor = Theme.Surface;
        actions.Controls.Add(computerSummary);
        panel.Controls.Add(actions, 0, 0);
        computerTable.Dock = DockStyle.Fill;
        computerTable.View = View.Details;
        computerTable.FullRowSelect = true;
        computerTable.ShowItemToolTips = true;
        computerTable.AccessibleName = "Ход поиска по сетевым компьютерам";
        computerTable.Columns.Add("Компьютер", 155);
        computerTable.Columns.Add("Доступ к Users", 140);
        computerTable.Columns.Add("Проверка", 150);
        computerTable.Columns.Add("Текущая папка или ошибка", 520);
        computerTable.ItemActivate += delegate
        {
            if (computerTable.SelectedItems.Count > 0)
                Tell(computerTable.SelectedItems[0].ToolTipText);
        };
        panel.Controls.Add(computerTable, 0, 1);
        return panel;
    }

    private void ImportComputers()
    {
        using (var dialog = new OpenFileDialog
        {
            Title = "Загрузить список компьютеров",
            Filter = "Списки TXT и CSV|*.txt;*.csv|Все файлы|*.*"
        })
        {
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                string text = ProfileTargets.ReadListFile(dialog.FileName);
                string separator = computerList.TextLength == 0 || computerList.Text.EndsWith("\n") ? "" : Environment.NewLine;
                computerList.AppendText(separator + text);
            }
            catch (Exception error)
            {
                if (!SearchJob.IsFileError(error)) throw;
                Tell("Не удалось загрузить список. " + error.Message);
            }
        }
    }

    private bool AddFolder(string input)
    {
        string path;
        try
        {
            string value = input.Trim().Trim('"');
            bool unc = value.StartsWith(@"\\", StringComparison.Ordinal);
            if (unc && value.Substring(2).Split(new[] { '\\', '/' },
                StringSplitOptions.RemoveEmptyEntries).Length < 2)
                throw new ArgumentException();
            if (!unc && (value.Length < 3 || !char.IsLetter(value[0]) || value[1] != ':' ||
                (value[2] != '\\' && value[2] != '/')))
                throw new ArgumentException();
            path = Path.GetFullPath(value);
            if (path.Length > Path.GetPathRoot(path).Length) path = path.TrimEnd('\\');
        }
        catch (Exception error)
        {
            if (!SearchJob.IsFileError(error)) throw;
            Tell(@"Укажите полный путь, например C:\Документы или \\сервер\папка.");
            return false;
        }
        AddRoot(path);
        return true;
    }

    private void AddRoot(string path)
    {
        FolderNode root = null;
        foreach (FolderNode candidate in folders.Nodes)
        {
            if (!string.Equals(candidate.DirectoryPath, path, StringComparison.OrdinalIgnoreCase)) continue;
            root = candidate;
            break;
        }
        if (root == null)
        {
            root = new FolderNode(path, path);
            UpdateFolderMark(root);
            folders.Nodes.Add(root);
        }
        folders.SelectedNode = root;
        root.Expand();
    }

    private void LoadSubfolders(FolderNode folder)
    {
        if (folder.Loaded || folder.Loading) return;
        folder.Loading = true;
        folder.Nodes[0].Text = "Загрузка папок…";
        folder.Nodes[0].ToolTipText = string.Empty;
        string path = folder.DirectoryPath;
        Task.Run(delegate
        {
            var children = new List<DirectoryInfo>(new DirectoryInfo(path).EnumerateDirectories());
            children.Sort((first, second) => StringComparer.CurrentCultureIgnoreCase.Compare(first.Name, second.Name));
            return children;
        }).ContinueWith(task =>
        {
            Exception error = task.IsFaulted ? task.Exception.GetBaseException() : null;
            try
            {
                BeginInvoke(new Action(() => ShowSubfolders(folder, error == null ? task.Result : null, error)));
            }
            catch (InvalidOperationException)
            {
                if (IsHandleCreated && !Disposing && !IsDisposed) throw;
            }
        }, TaskScheduler.Default);
    }

    private void ShowSubfolders(FolderNode folder, List<DirectoryInfo> children, Exception error)
    {
        if (IsDisposed || folder.TreeView != folders) return;
        folder.Loading = false;
        if (error != null)
        {
            folder.Nodes[0].Text = "Ошибка чтения. Сверните и раскройте папку для повтора.";
            folder.Nodes[0].ToolTipText = error.Message;
            ClearFolderError(folder);
            var row = ErrorRow(new SearchFailure(folder.DirectoryPath, "Загрузка подпапок", error.Message));
            folderErrors.Add(folder, row);
            if (!ProfileResults) errors.Items.Add(row);
            UpdateTabTitles();
            return;
        }
        ClearFolderError(folder);
        UpdateTabTitles();
        folders.BeginUpdate();
        try
        {
            bool expanded = folder.IsExpanded;
            folder.Nodes.Clear();
            foreach (DirectoryInfo child in children)
            {
                var node = new FolderNode(child.Name, child.FullName);
                UpdateFolderMark(node);
                folder.Nodes.Add(node);
            }
            folder.Loaded = true;
            if (expanded && folder.Nodes.Count > 0) folder.Expand();
        }
        finally { folders.EndUpdate(); }
    }

    private void StartSearch()
    {
        if (searchTask != null || deletingFile) return;
        string term = exactPhrase.Checked ? query.Text : query.Text.Trim();
        if (string.IsNullOrWhiteSpace(term)) { Tell("Введите слово или фразу для поиска."); query.Focus(); return; }
        if (!names.Checked && !contents.Checked) { Tell("Выберите поиск по имени или содержимому."); return; }
        var roots = new List<string>();
        List<string> profiles = null;
        List<ComputerScan> computers = null;
        if (scopeTabs.SelectedTab == thisPcScope)
        {
            try { profiles = readLocalProfiles(); }
            catch (Exception error)
            {
                if (!SearchJob.IsFileError(error)) throw;
                Tell("Не удалось получить список профилей Windows. " + error.Message);
                return;
            }
            if (profiles.Count == 0) { Tell("На этом ПК не найдены зарегистрированные папки профилей."); return; }
        }
        else if (scopeTabs.SelectedTab == computerScope)
        {
            try
            {
                computers = readComputerRoots(computerList.Text).ConvertAll(path => new ComputerScan(path));
            }
            catch (FormatException error) { Tell(error.Message); computerList.Focus(); return; }
        }
        else
        {
            var pending = new Stack<FolderNode>();
            foreach (FolderNode folder in folders.Nodes) pending.Push(folder);
            while (pending.Count > 0)
            {
                FolderNode folder = pending.Pop();
                if (folder.Checked) roots.Add(folder.DirectoryPath);
                foreach (TreeNode child in folder.Nodes)
                {
                    var subfolder = child as FolderNode;
                    if (subfolder != null) pending.Push(subfolder);
                }
            }
            if (roots.Count == 0) { Tell("Отметьте хотя бы одну папку."); return; }
        }
        resultScope = scopeTabs.SelectedTab;
        if (resultScope == folderScope)
        {
            folderChecks.Clear();
            foreach (string path in roots) folderChecks[path.TrimEnd('\\')] = FolderCheckState.Pending;
            RefreshFolderMarks();
        }
        results.Items.Clear();
        errors.Items.Clear();
        if (!ProfileResults)
            foreach (ListViewItem row in folderErrors.Values) errors.Items.Add(row);
        UpdateTabTitles();
        cancellation = new CancellationTokenSource();
        var current = new SearchJob(roots, term, names.Checked, contents.Checked, exactPhrase.Checked,
            includeSubfolders.Checked, cancellation.Token, profiles, computers, (int)parallelComputers.Value,
            (int)parallelFolders.Value);
        lastComputerJob = computers == null ? null : current;
        computerTable.Items.Clear();
        if (computers != null)
        {
            if (!tabs.TabPages.Contains(computerStatusTab)) tabs.TabPages.Add(computerStatusTab);
            computerTable.BeginUpdate();
            foreach (ComputerScan computer in computers)
            {
                string name = computer.UsersPath.Split(new[] { '\\' }, StringSplitOptions.RemoveEmptyEntries)[0];
                var row = new ListViewItem(new[] { name, "", "", "" }) { Tag = computer };
                computerTable.Items.Add(row);
            }
            computerTable.EndUpdate();
            tabs.SelectedTab = computerStatusTab;
        }
        else
        {
            tabs.TabPages.Remove(computerStatusTab);
            tabs.SelectedTab = resultTab;
        }
        BeginSearch(current);
    }

    private void BeginSearch(SearchJob current)
    {
        currentPath.Clear();
        job = current;
        start.Enabled = false;
        stop.Enabled = true;
        progress.Style = ProgressBarStyle.Marquee;
        progress.MarqueeAnimationSpeed = 30;
        status.Text = "Поиск…";
        searchTask = Task.Factory.StartNew(current.Run, CancellationToken.None,
            TaskCreationOptions.LongRunning, TaskScheduler.Default);
        RefreshComputerRows();
        UpdateResultActions();
        timer.Start();
    }

    private void RefreshResults()
    {
        string activePath = (job.ComputerCount > 0 ? RefreshComputerRows() : job.CurrentFolder) ?? string.Empty;
        if (currentPath.Text != activePath) currentPath.Text = activePath;

        Hit hit;
        var batch = new List<ListViewItem>();
        while (batch.Count < 350 && job.Hits.TryDequeue(out hit))
        {
            var row = new ListViewItem(Path.GetFileName(hit.Path));
            row.SubItems.Add(hit.Name ? (hit.Content ? "Имя и содержимое" : "Имя") : "Содержимое");
            row.SubItems.Add(Path.GetDirectoryName(hit.Path));
            row.Tag = hit;
            batch.Add(row);
        }
        if (batch.Count > 0) results.Items.AddRange(batch.ToArray());

        SearchFailure failure;
        var errorBatch = new List<ListViewItem>();
        while (errorBatch.Count < 350 && job.Failures.TryDequeue(out failure))
            errorBatch.Add(ErrorRow(failure));
        if (errorBatch.Count > 0) errors.Items.AddRange(errorBatch.ToArray());
        FolderCheckResult folderCheck;
        bool folderMarksChanged = false;
        for (int index = 0; index < 1200 && job.FolderChecks.TryDequeue(out folderCheck); index++)
        {
            folderChecks[folderCheck.Path.TrimEnd('\\')] = folderCheck.State;
            folderMarksChanged = true;
        }
        if (folderMarksChanged) RefreshFolderMarks();
        UpdateTabTitles();

        string counts = string.Format("Папок: {0:N0}   Файлов: {1:N0}   Найдено: {2:N0}",
            Interlocked.Read(ref job.CheckedFolders), Interlocked.Read(ref job.CheckedFiles),
            results.Items.Count);
        if (job.ComputerCount > 0)
            counts = string.Format("ПК: {0:N0}/{1:N0}   ", Volatile.Read(ref job.CheckedComputers), job.ComputerCount) + counts;
        else if (job.ProfileCount > 0)
            counts = string.Format("Профилей: {0:N0}/{1:N0}   ", Volatile.Read(ref job.CheckedProfiles), job.ProfileCount) + counts;
        if (!searchTask.IsCompleted || !job.Hits.IsEmpty || !job.Failures.IsEmpty || !job.FolderChecks.IsEmpty)
        {
            int workers = Volatile.Read(ref job.ActiveNetworkWorkers);
            if (workers > 0) counts = string.Format("Потоков: {0:N0}   ", workers) + counts;
            status.Text = (cancellation.IsCancellationRequested ? "Остановка…   " : "Поиск…   ") + counts;
            return;
        }
        timer.Stop();
        currentPath.Clear();
        bool stopped = cancellation.IsCancellationRequested;
        bool failed = searchTask.IsFaulted;
        if (resultScope == folderScope && (stopped || failed))
        {
            foreach (string path in new List<string>(folderChecks.Keys))
                if (folderChecks[path] == FolderCheckState.Running) folderChecks[path] = FolderCheckState.Interrupted;
            RefreshFolderMarks();
        }
        progress.MarqueeAnimationSpeed = 0;
        progress.Style = ProgressBarStyle.Continuous;
        progress.Value = stopped || failed ? 0 : progress.Maximum;
        status.Text = (failed ? "Сбой поиска.   " : stopped ? "Остановлено.   " : "Завершено.   ") + counts;
        if (failed)
            Tell("Поиск прерван. " + searchTask.Exception.GetBaseException().Message);
        searchTask = null;
        job = null;
        cancellation.Dispose();
        cancellation = null;
        start.Enabled = true;
        stop.Enabled = false;
        RefreshComputerRows();
        UpdateResultActions();
    }

    private string RefreshComputerRows()
    {
        int remaining = 0;
        int active = 0;
        string activePath = null;
        foreach (ListViewItem row in computerTable.Items)
        {
            var computer = (ComputerScan)row.Tag;
            ComputerState state = computer.State;
            ComputerAccess access = computer.Access;
            string path = computer.CurrentPath;
            string detail = state == ComputerState.Running ? path : computer.FirstError;
            string accessText = access == ComputerAccess.Available ? "Доступен" :
                access == ComputerAccess.Unavailable ? "Недоступен" : "Не определён";
            string stateText;
            switch (state)
            {
                case ComputerState.Running: stateText = "Проверяется"; break;
                case ComputerState.Completed: stateText = "Проверен"; break;
                case ComputerState.Partial: stateText = "С ошибками"; break;
                case ComputerState.Interrupted: stateText = "Прервана"; break;
                default: stateText = "Не проверен"; break;
            }
            if (state == ComputerState.Running)
            {
                active++;
                if (activePath == null) activePath = path;
            }
            else if (state != ComputerState.Completed) remaining++;
            if (SetCell(row, 1, accessText) | SetCell(row, 2, stateText) | SetCell(row, 3, detail ?? ""))
                row.ToolTipText = computer.UsersPath + "\r\n" + accessText + " · " + stateText +
                    (string.IsNullOrEmpty(detail) ? "" : "\r\n" + detail);
            Color foreground;
            switch (state)
            {
                case ComputerState.Running: foreground = Theme.Scanning; break;
                case ComputerState.Completed: foreground = Theme.Done; break;
                case ComputerState.Partial:
                case ComputerState.Unavailable: foreground = Theme.Error; break;
                case ComputerState.Interrupted: foreground = Theme.Canceled; break;
                default: foreground = Theme.Queued; break;
            }
            if (row.ForeColor.ToArgb() != foreground.ToArgb()) row.ForeColor = foreground;
        }
        string summary = string.Format("В работе: {0:N0}   Требуют проверки: {1:N0}", active, remaining);
        if (computerSummary.Text != summary) computerSummary.Text = summary;
        retryComputers.Enabled = lastComputerJob != null && searchTask == null && !deletingFile && remaining > 0;
        return activePath;
    }

    private static bool SetCell(ListViewItem row, int column, string value)
    {
        if (row.SubItems[column].Text == value) return false;
        row.SubItems[column].Text = value;
        return true;
    }

    private void RefreshFolderMarks()
    {
        var pending = new Stack<FolderNode>();
        foreach (FolderNode root in folders.Nodes) pending.Push(root);
        while (pending.Count > 0)
        {
            FolderNode folder = pending.Pop();
            UpdateFolderMark(folder);
            foreach (TreeNode child in folder.Nodes)
            {
                var subfolder = child as FolderNode;
                if (subfolder != null) pending.Push(subfolder);
            }
        }
    }

    private void UpdateFolderMark(FolderNode folder)
    {
        FolderCheckState state;
        bool hasStatus = folderChecks.TryGetValue(folder.DirectoryPath.TrimEnd('\\'), out state);
        Color foreground = Color.Empty;
        if (hasStatus)
        {
            switch (state)
            {
                case FolderCheckState.Pending: foreground = Theme.Queued; break;
                case FolderCheckState.Running: foreground = Theme.Scanning; break;
                case FolderCheckState.Completed: foreground = Theme.Done; break;
                case FolderCheckState.Failed: foreground = Theme.Error; break;
                case FolderCheckState.Interrupted: foreground = Theme.Canceled; break;
            }
        }
        if (folder.ForeColor.ToArgb() != foreground.ToArgb()) folder.ForeColor = foreground;
        string stateText = "";
        if (hasStatus)
        {
            switch (state)
            {
                case FolderCheckState.Pending: stateText = "В очереди"; break;
                case FolderCheckState.Running: stateText = "Проверяется"; break;
                case FolderCheckState.Completed: stateText = "Проверена"; break;
                case FolderCheckState.Failed: stateText = "С ошибками"; break;
                case FolderCheckState.Interrupted: stateText = "Прервана"; break;
            }
        }
        string text = hasStatus ? folder.DisplayName + "   [" + stateText + "]" : folder.DisplayName;
        if (folder.Text != text) folder.Text = text;
        string tip = hasStatus ? folder.DirectoryPath + "\r\nФайлы в этой папке · " + stateText : folder.DirectoryPath;
        if (folder.ToolTipText != tip) folder.ToolTipText = tip;
    }

    private void RetryComputers()
    {
        if (!retryComputers.Enabled) return;
        var remaining = new List<ComputerScan>();
        foreach (ListViewItem row in computerTable.Items)
        {
            var computer = (ComputerScan)row.Tag;
            if (computer.State == ComputerState.Completed) continue;
            computer.Reset();
            remaining.Add(computer);
        }
        var retrying = new HashSet<ComputerScan>(remaining);
        for (int index = results.Items.Count - 1; index >= 0; index--)
            if (retrying.Contains(((Hit)results.Items[index].Tag).Computer)) results.Items.RemoveAt(index);
        for (int index = errors.Items.Count - 1; index >= 0; index--)
            if (retrying.Contains(((SearchFailure)errors.Items[index].Tag).Computer)) errors.Items.RemoveAt(index);
        UpdateTabTitles();
        scopeTabs.SelectedTab = computerScope;
        cancellation = new CancellationTokenSource();
        BeginSearch(lastComputerJob.RetryComputers(remaining, (int)parallelComputers.Value, cancellation.Token));
    }

    private void ClearFolderError(FolderNode folder)
    {
        ListViewItem row;
        if (!folderErrors.TryGetValue(folder, out row)) return;
        row.Remove();
        folderErrors.Remove(folder);
    }

    private void UpdateTabTitles()
    {
        string title = resultScope == thisPcScope ? "Результаты на этом ПК" :
            resultScope == computerScope ? "Результаты по компьютерам" : "Результаты";
        string resultTitle = string.Format("{0} ({1:N0})", title, results.Items.Count);
        string errorTitle = string.Format("Ошибки ({0:N0})", errors.Items.Count);
        if (resultTab.Text != resultTitle) resultTab.Text = resultTitle;
        if (errorTab.Text != errorTitle) errorTab.Text = errorTitle;
    }

    private static ListViewItem ErrorRow(SearchFailure failure)
    {
        var row = new ListViewItem(failure.Path) { Tag = failure };
        row.SubItems.Add(failure.Operation);
        row.SubItems.Add(failure.Message.Replace("\r", " ").Replace("\n", " "));
        row.ToolTipText = failure.Path + Environment.NewLine + failure.Operation +
            Environment.NewLine + failure.Message;
        return row;
    }

    private void OpenSelectedFile()
    {
        if (results.SelectedItems.Count != 1) return;
        OpenFilePath(((Hit)results.SelectedItems[0].Tag).Path);
    }

    private void UpdateResultActions()
    {
        int selected = results.SelectedItems.Count;
        bool ready = searchTask == null && !deletingFile;
        deleteFile.Enabled = ready && selected > 0;
        openFile.Enabled = reveal.Enabled = selected == 1;
        selectGroups.Enabled = selectAll.Enabled = ready && results.Items.Count > 0;
        selectionCount.Text = string.Format("Выбрано файлов: {0:N0}", selected);
    }

    private void ChooseResultGroups()
    {
        using (var dialog = ResultDialog("Выбор групп файлов"))
        {
            var layout = Grid(1, 3);
            layout.Padding = new Padding(12);
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 35));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            var kind = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
            kind.Items.AddRange(new object[] { "По папке", "По серверу или диску", "По расширению файла" });
            kind.AccessibleName = "Группировка найденных файлов";
            StyleCombo(kind);
            var groups = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = true, HorizontalScrollbar = true };
            groups.AccessibleName = "Группы найденных файлов";
            StyleChecks(groups);
            kind.SelectedIndexChanged += delegate
            {
                groups.Items.Clear();
                foreach (ResultGroup group in GroupResults(kind.SelectedIndex)) groups.Items.Add(group);
            };
            kind.SelectedIndex = 0;
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, BackColor = Theme.Surface, WrapContents = false };
            var cancel = ButtonFor("Отмена", delegate { dialog.DialogResult = DialogResult.Cancel; });
            var choose = ButtonFor("Выбрать отмеченные", delegate { dialog.DialogResult = DialogResult.OK; }, ButtonTone.Primary);
            choose.Enabled = false;
            groups.ItemCheck += delegate(object sender, ItemCheckEventArgs e)
            {
                int selected = groups.CheckedItems.Count;
                if (e.CurrentValue == CheckState.Checked) selected--;
                if (e.NewValue == CheckState.Checked) selected++;
                choose.Enabled = selected > 0;
            };
            kind.SelectedIndexChanged += delegate { choose.Enabled = false; };
            buttons.Controls.AddRange(new Control[] { cancel, choose });
            layout.Controls.Add(kind, 0, 0);
            layout.Controls.Add(groups, 0, 1);
            layout.Controls.Add(buttons, 0, 2);
            dialog.Controls.Add(layout);
            dialog.AcceptButton = choose;
            dialog.CancelButton = cancel;
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            var selectedRows = new HashSet<ListViewItem>();
            foreach (ResultGroup group in groups.CheckedItems) selectedRows.UnionWith(group.Rows);
            results.BeginUpdate();
            try { foreach (ListViewItem row in results.Items) row.Selected = selectedRows.Contains(row); }
            finally { results.EndUpdate(); }
        }
    }

    private IEnumerable<ResultGroup> GroupResults(int kind)
    {
        var groups = new SortedDictionary<string, ResultGroup>(StringComparer.OrdinalIgnoreCase);
        foreach (ListViewItem row in results.Items)
        {
            string path = ((Hit)row.Tag).Path;
            string key = Path.GetDirectoryName(path);
            if (kind == 1)
            {
                string root = Path.GetPathRoot(path);
                key = root.StartsWith(@"\\", StringComparison.Ordinal)
                    ? root.Split(new[] { '\\' }, StringSplitOptions.RemoveEmptyEntries)[0] : root;
            }
            else if (kind == 2)
            {
                key = Path.GetExtension(path);
                if (key.Length == 0) key = "Без расширения";
            }
            ResultGroup group;
            if (!groups.TryGetValue(key, out group)) groups.Add(key, group = new ResultGroup(key));
            group.Rows.Add(row);
        }
        return groups.Values;
    }

    private sealed class ResultGroup
    {
        public readonly string Name;
        public readonly List<ListViewItem> Rows = new List<ListViewItem>();

        public ResultGroup(string name) { Name = name; }
        public override string ToString() { return string.Format("{0}  ({1:N0})", Name, Rows.Count); }
    }

    private Form ResultDialog(string title)
    {
        Form dialog = new Form();
        dialog.Text = title;
        dialog.Font = Font;
        dialog.ClientSize = new Size(710, 440);
        dialog.MinimumSize = new Size(530, 340);
        dialog.StartPosition = FormStartPosition.CenterParent;
        dialog.MinimizeBox = false;
        dialog.MaximizeBox = false;
        dialog.ShowInTaskbar = false;
        dialog.ShowIcon = true;
        dialog.BackColor = Theme.Surface;
        dialog.ForeColor = Theme.Text;
        dialog.HandleCreated += delegate
        {
            Theme.UseDarkTitle(dialog.Handle);
            try
            {
                if (Icon != null) dialog.Icon = (Icon)Icon.Clone();
            }
            catch (Exception)
            {
            }
        };
        return dialog;
    }

    private void DeleteSelected()
    {
        if (!deleteFile.Enabled) return;
        var selected = new List<ListViewItem>();
        var paths = new List<string>();
        var unique = new HashSet<string>(StringComparer.Ordinal);
        foreach (ListViewItem row in results.SelectedItems)
        {
            selected.Add(row);
            string path = ((Hit)row.Tag).Path;
            if (unique.Add(path)) paths.Add(path);
        }
        if (!ConfirmDeletion(paths)) return;
        BeginDeleting(selected, paths);
    }

    private bool ConfirmDeletion(List<string> paths)
    {
        using (var dialog = ResultDialog("Подтверждение удаления файлов"))
        {
            var layout = Grid(1, 3);
            layout.Padding = new Padding(12);
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
            layout.Controls.Add(Caption(string.Format(
                "Будет удалено файлов: {0:N0}\r\nФайлы будут удалены по указанным путям без корзины.", paths.Count)), 0, 0);
            layout.Controls.Add(new DarkTextBox
            {
                Dock = DockStyle.Fill, ReadOnly = true, Multiline = true, WordWrap = false, ScrollBars = ScrollBars.Both,
                BorderStyle = BorderStyle.FixedSingle, BackColor = Theme.Input, ForeColor = Theme.Text,
                MaxLength = 0, Text = string.Join(Environment.NewLine, paths), AccessibleName = "Полные пути к удаляемым файлам"
            }, 0, 1);
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft, BackColor = Theme.Surface, WrapContents = false };
            var cancel = ButtonFor("Отмена", delegate { dialog.DialogResult = DialogResult.Cancel; });
            var confirm = ButtonFor("Удалить файлы", delegate { dialog.DialogResult = DialogResult.OK; }, ButtonTone.Danger);
            buttons.Controls.AddRange(new Control[] { cancel, confirm });
            layout.Controls.Add(buttons, 0, 2);
            dialog.Controls.Add(layout);
            dialog.AcceptButton = cancel;
            dialog.CancelButton = cancel;
            dialog.ActiveControl = cancel;
            return dialog.ShowDialog(this) == DialogResult.OK;
        }
    }

    private void BeginDeleting(List<ListViewItem> selected, List<string> paths)
    {
        deletingFile = true;
        RefreshComputerRows();
        start.Enabled = false;
        UpdateResultActions();
        status.Text = string.Format("Удаление файлов: {0:N0}…", paths.Count);
        Task.Run(() => ResultFile.DeleteBatch(paths)).ContinueWith(task =>
        {
            try { BeginInvoke(new Action(() => FinishDeleting(selected, paths, task))); }
            catch (InvalidOperationException)
            {
                if (IsHandleCreated && !Disposing && !IsDisposed) throw;
            }
        }, TaskScheduler.Default);
    }

    private void FinishDeleting(List<ListViewItem> selected, List<string> paths, Task<List<SearchFailure>> task)
    {
        if (IsDisposed) return;
        deletingFile = false;
        start.Enabled = true;
        if (task.IsFaulted)
        {
            status.Text = "Удаление прервано.";
            Tell(status.Text + " " + task.Exception.GetBaseException().Message);
        }
        else
        {
            var failed = new HashSet<string>(StringComparer.Ordinal);
            var attempted = new HashSet<string>(paths, StringComparer.Ordinal);
            for (int index = errors.Items.Count - 1; index >= 0; index--)
            {
                var previous = (SearchFailure)errors.Items[index].Tag;
                if (previous.Operation == ResultFile.DeleteOperation && attempted.Contains(previous.Path))
                    errors.Items.RemoveAt(index);
            }
            foreach (SearchFailure failure in task.Result)
            {
                failed.Add(failure.Path);
                errors.Items.Add(ErrorRow(failure));
            }
            foreach (ListViewItem row in selected)
                if (!failed.Contains(((Hit)row.Tag).Path)) row.Remove();
            status.Text = string.Format("Удалено файлов: {0:N0}   Ошибок удаления: {1:N0}", paths.Count - failed.Count, failed.Count);
            if (failed.Count > 0) tabs.SelectedTab = errorTab;
        }
        UpdateTabTitles();
        RefreshComputerRows();
        UpdateResultActions();
    }

    private void OpenFilePath(string path)
    {
        var startInfo = ResultFile.GetStartInfo(path);
        if (startInfo == null)
        {
            Tell("Для этого типа файла просмотр из программы недоступен.");
            return;
        }
        try
        {
            using (Process.Start(startInfo)) { }
        }
        catch (System.ComponentModel.Win32Exception error)
        {
            Tell("Не удалось открыть файл. " + error.Message);
        }
    }

    private void RevealSelected()
    {
        if (results.SelectedItems.Count != 1) return;
        string path = ((Hit)results.SelectedItems[0].Tag).Path;
        tabs.SelectedTab = explorerTab;
        explorer.Navigate(Path.GetDirectoryName(path), path);
    }

    private void RevealInWindows(string path)
    {
        try
        {
            using (Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + path + "\"")
            {
                UseShellExecute = true
            })) { }
        }
        catch (System.ComponentModel.Win32Exception error)
        {
            Tell("Не удалось открыть расположение. " + error.Message);
        }
    }

    private void Tell(string message)
    {
        if (message == null) message = "";
        using (Form dialog = ResultDialog(Text))
        {
            int height = Math.Min(480, Math.Max(190, 130 + Math.Min(message.Length, 800) / 2));
            dialog.ClientSize = new Size(520, height);
            dialog.MinimumSize = new Size(380, 190);
            var layout = Grid(1, 2);
            layout.Padding = new Padding(14, 12, 14, 10);
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44F));
            var body = new DarkTextBox();
            body.Dock = DockStyle.Fill;
            body.Multiline = true;
            body.ReadOnly = true;
            body.BorderStyle = BorderStyle.None;
            body.ScrollBars = message.Length > 280 ? ScrollBars.Vertical : ScrollBars.None;
            body.BackColor = Theme.Surface;
            body.ForeColor = Theme.Text;
            body.Text = message;
            body.TabStop = false;
            layout.Controls.Add(body, 0, 0);
            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,
                BackColor = Theme.Surface,
                WrapContents = false
            };
            Button ok = ButtonFor("ОК", delegate { dialog.DialogResult = DialogResult.OK; }, ButtonTone.Primary);
            buttons.Controls.Add(ok);
            layout.Controls.Add(buttons, 0, 1);
            dialog.Controls.Add(layout);
            dialog.AcceptButton = ok;
            dialog.CancelButton = ok;
            dialog.ShowDialog(this);
        }
    }

    private sealed class FolderExplorer : UserControl
    {
        private readonly ListView entries = new DarkListView();
        private readonly TextBox address = new DarkTextBox();
        private readonly Label information = Caption("Выберите файл на вкладке «Результаты» и нажмите «Открыть расположение».");
        private readonly Button up;
        private readonly Button open;
        private readonly Button windowsExplorer;
        private readonly Action<string> openFile;
        private string parentPath;
        private int navigationId;

        public FolderExplorer(Action<string> openFile, Action<string> revealInWindows)
        {
            this.openFile = openFile;
            Dock = DockStyle.Fill;
            BackColor = Theme.Surface;
            DoubleBuffered = true;
            information.ForeColor = Theme.Muted;
            information.BackColor = Theme.Surface;
            var layout = Grid(1, 3);
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 39));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 27));

            var toolbar = Grid(4, 1);
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            up = ButtonFor("Вверх", delegate
            {
                if (parentPath != null) Navigate(parentPath, address.Text);
            });
            up.Enabled = false;
            address.Dock = DockStyle.Fill;
            address.Margin = new Padding(3, 7, 3, 3);
            address.ReadOnly = true;
            address.AccessibleName = "Путь к папке в проводнике";
            open = ButtonFor("Открыть", delegate { OpenEntry(); });
            open.Enabled = false;
            windowsExplorer = ButtonFor("В Проводнике Windows", delegate
            {
                if (entries.SelectedItems.Count > 0)
                    revealInWindows(((FileSystemInfo)entries.SelectedItems[0].Tag).FullName);
            });
            windowsExplorer.Enabled = false;
            toolbar.Controls.Add(up, 0, 0);
            toolbar.Controls.Add(address, 1, 0);
            toolbar.Controls.Add(open, 2, 0);
            toolbar.Controls.Add(windowsExplorer, 3, 0);
            layout.Controls.Add(toolbar, 0, 0);

            entries.Dock = DockStyle.Fill;
            entries.View = View.Details;
            entries.FullRowSelect = true;
            entries.MultiSelect = false;
            entries.HideSelection = false;
            entries.ShowItemToolTips = true;
            entries.AccessibleName = "Файлы и папки в проводнике";
            entries.Columns.Add("Имя", 500);
            entries.Columns.Add("Тип", 110);
            entries.Resize += delegate
            {
                entries.Columns[0].Width = Math.Max(120, entries.ClientSize.Width - 135);
            };
            entries.SelectedIndexChanged += delegate
            {
                open.Enabled = windowsExplorer.Enabled = entries.SelectedItems.Count > 0;
            };
            entries.ItemActivate += delegate { OpenEntry(); };
            layout.Controls.Add(entries, 0, 1);
            information.AutoEllipsis = true;
            layout.Controls.Add(information, 0, 2);
            Controls.Add(layout);
        }

        public void Navigate(string path, string selectedPath)
        {
            DirectoryInfo directory = new DirectoryInfo(path);
            DirectoryInfo parent = directory.Parent;
            parentPath = parent == null ? null : parent.FullName;
            up.Enabled = parentPath != null;
            address.Text = directory.FullName;
            entries.Items.Clear();
            information.Text = "Загрузка содержимого папки…";
            int request = ++navigationId;
            Task.Run(delegate
            {
                var found = new List<FileSystemInfo>(directory.EnumerateFileSystemInfos());
                found.Sort((first, second) =>
                {
                    int byType = (second is DirectoryInfo).CompareTo(first is DirectoryInfo);
                    return byType != 0 ? byType : StringComparer.CurrentCultureIgnoreCase.Compare(first.Name, second.Name);
                });
                return found;
            }).ContinueWith(task =>
            {
                Exception error = task.IsFaulted ? task.Exception.GetBaseException() : null;
                try
                {
                    BeginInvoke(new Action(delegate
                    {
                        if (IsDisposed || request != navigationId) return;
                        if (error != null)
                        {
                            information.Text = "Не удалось открыть папку. " + error.Message;
                            return;
                        }
                        ShowEntries(task.Result, selectedPath);
                    }));
                }
                catch (InvalidOperationException)
                {
                    if (IsHandleCreated && !Disposing && !IsDisposed) throw;
                }
            }, TaskScheduler.Default);
        }

        private void ShowEntries(List<FileSystemInfo> found, string selectedPath)
        {
            var rows = new List<ListViewItem>(found.Count);
            ListViewItem selected = null;
            foreach (FileSystemInfo entry in found)
            {
                bool isFolder = entry is DirectoryInfo;
                var row = new ListViewItem(entry.Name) { Tag = entry, ToolTipText = entry.FullName };
                row.SubItems.Add(isFolder ? "Папка" : "Файл");
                rows.Add(row);
                if (string.Equals(entry.FullName, selectedPath, StringComparison.OrdinalIgnoreCase)) selected = row;
            }
            entries.Items.AddRange(rows.ToArray());
            if (selected != null)
            {
                selected.Selected = selected.Focused = true;
                selected.EnsureVisible();
                if (Visible) entries.Focus();
            }
            information.Text = selectedPath != null && selected == null
                ? "Файл или папка больше не найдены в этом расположении."
                : string.Format("Объектов: {0:N0}", found.Count);
        }

        private void OpenEntry()
        {
            if (entries.SelectedItems.Count == 0) return;
            var entry = (FileSystemInfo)entries.SelectedItems[0].Tag;
            if (entry is DirectoryInfo) Navigate(entry.FullName, null);
            else openFile(entry.FullName);
        }
    }

    private sealed class FolderNode : TreeNode
    {
        public readonly string DirectoryPath;
        public readonly string DisplayName;
        public bool Loaded;
        public bool Loading;

        public FolderNode(string name, string path) : base(name)
        {
            DirectoryPath = path;
            DisplayName = name;
            ToolTipText = path;
            Nodes.Add(new TreeNode("Раскройте папку, чтобы увидеть подпапки") { ForeColor = Theme.Muted });
        }
    }
}

internal static class ProfileTargets
{
    private static readonly Regex UserSid = new Regex(@"\AS-1-(?:5-21|12-1)(?:-[0-9]+){4}\z", RegexOptions.IgnoreCase);
    private static readonly Regex ComputerName = new Regex(@"\A[A-Za-z0-9](?:[A-Za-z0-9-]*[A-Za-z0-9])?(?:\.[A-Za-z0-9](?:[A-Za-z0-9-]*[A-Za-z0-9])?)*\z");
    private static readonly HashSet<string> ComputerHeaders = new HashSet<string>(
        new[] { "компьютер", "имя компьютера", "пк", "computer", "hostname", "host" }, StringComparer.OrdinalIgnoreCase);

    public static List<string> FindLocalProfiles()
    {
        var view = Environment.Is64BitOperatingSystem ? RegistryView.Registry64 : RegistryView.Default;
        using (RegistryKey machine = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view))
        using (RegistryKey profiles = machine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion\ProfileList"))
        {
            if (profiles == null) throw new IOException("Раздел ProfileList отсутствует в реестре Windows.");
            return ReadLocalProfiles(profiles);
        }
    }

    private static List<string> ReadLocalProfiles(RegistryKey profiles)
    {
        var paths = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string sid in profiles.GetSubKeyNames())
        {
            if (!UserSid.IsMatch(sid)) continue;
            using (RegistryKey profile = profiles.OpenSubKey(sid))
            {
                string imagePath = profile == null ? null : profile.GetValue("ProfileImagePath") as string;
                if (string.IsNullOrWhiteSpace(imagePath)) continue;
                string path = Environment.ExpandEnvironmentVariables(imagePath.Trim()).Replace('/', '\\');
                if (path.Length <= 3 || !char.IsLetter(path[0]) || path[1] != ':' || path[2] != '\\') continue;
                try { path = Path.GetFullPath(path).TrimEnd('\\'); }
                catch (ArgumentException) { continue; }
                catch (NotSupportedException) { continue; }
                catch (PathTooLongException) { continue; }
                if (path.Length > 2 && seen.Add(path)) paths.Add(path);
            }
        }
        paths.Sort(StringComparer.OrdinalIgnoreCase);
        return paths;
    }

    public static string ReadListFile(string path)
    {
        try { return File.ReadAllText(path, new UTF8Encoding(false, true)); }
        catch (DecoderFallbackException) { return File.ReadAllText(path, Encoding.GetEncoding(1251)); }
    }

    public static List<string> ParseComputerRoots(string text)
    {
        var paths = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        using (var lines = new StringReader(text))
        {
            string line;
            int lineNumber = 0;
            while ((line = lines.ReadLine()) != null)
            {
                lineNumber++;
                string value = line.Trim().Trim('|').Trim();
                if (value.Length == 0 || Regex.IsMatch(value, @"\A[\s|:\-]+\z")) continue;
                if (value.Length >= 2 && value[0] == '"' && value[value.Length - 1] == '"')
                    value = value.Substring(1, value.Length - 2);
                if (ComputerHeaders.Contains(value)) continue;
                if (value.Length > 253 || !ComputerName.IsMatch(value))
                    throw new FormatException(string.Format("Проверьте строку {0}. Укажите только имя компьютера.", lineNumber));
                string path = @"\\" + value + @"\c$\Users";
                if (seen.Add(path)) paths.Add(path);
            }
        }
        if (paths.Count == 0) throw new FormatException("Добавьте хотя бы одно имя компьютера.");
        return paths;
    }

}

internal static class ResultFile
{
    public const string DeleteOperation = "Удаление файла";

    public static List<SearchFailure> DeleteBatch(IEnumerable<string> paths)
    {
        var failures = new List<SearchFailure>();
        foreach (string path in paths)
        {
            try
            {
                if ((File.GetAttributes(path) & FileAttributes.Directory) != 0)
                    throw new IOException("Выбранный путь теперь указывает на папку.");
                File.Delete(path);
            }
            catch (Exception error)
            {
                if (!SearchJob.IsFileError(error)) throw;
                failures.Add(new SearchFailure(path, DeleteOperation, error.Message));
            }
        }
        return failures;
    }

    private static readonly HashSet<string> DocumentsAndMedia = new HashSet<string>(
        (".txt .csv .tsv .doc .docx .docm .xls .xlsx .xlsm .xlsb .ppt .pptx .pptm .ppsx .odt .ods .odp " +
         ".pdf .xps .rtf .epub .png .jpg .jpeg .jfif .gif .bmp .tif .tiff .ico .svg .webp .heic " +
         ".mp3 .wav .aac .m4a .ogg .flac .mp4 .m4v .mov .avi .mkv .webm .wmv").Split(' '),
        StringComparer.OrdinalIgnoreCase);

    public static ProcessStartInfo GetStartInfo(string path)
    {
        string extension = Path.GetExtension(path);
        if (DocumentsAndMedia.Contains(extension))
            return new ProcessStartInfo(path) { UseShellExecute = true, Verb = "open" };
        if (SearchJob.IsTextExtension(extension))
            return new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "notepad.exe"), "\"" + path + "\"")
                { UseShellExecute = false };
        return null;
    }
}

internal enum ComputerState { Pending, Running, Completed, Partial, Unavailable, Interrupted }
internal enum ComputerAccess { Unknown, Available, Unavailable }

internal sealed class ComputerScan
{
    public readonly string UsersPath;
    public volatile ComputerState State;
    public volatile ComputerAccess Access;
    public volatile string CurrentPath;
    public volatile string FirstError;

    public ComputerScan(string usersPath) { UsersPath = usersPath; }

    public void Reset()
    {
        Access = ComputerAccess.Unknown;
        CurrentPath = FirstError = null;
        State = ComputerState.Pending;
    }
}

internal sealed class Hit
{
    public readonly string Path;
    public readonly bool Name;
    public readonly bool Content;
    public readonly ComputerScan Computer;

    public Hit(string path, bool name, bool content, ComputerScan computer)
    {
        Path = path;
        Name = name;
        Content = content;
        Computer = computer;
    }
}

internal sealed class SearchFailure
{
    public readonly string Path;
    public readonly string Operation;
    public readonly string Message;
    public readonly ComputerScan Computer;

    public SearchFailure(string path, string operation, string message, ComputerScan computer = null)
    {
        Path = path;
        Operation = operation;
        Message = message;
        Computer = computer;
    }
}

internal enum FolderCheckState { Pending, Running, Completed, Failed, Interrupted }

internal sealed class FolderCheckResult
{
    public readonly string Path;
    public readonly FolderCheckState State;

    public FolderCheckResult(string path, FolderCheckState state)
    {
        Path = path;
        State = state;
    }
}

internal sealed class SearchJob
{
    private static readonly HashSet<string> TextExtensions = new HashSet<string>(
        (".txt .log .csv .tsv .tab .md .rst .ini .cfg .conf .config .json .jsonl .xml .html .htm " +
         ".css .yaml .yml .toml .sql .ps1 .psm1 .bat .cmd .sh .py .js .ts .cs .java .c .cpp .h " +
         ".hpp .php .rb .go .rs .srt .vtt .reg .tex .properties").Split(' '), StringComparer.OrdinalIgnoreCase);
    private static readonly Regex WordParts = new Regex(@"[\p{L}\p{M}\p{N}]");
    private static readonly Encoding Utf8 = new UTF8Encoding(false, true);
    private static readonly Encoding Legacy = Encoding.GetEncoding(1251);
    private static readonly HashSet<string> SpecialUserFolders = new HashSet<string>(
        new[] { "All Users", "Default", "Default User", "Public", "defaultuser0" }, StringComparer.OrdinalIgnoreCase);
    private static readonly HashSet<string> ProfileSearchFolders = new HashSet<string>(
        new[] { "Desktop", "Downloads", "Documents", "Pictures", "Рабочий стол", "Загрузки", "Документы", "Изображения" },
        StringComparer.OrdinalIgnoreCase);

    public readonly ConcurrentQueue<Hit> Hits = new ConcurrentQueue<Hit>();
    public readonly ConcurrentQueue<SearchFailure> Failures = new ConcurrentQueue<SearchFailure>();
    public readonly ConcurrentQueue<FolderCheckResult> FolderChecks = new ConcurrentQueue<FolderCheckResult>();
    public long CheckedFolders;
    public long CheckedFiles;
    public int CheckedProfiles;
    public int ProfileCount { get { return profiles == null ? 0 : profiles.Count; } }
    public int CheckedComputers;
    public int ActiveNetworkWorkers;
    public int ComputerCount { get { return computers == null ? 0 : computers.Count; } }
    public string CurrentFolder
    {
        get
        {
            foreach (var active in activeNetworkPaths) return active.Value;
            return Volatile.Read(ref currentFolder);
        }
    }

    private string currentFolder;
    private readonly ConcurrentDictionary<int, string> activeNetworkPaths = new ConcurrentDictionary<int, string>();
    private readonly IEnumerable<string> roots;
    private readonly IList<string> profiles;
    private readonly IList<ComputerScan> computers;
    private readonly int parallelComputers;
    private readonly int parallelFolders;
    private readonly string term;
    private readonly bool names;
    private readonly bool contents;
    private readonly bool exactPhrase;
    private readonly bool needsLeftBoundary;
    private readonly bool needsRightBoundary;
    private readonly bool includeSubfolders;
    private readonly CancellationToken token;

    public SearchJob(IEnumerable<string> roots, string term, bool names, bool contents, bool exactPhrase,
        bool includeSubfolders, CancellationToken token, IList<string> profiles = null,
        IList<ComputerScan> computers = null, int parallelComputers = 4, int parallelFolders = 4)
    {
        this.roots = roots;
        this.profiles = profiles;
        this.computers = computers;
        this.parallelComputers = parallelComputers;
        this.parallelFolders = parallelFolders;
        this.term = term;
        this.names = names;
        this.contents = contents;
        this.exactPhrase = exactPhrase;
        needsLeftBoundary = exactPhrase && WordParts.IsMatch(term[0].ToString());
        needsRightBoundary = exactPhrase && WordParts.IsMatch(term[term.Length - 1].ToString());
        this.includeSubfolders = includeSubfolders;
        this.token = token;
    }

    public SearchJob RetryComputers(IList<ComputerScan> remaining, int parallelism, CancellationToken cancellationToken)
    {
        return new SearchJob(new string[0], term, names, contents, exactPhrase, false,
            cancellationToken, null, remaining, parallelism);
    }

    public void Run()
    {
        var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            if (computers != null)
                Parallel.ForEach(computers,
                    new ParallelOptions { CancellationToken = token, MaxDegreeOfParallelism = parallelComputers }, ScanComputer);
            if (profiles != null)
            {
                foreach (string profile in profiles)
                {
                    ScanProfile(profile, visited);
                    Interlocked.Increment(ref CheckedProfiles);
                }
            }
            var local = new List<string>();
            var network = new List<string>();
            foreach (string path in roots)
                (IsNetworkFolder(path) ? network : local).Add(path);
            if (parallelFolders == 1)
                ScanFolders(network, includeSubfolders, false, visited);
            else if (network.Count > 0)
                ScanNetworkFolders(network);
            ScanFolders(local, includeSubfolders, false, visited);
        }
        catch (OperationCanceledException)
        {
            if (!token.IsCancellationRequested) throw;
        }
        finally
        {
            Volatile.Write(ref currentFolder, null);
        }
    }

    private void ScanComputer(ComputerScan computer)
    {
        token.ThrowIfCancellationRequested();
        computer.State = ComputerState.Running;
        try
        {
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var profilesFound = FindDirectories(computer.UsersPath, name => !SpecialUserFolders.Contains(name),
                "Получение списка профилей", "Проверка профиля", computer, true);
            foreach (string profile in profilesFound) ScanProfile(profile, visited, computer);
            token.ThrowIfCancellationRequested();
            computer.State = computer.Access == ComputerAccess.Unavailable ? ComputerState.Unavailable :
                computer.FirstError != null ? ComputerState.Partial : ComputerState.Completed;
            Interlocked.Increment(ref CheckedComputers);
        }
        finally
        {
            computer.CurrentPath = null;
            if (computer.State == ComputerState.Running) computer.State = ComputerState.Interrupted;
        }
    }

    private void ScanProfile(string profile, HashSet<string> visited, ComputerScan computer = null)
    {
        var folders = FindDirectories(profile, ProfileSearchFolders.Contains,
            "Получение папок профиля", "Проверка папки профиля", computer);
        ScanFolders(folders, true, true, visited, computer);
    }

    private List<string> FindDirectories(string path, Predicate<string> includeName, string listOperation,
        string childOperation, ComputerScan computer, bool checkAccess = false)
    {
        token.ThrowIfCancellationRequested();
        ReportFolder(path, computer);
        var found = new List<string>();
        try
        {
            foreach (DirectoryInfo directory in new DirectoryInfo(path).EnumerateDirectories())
            {
                if (checkAccess) computer.Access = ComputerAccess.Available;
                token.ThrowIfCancellationRequested();
                if (!includeName(directory.Name)) continue;
                try
                {
                    if ((directory.Attributes & FileAttributes.ReparsePoint) == 0) found.Add(directory.FullName);
                }
                catch (Exception error)
                {
                    if (!IsFileError(error)) throw;
                    RecordFailure(directory.FullName, childOperation, error, computer);
                }
            }
            if (checkAccess) computer.Access = ComputerAccess.Available;
        }
        catch (Exception error)
        {
            if (!IsFileError(error)) throw;
            if (checkAccess && computer.Access == ComputerAccess.Unknown) computer.Access = ComputerAccess.Unavailable;
            RecordFailure(path, listOperation, error, computer);
        }
        return found;
    }

    private void ScanFolders(IEnumerable<string> paths, bool recursive, bool fromProfile, HashSet<string> visited,
        ComputerScan computer = null)
    {
        var pending = new Stack<string>();
        foreach (string path in paths) pending.Push(path);
        Action<string> addFolder = recursive ? (Action<string>)pending.Push : null;
        while (pending.Count > 0)
        {
            token.ThrowIfCancellationRequested();
            string path = pending.Pop();
            if (!visited.Add(path.TrimEnd('\\'))) continue;
            var progress = fromProfile ? null : new FolderProgress(path);
            ScanFolder(path, entry =>
            {
                if (!CheckFile(entry.FullName, entry.Name, computer) && progress != null)
                    progress.MarkError();
            }, addFolder, computer, progress);
        }
    }

    private static bool IsNetworkFolder(string path)
    {
        if (path.StartsWith(@"\\", StringComparison.Ordinal)) return true;
        try { return new DriveInfo(Path.GetPathRoot(path)).DriveType == DriveType.Network; }
        catch (Exception error)
        {
            if (!IsFileError(error)) throw;
            return false;
        }
    }

    private struct NetworkWork
    {
        public readonly string Path;
        public readonly string FileName;
        public readonly FolderProgress Folder;

        public NetworkWork(string path, string fileName, FolderProgress folder = null)
        {
            Path = path;
            FileName = fileName;
            Folder = folder;
        }
    }

    private sealed class FolderProgress
    {
        public readonly string Path;
        public int Outstanding = 1;
        public int Error;

        public FolderProgress(string path) { Path = path; }
        public void MarkError() { Interlocked.Exchange(ref Error, 1); }
    }

    private void ScanNetworkFolders(List<string> paths)
    {
        using (var pending = new BlockingCollection<NetworkWork>())
        using (var stopWorkers = CancellationTokenSource.CreateLinkedTokenSource(token))
        {
            var visited = new ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);
            int outstanding = 0;
            Action<NetworkWork> enqueue = work =>
            {
                Interlocked.Increment(ref outstanding);
                pending.Add(work);
            };
            Action<string> enqueueFolder = path =>
            {
                if (visited.TryAdd(path.TrimEnd('\\'), 0)) enqueue(new NetworkWork(path, null));
            };
            foreach (string path in paths) enqueueFolder(path);

            Action<FileSystemInfo, FolderProgress> scheduleFile = (entry, folder) =>
            {
                // Keep the file backlog small. A worker can check files inline while enumerating.
                if (pending.Count >= parallelFolders * 8)
                {
                    if (!CheckFile(entry.FullName, entry.Name, null)) folder.MarkError();
                }
                else
                {
                    Interlocked.Increment(ref folder.Outstanding);
                    enqueue(new NetworkWork(entry.FullName, entry.Name, folder));
                }
            };
            Action<string> scheduleFolder = includeSubfolders ? enqueueFolder : null;
            var options = new ParallelOptions { CancellationToken = stopWorkers.Token, MaxDegreeOfParallelism = parallelFolders };
            Parallel.For(0, parallelFolders, options, worker =>
            {
                try
                {
                    foreach (NetworkWork work in pending.GetConsumingEnumerable(stopWorkers.Token))
                    {
                        int workerId = Thread.CurrentThread.ManagedThreadId;
                        activeNetworkPaths[workerId] = work.Folder == null ? work.Path : work.Folder.Path;
                        Interlocked.Increment(ref ActiveNetworkWorkers);
                        try
                        {
                            token.ThrowIfCancellationRequested();
                            if (work.FileName == null)
                            {
                                var folder = new FolderProgress(work.Path);
                                ScanFolder(work.Path, entry => scheduleFile(entry, folder), scheduleFolder, null, folder, false);
                            }
                            else
                            {
                                if (!CheckFile(work.Path, work.FileName, null)) work.Folder.MarkError();
                                FinishFolderWork(work.Folder);
                            }
                        }
                        finally
                        {
                            string previousPath;
                            activeNetworkPaths.TryRemove(workerId, out previousPath);
                            Interlocked.Decrement(ref ActiveNetworkWorkers);
                            // Work can enqueue more work. Close the queue only after the last item finishes.
                            if (Interlocked.Decrement(ref outstanding) == 0) pending.CompleteAdding();
                        }
                    }
                }
                catch (OperationCanceledException)
                {
                    if (!token.IsCancellationRequested) throw;
                }
                catch
                {
                    stopWorkers.Cancel();
                    throw;
                }
            });
        }
    }

    private void ScanFolder(string path, Action<FileSystemInfo> check, Action<string> enqueueFolder,
        ComputerScan computer, FolderProgress progress, bool reportCurrent = true)
    {
        if (reportCurrent) ReportFolder(path, computer);
        if (progress != null) FolderChecks.Enqueue(new FolderCheckResult(path, FolderCheckState.Running));
        try
        {
            foreach (FileSystemInfo entry in new DirectoryInfo(path).EnumerateFileSystemInfos())
            {
                token.ThrowIfCancellationRequested();
                var child = entry as DirectoryInfo;
                if (child == null)
                    check(entry);
                else if (enqueueFolder != null)
                {
                    try
                    {
                        if ((child.Attributes & FileAttributes.ReparsePoint) == 0) enqueueFolder(child.FullName);
                    }
                    catch (Exception error)
                    {
                        if (!IsFileError(error)) throw;
                        RecordFailure(child.FullName, "Проверка подпапки", error, computer);
                        if (progress != null) progress.MarkError();
                    }
                }
            }
        }
        catch (Exception error)
        {
            if (!IsFileError(error)) throw;
            RecordFailure(path, "Просмотр папки", error, computer);
            if (progress != null) progress.MarkError();
        }
        if (progress == null) Interlocked.Increment(ref CheckedFolders);
        else FinishFolderWork(progress);
    }

    private void FinishFolderWork(FolderProgress folder)
    {
        if (Interlocked.Decrement(ref folder.Outstanding) != 0 || token.IsCancellationRequested) return;
        Interlocked.Increment(ref CheckedFolders);
        FolderChecks.Enqueue(new FolderCheckResult(folder.Path,
            Volatile.Read(ref folder.Error) == 0 ? FolderCheckState.Completed : FolderCheckState.Failed));
    }

    private void ReportFolder(string path, ComputerScan computer)
    {
        if (computer != null) computer.CurrentPath = path;
        else Volatile.Write(ref currentFolder, path);
    }

    private void RecordFailure(string path, string operation, Exception error, ComputerScan computer)
    {
        if (computer != null && computer.FirstError == null)
            computer.FirstError = path + " — " + error.Message;
        Failures.Enqueue(new SearchFailure(path, operation, error.Message, computer));
    }

    private bool CheckFile(string path, string fileName, ComputerScan computer)
    {
        bool foundName = names && Matches(fileName);
        bool foundContent = false;
        bool readable = true;
        if (contents)
        {
            try { foundContent = SearchContent(path); }
            catch (Exception error)
            {
                if (!IsFileError(error) && !(error is InvalidDataException) && !(error is XmlException)) throw;
                RecordFailure(path, "Чтение файла", error, computer);
                readable = false;
            }
        }
        Interlocked.Increment(ref CheckedFiles);
        if (foundName || foundContent) Hits.Enqueue(new Hit(path, foundName, foundContent, computer));
        return readable;
    }

    public static bool IsFileError(Exception error)
    {
        return error is IOException || error is UnauthorizedAccessException ||
            error is System.Security.SecurityException || error is ArgumentException || error is NotSupportedException;
    }

    public static bool IsTextExtension(string extension)
    {
        return TextExtensions.Contains(extension);
    }

    private bool Matches(string value)
    {
        int start = 0;
        while (start <= value.Length - term.Length)
        {
            int index = value.IndexOf(term, start, StringComparison.OrdinalIgnoreCase);
            if (index == -1) return false;
            int end = index + term.Length;
            if ((!needsLeftBoundary || index == 0 || !WordParts.IsMatch(value[index - 1].ToString())) &&
                (!needsRightBoundary || end == value.Length || !WordParts.IsMatch(value[end].ToString())))
                return true;
            start = index + 1;
        }
        return false;
    }

    private bool SearchContent(string path)
    {
        string extension = Path.GetExtension(path).ToLowerInvariant();
        if (IsTextExtension(extension))
        {
            try { return ReadText(path, Utf8); }
            catch (DecoderFallbackException) { return ReadText(path, Legacy); }
        }
        if (extension != ".docx" && extension != ".xlsx" && extension != ".pptx") return false;
        using (var stream = OpenFile(path))
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
        {
            if (extension == ".xlsx") return SearchSpreadsheet(archive);
            foreach (ZipArchiveEntry entry in archive.Entries)
            {
                token.ThrowIfCancellationRequested();
                string part = entry.FullName;
                bool selected = extension == ".docx"
                    ? Regex.IsMatch(part, @"^word/(document|footnotes|endnotes|header[0-9]+|footer[0-9]+)\.xml$")
                    : Regex.IsMatch(part, @"^ppt/(slides/slide|notesSlides/notesSlide)[0-9]+\.xml$");
                if (!selected) continue;
                foreach (string paragraph in ReadGroups(entry, "p", "t", null))
                    if (Matches(paragraph)) return true;
            }
        }
        return false;
    }

    private bool SearchSpreadsheet(ZipArchive archive)
    {
        var sharedMatches = new HashSet<int>();
        ZipArchiveEntry shared = archive.GetEntry("xl/sharedStrings.xml");
        if (shared != null)
        {
            int index = 0;
            foreach (string value in ReadGroups(shared, "si", "t", null))
            {
                if (Matches(value)) sharedMatches.Add(index);
                index++;
            }
        }
        foreach (ZipArchiveEntry entry in archive.Entries)
        {
            token.ThrowIfCancellationRequested();
            if (!Regex.IsMatch(entry.FullName, @"^xl/worksheets/[^/]+\.xml$")) continue;
            using (XmlReader reader = OpenXml(entry))
            {
                while (reader.Read())
                {
                    token.ThrowIfCancellationRequested();
                    if (reader.NodeType != XmlNodeType.Element || reader.LocalName != "c") continue;
                    bool sharedCell = reader.GetAttribute("t") == "s";
                    string value = ReadGroup(reader, "t", "v");
                    int index;
                    if (sharedCell ? int.TryParse(value, out index) && sharedMatches.Contains(index) : Matches(value))
                        return true;
                }
            }
        }
        return false;
    }

    private IEnumerable<string> ReadGroups(ZipArchiveEntry entry, string group, string text, string alternate)
    {
        using (XmlReader reader = OpenXml(entry))
        {
            while (reader.Read())
            {
                token.ThrowIfCancellationRequested();
                if (reader.NodeType == XmlNodeType.Element && reader.LocalName == group)
                    yield return ReadGroup(reader, text, alternate);
            }
        }
    }

    private string ReadGroup(XmlReader reader, string text, string alternate)
    {
        var value = new StringBuilder();
        using (XmlReader inner = reader.ReadSubtree())
        {
            while (inner.Read())
            {
                token.ThrowIfCancellationRequested();
                if (inner.NodeType != XmlNodeType.Element) continue;
                if ((inner.LocalName == text || inner.LocalName == alternate) && !inner.IsEmptyElement)
                    value.Append(inner.ReadString());
                else if (inner.LocalName == "tab")
                    value.Append(exactPhrase ? '\t' : ' ');
                else if (inner.LocalName == "br" || inner.LocalName == "cr")
                    value.Append(exactPhrase ? '\n' : ' ');
            }
        }
        return value.ToString();
    }

    private static XmlReader OpenXml(ZipArchiveEntry entry)
    {
        return XmlReader.Create(entry.Open(),
            new XmlReaderSettings { CloseInput = true, DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null });
    }

    private bool ReadText(string path, Encoding encoding)
    {
        using (var stream = OpenFile(path))
        using (var reader = new StreamReader(stream, encoding, true, 16384))
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                token.ThrowIfCancellationRequested();
                if (Matches(line)) return true;
            }
        }
        return false;
    }

    private static FileStream OpenFile(string path)
    {
        return new FileStream(path, FileMode.Open, FileAccess.Read,
            FileShare.ReadWrite | FileShare.Delete, 16384, FileOptions.SequentialScan);
    }
}
