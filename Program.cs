// Mosaico v0.6.1 — organizador modular de janelas para Windows.
// Espacos modulares (slots) que voce move e redimensiona arrastando as bordas.
// Arraste para dentro: janelas de outros programas (soltando sobre o Mosaico),
// arquivos, imagens, textos e links. Janelas encaixadas continuam sendo as
// janelas reais dos programas — o Mosaico so as posiciona sobre o espaco e
// elas acompanham mover/redimensionar. Nada de Electron: WinForms nativo,
// um unico .exe pequeno e leve.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;

namespace Mosaico
{
    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            // DPI por monitor: sem isso, em monitor com escala (125% etc.) as
            // coordenadas desalinham e a janela encaixada fica torta/quebrada.
            try { Native.SetProcessDpiAwarenessContext(new IntPtr(-4)); }
            catch { try { Native.SetProcessDPIAware(); } catch { } }
            // GitHub exige TLS 1.2+; o padrao antigo do .NET Framework pode falhar.
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    internal sealed class DarkMenuColorTable : ProfessionalColorTable
    {
        public override Color MenuBorder { get { return Theme.Border; } }
        public override Color ToolStripDropDownBackground { get { return Theme.SlotBg; } }
        public override Color ImageMarginGradientBegin { get { return Theme.SlotBg; } }
        public override Color ImageMarginGradientMiddle { get { return Theme.SlotBg; } }
        public override Color ImageMarginGradientEnd { get { return Theme.SlotBg; } }
        public override Color MenuItemSelected { get { return Theme.SlotHeader; } }
        public override Color MenuItemSelectedGradientBegin { get { return Theme.SlotHeader; } }
        public override Color MenuItemSelectedGradientEnd { get { return Theme.SlotHeader; } }
        public override Color MenuItemBorder { get { return Theme.Border; } }
        public override Color MenuItemPressedGradientBegin { get { return Theme.SlotHeader; } }
        public override Color MenuItemPressedGradientEnd { get { return Theme.SlotHeader; } }
        public override Color SeparatorDark { get { return Theme.Border; } }
        public override Color SeparatorLight { get { return Theme.SlotBg; } }
        public override Color CheckBackground { get { return Theme.SlotHeader; } }
        public override Color CheckSelectedBackground { get { return Theme.SlotHeader; } }
        public override Color CheckPressedBackground { get { return Theme.SlotHeader; } }
    }

    internal static class Theme
    {
        public static readonly ToolStripRenderer MenuRenderer =
            new ToolStripProfessionalRenderer(new DarkMenuColorTable());
        // Tema escuro em cinza, 3 tons: fundo / superficie / borda.
        public static readonly Color Bg = Color.FromArgb(16, 16, 16);         // fundo
        public static readonly Color CanvasBg = Color.FromArgb(16, 16, 16);   // fundo
        public static readonly Color SlotBg = Color.FromArgb(16, 16, 16);     // fundo
        public static readonly Color SlotHeader = Color.FromArgb(30, 30, 30); // superficie
        public static readonly Color Border = Color.FromArgb(52, 52, 52);     // borda suave
        public static readonly Color Accent = Color.FromArgb(217, 217, 217);  // destaque claro
        public static readonly Color Accent2 = Color.FromArgb(168, 168, 168);
        public static readonly Color Mid = Color.FromArgb(52, 52, 52);
        public static readonly Color Text = Color.FromArgb(240, 240, 240);
        public static readonly Color Muted = Color.FromArgb(168, 168, 168);
        public static readonly Font TitleFont = new Font("Segoe UI Semibold", 9f);
        public static readonly Font BodyFont = new Font("Segoe UI", 9.5f);
        public static readonly Font SmallFont = new Font("Segoe UI", 8.5f);
        public static readonly Font HintFont = new Font("Segoe UI", 10f, FontStyle.Italic);

        public static GraphicsPath Rounded(Rectangle r, int radius)
        {
            GraphicsPath p = new GraphicsPath();
            int d = radius * 2;
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }

    internal static class AppInfo
    {
        public const string Version = "0.6.1";
        public const string Repo = "artuSants/projeto-mosaico";
    }

    internal enum SlotKind { Blank, Window, Image, Note, File, Link }

    internal static class Native
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }

        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
        public delegate void WinEventProc(IntPtr hook, uint eventType, IntPtr hWnd,
            int idObject, int idChild, uint thread, uint time);

        public const uint EVENT_SYSTEM_MOVESIZESTART = 0x000A;
        public const uint EVENT_SYSTEM_MOVESIZEEND = 0x000B;
        public const int GWLP_HWNDPARENT = -8;
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_NOOWNERZORDER = 0x0200;
        public const int SW_RESTORE = 9;
        public static readonly IntPtr HWND_TOP = IntPtr.Zero;

        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr value);
        [DllImport("dwmapi.dll")]
        public static extern int DwmGetWindowAttribute(IntPtr hWnd, int attr, out RECT rect, int size);

        // Retangulo VISIVEL da janela, sem a borda invisivel de sombra/resize
        // que o GetWindowRect inclui. E ele que tem que preencher o espaco.
        public static Rectangle FrameBoundsOf(IntPtr hWnd)
        {
            RECT r;
            if (DwmGetWindowAttribute(hWnd, 9, out r, Marshal.SizeOf(typeof(RECT))) == 0)
                return Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
            return RectOf(hWnd);
        }
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr hWnd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int count);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetClassName(IntPtr hWnd, StringBuilder text, int count);
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
        [DllImport("user32.dll")]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int cmd);
        [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr hWnd, uint flags);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        public static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        public static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int index, IntPtr value);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
        public static extern int GetWindowLong32(IntPtr hWnd, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
        public static extern int SetWindowLong32(IntPtr hWnd, int index, int value);
        [DllImport("user32.dll")]
        public static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module,
            WinEventProc cb, uint pid, uint tid, uint flags);
        [DllImport("user32.dll")] public static extern bool UnhookWinEvent(IntPtr hook);

        public static IntPtr GetOwner(IntPtr hWnd)
        {
            if (IntPtr.Size == 8) return GetWindowLongPtr64(hWnd, GWLP_HWNDPARENT);
            return new IntPtr(GetWindowLong32(hWnd, GWLP_HWNDPARENT));
        }

        public static void SetOwner(IntPtr hWnd, IntPtr owner)
        {
            if (IntPtr.Size == 8) SetWindowLongPtr64(hWnd, GWLP_HWNDPARENT, owner);
            else SetWindowLong32(hWnd, GWLP_HWNDPARENT, owner.ToInt32());
        }

        public static int GetExStyle(IntPtr hWnd)
        {
            if (IntPtr.Size == 8) return (int)GetWindowLongPtr64(hWnd, GWL_EXSTYLE).ToInt64();
            return GetWindowLong32(hWnd, GWL_EXSTYLE);
        }

        public static string TitleOf(IntPtr hWnd)
        {
            StringBuilder sb = new StringBuilder(512);
            GetWindowText(hWnd, sb, sb.Capacity);
            return sb.ToString();
        }

        public static string ClassOf(IntPtr hWnd)
        {
            StringBuilder sb = new StringBuilder(256);
            GetClassName(hWnd, sb, sb.Capacity);
            return sb.ToString();
        }

        public static Rectangle RectOf(IntPtr hWnd)
        {
            RECT r;
            if (!GetWindowRect(hWnd, out r)) return Rectangle.Empty;
            return Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
        }
    }

    // Um espaco modular do canvas.
    internal class SlotControl : Panel
    {
        public const int HeaderH = 24;
        private const int Edge = 8;
        private const int MinW = 220;
        private const int MinH = 150;

        public SlotKind Kind = SlotKind.Blank;
        public string TitleText = "Espaço livre";
        public string Content = "";
        public IntPtr Docked = IntPtr.Zero;
        public Rectangle OriginalRect = Rectangle.Empty;
        public IntPtr OriginalOwner = IntPtr.Zero;
        public bool Selected = false;
        public bool DropHover = false;

        private Image cachedImage;
        private Icon fileIcon;

        public event Action<SlotControl> Changed;       // moveu/redimensionou (sincroniza janela)
        public event Action<SlotControl> DragEnded;     // soltou o arrasto (salva layout)
        public event Action<SlotControl> CloseRequested;
        public event Action<SlotControl> ActionRequested; // abrir arquivo/link ou soltar janela
        public event Action<SlotControl> Picked;          // clicou/selecionou
        public event Action<SlotControl, IDataObject> DroppedData;
        public event Action<SlotControl, bool> DoubleClicked; // bool = foi no cabecalho
        public delegate bool LayoutResizeHandler(SlotControl slot, Rectangle proposed, int dir);
        public event LayoutResizeHandler LayoutResizeRequested;

        public SlotControl()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.UserPaint, true);
            AllowDrop = true;
            BackColor = Theme.CanvasBg;
            MinimumSize = new Size(MinW, MinH);
        }

        public Rectangle BodyRect
        {
            get { return new Rectangle(2, HeaderH + 2, Math.Max(10, Width - 4), Math.Max(10, Height - HeaderH - 4)); }
        }

        public bool HasAction
        {
            get { return Kind == SlotKind.Window || Kind == SlotKind.File || Kind == SlotKind.Link; }
        }

        public string KindLabel
        {
            get
            {
                switch (Kind)
                {
                    case SlotKind.Window: return "JANELA";
                    case SlotKind.Image: return "IMAGEM";
                    case SlotKind.Note: return "NOTA";
                    case SlotKind.File: return "ARQUIVO";
                    case SlotKind.Link: return "LINK";
                    default: return "LIVRE";
                }
            }
        }

        public void SetContent(SlotKind kind, string title, string content)
        {
            Kind = kind;
            TitleText = string.IsNullOrEmpty(title) ? "Espaço livre" : title;
            Content = content == null ? "" : content;
            if (cachedImage != null) { cachedImage.Dispose(); cachedImage = null; }
            if (fileIcon != null) { fileIcon.Dispose(); fileIcon = null; }
            try
            {
                if (kind == SlotKind.Image && File.Exists(Content))
                    cachedImage = LoadScaled(Content, 1280);
                else if (kind == SlotKind.File && File.Exists(Content))
                    fileIcon = Icon.ExtractAssociatedIcon(Content);
            }
            catch { /* arquivo sumiu: o espaco mostra o caminho mesmo assim */ }
            Invalidate();
        }

        private static Image LoadScaled(string path, int maxSide)
        {
            using (Image src = Image.FromFile(path))
            {
                double scale = Math.Min(1.0, (double)maxSide / Math.Max(src.Width, src.Height));
                int w = Math.Max(1, (int)(src.Width * scale));
                int h = Math.Max(1, (int)(src.Height * scale));
                Bitmap bmp = new Bitmap(w, h);
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.DrawImage(src, 0, 0, w, h);
                }
                return bmp;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (cachedImage != null) cachedImage.Dispose();
                if (fileIcon != null) fileIcon.Dispose();
            }
            base.Dispose(disposing);
        }

        // ---------- desenho ----------
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle full = new Rectangle(0, 0, Width - 1, Height - 1);

            using (GraphicsPath path = Theme.Rounded(full, 6))
            using (SolidBrush bg = new SolidBrush(Theme.SlotBg))
                g.FillPath(bg, path);

            // cabecalho
            using (GraphicsPath hp = Theme.Rounded(new Rectangle(0, 0, Width - 1, HeaderH + 6), 6))
            using (SolidBrush hb = new SolidBrush(Theme.SlotHeader))
            {
                g.SetClip(new Rectangle(0, 0, Width, HeaderH));
                g.FillPath(hb, hp);
                g.ResetClip();
            }
            using (Pen line = new Pen(Theme.Border))
                g.DrawLine(line, 0, HeaderH, Width, HeaderH);

            // rotulo do tipo + titulo
            SizeF labelSize = g.MeasureString(KindLabel, Theme.SmallFont);
            using (SolidBrush accent = new SolidBrush(Kind == SlotKind.Blank ? Theme.Muted : Theme.Accent))
                g.DrawString(KindLabel, Theme.SmallFont, accent, 12, (HeaderH - labelSize.Height) / 2);
            int titleX = 12 + (int)labelSize.Width + 10;
            int buttonsW = HasAction ? 52 : 26;
            Rectangle titleRect = new Rectangle(titleX, 0, Math.Max(10, Width - titleX - buttonsW - 4), HeaderH);
            using (SolidBrush tb = new SolidBrush(Theme.Text))
            using (StringFormat sf = new StringFormat())
            {
                sf.Trimming = StringTrimming.EllipsisCharacter;
                sf.FormatFlags = StringFormatFlags.NoWrap;
                sf.LineAlignment = StringAlignment.Center;
                g.DrawString(TitleText, Theme.TitleFont, tb, titleRect, sf);
            }

            // botoes do cabecalho
            DrawHeaderButton(g, CloseRect, "✕", Theme.Muted);
            if (HasAction)
                DrawHeaderButton(g, ActionRect, Kind == SlotKind.Window ? "⏏" : "↗", Theme.Accent2);

            DrawBody(g);

            if (DropHover)
            {
                using (SolidBrush veil = new SolidBrush(Color.FromArgb(46, Theme.Accent)))
                    g.FillRectangle(veil, BodyRect);
                if (Kind == SlotKind.Blank)
                    DrawCentered(g, BodyRect, "Solte para encaixar aqui",
                        new Font("Segoe UI Semibold", 13f), Theme.Accent);
            }

            using (GraphicsPath path = Theme.Rounded(full, 10))
            using (Pen border = new Pen(DropHover || Selected ? Theme.Accent : Theme.Border,
                DropHover ? 2f : 1f))
                g.DrawPath(border, path);
        }

        private Rectangle CloseRect { get { return new Rectangle(Width - 26, 0, 26, HeaderH); } }
        private Rectangle ActionRect { get { return new Rectangle(Width - 52, 0, 26, HeaderH); } }

        private void DrawHeaderButton(Graphics g, Rectangle r, string glyph, Color color)
        {
            using (SolidBrush b = new SolidBrush(color))
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                g.DrawString(glyph, Theme.BodyFont, b, r, sf);
            }
        }

        private void DrawBody(Graphics g)
        {
            Rectangle body = BodyRect;
            switch (Kind)
            {
                case SlotKind.Blank:
                    using (Pen dash = new Pen(Theme.Border) { DashStyle = DashStyle.Dash })
                    using (GraphicsPath p = Theme.Rounded(body, 8))
                        g.DrawPath(dash, p);
                    DrawCentered(g, body, "Arraste uma janela, arquivo,\nimagem, texto ou link pra cá", Theme.HintFont, Theme.Muted);
                    break;
                case SlotKind.Window:
                    // A janela real fica por cima; isto aparece so se ela sumir.
                    DrawCentered(g, body, "Janela encaixada:\n" + TitleText, Theme.BodyFont, Theme.Muted);
                    break;
                case SlotKind.Image:
                    if (cachedImage != null)
                    {
                        Rectangle fit = FitRect(cachedImage.Size, body);
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.DrawImage(cachedImage, fit);
                    }
                    else DrawCentered(g, body, "Imagem não encontrada:\n" + Content, Theme.BodyFont, Theme.Muted);
                    break;
                case SlotKind.Note:
                    using (SolidBrush b = new SolidBrush(Theme.Text))
                        g.DrawString(Content, Theme.BodyFont, b,
                            new Rectangle(body.X + 10, body.Y + 8, body.Width - 20, body.Height - 16));
                    break;
                case SlotKind.File:
                    if (fileIcon != null)
                        g.DrawIcon(fileIcon, new Rectangle(body.X + (body.Width - 48) / 2, body.Y + 18, 48, 48));
                    DrawCentered(g, new Rectangle(body.X + 8, body.Y + 74, body.Width - 16, 60),
                        Path.GetFileName(Content) + "\n" + Content, Theme.BodyFont, Theme.Text);
                    break;
                case SlotKind.Link:
                    DrawCentered(g, body, "🌐\n" + Content, Theme.BodyFont, Theme.Accent2);
                    break;
            }
        }

        private static Rectangle FitRect(Size img, Rectangle box)
        {
            double scale = Math.Min((double)box.Width / img.Width, (double)box.Height / img.Height);
            int w = Math.Max(1, (int)(img.Width * scale));
            int h = Math.Max(1, (int)(img.Height * scale));
            return new Rectangle(box.X + (box.Width - w) / 2, box.Y + (box.Height - h) / 2, w, h);
        }

        private static void DrawCentered(Graphics g, Rectangle r, string text, Font font, Color color)
        {
            using (SolidBrush b = new SolidBrush(color))
            using (StringFormat sf = new StringFormat())
            {
                sf.Alignment = StringAlignment.Center;
                sf.LineAlignment = StringAlignment.Center;
                sf.Trimming = StringTrimming.EllipsisCharacter;
                g.DrawString(text, font, b, r, sf);
            }
        }

        // ---------- mover / redimensionar arrastando ----------
        private enum DragMode { None, Move, Resize }
        private DragMode dragMode = DragMode.None;
        private int resizeDir; // bits: 1=esq 2=dir 4=topo 8=base
        private Point dragStartScreen;
        private Rectangle dragStartBounds;

        private int EdgeAt(Point p)
        {
            int d = 0;
            if (p.X <= Edge) d |= 1;
            if (p.X >= Width - Edge) d |= 2;
            if (p.Y <= Edge) d |= 4;
            if (p.Y >= Height - Edge) d |= 8;
            return d;
        }

        private static Cursor CursorFor(int dir)
        {
            if (dir == 5 || dir == 10) return Cursors.SizeNWSE;
            if (dir == 6 || dir == 9) return Cursors.SizeNESW;
            if (dir == 1 || dir == 2) return Cursors.SizeWE;
            if (dir == 4 || dir == 8) return Cursors.SizeNS;
            return Cursors.Default;
        }

        private static int Snap(int v) { return (int)Math.Round(v / 8.0) * 8; }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            if (Picked != null) Picked(this);
            if (CloseRect.Contains(e.Location))
            {
                if (CloseRequested != null) CloseRequested(this);
                return;
            }
            if (HasAction && ActionRect.Contains(e.Location))
            {
                if (ActionRequested != null) ActionRequested(this);
                return;
            }
            int dir = EdgeAt(e.Location);
            if (dir != 0) { dragMode = DragMode.Resize; resizeDir = dir; }
            else if (e.Y < HeaderH || Kind == SlotKind.Blank) dragMode = DragMode.Move;
            else return;
            dragStartScreen = PointToScreen(e.Location);
            dragStartBounds = Bounds;
            Capture = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragMode == DragMode.None)
            {
                int dir = EdgeAt(e.Location);
                Cursor = dir != 0 ? CursorFor(dir)
                    : (e.Y < HeaderH || Kind == SlotKind.Blank ? Cursors.SizeAll : Cursors.Default);
                return;
            }
            Point now = PointToScreen(e.Location);
            int dx = now.X - dragStartScreen.X;
            int dy = now.Y - dragStartScreen.Y;
            Rectangle b = dragStartBounds;
            if (dragMode == DragMode.Move)
            {
                // Preso dentro da area visivel do canvas (sem scroll infinito).
                int maxX = Parent != null ? Math.Max(0, Parent.ClientSize.Width - b.Width) : int.MaxValue;
                int maxY = Parent != null ? Math.Max(0, Parent.ClientSize.Height - b.Height) : int.MaxValue;
                b.X = Math.Max(0, Math.Min(maxX, Snap(b.X + dx)));
                b.Y = Math.Max(0, Math.Min(maxY, Snap(b.Y + dy)));
            }
            else
            {
                if ((resizeDir & 2) != 0)
                {
                    b.Width = Math.Max(MinW, Snap(b.Width + dx));
                    if (Parent != null) b.Width = Math.Min(b.Width, Parent.ClientSize.Width - b.X);
                }
                if ((resizeDir & 8) != 0)
                {
                    b.Height = Math.Max(MinH, Snap(b.Height + dy));
                    if (Parent != null) b.Height = Math.Min(b.Height, Parent.ClientSize.Height - b.Y);
                }
                if ((resizeDir & 1) != 0)
                {
                    int right = b.Right;
                    int newX = Math.Max(0, Snap(b.X + dx));
                    b.Width = Math.Max(MinW, right - newX);
                    b.X = right - b.Width;
                }
                if ((resizeDir & 4) != 0)
                {
                    int bottom = b.Bottom;
                    int newY = Math.Max(0, Snap(b.Y + dy));
                    b.Height = Math.Max(MinH, bottom - newY);
                    b.Y = bottom - b.Height;
                }
            }
            if (dragMode == DragMode.Resize && LayoutResizeRequested != null
                && LayoutResizeRequested(this, b, resizeDir))
                return;
            if (b != Bounds)
            {
                Rectangle old = Bounds;
                Bounds = b;
                if (Parent != null)
                {
                    Rectangle dirty = Rectangle.Union(old, b);
                    dirty.Inflate(4, 4);
                    Parent.Invalidate(dirty);
                    foreach (Control sibling in Parent.Controls)
                        if (sibling != this && sibling.Bounds.IntersectsWith(dirty))
                            sibling.Invalidate();
                    Parent.Update();
                    foreach (Control sibling in Parent.Controls)
                        if (sibling != this && sibling.Bounds.IntersectsWith(dirty))
                            sibling.Update();
                }
                Invalidate();
                Update();
                if (Changed != null) Changed(this);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (dragMode != DragMode.None)
            {
                dragMode = DragMode.None;
                Capture = false;
                if (DragEnded != null) DragEnded(this);
            }
        }

        protected override void OnDoubleClick(EventArgs e)
        {
            base.OnDoubleClick(e);
            Point p = PointToClient(Cursor.Position);
            if (DoubleClicked != null) DoubleClicked(this, p.Y < HeaderH);
        }

        // ---------- arrastar coisas pra dentro ----------
        protected override void OnDragEnter(DragEventArgs e)
        {
            e.Effect = HasUsableData(e.Data) ? DragDropEffects.Copy : DragDropEffects.None;
            if (e.Effect != DragDropEffects.None) { DropHover = true; Invalidate(); }
        }

        protected override void OnDragLeave(EventArgs e) { DropHover = false; Invalidate(); }

        protected override void OnDragDrop(DragEventArgs e)
        {
            DropHover = false;
            Invalidate();
            if (DroppedData != null) DroppedData(this, e.Data);
        }

        public static bool HasUsableData(IDataObject data)
        {
            return data.GetDataPresent(DataFormats.FileDrop)
                || data.GetDataPresent(DataFormats.Bitmap)
                || data.GetDataPresent(DataFormats.UnicodeText)
                || data.GetDataPresent(DataFormats.Text);
        }
    }

    // Dialogo simples de texto (nota / renomear).
    internal class TextDialog : Form
    {
        private readonly TextBox box;
        public string ResultText { get { return box.Text; } }

        public TextDialog(string title, string initial, bool multiline)
        {
            Text = title;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.BodyFont;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ClientSize = new Size(460, multiline ? 300 : 130);

            box = new TextBox();
            box.Multiline = multiline;
            box.Text = initial == null ? "" : initial;
            box.BackColor = Theme.SlotBg;
            box.ForeColor = Theme.Text;
            box.BorderStyle = BorderStyle.FixedSingle;
            box.SetBounds(14, 14, ClientSize.Width - 28, ClientSize.Height - 70);
            box.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            if (multiline) box.ScrollBars = ScrollBars.Vertical;
            Controls.Add(box);

            Button ok = MakeButton("Salvar", DialogResult.OK);
            ok.SetBounds(ClientSize.Width - 196, ClientSize.Height - 46, 88, 32);
            Button cancel = MakeButton("Cancelar", DialogResult.Cancel);
            cancel.SetBounds(ClientSize.Width - 100, ClientSize.Height - 46, 88, 32);
            Controls.Add(ok);
            Controls.Add(cancel);
            AcceptButton = ok;
            CancelButton = cancel;
        }

        private Button MakeButton(string text, DialogResult result)
        {
            Button b = new Button();
            b.Text = text;
            b.DialogResult = result;
            b.FlatStyle = FlatStyle.Flat;
            b.BackColor = Theme.SlotHeader;
            b.ForeColor = Theme.Text;
            b.FlatAppearance.BorderColor = Theme.Border;
            return b;
        }
    }

    // Atualizacao automatica: ao abrir, consulta a release mais nova no GitHub
    // e pergunta se quer baixar. Confirmando, baixa o Mosaico.exe dela,
    // substitui o executavel atual e reabre o app ja atualizado.
    internal static class UpdateChecker
    {
        private static bool checking;

        public static void Check(Form owner, Label status, bool manual, Action beforeExit)
        {
            if (checking)
            {
                if (manual && status != null) status.Text = "Já estou verificando atualizações...";
                return;
            }
            checking = true;
            if (manual && status != null) status.Text = "Verificando atualizações...";
            Thread thread = new Thread(new ThreadStart(delegate
            {
                string latestTag = null;
                string downloadUrl = null;
                string error = null;
                try
                {
                    using (WebClient client = new WebClient())
                    {
                        client.Headers.Add("User-Agent", "Mosaico/" + AppInfo.Version);
                        client.Headers.Add("Accept", "application/vnd.github+json");
                        string json = client.DownloadString(
                            "https://api.github.com/repos/" + AppInfo.Repo + "/releases/latest");
                        Match tag = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"([^\"]+)\"");
                        if (tag.Success) latestTag = tag.Groups[1].Value;
                        foreach (Match m in Regex.Matches(json, "\"browser_download_url\"\\s*:\\s*\"([^\"]+)\""))
                        {
                            string url = m.Groups[1].Value;
                            if (url.EndsWith("/Mosaico.exe", StringComparison.OrdinalIgnoreCase)
                                && url.StartsWith("https://github.com/" + AppInfo.Repo + "/releases/",
                                    StringComparison.OrdinalIgnoreCase))
                                downloadUrl = url;
                        }
                    }
                }
                catch (Exception ex) { error = ex.Message; }
                checking = false;
                if (owner == null || owner.IsDisposed) return;
                try
                {
                    owner.BeginInvoke(new MethodInvoker(delegate
                    {
                        HandleResult(owner, status, manual, beforeExit, latestTag, downloadUrl, error);
                    }));
                }
                catch { }
            }));
            thread.IsBackground = true;
            thread.Start();
        }

        private static void HandleResult(Form owner, Label status, bool manual, Action beforeExit,
            string latestTag, string downloadUrl, string error)
        {
            if (error != null || latestTag == null)
            {
                if (manual && status != null)
                    status.Text = "Não consegui verificar atualizações agora (sem internet ou sem release publicada).";
                return;
            }
            Version current, latest;
            if (!Version.TryParse(AppInfo.Version, out current)
                || !Version.TryParse(latestTag.TrimStart('v', 'V'), out latest))
                return;
            if (latest <= current)
            {
                if (manual && status != null)
                    status.Text = "Você já está na versão mais nova (v" + AppInfo.Version + ").";
                return;
            }
            if (downloadUrl == null)
            {
                if (status != null)
                    status.Text = "Nova versão " + latestTag + " disponível, mas sem o Mosaico.exe na release.";
                return;
            }
            DialogResult answer = MessageBox.Show(owner,
                "Nova versão " + latestTag + " disponível (você está na v" + AppInfo.Version + ").\r\n\r\n"
                + "Baixar e atualizar agora? O app baixa a versão nova, se substitui e reabre sozinho, "
                + "com seu layout e janelas encaixadas de volta.",
                "Atualização disponível", MessageBoxButtons.YesNo, MessageBoxIcon.Information);
            if (answer != DialogResult.Yes)
            {
                if (status != null)
                    status.Text = "Nova versão " + latestTag + " disponível. Atualize pelo botão 🔄 quando quiser.";
                return;
            }
            DownloadAndRestart(owner, status, beforeExit, downloadUrl);
        }

        private static void DownloadAndRestart(Form owner, Label status, Action beforeExit, string downloadUrl)
        {
            if (status != null) status.Text = "Baixando a atualização...";
            string tempExe = Path.Combine(Path.GetTempPath(), "mosaico-novo.exe");
            Thread thread = new Thread(new ThreadStart(delegate
            {
                string error = null;
                try
                {
                    using (WebClient client = new WebClient())
                    {
                        client.Headers.Add("User-Agent", "Mosaico/" + AppInfo.Version);
                        client.DownloadFile(downloadUrl, tempExe);
                    }
                    if (!File.Exists(tempExe) || new FileInfo(tempExe).Length < 10000)
                        error = "O arquivo baixado veio incompleto.";
                    else
                    {
                        using (FileStream fs = File.OpenRead(tempExe))
                        {
                            if (fs.ReadByte() != 'M' || fs.ReadByte() != 'Z')
                                error = "O arquivo baixado não é um executável válido.";
                        }
                    }
                }
                catch (Exception ex) { error = ex.Message; }
                if (owner == null || owner.IsDisposed) return;
                try
                {
                    owner.BeginInvoke(new MethodInvoker(delegate
                    {
                        if (error != null)
                        {
                            if (status != null) status.Text = "A atualização falhou: " + error;
                            MessageBox.Show(owner, "Não consegui baixar a atualização.\r\n\r\n" + error,
                                "Atualização", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return;
                        }
                        try { StartUpdater(tempExe, beforeExit); }
                        catch (Exception ex)
                        {
                            if (status != null) status.Text = "A atualização falhou: " + ex.Message;
                            MessageBox.Show(owner, "Não consegui iniciar a atualização.\r\n\r\n" + ex.Message,
                                "Atualização", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        }
                    }));
                }
                catch { }
            }));
            thread.IsBackground = true;
            thread.Start();
        }

        private static void StartUpdater(string tempExe, Action beforeExit)
        {
            string currentExe = Application.ExecutablePath;
            string batPath = Path.Combine(Path.GetTempPath(), "mosaico-atualizar.bat");
            string logPath = Path.Combine(Path.GetTempPath(), "mosaico-update.log");
            string[] lines = new string[]
            {
                "@echo off",
                "title Mosaico - atualizando",
                "echo Atualizando o Mosaico, um instante...",
                "echo [%date% %time%] atualizador iniciado > \"" + logPath + "\"",
                "set /a tentativas=0",
                ":esperar",
                "ping -n 2 127.0.0.1 >nul",
                "copy /y \"" + tempExe + "\" \"" + currentExe + "\" >nul 2>>\"" + logPath + "\"",
                "if not errorlevel 1 goto pronto",
                "set /a tentativas+=1",
                "echo tentativa %tentativas% falhou >> \"" + logPath + "\"",
                "if %tentativas% GEQ 60 goto falhou",
                "goto esperar",
                ":falhou",
                "echo [%date% %time%] nao consegui substituir o exe >> \"" + logPath + "\"",
                "echo Nao consegui atualizar automaticamente. Baixe a versao nova no GitHub:",
                "echo https://github.com/" + AppInfo.Repo + "/releases/latest",
                "pause",
                "exit",
                ":pronto",
                "echo [%date% %time%] exe substituido, reabrindo >> \"" + logPath + "\"",
                "start \"\" \"" + currentExe + "\"",
                "del \"" + tempExe + "\" >nul 2>nul",
                "del \"%~f0\" >nul 2>nul"
            };
            File.WriteAllText(batPath, string.Join("\r\n", lines), Encoding.Default);
            if (beforeExit != null) beforeExit();
            ProcessStartInfo info = new ProcessStartInfo(batPath);
            info.WindowStyle = ProcessWindowStyle.Minimized;
            Process.Start(info);
            Environment.Exit(0);
        }
    }

    internal class CanvasPanel : Panel
    {
        public CanvasPanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.UserPaint, true);
        }
    }

    internal class PlusButton : Control
    {
        public int Side; // 0=esquerda 1=direita 2=cima 3=baixo
        private bool hover;

        public PlusButton(int side)
        {
            Side = side;
            Size = new Size(24, 24);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                | ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle circle = new Rectangle(1, 1, Width - 3, Height - 3);
            using (SolidBrush fill = new SolidBrush(hover ? Theme.Accent : Theme.SlotHeader))
                g.FillEllipse(fill, circle);
            using (Pen ring = new Pen(Theme.Accent, 1.6f))
                g.DrawEllipse(ring, circle);
            using (Pen plus = new Pen(hover ? Theme.CanvasBg : Theme.Accent, 2.2f))
            {
                int cx = Width / 2, cy = Height / 2, arm = 5;
                g.DrawLine(plus, cx - arm, cy, cx + arm, cy);
                g.DrawLine(plus, cx, cy - arm, cx, cy + arm);
            }
        }
    }

    internal class MainForm : Form
    {
        private const string Version = AppInfo.Version;
        private readonly Panel canvas;
        private readonly Panel toolbar;
        private bool firstRun;
        private bool fullscreen;
        private FormWindowState stateBeforeFullscreen;
        private bool menuPinned;
        private bool toolbarExpanded = true;
        private bool menuOpen;
        private Button pinButton;
        private Button modeButton;
        private bool layoutMode;
        private int layoutCols = 2;
        private double[] colFractions;
        private double[] rowFractions;
        private bool loadingLayout;
        private IntPtr draggingWindow;
        private readonly PlusButton[] plusButtons = new PlusButton[4];
        private System.Windows.Forms.Timer dragTimer;
        private readonly System.Windows.Forms.Timer toolbarTimer;
        private readonly Label status;
        private readonly Button captureButton;
        private readonly List<SlotControl> slots = new List<SlotControl>();
        private SlotControl selected;
        private bool captureOnDrop = true;
        private Native.WinEventProc hookProc;
        private IntPtr hook = IntPtr.Zero;
        private readonly System.Windows.Forms.Timer watchdog;

        private static string DataDir
        {
            get
            {
                string dir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Mosaico");
                Directory.CreateDirectory(dir);
                return dir;
            }
        }
        private static string LayoutPath { get { return Path.Combine(DataDir, "layout.txt"); } }

        public MainForm()
        {
            Text = "Mosaico v" + Version;
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = Theme.BodyFont;
            MinimumSize = new Size(760, 520);
            Size = new Size(1280, 800);
            StartPosition = FormStartPosition.CenterScreen;
            WindowState = FormWindowState.Maximized; // aproveitar o monitor todo
            KeyPreview = true;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            // barra superior
            toolbar = new Panel();
            toolbar.Dock = DockStyle.Top;
            toolbar.Height = 30;
            toolbar.BackColor = Theme.Bg;
            Controls.Add(toolbar);

            Label logo = new Label();
            logo.Text = "▦ MOSAICO";
            logo.Font = new Font("Segoe UI Semibold", 10f);
            logo.ForeColor = Theme.Accent;
            logo.AutoSize = true;
            logo.Location = new Point(10, 6);
            toolbar.Controls.Add(logo);

            int x = 112;
            x = AddToolbarButton(toolbar, x, "+ Espaço", delegate { AddSlotAtCascade(); });
            x = AddToolbarButton(toolbar, x, "🪟 Janelas abertas ▾", delegate(object s, EventArgs e)
            {
                ShowWindowsMenu((Control)s);
            });
            x = AddToolbarButton(toolbar, x, "Layouts ▾", delegate(object s, EventArgs e)
            {
                ShowLayoutsMenu((Control)s);
            });
            captureButton = null;
            x = AddToolbarButton(toolbar, x, "", delegate
            {
                captureOnDrop = !captureOnDrop;
                RefreshCaptureButton();
                SetStatus(captureOnDrop
                    ? "Captura ligada: arraste a janela de um programa pra cima do Mosaico e solte."
                    : "Captura desligada: use o menu Janelas abertas para encaixar.");
                SaveLayout();
            }, out captureButton);
            x = AddToolbarButton(toolbar, x, "Soltar tudo", delegate { ReleaseAll(true); });
            x = AddToolbarButton(toolbar, x, "Salvar layout", delegate
            {
                SaveLayout();
                SetStatus("Layout salvo.");
            });
            x = AddToolbarButton(toolbar, x, "🔄 Atualizações", delegate
            {
                UpdateChecker.Check(this, status, true, PrepareForUpdate);
            });
            x = AddToolbarButton(toolbar, x, "", delegate
            {
                menuPinned = !menuPinned;
                RefreshPinButton();
                SetToolbarExpanded(true);
                SetStatus(menuPinned
                    ? "Menu fixado no topo."
                    : "Menu recolhível: aproxime o mouse do topo para expandir.");
                SaveLayout();
            }, out pinButton);
            RefreshPinButton();
            AddToolbarButton(toolbar, x, "", delegate
            {
                if (layoutMode) SetFreeMode();
                else ApplyGridLayout(layoutCols);
            }, out modeButton);
            RefreshModeButton();
            RefreshCaptureButton();

            // barra de status / dicas
            status = new Label();
            status.Dock = DockStyle.Bottom;
            status.Height = 20;
            status.BackColor = Theme.Bg;
            status.ForeColor = Theme.Muted;
            status.Font = Theme.SmallFont;
            status.TextAlign = ContentAlignment.MiddleLeft;
            status.Padding = new Padding(8, 0, 0, 0);
            Controls.Add(status);

            // canvas modular
            canvas = new CanvasPanel();
            canvas.Dock = DockStyle.Fill;
            canvas.BackColor = Theme.CanvasBg;
            canvas.AutoScroll = false; // area fixa, sem tela infinita por enquanto
            canvas.AllowDrop = true;
            canvas.DoubleClick += delegate
            {
                Point p = canvas.PointToClient(Cursor.Position);
                AddSlot(new Rectangle(Math.Max(8, p.X - 210), Math.Max(8, p.Y - 18), 420, 300));
                SaveLayout();
            };
            canvas.Click += delegate { SelectSlot(null); };
            canvas.DragEnter += delegate(object s, DragEventArgs e)
            {
                e.Effect = SlotControl.HasUsableData(e.Data) ? DragDropEffects.Copy : DragDropEffects.None;
            };
            canvas.DragDrop += delegate(object s, DragEventArgs e)
            {
                Point p = canvas.PointToClient(new Point(e.X, e.Y));
                ProcessDrop(null, e.Data, p);
            };
            canvas.Paint += PaintCanvasGrid;
            Controls.Add(canvas);
            for (int i = 0; i < 4; i++)
            {
                PlusButton pb = new PlusButton(i);
                pb.Visible = false;
                pb.Click += delegate(object sender, EventArgs e)
                {
                    AddSlotAdjacent(((PlusButton)sender).Side);
                };
                plusButtons[i] = pb;
                canvas.Controls.Add(pb);
            }
            canvas.BringToFront();
            toolbar.BringToFront();
            status.BringToFront();

            firstRun = !LoadLayout();
            if (firstRun)
            {
                AddSlot(new Rectangle(4, 4, 560, 420));
                AddSlot(new Rectangle(568, 4, 560, 420));
                SetStatus("Arraste a janela de um programa pra cá e solte — ou use Janelas abertas. Duplo clique no fundo cria um espaço novo.");
            }

            // captura de janelas arrastadas (sem polling: hook do Windows)
            hookProc = OnWinEvent;
            hook = Native.SetWinEventHook(Native.EVENT_SYSTEM_MOVESIZESTART,
                Native.EVENT_SYSTEM_MOVESIZEEND, IntPtr.Zero, hookProc, 0, 0, 0);
            dragTimer = new System.Windows.Forms.Timer();
            dragTimer.Interval = 40;
            dragTimer.Tick += delegate { UpdateDragIndicator(); };

            // vigia leve: so confere se janelas encaixadas ainda existem
            watchdog = new System.Windows.Forms.Timer();
            watchdog.Interval = 700;
            watchdog.Tick += delegate { WatchDocked(); };
            watchdog.Start();

            // Menu recolhivel: expande ao aproximar o mouse do topo e recolhe
            // ao afastar, devolvendo a tela toda pros espacos.
            toolbarTimer = new System.Windows.Forms.Timer();
            toolbarTimer.Interval = 120;
            toolbarTimer.Tick += delegate { ToolbarAutoHideTick(); };
            toolbarTimer.Start();

            Move += delegate { SyncAllDocked(); };
            Resize += delegate
            {
                if (layoutMode) ApplyGridInternal();
                else { ClampSlotsToCanvas(); SyncAllDocked(); }
            };
            Activated += delegate { RaiseDocked(); };
            FormClosing += delegate
            {
                SaveLayout();
                ReleaseAll(true);
                if (hook != IntPtr.Zero) Native.UnhookWinEvent(hook);
            };
            KeyDown += OnKeyDown;
            Shown += delegate
            {
                if (firstRun) { layoutCols = 2; ApplyGridInternal(); }
                if (!layoutMode) ClampSlotsToCanvas();
                SyncAllDocked();
                UpdatePlusButtons();
                // Ao abrir: verifica em segundo plano e so pergunta se houver versao nova.
                UpdateChecker.Check(this, status, false, PrepareForUpdate);
            };
        }

        private int AddToolbarButton(Panel toolbar, int x, string text, EventHandler onClick)
        {
            Button ignored;
            return AddToolbarButton(toolbar, x, text, onClick, out ignored);
        }

        private int AddToolbarButton(Panel toolbar, int x, string text, EventHandler onClick, out Button button)
        {
            button = new Button();
            button.Text = text;
            button.FlatStyle = FlatStyle.Flat;
            button.BackColor = Theme.Bg;
            button.ForeColor = Theme.Text;
            button.Font = Theme.BodyFont;
            button.FlatAppearance.BorderSize = 0;
            button.FlatAppearance.MouseOverBackColor = Theme.SlotHeader;
            button.FlatAppearance.MouseDownBackColor = Theme.Border;
            int w = TextRenderer.MeasureText(text.Length > 0 ? text : "● Capturar ao soltar", Theme.BodyFont).Width + 18;
            button.SetBounds(x, 3, w, 24);
            button.Click += onClick;
            toolbar.Controls.Add(button);
            return x + w + 2;
        }

        private void RefreshCaptureButton()
        {
            captureButton.Text = (captureOnDrop ? "● " : "○ ") + "Capturar ao soltar";
            captureButton.ForeColor = captureOnDrop ? Theme.Accent : Theme.Muted;
        }

        private void SetStatus(string text) { status.Text = text; }

        private void PaintCanvasGrid(object sender, PaintEventArgs e)
        {
            Rectangle clip = e.ClipRectangle;
            int ox = 0;
            int oy = 0;
            int startX = ox + Math.Max(0, (clip.Left - ox) / 32) * 32;
            int startY = oy + Math.Max(0, (clip.Top - oy) / 32) * 32;
            using (SolidBrush dot = new SolidBrush(Theme.SlotHeader))
            {
                for (int gx = startX; gx < clip.Right; gx += 32)
                    for (int gy = startY; gy < clip.Bottom; gy += 32)
                        e.Graphics.FillRectangle(dot, gx, gy, 2, 2);
            }
        }

        // Antes de se substituir pela versao nova: salva o layout (com as
        // janelas encaixadas) e solta as janelas de verdade, pra nenhuma ficar
        // orfa. Ao reabrir, o layout restaurado reencaixa pelo titulo.
        private void PrepareForUpdate()
        {
            SaveLayout();
            foreach (SlotControl s in slots) Undock(s, true);
        }

        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Control && e.KeyCode == Keys.N) { AddSlotAtCascade(); e.Handled = true; }
            else if (e.Control && e.KeyCode == Keys.S) { SaveLayout(); SetStatus("Layout salvo."); e.Handled = true; }
            else if (e.KeyCode == Keys.Delete && selected != null) { RemoveSlot(selected); e.Handled = true; }
            else if (e.KeyCode == Keys.F2 && selected != null) { RenameSlot(selected); e.Handled = true; }
            else if (e.KeyCode == Keys.F11) { ToggleFullscreen(); e.Handled = true; }
            else if (e.KeyCode == Keys.Escape && fullscreen) { ToggleFullscreen(); e.Handled = true; }
        }

        private void RefreshPinButton()
        {
            if (pinButton == null) return;
            pinButton.Text = (menuPinned ? "● " : "○ ") + "Fixar menu";
            pinButton.ForeColor = menuPinned ? Theme.Accent : Theme.Muted;
        }

        private void SetToolbarExpanded(bool expanded)
        {
            if (fullscreen || toolbarExpanded == expanded) return;
            toolbarExpanded = expanded;
            toolbar.Height = expanded ? 30 : 4;
            toolbar.BackColor = expanded ? Theme.Bg : Theme.Accent;
            foreach (Control c in toolbar.Controls) c.Visible = expanded;
            if (layoutMode) ApplyGridInternal();
            else { ClampSlotsToCanvas(); SyncAllDocked(); }
        }

        private void ToolbarAutoHideTick()
        {
            if (fullscreen || menuOpen || WindowState == FormWindowState.Minimized) return;
            if (menuPinned) { SetToolbarExpanded(true); return; }
            Point p = PointToClient(Cursor.Position);
            bool inside = p.X >= 0 && p.X < ClientSize.Width && p.Y >= 0 && p.Y < ClientSize.Height;
            if (!toolbarExpanded)
            {
                if (!inside || p.Y > 6) return;
                IntPtr fg = Native.GetForegroundWindow();
                bool relevant = fg == Handle;
                if (!relevant)
                    foreach (SlotControl s in slots)
                        if (s.Docked != IntPtr.Zero && s.Docked == fg) relevant = true;
                if (relevant) SetToolbarExpanded(true);
            }
            else if (!inside || p.Y > 46)
            {
                SetToolbarExpanded(false);
            }
        }

        private void ToggleFullscreen()
        {
            fullscreen = !fullscreen;
            if (fullscreen)
            {
                stateBeforeFullscreen = WindowState;
                toolbar.Visible = false;
                status.Visible = false;
                FormBorderStyle = FormBorderStyle.None;
                WindowState = FormWindowState.Maximized;
            }
            else
            {
                FormBorderStyle = FormBorderStyle.Sizable;
                toolbar.Visible = true;
                status.Visible = true;
                WindowState = stateBeforeFullscreen;
                toolbarExpanded = true;
                toolbar.Height = 30;
                toolbar.BackColor = Theme.Bg;
                foreach (Control c in toolbar.Controls) c.Visible = true;
            }
            SyncAllDocked();
        }

        // ---------- espacos ----------
        private SlotControl AddSlot(Rectangle bounds)
        {
            SlotControl slot = new SlotControl();
            slot.Bounds = bounds;
            slot.Picked += delegate(SlotControl s) { SelectSlot(s); };
            slot.Changed += delegate(SlotControl s) { PositionDocked(s); UpdateScrollArea(); };
            slot.LayoutResizeRequested += HandleLayoutResize;
            slot.DragEnded += delegate(SlotControl s)
            {
                if (layoutMode)
                {
                    Point center = new Point(s.Left + s.Width / 2, s.Top + s.Height / 2);
                    foreach (SlotControl other in slots)
                    {
                        if (other != s && other.Bounds.Contains(center))
                        {
                            int i = slots.IndexOf(s);
                            int j = slots.IndexOf(other);
                            slots[i] = other;
                            slots[j] = s;
                            break;
                        }
                    }
                    ApplyGridInternal();
                }
                SaveLayout();
            };
            slot.CloseRequested += delegate(SlotControl s) { RemoveSlot(s); };
            slot.ActionRequested += delegate(SlotControl s) { SlotAction(s); };
            slot.DroppedData += delegate(SlotControl s, IDataObject data)
            {
                ProcessDrop(s, data, s.Location);
            };
            slot.DoubleClicked += delegate(SlotControl s, bool header)
            {
                if (header) RenameSlot(s);
                else SlotDoubleClick(s);
            };
            slots.Add(slot);
            canvas.Controls.Add(slot);
            slot.BringToFront();
            SelectSlot(slot);
            if (layoutMode && !loadingLayout) ApplyGridInternal();
            UpdateScrollArea();
            return slot;
        }

        private void AddSlotAtCascade()
        {
            int offset = (slots.Count % 6) * 28;
            int w = Math.Max(360, canvas.ClientSize.Width / 2 - 6);
            int h = Math.Max(260, canvas.ClientSize.Height - 8);
            AddSlot(new Rectangle(4 + offset, 4 + offset, w, h));
            SaveLayout();
            SetStatus("Espaço novo criado. Arraste algo pra dentro dele, ou mova/redimensione pelas bordas.");
        }

        private void RemoveSlot(SlotControl slot)
        {
            Undock(slot, true);
            slots.Remove(slot);
            canvas.Controls.Remove(slot);
            if (selected == slot) selected = null;
            slot.Dispose();
            if (layoutMode) ApplyGridInternal();
            UpdateScrollArea();
            SaveLayout();
        }

        private void SelectSlot(SlotControl slot)
        {
            selected = slot;
            foreach (SlotControl s in slots)
            {
                bool now = s == slot;
                if (s.Selected != now) { s.Selected = now; s.Invalidate(); }
            }
            if (slot != null) slot.BringToFront();
            UpdatePlusButtons();
        }

        private const int MinNewSlotW = 240;
        private const int MinNewSlotH = 180;

        private void UpdatePlusButtons()
        {
            if (plusButtons[0] == null) return;
            SlotControl s = selected;
            bool show = s != null && Visible && WindowState != FormWindowState.Minimized;
            int gap = 4;
            bool[] allowed = new bool[4];
            if (show)
            {
                if (layoutMode)
                {
                    allowed[0] = allowed[1] = allowed[2] = allowed[3] = true;
                }
                else
                {
                    allowed[0] = s.Left - gap * 2 >= MinNewSlotW;
                    allowed[1] = canvas.ClientSize.Width - s.Right - gap * 2 >= MinNewSlotW;
                    allowed[2] = s.Top - gap * 2 >= MinNewSlotH;
                    allowed[3] = canvas.ClientSize.Height - s.Bottom - gap * 2 >= MinNewSlotH;
                }
            }
            Point[] centers = show ? new Point[]
            {
                new Point(s.Left, s.Top + s.Height / 2),
                new Point(s.Right, s.Top + s.Height / 2),
                new Point(s.Left + s.Width / 2, s.Top),
                new Point(s.Left + s.Width / 2, s.Bottom)
            } : new Point[4];
            for (int i = 0; i < 4; i++)
            {
                PlusButton pb = plusButtons[i];
                pb.Visible = show && allowed[i];
                if (pb.Visible)
                {
                    pb.Location = new Point(centers[i].X - pb.Width / 2, centers[i].Y - pb.Height / 2);
                    pb.BringToFront();
                }
            }
        }

        private void AddSlotAdjacent(int side)
        {
            SlotControl s = selected;
            if (s == null) return;
            int gap = 4;
            Rectangle bounds;
            if (side == 1)
                bounds = new Rectangle(s.Right + gap, s.Top,
                    canvas.ClientSize.Width - s.Right - gap * 2, s.Height);
            else if (side == 0)
                bounds = new Rectangle(gap, s.Top, s.Left - gap * 2, s.Height);
            else if (side == 3)
                bounds = new Rectangle(s.Left, s.Bottom + gap,
                    s.Width, canvas.ClientSize.Height - s.Bottom - gap * 2);
            else
                bounds = new Rectangle(s.Left, gap, s.Width, s.Top - gap * 2);
            if (!layoutMode && (bounds.Width < 120 || bounds.Height < 90)) return;
            if (layoutMode) bounds = new Rectangle(s.Left, s.Top, 420, 300);
            int insertAt = slots.IndexOf(s) + (side == 1 || side == 3 ? 1 : 0);
            SlotControl created = AddSlot(bounds);
            slots.Remove(created);
            slots.Insert(Math.Min(insertAt, slots.Count), created);
            if (layoutMode) ApplyGridInternal();
            SelectSlot(created);
            SaveLayout();
            SetStatus("Espaço novo criado ao lado. Arraste uma janela pra ele ou use Janelas abertas.");
        }

        private void UpdateScrollArea()
        {
            // Sem scroll: so mantem os botoes + do espaco selecionado no lugar.
            UpdatePlusButtons();
        }

        private void ClampSlotsToCanvas()
        {
            if (canvas.ClientSize.Width < 100) return;
            foreach (SlotControl s in slots)
            {
                int w = Math.Min(s.Width, canvas.ClientSize.Width);
                int h = Math.Min(s.Height, canvas.ClientSize.Height);
                int x = Math.Max(0, Math.Min(s.Left, canvas.ClientSize.Width - w));
                int y = Math.Max(0, Math.Min(s.Top, canvas.ClientSize.Height - h));
                if (s.Bounds != new Rectangle(x, y, w, h))
                {
                    s.Bounds = new Rectangle(x, y, w, h);
                    PositionDocked(s);
                }
            }
            UpdatePlusButtons();
        }

        private void RenameSlot(SlotControl slot)
        {
            using (TextDialog dlg = new TextDialog("Renomear espaço", slot.TitleText, false))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK && dlg.ResultText.Trim().Length > 0)
                {
                    slot.TitleText = dlg.ResultText.Trim();
                    slot.Invalidate();
                    SaveLayout();
                }
            }
        }

        private void SlotDoubleClick(SlotControl slot)
        {
            if (slot.Kind == SlotKind.Note || slot.Kind == SlotKind.Blank)
            {
                using (TextDialog dlg = new TextDialog("Nota", slot.Kind == SlotKind.Note ? slot.Content : "", true))
                {
                    if (dlg.ShowDialog(this) == DialogResult.OK)
                    {
                        string text = dlg.ResultText;
                        string title = text.Split('\n')[0].Trim();
                        if (title.Length > 48) title = title.Substring(0, 48) + "…";
                        slot.SetContent(SlotKind.Note, title.Length > 0 ? title : "Nota", text);
                        SaveLayout();
                    }
                }
            }
            else SlotAction(slot);
        }

        private void SlotAction(SlotControl slot)
        {
            try
            {
                if (slot.Kind == SlotKind.Window)
                {
                    string title = slot.TitleText;
                    Undock(slot, true);
                    slot.SetContent(SlotKind.Blank, "Espaço livre", "");
                    SetStatus("Janela solta: " + title);
                    SaveLayout();
                }
                else if (slot.Kind == SlotKind.File || slot.Kind == SlotKind.Link)
                    Process.Start(slot.Content);
            }
            catch (Exception ex) { SetStatus("Não consegui abrir: " + ex.Message); }
        }

        // ---------- arrastar coisas pra dentro ----------
        private void ProcessDrop(SlotControl target, IDataObject data, Point canvasPoint)
        {
            try
            {
                if (data.GetDataPresent(DataFormats.FileDrop))
                {
                    string[] files = (string[])data.GetData(DataFormats.FileDrop);
                    bool first = true;
                    foreach (string file in files)
                    {
                        SlotControl slot = first && target != null ? target
                            : AddSlot(new Rectangle(canvasPoint.X, canvasPoint.Y, 420, 300));
                        FillFromFile(slot, file);
                        canvasPoint.Offset(36, 36);
                        first = false;
                    }
                }
                else if (data.GetDataPresent(DataFormats.Bitmap))
                {
                    Image img = (Image)data.GetData(DataFormats.Bitmap);
                    string dir = Path.Combine(DataDir, "imagens");
                    Directory.CreateDirectory(dir);
                    string path = Path.Combine(dir, DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".png");
                    img.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                    SlotControl slot = target != null ? target
                        : AddSlot(new Rectangle(canvasPoint.X, canvasPoint.Y, 420, 300));
                    slot.SetContent(SlotKind.Image, "Imagem colada", path);
                }
                else if (data.GetDataPresent(DataFormats.UnicodeText) || data.GetDataPresent(DataFormats.Text))
                {
                    string text = (string)data.GetData(DataFormats.UnicodeText);
                    if (text == null) text = (string)data.GetData(DataFormats.Text);
                    if (text == null) return;
                    text = text.Trim();
                    SlotControl slot = target != null ? target
                        : AddSlot(new Rectangle(canvasPoint.X, canvasPoint.Y, 420, 300));
                    if (text.StartsWith("http://") || text.StartsWith("https://"))
                        slot.SetContent(SlotKind.Link, text, text);
                    else
                    {
                        string title = text.Split('\n')[0].Trim();
                        if (title.Length > 48) title = title.Substring(0, 48) + "…";
                        slot.SetContent(SlotKind.Note, title.Length > 0 ? title : "Nota", text);
                    }
                }
                SaveLayout();
            }
            catch (Exception ex) { SetStatus("Não consegui soltar isso aqui: " + ex.Message); }
        }

        private void FillFromFile(SlotControl slot, string file)
        {
            string ext = Path.GetExtension(file).ToLowerInvariant();
            bool isImage = ext == ".png" || ext == ".jpg" || ext == ".jpeg" || ext == ".gif"
                || ext == ".bmp" || ext == ".webp";
            Undock(slot, true);
            slot.SetContent(isImage ? SlotKind.Image : SlotKind.File, Path.GetFileName(file), file);
        }

        // ---------- janelas de outros programas ----------
        private List<KeyValuePair<IntPtr, string>> ListOpenWindows()
        {
            List<KeyValuePair<IntPtr, string>> result = new List<KeyValuePair<IntPtr, string>>();
            Native.EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
            {
                if (hWnd == Handle || !Native.IsWindowVisible(hWnd)) return true;
                if (Native.GetAncestor(hWnd, 2) != hWnd) return true; // so janelas raiz
                if ((Native.GetExStyle(hWnd) & Native.WS_EX_TOOLWINDOW) != 0) return true;
                string cls = Native.ClassOf(hWnd);
                if (cls == "Shell_TrayWnd" || cls == "Progman" || cls == "WorkerW") return true;
                string title = Native.TitleOf(hWnd).Trim();
                if (title.Length == 0) return true;
                Rectangle r = Native.RectOf(hWnd);
                if (r.Width < 120 || r.Height < 80) return true;
                foreach (SlotControl s in slots) if (s.Docked == hWnd) return true;
                string label = title;
                try
                {
                    uint pid;
                    Native.GetWindowThreadProcessId(hWnd, out pid);
                    label = title + "  —  " + Process.GetProcessById((int)pid).ProcessName;
                }
                catch { }
                result.Add(new KeyValuePair<IntPtr, string>(hWnd, label));
                return true;
            }, IntPtr.Zero);
            return result;
        }

        private static void StyleMenu(ContextMenuStrip menu)
        {
            menu.Renderer = Theme.MenuRenderer;
            menu.ShowImageMargin = false;
            menu.ShowCheckMargin = false;
            menu.Padding = new Padding(4);
            menu.Opening += delegate
            {
                foreach (ToolStripItem item in menu.Items)
                    item.Padding = new Padding(10, 5, 14, 5);
                // Cantos arredondados no menu expandido.
                Rectangle r = new Rectangle(0, 0, menu.Width, menu.Height);
                using (GraphicsPath path = Theme.Rounded(r, 10))
                {
                    Region old = menu.Region;
                    menu.Region = new Region(path);
                    if (old != null) old.Dispose();
                }
            };
        }

        private void ShowWindowsMenu(Control anchor)
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.BackColor = Theme.SlotBg;
            menu.ForeColor = Theme.Text;
            menu.Font = Theme.BodyFont;
            StyleMenu(menu);
            List<KeyValuePair<IntPtr, string>> windows = ListOpenWindows();
            if (windows.Count == 0)
            {
                ToolStripMenuItem none = new ToolStripMenuItem("Nenhuma janela disponível");
                none.Enabled = false;
                menu.Items.Add(none);
            }
            foreach (KeyValuePair<IntPtr, string> w in windows)
            {
                IntPtr hwnd = w.Key;
                ToolStripMenuItem item = new ToolStripMenuItem(w.Value);
                item.Click += delegate { DockIntoBestSlot(hwnd); };
                menu.Items.Add(item);
            }
            menu.Opening += delegate { menuOpen = true; };
            menu.Closed += delegate { menuOpen = false; };
            menu.Show(anchor, new Point(0, anchor.Height + 4));
        }

        private void ShowLayoutsMenu(Control anchor)
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            menu.BackColor = Theme.SlotBg;
            menu.ForeColor = Theme.Text;
            menu.Font = Theme.BodyFont;
            StyleMenu(menu);
            ToolStripMenuItem free = new ToolStripMenuItem("Modo livre (sobrepor à vontade)");
            free.Click += delegate { SetFreeMode(); };
            menu.Items.Add(free);
            menu.Items.Add(new ToolStripSeparator());
            AddLayoutItem(menu, "2 colunas", 2);
            AddLayoutItem(menu, "3 colunas", 3);
            AddLayoutItem(menu, "Grade 2 × 2", -2);
            AddLayoutItem(menu, "Empilhar na vertical", 1);
            menu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem max = new ToolStripMenuItem("Maximizar espaço selecionado");
            max.Click += delegate
            {
                if (selected == null) { SetStatus("Selecione um espaço primeiro."); return; }
                layoutMode = false;
                RefreshModeButton();
                selected.Bounds = new Rectangle(4, 4,
                    Math.Max(300, canvas.ClientSize.Width - 8),
                    Math.Max(200, canvas.ClientSize.Height - 8));
                PositionDocked(selected);
                UpdateScrollArea();
                SaveLayout();
            };
            menu.Items.Add(max);
            menu.Opening += delegate { menuOpen = true; };
            menu.Closed += delegate { menuOpen = false; };
            menu.Show(anchor, new Point(0, anchor.Height + 4));
        }

        private void AddLayoutItem(ContextMenuStrip menu, string text, int cols)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(text);
            item.Click += delegate { ApplyGridLayout(cols); };
            menu.Items.Add(item);
        }

        private void RefreshModeButton()
        {
            if (modeButton == null) return;
            modeButton.Text = layoutMode ? "▦ Modo: Layout" : "▦ Modo: Livre";
            modeButton.ForeColor = layoutMode ? Theme.Accent : Theme.Muted;
        }

        private void SetFreeMode()
        {
            layoutMode = false;
            RefreshModeButton();
            SetStatus("Modo livre: os espaços podem se sobrepor à vontade.");
            SaveLayout();
        }

        private static double[] EqualFractions(int count)
        {
            double[] f = new double[Math.Max(1, count)];
            for (int i = 0; i < f.Length; i++) f[i] = 1.0 / f.Length;
            return f;
        }

        private static double[] EnsureFractions(double[] current, int count)
        {
            if (current == null || current.Length != count) return EqualFractions(count);
            double sum = 0;
            foreach (double v in current) sum += v;
            if (sum <= 0) return EqualFractions(count);
            double[] f = new double[count];
            for (int i = 0; i < count; i++) f[i] = current[i] / sum;
            return f;
        }

        private int LayoutRows()
        {
            return Math.Max(1, (int)Math.Ceiling((double)Math.Max(1, slots.Count) / layoutCols));
        }

        // Aplica um preset e entra no modo layout: a partir dai, adicionar ou
        // remover espacos e arrastar divisorias reajusta tudo sozinho.
        private void ApplyGridLayout(int cols)
        {
            if (cols == -2) { while (slots.Count < 4) AddSlot(new Rectangle(4, 4, 420, 300)); cols = 2; }
            if (slots.Count == 0) { SetStatus("Crie um espaço primeiro."); return; }
            layoutMode = true;
            layoutCols = cols;
            colFractions = EqualFractions(cols);
            rowFractions = EqualFractions(LayoutRows());
            ApplyGridInternal();
            RefreshModeButton();
            SaveLayout();
            SetStatus("Modo layout (" + cols + (cols == 1 ? " coluna" : " colunas")
                + "): arraste a divisória entre os espaços e os dois lados se ajustam juntos.");
        }

        private void ApplyGridInternal()
        {
            if (slots.Count == 0 || canvas.ClientSize.Width < 100) return;
            int cols = layoutCols;
            int rows = LayoutRows();
            colFractions = EnsureFractions(colFractions, cols);
            rowFractions = EnsureFractions(rowFractions, rows);
            int gap = 4;
            int availW = Math.Max(100, canvas.ClientSize.Width - gap * (cols + 1));
            int availH = Math.Max(100, canvas.ClientSize.Height - gap * (rows + 1));
            int[] widths = new int[cols];
            int[] heights = new int[rows];
            int usedW = 0, usedH = 0;
            for (int c = 0; c < cols; c++)
            {
                widths[c] = c == cols - 1 ? availW - usedW : (int)Math.Round(availW * colFractions[c]);
                usedW += widths[c];
            }
            for (int r = 0; r < rows; r++)
            {
                heights[r] = r == rows - 1 ? availH - usedH : (int)Math.Round(availH * rowFractions[r]);
                usedH += heights[r];
            }
            for (int i = 0; i < slots.Count; i++)
            {
                int col = i % cols;
                int row = i / cols;
                int x = gap, y = gap;
                for (int c = 0; c < col; c++) x += widths[c] + gap;
                for (int r = 0; r < row; r++) y += heights[r] + gap;
                slots[i].Bounds = new Rectangle(x, y,
                    Math.Max(220, widths[col]), Math.Max(150, heights[row]));
                PositionDocked(slots[i]);
            }
            UpdateScrollArea();
        }


        // Divisoria compartilhada: arrastar a borda entre dois espacos move
        // os dois lados juntos, agarrando por qualquer um dos lados.
        private bool HandleLayoutResize(SlotControl slot, Rectangle proposed, int dir)
        {
            if (!layoutMode) return false;
            int index = slots.IndexOf(slot);
            if (index < 0) return true;
            int cols = layoutCols;
            int rows = LayoutRows();
            int col = index % cols;
            int row = index / cols;
            int gap = 4;
            int availW = Math.Max(100, canvas.ClientSize.Width - gap * (cols + 1));
            int availH = Math.Max(100, canvas.ClientSize.Height - gap * (rows + 1));
            colFractions = EnsureFractions(colFractions, cols);
            rowFractions = EnsureFractions(rowFractions, rows);

            if ((dir & 2) != 0 && col < cols - 1)
                AdjustDivider(colFractions, col, proposed.Right - slot.Right, availW, 220);
            if ((dir & 1) != 0 && col > 0)
                AdjustDivider(colFractions, col - 1, proposed.Left - slot.Left, availW, 220);
            if ((dir & 8) != 0 && row < rows - 1)
                AdjustDivider(rowFractions, row, proposed.Bottom - slot.Bottom, availH, 150);
            if ((dir & 4) != 0 && row > 0)
                AdjustDivider(rowFractions, row - 1, proposed.Top - slot.Top, availH, 150);

            ApplyGridInternal();
            canvas.Invalidate();
            foreach (SlotControl s in slots) s.Invalidate();
            canvas.Update();
            foreach (SlotControl s in slots) s.Update();
            return true;
        }

        private static void AdjustDivider(double[] fractions, int left, int deltaPx, int avail, int minPx)
        {
            if (deltaPx == 0 || left < 0 || left + 1 >= fractions.Length) return;
            double delta = (double)deltaPx / avail;
            double min = (double)minPx / avail;
            double maxDelta = fractions[left + 1] - min;
            double minDelta = min - fractions[left];
            if (delta > maxDelta) delta = maxDelta;
            if (delta < minDelta) delta = minDelta;
            fractions[left] += delta;
            fractions[left + 1] -= delta;
        }

        private SlotControl BestSlotFor(IntPtr hwnd)
        {
            if (selected != null && selected.Kind == SlotKind.Blank) return selected;
            foreach (SlotControl s in slots) if (s.Kind == SlotKind.Blank) return s;
            Rectangle r = Native.RectOf(hwnd);
            int w = Math.Max(360, Math.Min(720, r.Width));
            int h = Math.Max(260, Math.Min(560, r.Height + SlotControl.HeaderH));
            return AddSlot(new Rectangle(16 + (slots.Count % 6) * 36, 16 + (slots.Count % 6) * 36, w, h));
        }

        private void DockIntoBestSlot(IntPtr hwnd)
        {
            DockWindow(BestSlotFor(hwnd), hwnd);
            SaveLayout();
        }

        private void DockWindow(SlotControl slot, IntPtr hwnd)
        {
            if (slot.Docked == hwnd) { PositionDocked(slot); return; }
            Undock(slot, true);
            slot.Docked = hwnd;
            slot.OriginalRect = Native.RectOf(hwnd);
            slot.OriginalOwner = Native.GetOwner(hwnd);
            string title = Native.TitleOf(hwnd).Trim();
            slot.SetContent(SlotKind.Window, title.Length > 0 ? title : "Janela", title);
            // Janela "adotada": fica sempre sobre o Mosaico e minimiza junto,
            // sem ser engolida de verdade (o programa continua intacto).
            Native.SetOwner(hwnd, Handle);
            if (Native.IsIconic(hwnd)) Native.ShowWindow(hwnd, Native.SW_RESTORE);
            if (Native.IsZoomed(hwnd)) Native.ShowWindow(hwnd, Native.SW_RESTORE);
            PositionDocked(slot);
            SelectSlot(slot);
            SetStatus("Janela encaixada: " + slot.TitleText + "  (⏏ no cabeçalho solta ela de volta)");
        }

        private void Undock(SlotControl slot, bool restorePosition)
        {
            IntPtr hwnd = slot.Docked;
            if (hwnd == IntPtr.Zero) return;
            slot.Docked = IntPtr.Zero;
            if (Native.IsWindow(hwnd))
            {
                Native.SetOwner(hwnd, slot.OriginalOwner);
                Rectangle orig = slot.OriginalRect;
                if (restorePosition && orig != Rectangle.Empty)
                    Native.SetWindowPos(hwnd, Native.HWND_TOP,
                        orig.X, orig.Y, orig.Width, orig.Height,
                        Native.SWP_NOACTIVATE);
            }
            slot.OriginalOwner = IntPtr.Zero;
            slot.OriginalRect = Rectangle.Empty;
        }

        private void ReleaseAll(bool restorePositions)
        {
            foreach (SlotControl s in slots)
            {
                if (s.Docked != IntPtr.Zero)
                {
                    Undock(s, restorePositions);
                    s.SetContent(SlotKind.Blank, "Espaço livre", "");
                }
            }
            SetStatus("Todas as janelas foram soltas.");
            SaveLayout();
        }

        private bool syncingDocked;

        private void PositionDocked(SlotControl slot)
        {
            if (syncingDocked) return;
            syncingDocked = true;
            try { PositionDockedCore(slot, true); }
            finally { syncingDocked = false; }
        }

        private void PositionDockedCore(SlotControl slot, bool growSlot)
        {
            if (slot.Docked == IntPtr.Zero || !Native.IsWindow(slot.Docked)) return;
            if (WindowState == FormWindowState.Minimized) return;
            Rectangle body = slot.BodyRect;
            Point screen = slot.PointToScreen(body.Location);
            // Compensa a borda invisivel: quem preenche o espaco e o retangulo
            // visivel da janela, nao o retangulo bruto do Windows.
            Rectangle rect = Native.RectOf(slot.Docked);
            Rectangle frame = Native.FrameBoundsOf(slot.Docked);
            int dx = Math.Max(0, Math.Min(16, frame.X - rect.X));
            int dy = Math.Max(0, Math.Min(16, frame.Y - rect.Y));
            int extraW = Math.Max(0, Math.Min(32, rect.Width - frame.Width));
            int extraH = Math.Max(0, Math.Min(32, rect.Height - frame.Height));
            Native.SetWindowPos(slot.Docked, Native.HWND_TOP,
                screen.X - dx, screen.Y - dy,
                body.Width + extraW, body.Height + extraH,
                Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER);
            if (!growSlot) return;
            // App com tamanho minimo maior que o espaco: o espaco cresce ate
            // caber, em vez de a janela vazar quebrada pra fora.
            Rectangle actual = Native.FrameBoundsOf(slot.Docked);
            int growW = actual.Width - body.Width;
            int growH = actual.Height - body.Height;
            if (growW > 2 || growH > 2)
            {
                if (growW > 2) slot.Width += growW;
                if (growH > 2) slot.Height += growH;
                UpdateScrollArea();
                PositionDockedCore(slot, false);
            }
        }

        private void SyncAllDocked()
        {
            foreach (SlotControl s in slots) PositionDocked(s);
        }

        private void RaiseDocked()
        {
            foreach (SlotControl s in slots)
            {
                if (s.Docked != IntPtr.Zero && Native.IsWindow(s.Docked))
                    Native.SetWindowPos(s.Docked, Native.HWND_TOP, 0, 0, 0, 0,
                        Native.SWP_NOACTIVATE | Native.SWP_NOOWNERZORDER | 0x0002 | 0x0001);
            }
            SyncAllDocked();
        }

        private void WatchDocked()
        {
            foreach (SlotControl s in slots)
            {
                if (s.Docked == IntPtr.Zero) continue;
                if (!Native.IsWindow(s.Docked))
                {
                    s.Docked = IntPtr.Zero;
                    s.SetContent(SlotKind.Blank, "Espaço livre", "");
                    SetStatus("Uma janela encaixada foi fechada; o espaço ficou livre.");
                    SaveLayout();
                    continue;
                }
                if (Native.IsIconic(s.Docked))
                {
                    Native.ShowWindow(s.Docked, Native.SW_RESTORE);
                    PositionDocked(s);
                }
                string title = Native.TitleOf(s.Docked).Trim();
                if (title.Length > 0 && title != s.TitleText)
                {
                    s.TitleText = title;
                    s.Content = title;
                    s.Invalidate();
                }
            }
        }

        private void OnWinEvent(IntPtr hookHandle, uint eventType, IntPtr hwnd,
            int idObject, int idChild, uint thread, uint time)
        {
            if (hwnd == IntPtr.Zero || hwnd == Handle) return;
            if (WindowState == FormWindowState.Minimized || !Visible) return;
            hwnd = Native.GetAncestor(hwnd, 2); // janela raiz (WhatsApp/UWP incluso)
            if (hwnd == IntPtr.Zero || hwnd == Handle) return;

            if (eventType == Native.EVENT_SYSTEM_MOVESIZESTART)
            {
                draggingWindow = hwnd;
                dragTimer.Start();
                UpdateDragIndicator();
                return;
            }
            draggingWindow = IntPtr.Zero;
            dragTimer.Stop();
            ClearDragIndicator();
            OnMoveSizeEnd(hwnd);
        }

        // Durante o arrasto de uma janela externa, acende o espaco alvo
        // (o que esta sob o mouse) pra deixar claro onde ela vai encaixar.
        private void UpdateDragIndicator()
        {
            if (draggingWindow == IntPtr.Zero) return;
            SlotControl target = null;
            Rectangle canvasScreen = canvas.RectangleToScreen(canvas.ClientRectangle);
            if (canvasScreen.Contains(Cursor.Position))
            {
                SlotControl under = SlotAtScreenPoint(Cursor.Position);
                if (under != null && under.Kind == SlotKind.Blank
                    && under.Docked != draggingWindow)
                    target = under;
            }
            foreach (SlotControl s in slots)
            {
                bool hover = s == target;
                if (s.DropHover != hover)
                {
                    s.DropHover = hover;
                    s.Invalidate();
                    s.Update();
                }
            }
        }

        private void ClearDragIndicator()
        {
            foreach (SlotControl s in slots)
                if (s.DropHover) { s.DropHover = false; s.Invalidate(); }
        }

        // Arrastou uma janela de verdade e soltou: encaixa, troca de espaco ou solta.
        // O alvo e onde esta o mouse ao soltar, nao o centro da janela.
        private void OnMoveSizeEnd(IntPtr hwnd)
        {

            SlotControl dockedSlot = null;
            foreach (SlotControl s in slots) if (s.Docked == hwnd) dockedSlot = s;

            Point center = Cursor.Position;
            Rectangle canvasScreen = canvas.RectangleToScreen(canvas.ClientRectangle);

            if (dockedSlot != null)
            {
                if (!canvasScreen.Contains(center))
                {
                    // arrastou pra fora: solta onde ele largou
                    string title = dockedSlot.TitleText;
                    Native.SetOwner(hwnd, dockedSlot.OriginalOwner);
                    dockedSlot.Docked = IntPtr.Zero;
                    dockedSlot.OriginalOwner = IntPtr.Zero;
                    dockedSlot.SetContent(SlotKind.Blank, "Espaço livre", "");
                    SetStatus("Janela solta: " + title);
                    SaveLayout();
                }
                else
                {
                    SlotControl under = SlotAtScreenPoint(center);
                    if (under != null && under != dockedSlot && under.Kind == SlotKind.Blank)
                    {
                        dockedSlot.Docked = IntPtr.Zero;
                        dockedSlot.SetContent(SlotKind.Blank, "Espaço livre", "");
                        DockWindow(under, hwnd);
                    }
                    else PositionDocked(dockedSlot); // volta pro lugar certinho
                    SaveLayout();
                }
                return;
            }

            if (!canvasScreen.Contains(center)) return;
            if (!captureOnDrop)
            {
                SetStatus("Não encaixei: o \"Capturar ao soltar\" está desligado na barra superior.");
                return;
            }
            if ((Native.GetExStyle(hwnd) & Native.WS_EX_TOOLWINDOW) != 0)
            {
                SetStatus("Não encaixei: essa janela é uma janela auxiliar do Windows.");
                return;
            }
            string cls = Native.ClassOf(hwnd);
            if (cls == "Shell_TrayWnd" || cls == "Progman" || cls == "WorkerW") return;
            if (Native.TitleOf(hwnd).Trim().Length == 0)
            {
                SetStatus("Não encaixei: essa janela não tem título.");
                return;
            }

            SlotControl target = SlotAtScreenPoint(center);
            if (target == null || target.Kind != SlotKind.Blank)
                target = BestSlotFor(hwnd);
            DockWindow(target, hwnd);
            SaveLayout();
        }

        private SlotControl SlotAtScreenPoint(Point screenPoint)
        {
            Point p = canvas.PointToClient(screenPoint);
            SlotControl found = null;
            foreach (SlotControl s in slots)
                if (s.Bounds.Contains(p)) found = s; // o ultimo e o de cima
            return found;
        }

        // ---------- persistencia ----------
        private static string FractionsToText(double[] fractions)
        {
            if (fractions == null) return "";
            string[] parts = new string[fractions.Length];
            for (int i = 0; i < fractions.Length; i++)
                parts[i] = fractions[i].ToString("0.0000",
                    System.Globalization.CultureInfo.InvariantCulture);
            return string.Join(",", parts);
        }

        private static double[] TextToFractions(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            string[] parts = text.Split(',');
            double[] f = new double[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                double v;
                if (!double.TryParse(parts[i],
                    System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out v) || v <= 0)
                    return null;
                f[i] = v;
            }
            return f;
        }

        private static string Esc(string s)
        {
            if (s == null) return "";
            return s.Replace("\\", "\\\\").Replace("\t", "\\t").Replace("\r", "").Replace("\n", "\\n");
        }

        private static string Unesc(string s)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                if (s[i] == '\\' && i + 1 < s.Length)
                {
                    char n = s[++i];
                    if (n == 't') sb.Append('\t');
                    else if (n == 'n') sb.Append('\n');
                    else sb.Append(n);
                }
                else sb.Append(s[i]);
            }
            return sb.ToString();
        }

        private void SaveLayout()
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.AppendLine("mosaico\t" + Version);
                Rectangle b = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
                sb.AppendLine("main\t" + b.X + "\t" + b.Y + "\t" + b.Width + "\t" + b.Height
                    + "\t" + (captureOnDrop ? "1" : "0") + "\t" + (menuPinned ? "1" : "0")
                    + "\t" + (layoutMode ? "1" : "0") + "\t" + layoutCols
                    + "\t" + FractionsToText(colFractions) + "\t" + FractionsToText(rowFractions));
                foreach (SlotControl s in slots)
                {
                    sb.AppendLine("slot\t" + s.Kind + "\t" + s.Left + "\t" + s.Top + "\t"
                        + s.Width + "\t" + s.Height + "\t" + Esc(s.TitleText) + "\t" + Esc(s.Content));
                }
                File.WriteAllText(LayoutPath, sb.ToString(), Encoding.UTF8);
            }
            catch { /* salvar nunca pode derrubar o app */ }
        }

        private bool LoadLayout()
        {
            try
            {
                if (!File.Exists(LayoutPath)) return false;
                string[] lines = File.ReadAllLines(LayoutPath, Encoding.UTF8);
                List<string[]> slotLines = new List<string[]>();
                foreach (string line in lines)
                {
                    string[] parts = line.Split('\t');
                    if (parts.Length >= 6 && parts[0] == "main")
                    {
                        int x, y, w, h;
                        if (int.TryParse(parts[1], out x) && int.TryParse(parts[2], out y)
                            && int.TryParse(parts[3], out w) && int.TryParse(parts[4], out h)
                            && w >= 760 && h >= 520)
                        {
                            StartPosition = FormStartPosition.Manual;
                            WindowState = FormWindowState.Normal;
                            Bounds = new Rectangle(x, y, w, h);
                        }
                        captureOnDrop = parts[5] != "0";
                        RefreshCaptureButton();
                        if (parts.Length >= 7)
                        {
                            menuPinned = parts[6] == "1";
                            RefreshPinButton();
                        }
                        if (parts.Length >= 11)
                        {
                            layoutMode = parts[7] == "1";
                            int cols;
                            if (int.TryParse(parts[8], out cols) && cols >= 1 && cols <= 6)
                                layoutCols = cols;
                            colFractions = TextToFractions(parts[9]);
                            rowFractions = TextToFractions(parts[10]);
                            RefreshModeButton();
                        }
                    }
                    else if (parts.Length >= 8 && parts[0] == "slot") slotLines.Add(parts);
                }
                if (slotLines.Count == 0) return false;
                loadingLayout = true;
                foreach (string[] p in slotLines)
                {
                    int x, y, w, h;
                    if (!int.TryParse(p[2], out x) || !int.TryParse(p[3], out y)
                        || !int.TryParse(p[4], out w) || !int.TryParse(p[5], out h)) continue;
                    SlotControl slot = AddSlot(new Rectangle(x, y, Math.Max(220, w), Math.Max(150, h)));
                    SlotKind kind;
                    try { kind = (SlotKind)Enum.Parse(typeof(SlotKind), p[1]); }
                    catch { kind = SlotKind.Blank; }
                    string title = Unesc(p[6]);
                    string content = Unesc(p[7]);
                    if (kind == SlotKind.Window)
                    {
                        // tenta reencaixar a janela com o mesmo titulo, se estiver aberta
                        IntPtr found = IntPtr.Zero;
                        foreach (KeyValuePair<IntPtr, string> win in ListOpenWindows())
                            if (Native.TitleOf(win.Key).Trim() == content) { found = win.Key; break; }
                        if (found != IntPtr.Zero) DockWindow(slot, found);
                        else slot.SetContent(SlotKind.Blank, "Espaço livre", "");
                    }
                    else slot.SetContent(kind, title, content);
                }
                loadingLayout = false;
                if (layoutMode) ApplyGridInternal();
                SelectSlot(slots.Count > 0 ? slots[0] : null);
                SetStatus("Layout restaurado com " + slots.Count + " espaço(s)"
                    + (layoutMode ? " em modo layout." : "."));
                return true;
            }
            catch { return false; }
        }
    }
}
