// Heat 5 Driver Ratings 1.3 - change how fast, how short-tempered, and what the name of every driver is in NASCAR Heat 5, per track type (Windows: double-click; Linux: mono Heat5DriverRatings.exe).
// It writes <game>/H5TrackLoader/driverratings.txt, which NH5 Enhancements (H5TrackLoader/plugins/NH5Enhancements.dll, an H5 Core plugin) reads when a race starts.
//   Rating 0-100: 100 = the best driver of that race's field, 0 = the worst. Blank = the game's own rating. One rating per track type:
//   short tracks / intermediates / superspeedways / road courses / dirt. Temper 0-100: 100 = hothead, 0 = very patient (AI Retaliation in NH5 Enhancements 1.5 or
//   newer); blank = the automatic one, which goes by the driver's name. Driver names come from H5TrackLoader/multiclass_drivers.txt (written by the track loader's
//   multi-class module) and the game's own ratings from H5TrackLoader/driverratings_roster.txt (written by the plugin: they fill in as you race).
// New driver names (1.3, NH5 Enhancements 1.8 or newer) are in H5TrackLoader/drivernames.txt: persona id = New Name  # the game's own name. Name below is always the game's own, New the new one.
// "even = on" (the Even skill button): every AI driver equally good, the ratings stay in the file. Nothing of the game itself is changed. "Turn off" renames driverratings.txt to driverratings.txt.off.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("Heat 5 Driver Ratings")]
[assembly: System.Reflection.AssemblyProduct("Heat 5 Driver Ratings")]
[assembly: System.Reflection.AssemblyVersion("1.3.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.3.0.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("1.3")]

namespace Heat5DriverRatings
{
	public class Row
	{
		static readonly Dictionary<string, string> Names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
		{
			{ "c17", "Heat 5 Cup" }, { "x17", "Heat 5 Xfinity" }, { "t17", "Heat 5 Truck" }, { "cup22", "Cup 2022" }, { "cup21", "Cup 2021" }, { "cup18", "Cup 2018" }, { "cup16", "Cup 2016" },
			{ "cup13", "Cup 2013" }, { "cot12", "Cup 2012" }, { "cot10", "Cup 2010" }, { "cot08", "Cup 2008" }, { "cup17", "Cup 2017" }, { "cup26", "Cup 2026" }, { "xf26", "Xfinity 2026" },
			{ "tr26", "Truck 2026" }, { "ar26", "ARCA 2026" }, { "m26", "Modified 2026" }, { "h3cup", "Heat 3 Cup" }, { "h3xf", "Heat 3 Xfinity" }, { "h3tr", "Heat 3 Truck" },
			{ "h4cup", "Heat 4 Cup" }, { "h4xf", "Heat 4 Xfinity" }, { "h4tr", "Heat 4 Truck" }, { "indycar", "IndyCar" }, { "iracing", "iRacing test" }, { "xdirt", "Xtreme Dirt Tour" },
			{ "woo", "World of Outlaws" }, { "midget", "Midget" }, { "gn57", "Grand National 1957" }, { "dirt", "Dirt (Heat 3/4)" }
		};
		public string Series { get { int i = Id.IndexOf('_'); string k = i > 0 ? Id.Substring(0, i) : Id; string n; return Names.TryGetValue(k, out n) ? n : k; } }
		public string League, Id, Name, Number;
		public bool WasNamed;        // has a line in drivernames.txt: kept, it knows the game's own name
		public string New = "";      // the new name ("" = the game's own)
		public string Shown { get { return New != "" ? New : Real; } }
		// the list's text: a driver whose name is not known yet is shown from the id ("ar26_alex_malycke" -> "Alex Malycke")
		public string Real
		{
			get
			{
				int i = Id.IndexOf('_');
				if (Name != Id || i < 0 || i + 1 >= Id.Length) return Name;
				return string.Join(" ", Id.Substring(i + 1).Split(new[] { '_' }, StringSplitOptions.RemoveEmptyEntries).Select(w => char.ToUpperInvariant(w[0]) + w.Substring(1)).ToArray());
			}
		}
		public string[] Own = { "", "", "", "", "" };   // the game's own rating per track type ("" = not seen yet)
		public string[] Mine = { "", "", "", "", "", "" };  // the override ("" = keep); [5] = temper

		// the temper NH5 Enhancements gives a driver by his name when none is set here (AiAnger.Trait in its source: keep both the same)
		public string AutoTemper
		{
			get
			{
				string n = (Name ?? "").Trim().ToLowerInvariant();
				if (n == "" || Name == Id) return "-";
				unchecked
				{
					uint x = 2166136261u + 7919u;
					foreach (char c in n) x = (x ^ c) * 16777619u;
					x ^= x >> 16; x *= 0x85ebca6bu; x ^= x >> 13; x *= 0xc2b2ae35u; x ^= x >> 16;
					return ((int)Math.Round(100.0 - (x % 10000u) / 99.99)).ToString(CultureInfo.InvariantCulture);
				}
			}
		}
	}

	public class MainForm : Form
	{
		static readonly string[] Cols = { "Short tracks", "Intermediates", "Superspeedways", "Road courses", "Dirt", "Temper" };
		const int FIRST = 3;      // the first rating column of the list
		readonly List<Row> rows = new List<Row>();
		readonly TextBox search = new TextBox(), setValue = new TextBox();
		readonly ComboBox league = new ComboBox();
		readonly DataGridView grid = new DataGridView();
		readonly CheckBox[] apply = new CheckBox[6];
		readonly Label lblTitle = new Label(), lblGame = new Label(), lblStatus = new Label(), lblCount = new Label();
		readonly Button btnGame = new Button(), btnReload = new Button(), btnEven = new Button(), btnApply = new Button(), btnClear = new Button(), btnOff = new Button(), btnSave = new Button();
		string game = "";
		bool loading, dirty, even, off;
		bool badEdit, renaming;
		int editRow = -1, editCol = -1, sortCol = -1;
		bool sortDown;
		Font bold;

		// 1.2 (tester 2026-12-25): the look of the Heat 5 Music Manager
		static readonly Color BG = Color.FromArgb(24, 25, 30), PANEL = Color.FromArgb(32, 34, 41), FIELD = Color.FromArgb(44, 47, 56),
			LINE = Color.FromArgb(58, 61, 72), TEXT = Color.FromArgb(232, 234, 240), DIM = Color.FromArgb(150, 155, 168), FAINT = Color.FromArgb(108, 113, 127),
			ACCENT = Color.FromArgb(232, 76, 61), WARN = Color.FromArgb(255, 150, 130), GOOD = Color.FromArgb(120, 200, 140);

		// the screen's scale (1.75 at 168 dpi): the layout is drawn at that size
		float K = 1f;
		int P(float v) { return (int)Math.Round(v * K); }
		static readonly bool IsWindows = Environment.OSVersion.Platform == PlatformID.Win32NT;

		// Mono on Linux draws fonts at 96 dpi whatever the screen's scale; Windows (DPI aware) grows points by itself
		static float s_fontK = -1f;
		static float FontK
		{
			get
			{
				if (s_fontK < 0f)
				{
					s_fontK = 1f;
					if (!IsWindows) try { using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) s_fontK = Math.Max(1f, g.DpiX / 96f); } catch (Exception) { }
				}
				return s_fontK;
			}
		}

		static Font UiFont(float size, FontStyle st = FontStyle.Regular)
		{
			size *= FontK;
			foreach (string f in new[] { "Segoe UI", "Noto Sans", "DejaVu Sans" })
			{
				try { var font = new Font(f, size, st); if (font.Name == f) return font; font.Dispose(); } catch (Exception) { }
			}
			return new Font(FontFamily.GenericSansSerif, size, st);
		}

		static void Flat(Button b, bool primary)
		{
			b.FlatStyle = FlatStyle.Flat;
			b.FlatAppearance.BorderSize = primary ? 0 : 1;
			b.FlatAppearance.BorderColor = LINE;
			b.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(245, 100, 85) : Color.FromArgb(56, 60, 70);
			b.FlatAppearance.MouseDownBackColor = primary ? Color.FromArgb(200, 60, 48) : Color.FromArgb(66, 70, 82);
			b.BackColor = primary ? ACCENT : FIELD;
			b.ForeColor = Color.White;
			b.Cursor = Cursors.Hand;
			b.UseVisualStyleBackColor = false;
		}

		string LoaderDir { get { return game == "" ? Path.Combine(Path.GetTempPath(), "no-heat5-folder") : Path.Combine(game, "H5TrackLoader"); } }

		public MainForm()
		{
			Text = "Heat 5 Driver Ratings";
			Size = new Size(1100, 740);
			MinimumSize = new Size(1060, 560);
			StartPosition = FormStartPosition.CenterScreen;
			BackColor = BG; ForeColor = TEXT;
			Font = UiFont(9.75f); bold = UiFont(9.75f, FontStyle.Bold);
			try { using (Graphics g = CreateGraphics()) K = Math.Max(1f, g.DpiX / 96f); } catch (Exception) { }

			// header: title, game folder, what is going on; buttons on the right
			var top = new Panel { Dock = DockStyle.Top, Height = 92, BackColor = PANEL };
			top.Paint += (s, e) => { using (var p = new Pen(ACCENT, 3)) e.Graphics.DrawLine(p, 0, top.Height - 2, top.Width, top.Height - 2); };
			lblTitle.Text = "Heat 5 Driver Ratings"; lblTitle.Font = UiFont(17f, FontStyle.Bold); lblTitle.AutoSize = true; lblTitle.Location = new Point(18, 10);
			lblGame.ForeColor = DIM; lblGame.SetBounds(20, 43, 700, 21); lblGame.UseMnemonic = false;
			lblStatus.SetBounds(20, 64, 700, 21); lblStatus.UseMnemonic = false;
			btnGame.Text = "Game folder..."; btnGame.SetBounds(940, 14, 140, 30); btnGame.Click += (s, e) => PickGame();
			btnReload.Text = "Reload"; btnReload.SetBounds(840, 14, 90, 30); btnReload.Click += (s, e) => { if (KeepChanges()) Reload(); };
			top.Controls.AddRange(new Control[] { lblTitle, lblGame, lblStatus, btnGame, btnReload });

			// series, search, and the Even skill switch
			var bar = new Panel { Dock = DockStyle.Top, Height = 58, BackColor = BG };
			league.SetBounds(18, 16, 210, 26); league.DropDownStyle = ComboBoxStyle.DropDownList; league.FlatStyle = FlatStyle.Flat; league.BackColor = FIELD; league.ForeColor = TEXT;
			league.SelectedIndexChanged += (s, e) => Fill();
			var find = new Label { Text = "Find", AutoSize = true, ForeColor = DIM, Location = new Point(244, 20) };
			search.SetBounds(282, 16, 190, 26); search.TextChanged += (s, e) => Fill();
			lblCount.AutoSize = true; lblCount.ForeColor = DIM; lblCount.Location = new Point(486, 20);
			btnEven.SetBounds(880, 12, 200, 34); btnEven.Font = bold; btnEven.Click += (s, e) => ToggleEven();
			bar.Controls.AddRange(new Control[] { league, find, search, lblCount, btnEven });

			grid.Dock = DockStyle.Fill;
			grid.BackgroundColor = BG; grid.BorderStyle = BorderStyle.None; grid.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal; grid.GridColor = Color.FromArgb(38, 40, 48);
			grid.RowHeadersVisible = false; grid.AllowUserToAddRows = grid.AllowUserToDeleteRows = grid.AllowUserToResizeRows = false;
			grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect; grid.MultiSelect = true; grid.AutoGenerateColumns = false;
			grid.EnableHeadersVisualStyles = false; grid.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
			grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
			grid.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle { BackColor = PANEL, ForeColor = DIM, SelectionBackColor = PANEL, SelectionForeColor = DIM, Font = UiFont(9f, FontStyle.Bold), Padding = new Padding(6, 0, 0, 0), Alignment = DataGridViewContentAlignment.MiddleLeft };
			grid.DefaultCellStyle = new DataGridViewCellStyle { BackColor = BG, ForeColor = TEXT, SelectionBackColor = Color.FromArgb(74, 38, 40), SelectionForeColor = Color.White, Font = Font, Padding = new Padding(6, 0, 6, 0), Alignment = DataGridViewContentAlignment.MiddleLeft, WrapMode = DataGridViewTriState.False };
			grid.AlternatingRowsDefaultCellStyle = new DataGridViewCellStyle { BackColor = Color.FromArgb(28, 29, 35) };
			grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "name", HeaderText = "Driver", ToolTipText = "Double-click a name to change it. Leave it empty for the game's own name.", DefaultCellStyle = new DataGridViewCellStyle { Padding = new Padding(18, 0, 6, 0) } });
			grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "num", HeaderText = "#", ReadOnly = true });
			grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "lg", HeaderText = "Series", ReadOnly = true });
			for (int i = 0; i < 6; i++)
				grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "c" + i, HeaderText = Cols[i], ToolTipText = i == 5 ? "0 = very patient, 100 = hothead. Used by AI Retaliation in NH5 Enhancements 1.5 or newer. Grey = automatic." : "0 = slowest, 100 = fastest of the field. Grey = the game's own rating." });
			grid.CellBeginEdit += (s, e) => { if (e.ColumnIndex == 0 && !renaming) { e.Cancel = true; return; } editRow = e.RowIndex; editCol = e.ColumnIndex; };
			grid.CellEndEdit += OnEdit;
			// names only by a double-click or F2: a number typed with the wrong cell chosen must not rename a driver
			grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0 && e.ColumnIndex == 0) Rename(e.RowIndex); };
			grid.CellFormatting += OnFormat;
			// sorted here, not by the grid: Mono moves the rows while it sorts them
			foreach (DataGridViewColumn c in grid.Columns) c.SortMode = DataGridViewColumnSortMode.Programmatic;
			grid.ColumnHeaderMouseClick += (s, e) => { if (e.Button == MouseButtons.Left) SortBy(e.ColumnIndex); };
			grid.SelectionChanged += (s, e) => { if (!loading) Count(); };
			grid.DataError += (s, e) => { e.ThrowException = false; };
			grid.KeyDown += (s, e) => { if (e.KeyCode == Keys.Delete) { SetSelected(""); e.Handled = true; } else if (e.KeyCode == Keys.F2 && grid.CurrentCell != null && grid.CurrentCell.ColumnIndex == 0) { Rename(grid.CurrentCell.RowIndex); e.Handled = true; } };

			// the selected drivers, and saving
			var edit = new Panel { Dock = DockStyle.Bottom, Height = 112, BackColor = PANEL };
			edit.Paint += (s, e) => { using (var p = new Pen(LINE)) e.Graphics.DrawLine(p, 0, 0, edit.Width, 0); };
			edit.Controls.Add(new Label { Text = "SET THE SELECTED DRIVERS  (0 - 100)", AutoSize = true, ForeColor = DIM, Location = new Point(18, 12) });
			setValue.SetBounds(18, 40, 60, 26); setValue.Text = "80"; setValue.MaxLength = 3;
			foreach (TextBox t in new[] { search, setValue }) { t.BackColor = FIELD; t.ForeColor = TEXT; t.BorderStyle = BorderStyle.FixedSingle; }
			int[] xs = { 94, 206, 326, 462, 582, 650 };
			for (int i = 0; i < 6; i++) { apply[i] = new CheckBox { Text = Cols[i], AutoSize = true, ForeColor = TEXT, Checked = i < 5, Location = new Point(xs[i], 42) }; edit.Controls.Add(apply[i]); }
			btnApply.Text = "Apply"; btnApply.SetBounds(750, 37, 90, 30); btnApply.Click += (s, e) => ApplyValue();
			btnClear.Text = "Clear"; btnClear.SetBounds(848, 37, 90, 30); btnClear.Click += (s, e) => SetSelected("");
			edit.Controls.Add(new Label { Text = "Double-click a name or a number to change it. Grey = the game's own rating, or the automatic temper.", AutoSize = true, ForeColor = FAINT, Location = new Point(18, 80), UseMnemonic = false });
			btnOff.Text = "Turn all off"; btnOff.SetBounds(850, 72, 110, 32); btnOff.Click += (s, e) => TurnOff();
			btnSave.Text = "Save"; btnSave.SetBounds(970, 72, 110, 32); btnSave.Font = bold; btnSave.Click += (s, e) => Save();
			edit.Controls.AddRange(new Control[] { setValue, btnApply, btnClear, btnOff, btnSave });
			foreach (Button b in new[] { btnGame, btnReload, btnApply, btnClear, btnOff, btnEven }) Flat(b, false);
			Flat(btnSave, true);
			var tip = new ToolTip();
			tip.SetToolTip(btnEven, "Every AI driver gets the same skill, in every series and on every track. Your ratings are kept for when you turn it off.");
			tip.SetToolTip(btnOff, "The game uses its own ratings and names again and tempers are automatic. Save turns yours back on.");
			tip.SetToolTip(btnClear, "Back to the game's own for the ticked columns (or press Delete)");

			Controls.Add(grid); Controls.Add(edit); Controls.Add(bar); Controls.Add(top);
			// right-hand buttons placed from the panels' real width (anchors set before docking pushed them off-screen under Mono)
			EventHandler place = (s, e) =>
			{
				int cx = setValue.Right + P(16);
				foreach (CheckBox a in apply) { a.Left = cx; cx = a.Right + P(12); }
				btnApply.Left = cx + P(4); btnClear.Left = btnApply.Right + P(8);
				btnGame.Left = top.ClientSize.Width - btnGame.Width - P(18);
				btnReload.Left = btnGame.Left - btnReload.Width - P(10);
				lblGame.Width = Math.Max(P(200), btnReload.Left - P(32));
				lblStatus.Width = Math.Max(P(200), top.ClientSize.Width - P(40));
				btnEven.Left = bar.ClientSize.Width - btnEven.Width - P(18);
				btnSave.Left = edit.ClientSize.Width - btnSave.Width - P(18);
				btnOff.Left = btnSave.Left - btnOff.Width - P(10);
				int w = grid.ClientSize.Width - SystemInformation.VerticalScrollBarWidth - 2, used = P(50) + P(130) + P(100) + 3 * P(122) + P(136) + P(80);
				int[] cw = { Math.Max(P(150), w - used), P(50), P(130), P(122), P(122), P(136), P(122), P(80), P(100) };
				for (int i = 0; i < cw.Length; i++) grid.Columns[i].Width = cw[i];
			};
			foreach (Control c in new Control[] { top, bar, edit, grid }) c.Resize += place;
			Load += place;
			FormClosing += (s, e) => { if (!KeepChanges()) e.Cancel = true; };
			// everything above is in 96-dpi pixels: grown to the screen's scale (fonts are in points and grow by themselves)
			if (K > 1.01f)
			{
				foreach (Control c in new Control[] { top, bar, edit })
				{
					c.Height = P(c.Height);
					foreach (Control x in c.Controls)
						if (x is CheckBox || (x is Label && ((Label)x).AutoSize)) x.Location = new Point(P(x.Left), P(x.Top));
						else x.SetBounds(P(x.Left), P(x.Top), P(x.Width), P(x.Height));
				}
				Rectangle wa = Screen.PrimaryScreen.WorkingArea;
				MinimumSize = new Size(Math.Min(P(1060), wa.Width), Math.Min(P(560), wa.Height));
				Size = new Size(Math.Min(P(1100), wa.Width), Math.Min(P(740), wa.Height));
			}
			grid.RowTemplate.Height = P(30);
			grid.ColumnHeadersHeight = P(34);
			game = FindGame();
			Reload();
		}

		IEnumerable<Row> Selected() { foreach (DataGridViewRow gr in grid.SelectedRows) if (gr.Tag is Row) yield return (Row)gr.Tag; }

		void Say(string text, Color c) { lblStatus.Text = text; lblStatus.ForeColor = c; }

		void Dirty() { dirty = true; Say("Changes not saved yet.", WARN); }

		// asks about unsaved changes; false = the user wants to stay
		bool KeepChanges()
		{
			grid.EndEdit();      // a number still being typed counts too
			if (!dirty) return true;
			DialogResult r = MessageBox.Show(this, "Save your changes?", Text, MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
			return r == DialogResult.No || (r == DialogResult.Yes && Save());
		}

		void PickGame()
		{
			if (!KeepChanges()) return;
			using (FolderBrowserDialog d = new FolderBrowserDialog { Description = "Pick the NASCAR Heat 5 folder" })
				if (d.ShowDialog(this) == DialogResult.OK) { game = d.SelectedPath; Reload(); }
		}

		void ApplyValue()
		{
			int v;
			if (!int.TryParse(setValue.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v) || v < 0 || v > 100) { Say("Type a number from 0 to 100.", WARN); setValue.Focus(); return; }
			SetSelected(v.ToString(CultureInfo.InvariantCulture));
		}

		void SetSelected(string v)
		{
			int n = 0;
			foreach (DataGridViewRow gr in grid.SelectedRows)
			{
				Row r = gr.Tag as Row;
				if (r == null) continue;
				for (int i = 0; i < 6; i++) if (apply[i].Checked) { r.Mine[i] = v; gr.Cells[FIRST + i].Value = v; }
				n++;
			}
			if (n == 0) { Say("Select one or more drivers in the list first.", WARN); return; }
			if (!apply.Any(a => a.Checked)) { Say("Tick at least one column first.", WARN); return; }
			Dirty();
		}

		void Count() { lblCount.Text = grid.Rows.Count + " drivers" + (grid.SelectedRows.Count > 1 ? ", " + grid.SelectedRows.Count + " selected" : ""); }

		void ShowEven()
		{
			bool on = even && !off;
			btnEven.Text = on ? "Even skill: ON" : "Even skill: off";
			Flat(btnEven, on);
			grid.Invalidate();
		}

		// one click: on or off, and saved at once
		void ToggleEven()
		{
			bool was = even;
			even = off || !even;      // everything turned off: one click still means "on"
			if (!Save()) { even = was; return; }
			ShowEven();
			Say(even ? "Even skill is on and saved: every AI driver is equally good from the next race on. Your ratings are kept." : "Even skill is off and saved: the ratings in the list count again from the next race on.", GOOD);
		}

		// the user's own file: unreadable must not look like an empty one, or Save would wipe it
		bool unread;
		string[] Mine(string f)
		{
			try { return File.ReadAllLines(f); }
			catch (Exception ex) { unread = true; MessageBox.Show(this, "Your ratings could not be read: " + ex.Message + "\nClick Reload to try again; saving is blocked until then.", Text); return new string[0]; }
		}

		// a file that cannot be read counts as empty: the window must open anyway
		static string[] Lines(string f) { try { return File.ReadAllLines(f); } catch (Exception) { return new string[0]; } }

		static string FindGame()
		{
			string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			string pf = Environment.GetEnvironmentVariable("ProgramFiles(x86)") ?? @"C:\Program Files (x86)";
			List<string> libs = new List<string> { Path.Combine(home, ".local/share/Steam"), Path.Combine(home, ".steam/steam"), Path.Combine(home, ".var/app/com.valvesoftware.Steam/.local/share/Steam"), Path.Combine(pf, "Steam"), @"C:\Program Files\Steam" };
			foreach (string root in libs.ToArray())
			{
				string vdf = Path.Combine(root, "steamapps/libraryfolders.vdf");
				if (!File.Exists(vdf)) continue;
				foreach (string l in Lines(vdf))
				{
					string s = l.Trim();
					if (s.StartsWith("\"path\"")) { string[] q = s.Split('"'); if (q.Length > 3) libs.Add(q[3].Replace("\\\\", "\\")); }
				}
			}
			foreach (string r in libs) { string p = Path.Combine(Path.Combine(r, "steamapps"), Path.Combine("common", "NASCAR Heat 5")); if (File.Exists(Path.Combine(p, "NASCARHeat5.exe"))) return p; }
			return "";
		}

		static bool IsOn(string v) { v = v.Trim().ToLowerInvariant(); return v == "on" || v == "yes" || v == "true" || v == "1"; }

		void Reload()
		{
			grid.EndEdit(); rows.Clear(); dirty = false; even = false; unread = false;
			Dictionary<string, Row> byId = new Dictionary<string, Row>(StringComparer.OrdinalIgnoreCase);
			string f = Path.Combine(LoaderDir, "multiclass_drivers.txt");
			if (File.Exists(f))
				foreach (string l in Lines(f))
				{
					string[] p = l.Split('|');
					if (l.StartsWith("#") || p.Length < 4) continue;
					Row r = new Row { League = p[0], Id = p[1], Name = p[2], Number = p[3] };
					rows.Add(r); byId[r.Id] = r;
				}
			string ro = Path.Combine(LoaderDir, "driverratings_roster.txt");
			int seen = 0;
			if (File.Exists(ro))
				foreach (string l in Lines(ro))
				{
					string[] p = l.Split('|');
					if (l.StartsWith("#") || p.Length < 6) continue;
					Row r;
					if (!byId.TryGetValue(p[0], out r))
					{
						r = new Row { League = p.Length >= 9 && p[8] != "" ? p[8] : "?", Id = p[0], Name = p.Length >= 9 && p[6] != "" ? p[6] : p[0], Number = p.Length >= 9 ? p[7] : "" };
						rows.Add(r); byId[r.Id] = r;
					}
					for (int i = 0; i < 5; i++) r.Own[i] = p[1 + i] == "-" ? "" : p[1 + i];
					seen++;
				}
			// IndyCar roster files (H5TrackLoader\indycar\indycar_roster.txt, also inside the mods under Mods\*): P|persona id|full name|first|last|home|number|rank -> names, numbers and
			// the series' own rank turned into a 0-100 rating for every driver (the game's rating of an IndyCar driver IS that rank), so IndyCar drivers show without racing first.
			List<string> indyFiles = new List<string> { Path.Combine(LoaderDir, "indycar", "indycar_roster.txt") };
			try
			{
				string mods = Path.Combine(game, "Mods");
				if (Directory.Exists(mods))
					foreach (string m in Directory.GetDirectories(mods))
					{
						indyFiles.Add(Path.Combine(m, "H5TrackLoader", "indycar", "indycar_roster.txt"));
						indyFiles.Add(Path.Combine(m, "files", "H5TrackLoader", "indycar", "indycar_roster.txt"));
					}
			}
			catch (Exception) { }
			int indy = 0;
			foreach (string inf in indyFiles)
			{
				if (!File.Exists(inf)) continue;
				List<string[]> ps = new List<string[]>();
				foreach (string l in Lines(inf))
				{
					string[] p = l.Split('|');
					int rk;
					if (p.Length >= 8 && p[0] == "P" && int.TryParse(p[7], NumberStyles.Integer, CultureInfo.InvariantCulture, out rk)) ps.Add(p);
				}
				if (ps.Count < 2) continue;
				int lo = ps.Min(q => int.Parse(q[7], CultureInfo.InvariantCulture)), hi = ps.Max(q => int.Parse(q[7], CultureInfo.InvariantCulture));
				foreach (string[] q in ps)
				{
					Row r;
					if (!byId.TryGetValue(q[1], out r)) { r = new Row { League = "indycar", Id = q[1], Name = q[2], Number = q[6] }; rows.Add(r); byId[r.Id] = r; indy++; }
					else if (r.Name == r.Id || r.Name == "") { r.Name = q[2]; r.Number = q[6]; }
					if (hi > lo && r.Own.All(x => x == "")) { string v = ((int)Math.Round(100.0 * (hi - int.Parse(q[7], CultureInfo.InvariantCulture)) / (hi - lo))).ToString(CultureInfo.InvariantCulture); for (int i = 0; i < 5; i++) r.Own[i] = v; }
				}
			}
			string cf = Path.Combine(LoaderDir, "driverratings.txt");
			string nf = Path.Combine(LoaderDir, "drivernames.txt");
			bool cOff = !File.Exists(cf) && File.Exists(cf + ".off"), nOff = !File.Exists(nf) && File.Exists(nf + ".off");
			off = (cOff && !File.Exists(nf)) || (nOff && !File.Exists(cf));
			if (cOff) cf += ".off";      // turned off: still shown, Save turns them on again
			int mine = 0;
			if (File.Exists(cf))
				foreach (string raw in Mine(cf))
				{
					string line = raw.Split('#')[0].Trim();
					int eq = line.IndexOf('=');
					if (eq <= 0) continue;
					string id = line.Substring(0, eq).Trim();
					string[] v = line.Substring(eq + 1).Split(',');
					if (id.Equals("even", StringComparison.OrdinalIgnoreCase)) { even = IsOn(line.Substring(eq + 1)); continue; }
					Row r;
					if (!byId.TryGetValue(id, out r)) { r = new Row { League = "?", Id = id, Name = id, Number = "" }; rows.Add(r); byId[id] = r; }
					r.Mine[5] = "";
					for (int i = 0; i < (v.Length == 1 ? 5 : 6); i++)      // a single number: the speed on all track types
					{
						string s = (v.Length == 1 ? v[0] : (i < v.Length ? v[i] : "")).Trim();
						r.Mine[i] = (s == "-" ? "" : s);
					}
					mine++;
				}
			int named = 0;
			if (nOff) nf += ".off";
			if (File.Exists(nf))
				foreach (string raw in Mine(nf))
				{
					int hash = raw.IndexOf('#'); string line = hash < 0 ? raw : raw.Substring(0, hash), real = hash < 0 ? "" : raw.Substring(hash + 1).Trim();
					int eq = line.IndexOf('=');
					if (eq <= 0) continue;
					string id = line.Substring(0, eq).Trim(); Row r;
					if (!byId.TryGetValue(id, out r)) { r = new Row { League = "?", Id = id, Name = id, Number = "" }; rows.Add(r); byId[id] = r; }
					if (real != "") r.Name = real;      // the other lists may have the new name by now
					r.New = CleanName(line.Substring(eq + 1)); r.WasNamed = true;
					if (r.New != "") named++;
				}
			loading = true;
			league.Items.Clear(); league.Items.Add("All series");
			foreach (string lg in rows.Select(r => r.Series).Distinct().OrderBy(x => x)) league.Items.Add(lg);
			league.SelectedIndex = 0;
			loading = false;
			Fill();
			ShowEven();
			lblGame.Text = game == "" ? "NASCAR Heat 5 was not found: click Game folder..." : game;
			if (rows.Count == 0) Say("No drivers yet: start the game once, open a race setup, close the game, then click Reload.", WARN);
			else if (off) Say("Turned off: the game uses its own ratings and names. Click Save to turn yours back on.", WARN);
			else if (named > 0) Say(mine + " with a rating or temper of yours, " + named + " with a new name.", DIM);
			else Say(mine == 0 ? "No ratings of your own yet." : mine + (mine == 1 ? " driver has" : " drivers have") + " a rating or temper of yours.", DIM);
		}

		void Fill()
		{
			if (loading) return;
			grid.EndEdit();
			loading = true;
			grid.Rows.Clear();
			string q = search.Text.Trim().ToLowerInvariant();
			string lg = league.SelectedItem == null ? "All series" : league.SelectedItem.ToString();
			List<DataGridViewRow> add = new List<DataGridViewRow>();
			foreach (Row r in Sorted())
			{
				if (lg != "All series" && r.Series != lg) continue;
				if (q.Length > 0 && !(r.Shown + " " + r.Real + " " + r.Id + " " + r.Number).ToLowerInvariant().Contains(q)) continue;
				DataGridViewRow gr = (DataGridViewRow)grid.RowTemplate.Clone();
				gr.CreateCells(grid, r.Shown, r.Number, r.Series, r.Mine[0], r.Mine[1], r.Mine[2], r.Mine[3], r.Mine[4], r.Mine[5]);
				gr.Cells[0].ToolTipText = Tip(r);
				gr.Tag = r;
				add.Add(gr);
			}
			grid.Rows.AddRange(add.ToArray());
			grid.ClearSelection();
			loading = false;
			Count();
		}

		// what a cell stands for when nothing is set: the game's own rating, the automatic temper
		static string Own(Row r, int i) { return i == 5 ? r.AutoTemper : r.Own[i] == "" ? "-" : r.Own[i]; }

		void OnFormat(object sender, DataGridViewCellFormattingEventArgs e)
		{
			if (e.RowIndex < 0 || e.ColumnIndex < 0) return;
			if (e.ColumnIndex < FIRST)
			{
				if (e.RowIndex == editRow && e.ColumnIndex == editCol) return;
				Row d = grid.Rows[e.RowIndex].Tag as Row;
				if (e.ColumnIndex == 0 && d != null && d.New != "") e.CellStyle.Font = bold;
				// Mono draws "&" as a shortcut mark: doubled there
				string v = e.Value as string;
				if (!IsWindows && v != null && v.Contains("&")) { e.Value = v.Replace("&", "&&"); e.FormattingApplied = true; }
				if (e.ColumnIndex > 0) e.CellStyle.ForeColor = DIM;
				return;
			}
			if (e.RowIndex == editRow && e.ColumnIndex == editCol) return;      // being typed in: only what is really set
			Row r = grid.Rows[e.RowIndex].Tag as Row;
			if (r == null) return;
			int i = e.ColumnIndex - FIRST;
			bool set = r.Mine[i] != "";
			e.Value = set ? r.Mine[i] : Own(r, i); e.FormattingApplied = true;
			if (set) e.CellStyle.Font = bold;
			Color c = !set || (off || (even && i < 5)) ? FAINT : Color.White;
			e.CellStyle.ForeColor = c; e.CellStyle.SelectionForeColor = set ? Color.White : DIM;
		}

		// a header click: numbers from high to low first, names from A to Z; again = the other way round
		void SortBy(int col)
		{
			sortDown = col == sortCol ? !sortDown : col >= FIRST;
			sortCol = col;
			foreach (DataGridViewColumn c in grid.Columns) c.HeaderCell.SortGlyphDirection = c.Index != col ? SortOrder.None : sortDown ? SortOrder.Descending : SortOrder.Ascending;
			Fill();
		}

		IEnumerable<Row> Sorted()
		{
			IOrderedEnumerable<Row> o;
			int i = sortCol - FIRST;
			if (sortCol == 1 || i >= 0)
			{
				Func<Row, int> key = r => i < 0 ? Num(r.Number) : Num(r.Mine[i] != "" ? r.Mine[i] : Own(r, i));
				o = sortDown ? rows.OrderByDescending(key) : rows.OrderBy(key);
			}
			else if (sortCol == 0) return sortDown ? rows.OrderByDescending(x => x.Shown) : rows.OrderBy(x => x.Shown);
			else o = sortDown ? rows.OrderByDescending(x => x.Series) : rows.OrderBy(x => x.Series);
			return o.ThenBy(x => x.Shown);
		}

		static int Num(string s) { int v; return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : -1; }

		void OnEdit(object sender, DataGridViewCellEventArgs e)
		{
			editRow = editCol = -1; badEdit = false;
			if (e.RowIndex >= 0 && e.ColumnIndex == 0) { Named(e.RowIndex); return; }
			if (e.RowIndex < 0 || e.ColumnIndex < FIRST || e.ColumnIndex > FIRST + 5) return;
			DataGridViewCell cell = grid.Rows[e.RowIndex].Cells[e.ColumnIndex];
			Row r = grid.Rows[e.RowIndex].Tag as Row;
			if (r == null) return;
			int i = e.ColumnIndex - FIRST, v;
			string s = Convert.ToString(cell.Value ?? "").Trim();
			if (s.Length > 0)
			{
				if (!int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) || v < 0 || v > 100) { cell.Value = r.Mine[i]; badEdit = true; Say("Only a number from 0 to 100, or empty for the game's own.", WARN); return; }
				s = v.ToString(CultureInfo.InvariantCulture);
			}
			cell.Value = s;
			if (s == r.Mine[i]) return;
			r.Mine[i] = s;
			Dirty();
		}

		static string Tip(Row r) { return r.New == "" ? r.Id : r.Id + ", in the game: " + r.Real; }

		void Rename(int row)
		{
			grid.EndEdit();
			DataGridViewCell cell = grid.Rows[row].Cells[0];
			grid.CurrentCell = cell; renaming = true;
			try { grid.BeginEdit(true); } finally { renaming = false; }
		}

		// the same as the plugin takes (DriverNames.Clean); "=" is fine, "#" starts the comment
		static string CleanName(string s)
		{
			s = new string((s ?? "").Where(c => c != '<' && c != '>' && c != '|' && c != '#').Select(c => char.IsControl(c) ? ' ' : c).ToArray()).Trim();
			return s.Length > 32 ? s.Substring(0, 32).Trim() : s;
		}

		void Named(int row)
		{
			DataGridViewCell cell = grid.Rows[row].Cells[0];
			Row r = grid.Rows[row].Tag as Row;
			if (r == null) return;
			string s = CleanName(Convert.ToString(cell.Value ?? ""));
			if (s == r.Real) s = "";
			bool same = s == r.New;
			r.New = s; cell.Value = r.Shown; cell.ToolTipText = Tip(r);
			if (!same) Dirty();
		}

		// written beside it first, so a full disk or a crash never leaves half a file
		static void Write(string f, string text)
		{
			File.WriteAllText(f + ".tmp", text);
			if (File.Exists(f)) File.Replace(f + ".tmp", f, null); else File.Move(f + ".tmp", f);
		}

		void TurnOff()
		{
			if (!KeepChanges()) return;
			try
			{
				string f = Path.Combine(LoaderDir, "driverratings.txt");
				foreach (string x in new[] { Path.Combine(LoaderDir, "drivernames.txt"), f }) if (File.Exists(x)) { File.Delete(x + ".off"); File.Move(x, x + ".off"); }
				Reload();
				if (!off) Say("Nothing to turn off: the game already uses its own ratings.", DIM);
			}
			catch (Exception ex) { MessageBox.Show(this, "Could not turn it off: " + ex.Message, Text); }
		}

		bool Save()
		{
			badEdit = false;
			grid.EndEdit();
			if (badEdit) return false;      // a wrong number was just typed: the message says so
			if (unread) { Say("Your ratings file could not be read: click Reload first.", WARN); return false; }
			try
			{
				string f = Path.Combine(LoaderDir, "driverratings.txt");
				if (game == "" || !Directory.Exists(LoaderDir)) { MessageBox.Show(this, "Heat 5's H5TrackLoader folder was not found: pick the Heat 5 folder first.", Text); return false; }
				StringBuilder sb = new StringBuilder("# Heat 5 Driver Ratings: persona id = rating 0-100 (100 = best of the field) for all track types, or short,intermediate,superspeedway,road,dirt,temper ('-' = the game's own; temper 0 = patient, 100 = hothead)\n");
				if (even) sb.Append("even = on    # every AI driver equally good (NH5 Enhancements 1.5 or newer); the ratings below count again when this line is gone\n");
				int n = 0;
				foreach (Row r in rows.OrderBy(x => x.Id))
				{
					if (r.Mine.All(s => s == "")) continue;
					sb.Append(r.Id).Append(" = ").Append(string.Join(",", r.Mine.Select(s => s == "" ? "-" : s).ToArray())).Append("  # ").Append(r.Name).Append('\n');
					n++;
				}
				string nf = Path.Combine(LoaderDir, "drivernames.txt");
				StringBuilder nb = new StringBuilder("# Heat 5 Driver Ratings: persona id = new name  # the game's own name (NH5 Enhancements 1.8 or newer; nothing after the = is the game's own name)\n");
				int names = 0, lines = 0;
				foreach (Row r in rows.Where(x => x.New != "" || x.WasNamed).OrderBy(x => x.Id)) { nb.Append(r.Id).Append(" = ").Append(r.New).Append("  # ").Append(r.Real).Append('\n'); r.WasNamed = true; lines++; if (r.New != "") names++; }
				if (lines > 0) Write(nf, nb.ToString());
				Write(f, sb.ToString());
				foreach (string x in new[] { f, nf }) try { if (File.Exists(x + ".off")) File.Delete(x + ".off"); } catch (Exception) { }
				dirty = false; off = false;
				ShowEven();
				Say("Saved: " + n + (n == 1 ? " driver" : " drivers") + " with your ratings" + (names > 0 ? ", " + names + " with a new name" : "") + (even ? ", Even skill on" : "") + ". It counts from the next race on.", GOOD);
				return true;
			}
			catch (Exception ex) { MessageBox.Show(this, "Could not save: " + ex.Message, Text); return false; }
		}

		[System.Runtime.InteropServices.DllImport("user32.dll")]
		static extern bool SetProcessDPIAware();

		[STAThread]
		static void Main()
		{
			if (IsWindows) try { SetProcessDPIAware(); } catch (Exception) { }      // drawn at the screen's real size, not stretched (blurry)
			Application.EnableVisualStyles();
			Application.SetCompatibleTextRenderingDefault(false);
			Application.Run(new MainForm());
		}
	}
}
