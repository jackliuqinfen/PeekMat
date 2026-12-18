using System;
using System.Drawing;
using System.Windows.Forms;

namespace PeekMat
{
    internal sealed class Tray : IDisposable
    {
        private readonly NotifyIcon icon;
        private readonly Icon image;
        private readonly ContextMenuStrip menu;
        private readonly ToolStripMenuItem toggle, soft, liquid, glass, film;
        private readonly ToolStripLabel value;
        private readonly TrackBar slider;
        private readonly MatWindow mat;
        private static string T(string en, string zh) { return Program.T(en, zh); }

        internal Tray(MatWindow mat, bool hotkeyRegistered)
        {
            this.mat = mat;
            image = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            menu = new ContextMenuStrip { ShowImageMargin = false, ShowCheckMargin = true };
            toggle = Item("", mat.Toggle);
            if (hotkeyRegistered) toggle.ShortcutKeyDisplayString = "Ctrl+Alt+M";
            menu.Items.Add(toggle);
            menu.Items.Add(Item(T("Move pointer to mat", "指针移到桌垫中心"), mat.Locate));
            menu.Items.Add(Item(T("Center on this screen", "移到此屏幕中间"), mat.Center));
            menu.Items.Add(new ToolStripSeparator());
            soft = Item(T("Flexible PVC rug", "柔软 PVC 地毯"), delegate { mat.ChangeFinish(Finish.Soft); });
            liquid = Item(T("Liquid glass", "液态玻璃"), delegate { mat.ChangeFinish(Finish.Liquid); });
            glass = Item(T("Polished acrylic", "抛光亚克力"), delegate { mat.ChangeFinish(Finish.Acrylic); });
            film = Item(T("Flat film", "平铺薄膜"), delegate { mat.ChangeFinish(Finish.Film); });
            menu.Items.Add(soft);
            menu.Items.Add(liquid);
            menu.Items.Add(glass);
            menu.Items.Add(film);
            menu.Items.Add(new ToolStripSeparator());
            value = new ToolStripLabel { AutoSize = true, Alignment = ToolStripItemAlignment.Left };
            menu.Items.Add(value);
            slider = new TrackBar {
                Minimum = 0, Maximum = 100, TickStyle = TickStyle.None,
                AutoSize = false, Width = 192, Height = 29, Value = mat.Transparency,
                BackColor = menu.BackColor, SmallChange = 1, LargeChange = 5,
                AccessibleName = T("Hover transparency", "悬停透明度")
            };
            slider.ValueChanged += delegate {
                mat.ChangeTransparency(slider.Value);
                UpdateValue();
            };
            menu.Items.Add(new ToolStripControlHost(slider) { Margin = new Padding(2, 0, 4, 2) });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Item(T("Refresh wallpaper", "刷新壁纸"), mat.Refresh));
            menu.Items.Add(Item(T("How to use", "使用说明"), delegate { Help(hotkeyRegistered); }));
            menu.Items.Add(Item(T("Quit PeekMat", "退出 PeekMat"), mat.Quit));
            menu.Opening += delegate { Update(); };
            icon = new NotifyIcon { Icon = image, ContextMenuStrip = menu };
            icon.MouseClick += delegate(object s, MouseEventArgs e) {
                if (e.Button == MouseButtons.Left) mat.Toggle();
            };
            Update();
            icon.Visible = true;
        }

        private static ToolStripMenuItem Item(string text, Action click)
        {
            return new ToolStripMenuItem(text, null, delegate { click(); });
        }

        internal bool MenuOpen { get { return menu.Visible; } }
        internal void OpenAt(Point p)
        {
            if (!menu.Visible) menu.Show(p);
        }

        internal void Update()
        {
            toggle.Text = mat.Showing ? T("Uncover icons", "掀开桌垫，查看图标") : T("Cover icons", "盖回桌垫");
            soft.Checked = mat.Material == Finish.Soft;
            liquid.Checked = mat.Material == Finish.Liquid;
            glass.Checked = mat.Material == Finish.Acrylic;
            film.Checked = mat.Material == Finish.Film;
            slider.Value = mat.Transparency;
            UpdateValue();
            icon.Text = "PeekMat · " + (mat.Showing ? T("Click to uncover icons", "单击查看图标")
                                                   : T("Click to cover icons", "单击盖回桌垫"));
        }

        private void UpdateValue()
        {
            value.Text = T("Hover transparency    ", "悬停透明度    ") + mat.Transparency + "%";
        }

        internal void Warn(string text) { icon.ShowBalloonTip(4000, "PeekMat", text, ToolTipIcon.Warning); }

        private void Help(bool registered)
        {
            string key = registered ? "Ctrl + Alt + M" : T("Hotkey unavailable", "快捷键被占用");
            string text = T(
                "Drag the middle to slide the rug. In flexible PVC mode, pull a corner inward to peek underneath. Release to let it settle. Hold Shift while dragging an edge to resize.\n\n" +
                "Use Ctrl + mouse wheel over the mat or the slider to adjust hover transparency. 100% removes all reflections.\n\n" +
                "Click the tray icon to uncover the files, then click again to cover them. " +
                "You can also use the shortcut. Start PeekMat again to locate it.\n\n" +
                "The mat is a visual cover. Your files stay on the desktop.",
                "柔软 PVC 地毯 · 抓住边角向内拖，掀开看看。松手后自然落下。拖中间移动整张地毯，按住 Shift 拖边缘或四角调整大小。\n\n" +
                "在桌垫上按 Ctrl 滚动滚轮，或用菜单滑杆调整悬停透明度。100% 时连悬停反光也会消失。\n\n" +
                "单击托盘图标或按快捷键掀开桌垫，再操作一次盖回。找不到桌垫时，重新运行 PeekMat 即可定位。\n\n" +
                "桌垫只遮住图标，文件仍在原处。") + "\n\n" + key;
            MessageBox.Show(text, "PeekMat", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        public void Dispose()
        {
            icon.Visible = false;
            icon.Dispose();
            menu.Dispose();
            if (image != null) image.Dispose();
        }
    }
}
