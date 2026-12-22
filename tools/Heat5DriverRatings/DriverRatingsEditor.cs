// Heat 5 Driver Ratings 1.0 - change how fast every driver is in NASCAR Heat 5, per track type (Windows: double-click; Linux: mono Heat5DriverRatings.exe).
// It writes <game>/H5TrackLoader/driverratings.txt, which the H5 Driver Ratings plugin (H5TrackLoader/plugins/H5DriverRatings.dll, an H5 Core plugin) reads when a race starts.
//   Rating 0-100: 100 = the best driver of that race's field, 0 = the worst. Blank = the game's own rating. One rating per track type:
//   short tracks / intermediates / superspeedways / road courses / dirt. Driver names come from H5TrackLoader/multiclass_drivers.txt (written by the track loader's
//   multi-class module) and the game's own ratings from H5TrackLoader/driverratings_roster.txt (written by the plugin: they fill in as you race).
// Nothing of the game itself is changed. "Turn off" renames driverratings.txt to driverratings.txt.off.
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
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.0.0.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("1.0")]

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
		public string[] Own = { "", "", "", "", "" };   // the game's own rating per track type ("" = not seen yet)
		public string[] Mine = { "", "", "", "", "" };  // the override ("" = keep)
	}

	public class MainForm : Form
	{
		static readonly string[] Cols = { "Short tracks", "Intermediates", "Superspeedways", "Road courses", "Dirt" };
		static readonly string[] Keys = { "short", "intermediate", "superspeedway", "road", "dirt" };
		readonly List<Row> rows = new List<Row>();
		readonly TextBox gameBox = new TextBox(), search = new TextBox();
		readonly ComboBox league = new ComboBox();
		readonly DataGridView grid = new DataGridView();
		readonly CheckBox[] apply = new CheckBox[5];
		readonly NumericUpDown setValue = new NumericUpDown();
		readonly Label status = new Label();
		bool loading;

		string LoaderDir { get { return Path.Combine(gameBox.Text, "H5TrackLoader"); } }

		public MainForm()
		{
			Text = "Heat 5 Driver Ratings";
			Width = 1080; Height = 720; MinimumSize = new Size(900, 520);
			Label gl = new Label { Text = "Heat 5 folder:", Left = 10, Top = 14, Width = 90 };
			gameBox.SetBounds(100, 10, 600, 24);
			Button browse = new Button { Text = "Browse...", Left = 706, Top = 9, Width = 80 };
			browse.Click += (s, e) => { using (FolderBrowserDialog d = new FolderBrowserDialog()) { if (d.ShowDialog() == DialogResult.OK) { gameBox.Text = d.SelectedPath; Reload(); } } };
			Button reload = new Button { Text = "Reload", Left = 792, Top = 9, Width = 70 };
			reload.Click += (s, e) => Reload();

			Label fl = new Label { Text = "Series:", Left = 10, Top = 48, Width = 50 };
			league.SetBounds(62, 44, 170, 24); league.DropDownStyle = ComboBoxStyle.DropDownList;
			league.SelectedIndexChanged += (s, e) => Fill();
			Label sl = new Label { Text = "Find:", Left = 246, Top = 48, Width = 40 };
			search.SetBounds(288, 44, 200, 24); search.TextChanged += (s, e) => Fill();

			grid.SetBounds(10, 80, 1050, 480);
			grid.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
			grid.AllowUserToAddRows = false; grid.AllowUserToDeleteRows = false; grid.RowHeadersVisible = false;
			grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect; grid.MultiSelect = true;
			grid.BackgroundColor = SystemColors.Window;
			grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "name", HeaderText = "Driver", Width = 190, ReadOnly = true, SortMode = DataGridViewColumnSortMode.Automatic });
			grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "num", HeaderText = "#", Width = 40, ReadOnly = true });
			grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "lg", HeaderText = "Series", Width = 120, ReadOnly = true });
			grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "id", HeaderText = "Persona id", Width = 190, ReadOnly = true });
			for (int i = 0; i < 5; i++) grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "c" + i, HeaderText = Cols[i], Width = 95 });
			grid.Columns.Add(new DataGridViewTextBoxColumn { Name = "own", HeaderText = "Game's own (short / int. / super / road / dirt)", Width = 260, ReadOnly = true });
			grid.CellEndEdit += OnEdit;

			GroupBox set = new GroupBox { Text = "Set the selected drivers", Left = 10, Top = 568, Width = 640, Height = 70, Anchor = AnchorStyles.Bottom | AnchorStyles.Left };
			setValue.SetBounds(12, 28, 60, 24); setValue.Minimum = 0; setValue.Maximum = 100; setValue.Value = 80;
			set.Controls.Add(setValue);
			int x = 82;
			for (int i = 0; i < 5; i++)
			{
				apply[i] = new CheckBox { Text = Cols[i], Left = x, Top = 28, Width = i == 2 ? 112 : 96, Checked = true };
				set.Controls.Add(apply[i]); x += apply[i].Width;
			}
			Button go = new Button { Text = "Apply", Left = x + 6, Top = 26, Width = 60 };
			go.Click += (s, e) => { foreach (Row r in Selected()) for (int i = 0; i < 5; i++) if (apply[i].Checked) r.Mine[i] = ((int)setValue.Value).ToString(CultureInfo.InvariantCulture); Fill(); };
			set.Controls.Add(go);
			Button clear = new Button { Text = "Clear selected", Left = 664, Top = 586, Width = 110, Anchor = AnchorStyles.Bottom | AnchorStyles.Left };
			clear.Click += (s, e) => { foreach (Row r in Selected()) for (int i = 0; i < 5; i++) if (apply[i].Checked) r.Mine[i] = ""; Fill(); };
			Button save = new Button { Text = "Save", Left = 790, Top = 586, Width = 90, Anchor = AnchorStyles.Bottom | AnchorStyles.Left };
			save.Click += (s, e) => Save(false);
			Button off = new Button { Text = "Turn off", Left = 886, Top = 586, Width = 90, Anchor = AnchorStyles.Bottom | AnchorStyles.Left };
			off.Click += (s, e) => Save(true);
			status.SetBounds(10, 646, 1050, 36); status.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

			Controls.AddRange(new Control[] { gl, gameBox, browse, reload, fl, league, sl, search, grid, set, clear, save, off, status });
			gameBox.Text = FindGame();
			Reload();
		}

		IEnumerable<Row> Selected()
		{
			foreach (DataGridViewRow gr in grid.SelectedRows) if (gr.Tag is Row) yield return (Row)gr.Tag;
		}

		static string FindGame()
		{
			string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
			string pf = Environment.GetEnvironmentVariable("ProgramFiles(x86)") ?? @"C:\Program Files (x86)";
			List<string> libs = new List<string> { Path.Combine(home, ".local/share/Steam"), Path.Combine(home, ".steam/steam"), Path.Combine(home, ".var/app/com.valvesoftware.Steam/.local/share/Steam"), Path.Combine(pf, "Steam"), @"C:\Program Files\Steam" };
			foreach (string root in libs.ToArray())
			{
				string vdf = Path.Combine(root, "steamapps/libraryfolders.vdf");
				if (!File.Exists(vdf)) continue;
				foreach (string l in File.ReadAllLines(vdf))
				{
					string s = l.Trim();
					if (s.StartsWith("\"path\"")) { string[] q = s.Split('"'); if (q.Length > 3) libs.Add(q[3].Replace("\\\\", "\\")); }
				}
			}
			foreach (string r in libs) { string p = Path.Combine(Path.Combine(r, "steamapps"), Path.Combine("common", "NASCAR Heat 5")); if (File.Exists(Path.Combine(p, "NASCARHeat5.exe"))) return p; }
			return "";
		}

		void Reload()
		{
			rows.Clear();
			Dictionary<string, Row> byId = new Dictionary<string, Row>(StringComparer.OrdinalIgnoreCase);
			string f = Path.Combine(LoaderDir, "multiclass_drivers.txt");
			if (File.Exists(f))
				foreach (string l in File.ReadAllLines(f))
				{
					string[] p = l.Split('|');
					if (l.StartsWith("#") || p.Length < 4) continue;
					Row r = new Row { League = p[0], Id = p[1], Name = p[2], Number = p[3] };
					rows.Add(r); byId[r.Id] = r;
				}
			string ro = Path.Combine(LoaderDir, "driverratings_roster.txt");
			int seen = 0;
			if (File.Exists(ro))
				foreach (string l in File.ReadAllLines(ro))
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
				string mods = Path.Combine(gameBox.Text, "Mods");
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
				foreach (string l in File.ReadAllLines(inf))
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
			int mine = 0;
			if (File.Exists(cf))
				foreach (string raw in File.ReadAllLines(cf))
				{
					string line = raw.Split('#')[0].Trim();
					int eq = line.IndexOf('=');
					if (eq <= 0) continue;
					string id = line.Substring(0, eq).Trim();
					string[] v = line.Substring(eq + 1).Split(',');
					Row r;
					if (!byId.TryGetValue(id, out r)) { r = new Row { League = "?", Id = id, Name = id, Number = "" }; rows.Add(r); byId[id] = r; }
					for (int i = 0; i < 5; i++)
					{
						string s = (v.Length == 1 ? v[0] : (i < v.Length ? v[i] : "")).Trim();
						r.Mine[i] = (s == "-" ? "" : s);
					}
					mine++;
				}
			loading = true;
			league.Items.Clear(); league.Items.Add("All");
			foreach (string lg in rows.Select(r => r.Series).Distinct().OrderBy(x => x)) league.Items.Add(lg);
			league.SelectedIndex = 0;
			loading = false;
			Fill();
			status.Text = rows.Count == 0
				? "No driver list yet: start the game once, open a race setup, close the game, then press Reload (the track loader writes multiclass_drivers.txt)."
				: rows.Count + " drivers, " + mine + " with your ratings, the game's own rating known for " + seen + " (it fills in as you race with the H5 Driver Ratings plugin installed). Blank = the game's own. Click Save, then start the game.";
		}

		void Fill()
		{
			if (loading) return;
			grid.Rows.Clear();
			string q = search.Text.Trim().ToLowerInvariant();
			string lg = league.SelectedItem == null ? "All" : league.SelectedItem.ToString();
			foreach (Row r in rows.OrderBy(x => x.Series).ThenBy(x => x.Name))
			{
				if (lg != "All" && r.Series != lg) continue;
				if (q.Length > 0 && !(r.Name + " " + r.Id + " " + r.Number).ToLowerInvariant().Contains(q)) continue;
				int ix = grid.Rows.Add(r.Name, r.Number, r.Series, r.Id, r.Mine[0], r.Mine[1], r.Mine[2], r.Mine[3], r.Mine[4], string.Join(" / ", r.Own.Select(s => s == "" ? "-" : s).ToArray()));
				grid.Rows[ix].Tag = r;
			}
		}

		void OnEdit(object sender, DataGridViewCellEventArgs e)
		{
			if (e.RowIndex < 0 || e.ColumnIndex < 4 || e.ColumnIndex > 8) return;
			Row r = grid.Rows[e.RowIndex].Tag as Row;
			if (r == null) return;
			string s = Convert.ToString(grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value ?? "").Trim();
			int v;
			if (s.Length > 0 && !(int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) && v >= 0 && v <= 100)) s = "";
			r.Mine[e.ColumnIndex - 4] = s;
			grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value = s;
		}

		void Save(bool turnOff)
		{
			try
			{
				string f = Path.Combine(LoaderDir, "driverratings.txt");
				if (!Directory.Exists(LoaderDir)) { MessageBox.Show("Heat 5's H5TrackLoader folder was not found: pick the Heat 5 folder first.", Text); return; }
				if (turnOff)
				{
					if (File.Exists(f)) { File.Delete(f + ".off"); File.Move(f, f + ".off"); }
					status.Text = "Turned off (driverratings.txt.off): the game uses its own ratings. Save turns it back on.";
					return;
				}
				StringBuilder sb = new StringBuilder("# Heat 5 Driver Ratings: persona id = rating 0-100 (100 = best of the field) for all track types, or short,intermediate,superspeedway,road,dirt ('-' = the game's own)\n");
				int n = 0;
				foreach (Row r in rows.OrderBy(x => x.Id))
				{
					if (r.Mine.All(s => s == "")) continue;
					sb.Append(r.Id).Append(" = ").Append(string.Join(",", r.Mine.Select(s => s == "" ? "-" : s).ToArray())).Append("  # ").Append(r.Name).Append('\n');
					n++;
				}
				File.WriteAllText(f, sb.ToString());
				if (File.Exists(f + ".off")) File.Delete(f + ".off");
				status.Text = "Saved " + n + " drivers to " + f + ". Start the game (the H5 Driver Ratings plugin must be installed).";
			}
			catch (Exception ex) { MessageBox.Show("Could not save: " + ex.Message, Text); }
		}

		[STAThread]
		static void Main()
		{
			Application.EnableVisualStyles();
			Application.Run(new MainForm());
		}
	}
}
