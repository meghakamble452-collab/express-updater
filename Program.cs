using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Net;
using System.Threading;
using System.Windows.Forms;
using Timer = System.Windows.Forms.Timer;

namespace Updater
{
    internal static class Program
    {
        private const string Base = "https://expressts.co.in/api/files/";

        private static string _ver ="";

        [STAThread]
        private static void Main(string[] args)
        {
            bool created;
            using (System.Threading.Mutex m = new System.Threading.Mutex(true, "ExpressUpdaterSingle", out created))
            {
                if (!created) return;
                if (args != null && args.Length > 0) _ver = args[0];
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new UpdateForm());
            }
        }

        internal static void DoUpdate(UpdateForm f)
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            string exe = Path.Combine(dir, "Express.exe");
            string tmp = Path.Combine(dir, "Express.new");

            string logPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Express", "update.log");
            try { Directory.CreateDirectory(Path.GetDirectoryName(logPath)); } catch { }
            void L(string s) { try { File.AppendAllText(logPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + s + "\r\n"); } catch { } }

            L("--- update start  ver=" + _ver + "  dir=" + dir);

            try
            {
                f.Status("Connecting to update server…");
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;

                using (WebClient wc = new WebClient())
                {
                    wc.Headers.Add("User-Agent", "ExpressUpdater");
                    wc.DownloadProgressChanged += (s, e) => f.Progress(e.ProgressPercentage, e.TotalBytesToReceive);
                    wc.DownloadFileAsync(new Uri(Base + "Express.exe"), tmp);
                    while (wc.IsBusy) { Application.DoEvents(); Thread.Sleep(20); }
                }

                if (!File.Exists(tmp)) { Fail(f, "Download fail — file nahi mili.", L); return; }

                long len = new FileInfo(tmp).Length;
                bool isPe = false;
                using (FileStream fs = File.OpenRead(tmp))
                {
                    int a = fs.ReadByte(); int b = fs.ReadByte();
                    isPe = (a == 'M' && b == 'Z');
                }
                L("downloaded bytes=" + len + " pe=" + isPe);

                if (len < 100000 || !isPe)
                {
                    try { File.Delete(tmp); } catch { }
                    Fail(f, "Download fail — server ne galat file bheji.", L);
                    return;
                }

                f.Status("Installing update…");
                Application.DoEvents();

                for (int i = 0; i < 60; i++)
                {
                    if (Process.GetProcessesByName("Express").Length == 0) break;
                    Thread.Sleep(500);
                }
                foreach (Process p in Process.GetProcessesByName("Express"))
                {
                    try { p.Kill(); } catch { }
                }
                Thread.Sleep(800);

                if (File.Exists(exe))
                {
                    try { File.Copy(exe, exe + ".old", true); }
                    catch (Exception ex) { L("backup warn: " + ex.Message); }
                }
                File.Copy(tmp, exe, true);
                try { File.Delete(tmp); } catch { }
                L("installed ok");

                if (!string.IsNullOrEmpty(_ver))
                {
                    try { File.WriteAllText(Path.Combine(dir, "ver.txt"), _ver); }
                    catch (Exception ex) { L("ver.txt warn: " + ex.Message); }
                }

                f.Progress(100, 1);
                f.Status("Starting Express…");
                Application.DoEvents();
                Thread.Sleep(700);

                try { Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = dir }); }
                catch (Exception ex) { L("start err: " + ex.Message); }

                Thread.Sleep(600);
                Close(f);
            }
            catch (Exception ex)
            {
                L("ERR: " + ex);
                try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                Fail(f, "Update fail: " + ex.Message, L);
            }
        }

        private static void Fail(UpdateForm f, string msg, Action<string> L)
        {
            L("FAIL: " + msg);
            f.Status(msg);
            Thread.Sleep(2500);
            Close(f);
        }

        private static void Close(UpdateForm f)
        {
            try { f.BeginInvoke(new Action(() => Application.Exit())); } catch { }
        }
    }

    internal class UpdateForm : Form
    {
        // ===== Express theme (visual only). Program.DoUpdate drives Status()/Progress() exactly as before. =====
        private static readonly Color C_BG = Color.FromArgb(236, 242, 251);
        private static readonly Color C_HEAD_L = Color.FromArgb(214, 96, 4);
        private static readonly Color C_HEAD_R = Color.FromArgb(248, 158, 44);
        private static readonly Color C_NAVY = Color.FromArgb(15, 42, 92);
        private static readonly Color C_ORANGE = Color.FromArgb(245, 146, 28);
        private static readonly Color C_BLUE = Color.FromArgb(37, 99, 235);
        private static readonly Color C_EDGE = Color.FromArgb(59, 130, 246);
        private static readonly Color C_TEXT = Color.FromArgb(30, 41, 59);
        private static readonly Color C_MUTED = Color.FromArgb(100, 116, 139);
        private static readonly Color C_LINE = Color.FromArgb(220, 228, 241);
        private static readonly Color C_GREEN = Color.FromArgb(22, 163, 74);
        private static readonly Color C_RED = Color.FromArgb(220, 38, 38);

        // Same footprint as the key-login popup (420 x 272).
        // Width as before; height is computed from the right column's content (see constructor).
        private const int W = 420, RAD = 12, PAD = 12;
        private const string NOTE = "Update ke dauran Express band rahega, khud restart ho jayega.";
        private int H;

        // computed once in the constructor
        private int PANEL;
        private Rectangle CARD, BAR;
        private RectangleF _markDst;                // where the visible mark is drawn
        private RectangleF _imgDst;                 // where the whole logo image is drawn
        private GraphicsPath _word;                 // EXPRESS, already positioned on whole pixels
        private int _brandBottom;

        private readonly Font _fTitle = new Font("Segoe UI Semibold", 10.5f);
        private readonly Font _fSub = new Font("Segoe UI", 7.5f);
        private readonly Font _fTag = new Font("Segoe UI Semibold", 5.5f);
        private readonly Font _fPill = new Font("Segoe UI Semibold", 6.5f);
        private readonly Font _fStatus = new Font("Segoe UI Semibold", 8.5f);
        private readonly Font _fCaption = new Font("Segoe UI", 7.5f);
        private readonly Font _fStep = new Font("Segoe UI Semibold", 7f);
        private readonly Font _fNote = new Font("Segoe UI", 7f);
        private readonly Font _fBadge = new Font("Segoe UI Black", 18f);

        // The two labels still hold the live text (code sets them); they are drawn by OnPaint.
        private readonly Label _status;
        private readonly Label _pct;
        private int _percent;
        private long _total;
        private float _shown;                       // eased percentage for smooth bar movement
        private readonly Timer _anim = new Timer();
        private readonly int _t0 = Environment.TickCount;
        private static Image Logo;
        private static Color PanelBg = Color.Black;   // = the logo PNG's own background
        private static Rectangle LogoMark;            // visible mark inside the logo bitmap (pixels)
        private static bool[,] LogoMask;              // true = visible mark pixel
        static UpdateForm()
        {
            try
            {
                using (Stream s = typeof(UpdateForm).Assembly.GetManifestResourceStream("logo.png"))
                    if (s != null) using (Image t = Image.FromStream(s)) Logo = new Bitmap(t);
                AnalyseLogo(Logo as Bitmap);
            }
            catch { Logo = null; }
        }

        // Finds the logo's background colour and its visible mark (pixels that differ from the background).
        //chaged icon to latest
        private static void AnalyseLogo(Bitmap b)
        {
            if (b == null || b.Width < 4 || b.Height < 4) return;
            Color bg = b.GetPixel(0, 0);
            if (bg.A > 200) PanelBg = Color.FromArgb(bg.R, bg.G, bg.B);

            int w = b.Width, h = b.Height;
            LogoMask = new bool[w, h];
            int minX = w, minY = h, maxX = -1, maxY = -1;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    Color c = b.GetPixel(x, y);
                    bool on = c.A > 60 && (Math.Abs(c.R - bg.R) + Math.Abs(c.G - bg.G) + Math.Abs(c.B - bg.B)) > 60;
                    LogoMask[x, y] = on;
                    if (!on) continue;
                    if (x < minX) minX = x; if (x > maxX) maxX = x;
                    if (y < minY) minY = y; if (y > maxY) maxY = y;
                }
            if (maxX < minX) { LogoMark = new Rectangle(0, 0, w, h); return; }
            LogoMark = Rectangle.FromLTRB(minX, minY, maxX + 1, maxY + 1);
        }

        public UpdateForm()
        {
            // Fit the window height to the content: title + card + footer note + PAD.
            // The error state wraps inside the card's fixed text area, so one fixed height fits every state.
            PANEL = W - 224;
            CARD = new Rectangle(PANEL + 8, 50, W - PANEL - 16, 140);
            BAR = new Rectangle(CARD.X + 10, CARD.Y + 64, CARD.Width - 20 - 52, 10);
            int noteW = W - (CARD.X + 14) - 16;               // same width the footer is drawn with
            int noteH = TextRenderer.MeasureText(NOTE, _fNote, new Size(noteW, 200),
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding).Height;
            H = CARD.Bottom + 9 + noteH + PAD;

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(W, H);
            BackColor = C_BG;
            ShowInTaskbar = true;
            TopMost = true;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Text = "Express Update";

            _status = new Label { Text = "Preparing update…", Visible = false };
            _pct = new Label { Text = "0%", Visible = false };
            Controls.Add(_status);
            Controls.Add(_pct);

            LayoutBrand();

            using (GraphicsPath rp = Round(new Rectangle(0, 0, W, H), RAD))
                Region = new Region(rp);

            _anim.Interval = 16;
            _anim.Tick += (s, e) =>
            {
                _shown += (_percent - _shown) * 0.12f;
                if (Math.Abs(_percent - _shown) < 0.05f) _shown = _percent;
                Invalidate();
            };
            _anim.Start();
            FormClosed += (s, e) => { _anim.Stop(); _anim.Dispose(); if (_word != null) _word.Dispose(); };

            Shown += (s, e) =>
            {
                ThreadPool.QueueUserWorkItem(_ => Program.DoUpdate(this));
            };
        }

        public void Status(string t)
        {
            if (InvokeRequired) { BeginInvoke(new Action<string>(Status), t); return; }
            _status.Text = t;
            Invalidate();
        }

        public void Progress(int pct, long total)
        {
            if (InvokeRequired) { BeginInvoke(new Action<int, long>(Progress), pct, total); return; }
            _percent = Math.Max(0, Math.Min(100, pct));
            _total = total;
            _pct.Text = _percent + "%";
            Invalidate();
        }

        // ---- stage is read from the status text the update code already sets ----
        private bool Failed { get { return (_status.Text ?? "").IndexOf("fail", StringComparison.OrdinalIgnoreCase) >= 0; } }

        private int Stage
        {
            get
            {
                string s = _status.Text ?? "";
                if (s.StartsWith("Starting", StringComparison.OrdinalIgnoreCase)) return 2;
                if (s.StartsWith("Installing", StringComparison.OrdinalIgnoreCase)) return 1;
                return 0;
            }
        }

        private float Secs { get { return (Environment.TickCount - _t0) / 1000f; } }

        // ================= brand layout (big E icon on top, EXPRESS centred below) =================
        private bool _showTag;
        private int _tagY, _pillY;

        private void LayoutBrand()
        {
            PANEL = W - 224;                                   // right content keeps its width
            int avail = PANEL - 3;                             // inside the blue edge
            float aspect = Logo != null ? LogoMark.Width / (float)Math.Max(1, LogoMark.Height) : 1f;

            // EXPRESS sized to the panel width (with padding), cap height at most 20px
            float capPerPx, widthPerPx;
            using (GraphicsPath u = WordPath("EXPRESS", 100f))
            using (GraphicsPath e = WordPath("E", 100f))
            {
                capPerPx = e.GetBounds().Height / 100f;
                widthPerPx = u.GetBounds().Width / 100f;
            }
            float fontPx = Math.Min((avail - 28) / widthPerPx, 20f / capPerPx);
            _word = WordPath("EXPRESS", fontPx);
            RectangleF wb = _word.GetBounds();
            int wordH = (int)Math.Ceiling(wb.Height);

            // icon: as big as the panel allows (target ~70% of height), limited by width and by the
            // vertical room left for wordmark + tagline + pill; the tagline is dropped if it would make the icon small
            const int gapWord = 6, gapPill = 8, pillH = 18, tagBlock = 20;   // tagBlock = accent line + tagline
            float widthLimit = (avail - 20) / aspect;                       // 10px breathing room each side
            float rest = gapWord + wordH + gapPill + pillH;
            float withTag = Math.Min(Math.Min(H * 0.70f, widthLimit), H - 2 * PAD - rest - tagBlock);
            float noTag = Math.Min(Math.Min(H * 0.70f, widthLimit), H - 2 * PAD - rest);
            _showTag = withTag >= H * 0.55f || withTag >= noTag - 1;
            float markH = (float)Math.Floor(_showTag ? withTag : noTag);
            float markW = (float)Math.Floor(markH * aspect);

            int stack = (int)markH + (int)rest + (_showTag ? tagBlock : 0);
            int top = Math.Max(PAD, (H - stack) / 2);

            float markX = (float)Math.Round((avail - markW) / 2f);
            _markDst = new RectangleF(markX, top, markW, markH);
            if (Logo != null)
            {
                float sc = markH / LogoMark.Height;
                _imgDst = new RectangleF(markX - LogoMark.X * sc, top - LogoMark.Y * sc, Logo.Width * sc, Logo.Height * sc);
            }

            // EXPRESS centred under the icon, on whole pixels
            int wy = top + (int)markH + gapWord;
            using (Matrix m = new Matrix())
            {
                m.Translate((float)Math.Round((avail - wb.Width) / 2f - wb.X), (float)Math.Round(wy - wb.Y));
                _word.Transform(m);
            }
            _brandBottom = wy + wordH;
            _tagY = _brandBottom + 8;
            _pillY = _brandBottom + gapPill + (_showTag ? tagBlock : 0);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(C_BG);

            PaintBrand(g);
            PaintContent(g);

            using (GraphicsPath bp = Round(new Rectangle(0, 0, W - 1, H - 1), RAD))
            using (Pen p = new Pen(Color.FromArgb(150, 172, 210)))
                g.DrawPath(p, bp);
        }

        private void PaintBrand(Graphics g)
        {
            Rectangle r = new Rectangle(0, 0, PANEL, H);
            using (SolidBrush b = new SolidBrush(PanelBg)) g.FillRectangle(b, r);

            // glowing blue edge: soft strokes underneath, crisp line on top
            float ex = PANEL - 0.6f;
            for (int i = 4; i >= 1; i--)
                using (Pen gp = new Pen(Color.FromArgb(22 + 8 * (4 - i), C_EDGE), i * 2.2f))
                    g.DrawLine(gp, ex - i, 0, ex - i, H);
            using (Pen line = new Pen(Color.FromArgb(147, 197, 253), 1.2f))
                g.DrawLine(line, ex, 0, ex, H);

            // the big E icon (aspect kept, HighQualityBicubic)
            if (Logo != null)
            {
                GraphicsState st = g.Save();
                g.SetClip(new Rectangle(0, 0, PANEL - 3, H));
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(Logo, _imgDst);
                g.Restore(st);
            }
            else
            {
                // vector fallback: green E disc + bhagwa swoosh ending at the default rest point
                RectangleF m = _markDst;
                RectangleF disc = new RectangleF(m.X + m.Width * 0.14f, m.Y + m.Height * 0.02f, m.Width * 0.72f, m.Height * 0.72f);
                using (LinearGradientBrush db = new LinearGradientBrush(disc, Color.FromArgb(163, 230, 53), Color.FromArgb(77, 160, 30), 90f))
                    g.FillEllipse(db, disc);
                using (Font ef = new Font("Segoe UI Black", Math.Max(10f, disc.Height * 0.55f), FontStyle.Regular, GraphicsUnit.Pixel))
                    TextRenderer.DrawText(g, "E", ef, Rectangle.Round(disc), Color.FromArgb(40, 10, 60),
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                using (Pen sp = new Pen(C_ORANGE, Math.Max(2f, m.Height * 0.06f)) { StartCap = LineCap.Round, EndCap = LineCap.Triangle })
                    g.DrawArc(sp, m.X, m.Y + m.Height * 0.10f, m.Width, m.Height * 0.84f, 160, -160);
            }

            Metallic(g, _word);

            // optional accent line + tagline, then the AUTO UPDATE pill (never clipped)
            if (_showTag)
            {
                int lw = 56, lx = (PANEL - 3 - lw) / 2, ly = _tagY;
                using (LinearGradientBrush ab = new LinearGradientBrush(new Rectangle(lx, ly, lw, 2), C_HEAD_R, C_HEAD_L, 0f))
                {
                    ColorBlend bl = new ColorBlend();
                    bl.Positions = new[] { 0f, 0.5f, 1f };
                    bl.Colors = new[] { Color.FromArgb(0, C_HEAD_R), C_ORANGE, Color.FromArgb(0, C_HEAD_L) };
                    ab.InterpolationColors = bl;
                    g.FillRectangle(ab, lx, ly, lw, 2);
                }
                SpacedCaps(g, "PREMIUM TATKAL SOFTWARE", _fTag, ly + 6, Color.FromArgb(253, 186, 116), 0.6f);
            }

            string pill = "AUTO UPDATE";
            Size ps = TextRenderer.MeasureText(g, pill, _fPill, Size.Empty, TextFormatFlags.NoPadding);
            Rectangle pr = new Rectangle((PANEL - 3 - (ps.Width + 26)) / 2, _pillY, ps.Width + 26, 18);
            if (pr.Bottom <= H - 4)
            {
                using (GraphicsPath pp = Round(pr, 9))
                {
                    using (LinearGradientBrush pb = new LinearGradientBrush(pr, C_HEAD_R, C_HEAD_L, 90f)) g.FillPath(pb, pp);
                    using (Pen pen = new Pen(Color.FromArgb(110, 255, 255, 255))) g.DrawPath(pen, pp);
                }
                DrawIco(g, "refresh", new Rectangle(pr.X + 8, pr.Y + 4, 10, 10), Color.White, 1.5f);
                TextRenderer.DrawText(g, pill, _fPill, new Rectangle(pr.X + 21, pr.Y, pr.Width - 22, pr.Height), Color.White,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }
        }

        private static GraphicsPath WordPath(string text, float px)
        {
            GraphicsPath tp = new GraphicsPath();
            FontFamily ff;
            try { ff = new FontFamily("Segoe UI"); } catch { ff = FontFamily.GenericSansSerif; }
            using (ff)
            using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic))
                tp.AddString(text, ff, (int)(FontStyle.Bold | FontStyle.Italic), px, new PointF(0, 0), sf);
            return tp;
        }

        // Logo-matching metallic silver: glow strictly behind, 3D depth, thin dark outline, opaque face.
        private static void Metallic(Graphics g, GraphicsPath tp)
        {
            if (tp == null) return;
            RectangleF b = tp.GetBounds();
            if (b.Height < 1) return;
            for (int i = 3; i >= 1; i--)
                using (Pen gp = new Pen(Color.FromArgb(14, 147, 197, 253), i * 2.6f) { LineJoin = LineJoin.Round })
                    g.DrawPath(gp, tp);
            // depth: two darker copies offset down-right
            for (int d = 2; d >= 1; d--)
                using (Matrix m = new Matrix())
                using (GraphicsPath dp = (GraphicsPath)tp.Clone())
                {
                    m.Translate(d, d);
                    dp.Transform(m);
                    using (SolidBrush db = new SolidBrush(d == 2 ? Color.FromArgb(38, 42, 52) : Color.FromArgb(82, 90, 104)))
                        g.FillPath(db, dp);
                }
            using (Pen ol = new Pen(Color.FromArgb(24, 28, 36), 1.4f) { LineJoin = LineJoin.Round })
                g.DrawPath(ol, tp);
            using (LinearGradientBrush cb = new LinearGradientBrush(new RectangleF(b.X, b.Y - 0.5f, b.Width, b.Height + 1), Color.White, Color.White, 90f))
            {
                ColorBlend bl = new ColorBlend();
                bl.Positions = new[] { 0f, 0.35f, 0.62f, 1f };
                bl.Colors = new[] { Color.White, Color.FromArgb(226, 232, 240), Color.FromArgb(150, 160, 176), Color.FromArgb(214, 220, 230) };
                cb.InterpolationColors = bl;
                g.FillPath(cb, tp);
            }
        }

        private void SpacedCaps(Graphics g, string text, Font f, int y, Color c, float spacing)
        {
            TextFormatFlags fl = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
            float total = 0;
            int[] w = new int[text.Length];
            for (int i = 0; i < text.Length; i++)
            {
                w[i] = text[i] == ' ' ? 3 : TextRenderer.MeasureText(g, text[i].ToString(), f, Size.Empty, fl).Width;
                total += w[i] + (i < text.Length - 1 ? spacing : 0);
            }
            float x = (PANEL - 3 - total) / 2f;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] != ' ')
                    TextRenderer.DrawText(g, text[i].ToString(), f, new Point((int)Math.Round(x), y), c, fl);
                x += w[i] + spacing;
            }
        }

        // ================= right content =================
        private void PaintContent(Graphics g)
        {
            bool failed = Failed;
            int stage = Stage;
            int x0 = PANEL + 12;

            string sp = "SECURE";
            Size ss = TextRenderer.MeasureText(g, sp, _fPill, Size.Empty, TextFormatFlags.NoPadding);
            Rectangle spr = new Rectangle(W - 10 - (ss.Width + 22), 12, ss.Width + 22, 18);
            Fill(g, spr, 9, Color.FromArgb(219, 234, 254), Color.FromArgb(147, 197, 253));
            DrawIco(g, "shield", new Rectangle(spr.X + 6, spr.Y + 4, 10, 10), C_BLUE, 1.5f);
            TextRenderer.DrawText(g, sp, _fPill, new Rectangle(spr.X + 18, spr.Y, spr.Width - 19, spr.Height), C_BLUE,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

            TextRenderer.DrawText(g, failed ? "Update failed" : stage == 2 ? "Almost there" : "Updating Express", _fTitle,
                new Rectangle(x0, 10, spr.X - x0 - 4, 22), failed ? C_RED : C_TEXT,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            TextRenderer.DrawText(g, failed ? "Express apne aap band ho jayega" : "Naya version install ho raha hai",
                _fSub, new Rectangle(x0 + 1, 31, W - x0 - 12, 14), C_MUTED,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

            PaintCard(g, failed, stage);

            Rectangle ni = new Rectangle(CARD.X + 2, CARD.Bottom + 12, 12, 12);
            DrawIco(g, "info", ni, C_BLUE, 1.4f);
            TextRenderer.DrawText(g, NOTE, _fNote,
                new Rectangle(ni.Right + 6, CARD.Bottom + 9, W - ni.Right - 16, 40), C_MUTED,
                TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        }

        private void PaintCard(Graphics g, bool failed, int stage)
        {
            Color accent = failed ? C_RED : C_ORANGE;

            for (int i = 3; i >= 1; i--)
                Fill(g, new Rectangle(CARD.X - i + 1, CARD.Y + i, CARD.Width + 2 * i - 2, CARD.Height), 12,
                    Color.FromArgb(14, 30, 64, 120), Color.Empty);
            Fill(g, new Rectangle(CARD.X, CARD.Y, CARD.Width - 1, CARD.Height - 1), 10, Color.White, C_LINE);
            using (GraphicsPath ab = Round(new Rectangle(CARD.X + 1, CARD.Y + 14, 3, 32), 2))
            using (LinearGradientBrush abb = new LinearGradientBrush(new Rectangle(CARD.X, CARD.Y + 14, 3, 32),
                failed ? Color.FromArgb(248, 113, 113) : C_HEAD_R, failed ? C_RED : C_HEAD_L, 90f))
                g.FillPath(abb, ab);

            Rectangle ic = new Rectangle(CARD.X + 11, CARD.Y + 12, 34, 34);
            float pulse = (float)(Math.Sin(Secs * 3.2) * 0.5 + 0.5);
            Glow(g, new PointF(ic.X + ic.Width / 2f, ic.Y + ic.Height / 2f), 24 + 3 * pulse, accent, failed ? 70 : (int)(90 + 60 * pulse));
            Orb(g, ic, failed ? Color.FromArgb(248, 113, 113) : C_HEAD_R, failed ? Color.FromArgb(185, 28, 28) : C_HEAD_L);
            string kind = failed ? "alert" : stage == 2 ? "rocket" : stage == 1 ? "package" : "download";
            DrawIco(g, kind, Rectangle.Inflate(ic, -9, -9), Color.White, 1.9f);

            int sx = ic.Right + 9;
            int tw = CARD.Right - 10 - sx;
            if (failed)
            {
                TextRenderer.DrawText(g, _status.Text, _fCaption, new Rectangle(sx, CARD.Y + 8, tw, 48), C_RED,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak |
                    TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            }
            else
            {
                // status wraps to a second line instead of being cut
                Size need = TextRenderer.MeasureText(g, _status.Text, _fStatus, new Size(tw, 200),
                    TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
                bool two = need.Height > 18;
                TextRenderer.DrawText(g, _status.Text, _fStatus, new Rectangle(sx, CARD.Y + (two ? 7 : 12), tw, two ? 30 : 18), C_TEXT,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak |
                    TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
                int capY = CARD.Y + (two ? 38 : 30);
                string cap;
                if (stage == 2) cap = "Update complete — Express khul raha hai";
                else if (stage == 1) cap = "Nayi files install ho rahi hain";
                else if (_percent > 0 && _total > 0)
                    cap = string.Format("{0:0.0} MB of {1:0.0} MB", _total * _percent / 100.0 / 1048576.0, _total / 1048576.0);
                else cap = "Server se connect ho raha hai";
                TextRenderer.DrawText(g, cap, _fCaption, new Rectangle(sx, capY, tw, 14), C_MUTED,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
            }

            Rectangle pctR = new Rectangle(BAR.Right + 4, BAR.Y + BAR.Height / 2 - 15, CARD.Right - 10 - BAR.Right - 4, 30);
            GlowText(g, _pct.Text, pctR, 18f, failed);

            PaintBar(g, failed);
            PaintSteps(g, stage, failed);
        }

        private void PaintBar(Graphics g, bool failed)
        {
            Rectangle t = BAR;
            using (GraphicsPath tp = Round(t, t.Height / 2))
            {
                using (LinearGradientBrush tb = new LinearGradientBrush(t, Color.FromArgb(214, 222, 235), Color.FromArgb(236, 241, 248), 90f))
                    g.FillPath(tb, tp);
                using (Pen tpen = new Pen(Color.FromArgb(203, 213, 225))) g.DrawPath(tpen, tp);

                if (_shown < 0.5f && !failed)
                {
                    Region old = g.Clip;
                    g.SetClip(tp, CombineMode.Intersect);
                    float span = t.Width * 0.34f;
                    float ph = (float)((Math.Sin(Secs * 2.4) + 1) / 2);
                    float x = t.X - span + (t.Width + span) * ph;
                    RectangleF cr = new RectangleF(x, t.Y, span, t.Height);
                    using (LinearGradientBrush cb = new LinearGradientBrush(cr, C_HEAD_R, C_HEAD_L, 0f))
                    {
                        ColorBlend bl = new ColorBlend();
                        bl.Positions = new[] { 0f, 0.5f, 1f };
                        bl.Colors = new[] { Color.FromArgb(0, C_HEAD_R), C_ORANGE, Color.FromArgb(0, C_HEAD_L) };
                        cb.InterpolationColors = bl;
                        g.FillRectangle(cb, cr);
                    }
                    g.Clip = old;
                    return;
                }
            }

            float pct = failed ? Math.Max(_shown, 100f) : _shown;
            float fw = Math.Max(t.Height, t.Width * pct / 100f);
            Rectangle fr = new Rectangle(t.X, t.Y, (int)Math.Round(fw), t.Height);
            Color a = failed ? Color.FromArgb(248, 113, 113) : Color.FromArgb(253, 186, 90);
            Color b = failed ? C_RED : C_HEAD_L;

            for (int i = 3; i >= 1; i--)
                using (GraphicsPath gp = Round(Rectangle.Inflate(fr, i * 2, i * 2), t.Height / 2 + i * 2))
                using (SolidBrush gb = new SolidBrush(Color.FromArgb(16, failed ? C_RED : C_ORANGE)))
                    g.FillPath(gb, gp);

            using (GraphicsPath fp = Round(fr, t.Height / 2))
            {
                using (LinearGradientBrush fb = new LinearGradientBrush(t, a, b, 0f))
                    g.FillPath(fb, fp);
                Region o2 = g.Clip;
                g.SetClip(fp, CombineMode.Intersect);
                using (LinearGradientBrush hl = new LinearGradientBrush(new Rectangle(t.X, t.Y, t.Width, t.Height / 2 + 1),
                    Color.FromArgb(120, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
                    g.FillRectangle(hl, fr.X, fr.Y, fr.Width, t.Height / 2);
                if (!failed && pct < 100f)
                {
                    float sw = 48f, sx = t.X - sw + ((Secs * 140f) % (fw + sw));
                    using (LinearGradientBrush sh = new LinearGradientBrush(new RectangleF(sx, t.Y, sw, t.Height), Color.Transparent, Color.Transparent, 0f))
                    {
                        ColorBlend bl = new ColorBlend();
                        bl.Positions = new[] { 0f, 0.5f, 1f };
                        bl.Colors = new[] { Color.FromArgb(0, 255, 255, 255), Color.FromArgb(150, 255, 255, 255), Color.FromArgb(0, 255, 255, 255) };
                        sh.InterpolationColors = bl;
                        g.FillRectangle(sh, sx, t.Y, sw, t.Height);
                    }
                }
                g.Clip = o2;
            }

            if (!failed && pct < 100f && pct > 1f)
            {
                PointF hc = new PointF(fr.Right - t.Height / 2f, t.Y + t.Height / 2f);
                Glow(g, hc, 11, C_ORANGE, 150);
                using (SolidBrush w = new SolidBrush(Color.White))
                    g.FillEllipse(w, hc.X - 3, hc.Y - 3, 6, 6);
            }
        }

        private void PaintSteps(Graphics g, int stage, bool failed)
        {
            string[] names = { "Download", "Install", "Restart" };
            string[] icons = { "download", "package", "rocket" };
            int d = 20, y = BAR.Bottom + 16;
            int x0 = CARD.X + 10 + 24, x1 = CARD.Right - 10 - 24;
            int[] cx = { x0, (x0 + x1) / 2, x1 };

            for (int i = 0; i < 2; i++)
            {
                bool done = !failed && stage > i;
                float ly = y + d / 2f;
                float a = cx[i] + d / 2f + 4, bnd = cx[i + 1] - d / 2f - 4;
                using (Pen p = new Pen(C_LINE, 2.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawLine(p, a, ly, bnd, ly);
                float frac = done ? 1f : (!failed && stage == i ? (i == 0 ? _shown / 100f : 0.5f) : 0f);
                if (frac > 0f)
                    using (LinearGradientBrush lb = new LinearGradientBrush(new RectangleF(a, ly - 2, bnd - a + 1, 4),
                        done ? Color.FromArgb(74, 222, 128) : C_HEAD_R, done ? C_GREEN : C_HEAD_L, 0f))
                    using (Pen p = new Pen(lb, 2.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                        g.DrawLine(p, a, ly, a + (bnd - a) * Math.Min(1f, frac), ly);
            }

            for (int i = 0; i < 3; i++)
            {
                Rectangle c = new Rectangle(cx[i] - d / 2, y, d, d);
                bool done = !failed && stage > i;
                bool active = stage == i;
                Color label;
                if (active && failed)
                {
                    Glow(g, new PointF(c.X + d / 2f, c.Y + d / 2f), 16, C_RED, 90);
                    Orb(g, c, Color.FromArgb(248, 113, 113), Color.FromArgb(185, 28, 28));
                    DrawIco(g, "x", Rectangle.Inflate(c, -6, -6), Color.White, 2f);
                    label = C_RED;
                }
                else if (done)
                {
                    Orb(g, c, Color.FromArgb(74, 222, 128), Color.FromArgb(21, 128, 61));
                    DrawIco(g, "check", Rectangle.Inflate(c, -5, -5), Color.White, 2.1f);
                    label = C_GREEN;
                }
                else if (active)
                {
                    float pulse = (float)(Math.Sin(Secs * 4) * 0.5 + 0.5);
                    Glow(g, new PointF(c.X + d / 2f, c.Y + d / 2f), 16 + 4 * pulse, C_ORANGE, (int)(120 + 80 * pulse));
                    Orb(g, c, C_HEAD_R, C_HEAD_L);
                    DrawIco(g, icons[i], Rectangle.Inflate(c, -5, -5), Color.White, 1.7f);
                    label = C_HEAD_L;
                }
                else
                {
                    using (SolidBrush b = new SolidBrush(Color.White)) g.FillEllipse(b, c);
                    using (Pen p = new Pen(C_LINE, 1.8f)) g.DrawEllipse(p, c);
                    DrawIco(g, icons[i], Rectangle.Inflate(c, -6, -6), Color.FromArgb(148, 163, 184), 1.6f);
                    label = C_MUTED;
                }
                TextRenderer.DrawText(g, names[i], _fStep, new Rectangle(c.X - 30, c.Bottom + 3, d + 60, 14), label,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
            }
        }

        // ---------- effects ----------
        private static void Glow(Graphics g, PointF c, float radius, Color col, int alpha)
        {
            if (radius < 1) return;
            using (GraphicsPath gp = new GraphicsPath())
            {
                gp.AddEllipse(c.X - radius, c.Y - radius, radius * 2, radius * 2);
                using (PathGradientBrush pb = new PathGradientBrush(gp))
                {
                    pb.CenterPoint = c;
                    pb.CenterColor = Color.FromArgb(Math.Max(0, Math.Min(255, alpha)), col);
                    pb.SurroundColors = new[] { Color.FromArgb(0, col) };
                    g.FillPath(pb, gp);
                }
            }
        }

        private static void Orb(Graphics g, Rectangle c, Color top, Color bottom)
        {
            using (LinearGradientBrush ob = new LinearGradientBrush(c, top, bottom, 90f))
                g.FillEllipse(ob, c);
            using (LinearGradientBrush gloss = new LinearGradientBrush(new Rectangle(c.X, c.Y, c.Width, c.Height / 2 + 1),
                Color.FromArgb(120, 255, 255, 255), Color.FromArgb(0, 255, 255, 255), 90f))
                g.FillEllipse(gloss, c.X + 3, c.Y + 2, c.Width - 6, c.Height / 2);
        }

        // Percentage: crisp opaque bhagwa face (gradient), soft glow strictly behind.
        private void GlowText(Graphics g, string text, Rectangle r, float px, bool failed)
        {
            using (GraphicsPath tp = new GraphicsPath())
            using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic))
            using (FontFamily ff = new FontFamily("Segoe UI"))
            {
                tp.AddString(text, ff, (int)FontStyle.Bold, px, new PointF(0, 0), sf);
                RectangleF b = tp.GetBounds();
                if (b.Height < 1) return;
                using (Matrix m = new Matrix())
                {
                    m.Translate((float)Math.Round(r.Right - b.Right), (float)Math.Round(r.Y + (r.Height - b.Height) / 2f - b.Y));
                    tp.Transform(m);
                }
                b = tp.GetBounds();
                Color gc = failed ? C_RED : C_ORANGE;
                for (int i = 3; i >= 1; i--)
                    using (Pen gp = new Pen(Color.FromArgb(18, gc), i * 2.4f) { LineJoin = LineJoin.Round })
                        g.DrawPath(gp, tp);
                using (LinearGradientBrush fb = new LinearGradientBrush(new RectangleF(b.X, b.Y - 0.5f, b.Width, b.Height + 1),
                    failed ? Color.FromArgb(239, 68, 68) : Color.FromArgb(245, 130, 20), failed ? Color.FromArgb(185, 28, 28) : Color.FromArgb(194, 84, 0), 90f))
                    g.FillPath(fb, tp);
            }
        }

        // ---- Lucide-style line icons (24-grid scaled into r) ----
        private void DrawIco(Graphics g, string kind, Rectangle r, Color c, float stroke)
        {
            SmoothingMode old = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Math.Min(r.Width, r.Height) / 24f;
            Func<float, float, PointF> P = (x, y) => new PointF(r.X + x * s, r.Y + y * s);
            using (Pen p = new Pen(c, stroke))
            using (SolidBrush b = new SolidBrush(c))
            {
                p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
                switch (kind)
                {
                    case "download":
                    {
                        float bob = (float)(Math.Sin(Secs * 5) * 1.5);
                        g.DrawLines(p, new[] { P(3, 15), P(3, 19), P(5, 21), P(19, 21), P(21, 19), P(21, 15) });
                        g.DrawLine(p, P(12, 3 + bob), P(12, 15 + bob));
                        g.DrawLines(p, new[] { P(7, 10 + bob), P(12, 15 + bob), P(17, 10 + bob) });
                        break;
                    }
                    case "package":
                        g.DrawPolygon(p, new[] { P(12, 2), P(21, 7), P(21, 17), P(12, 22), P(3, 17), P(3, 7) });
                        g.DrawLines(p, new[] { P(3, 7), P(12, 12), P(21, 7) });
                        g.DrawLine(p, P(12, 12), P(12, 22));
                        g.DrawLine(p, P(7.5f, 4.5f), P(16.5f, 9.5f));
                        break;
                    case "rocket":
                    {
                        float fl = (float)(Math.Sin(Secs * 9) * 0.8);
                        g.DrawBezier(p, P(12, 15), P(9, 10), P(12, 4), P(20, 4));
                        g.DrawBezier(p, P(20, 4), P(20, 12), P(14, 15), P(9, 12));
                        g.DrawLines(p, new[] { P(9, 12), P(5, 12), P(7, 8), P(11, 8) });
                        g.DrawLines(p, new[] { P(12, 15), P(12, 19), P(16, 17), P(16, 13) });
                        g.DrawLine(p, P(7, 17 + fl), P(4, 20 + fl));
                        break;
                    }
                    case "refresh":
                    {
                        float ang = (Secs * 200f) % 360f;
                        GraphicsState st = g.Save();
                        g.TranslateTransform(r.X + r.Width / 2f, r.Y + r.Height / 2f);
                        g.RotateTransform(ang);
                        g.TranslateTransform(-(r.X + r.Width / 2f), -(r.Y + r.Height / 2f));
                        g.DrawArc(p, r.X + 3 * s, r.Y + 3 * s, 18 * s, 18 * s, -60, 250);
                        g.DrawLines(p, new[] { P(21, 3), P(21, 8), P(16, 8) });
                        g.Restore(st);
                        break;
                    }
                    case "alert":
                        g.DrawPolygon(p, new[] { P(12, 3), P(22, 20), P(2, 20) });
                        g.DrawLine(p, P(12, 9), P(12, 13));
                        g.FillEllipse(b, r.X + 11 * s, r.Y + 16 * s, 2 * s, 2 * s);
                        break;
                    case "info":
                        g.DrawEllipse(p, r.X + 1 * s, r.Y + 1 * s, 22 * s, 22 * s);
                        g.DrawLine(p, P(12, 11), P(12, 17));
                        g.FillEllipse(b, r.X + 10.8f * s, r.Y + 6.3f * s, 2.4f * s, 2.4f * s);
                        break;
                    case "shield":
                        g.DrawBezier(p, P(12, 22), P(4, 18), P(4, 13), P(4, 5));
                        g.DrawLine(p, P(4, 5), P(12, 2));
                        g.DrawLine(p, P(12, 2), P(20, 5));
                        g.DrawBezier(p, P(20, 5), P(20, 13), P(20, 18), P(12, 22));
                        g.DrawLines(p, new[] { P(9, 12), P(11, 14), P(15, 10) });
                        break;
                    case "check":
                        g.DrawLines(p, new[] { P(4, 12), P(10, 18), P(20, 6) });
                        break;
                    case "x":
                        g.DrawLine(p, P(5, 5), P(19, 19));
                        g.DrawLine(p, P(19, 5), P(5, 19));
                        break;
                }
            }
            g.SmoothingMode = old;
        }

        private static void Fill(Graphics g, Rectangle r, int rad, Color fill, Color border)
        {
            using (GraphicsPath p = Round(r, rad))
            {
                using (SolidBrush b = new SolidBrush(fill)) g.FillPath(b, p);
                if (border.A > 0) using (Pen pen = new Pen(border)) g.DrawPath(pen, p);
            }
        }

        private static GraphicsPath Round(Rectangle r, int rad)
        {
            GraphicsPath p = new GraphicsPath();
            int d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            if (d <= 1) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }
}
