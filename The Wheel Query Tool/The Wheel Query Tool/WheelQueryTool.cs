using Microsoft.Data.Sqlite;
using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace The_Wheel_Query_Tool
{
    public partial class frm_WheelQueryTool : Form
    {
        private List<WheelSubmission> allSubmissions = new();

        private List<WheelSubmission> submissions = new();

        private List<(string Name, string Query)> savedQueries = new();

        public frm_WheelQueryTool()
        {
            InitializeComponent();

            LoadSavedQueries();
            PopulateQueryComboBox();

            btn_CustomQuery_Click(null, EventArgs.Empty);
            sortWins_NewToOld();
            RefreshDisplay();
        }


        #region Database

        private string GetDatabasePath()
        {
            string exeFolder = AppContext.BaseDirectory;

            string root = Path.GetFullPath(
                Path.Combine(exeFolder, "..", "..", "..", "..", "..")
            );

            return Path.Combine(root, "The Wheel.db");
        }


        private List<WheelSubmission> LoadSubmissions(SqliteDataReader reader)
        {
            List<WheelSubmission> results = new();

            while (reader.Read())
            {
                string movieName = reader["movie_name"]?.ToString() ?? "";

                int releaseYear = 0;

                if (reader["release_year"] != DBNull.Value)
                {
                    releaseYear = Convert.ToInt32(reader["release_year"]);
                }

                string letterboxdLink = reader["letterboxd_link"]?.ToString() ?? "";

                List<DateTime> datesWon = new();
                string datesJson = reader["dates_won"]?.ToString() ?? "[]";

                try
                {
                    List<string>? dates = JsonSerializer.Deserialize<List<string>>(datesJson);

                    if (dates != null)
                    {
                        foreach (string date in dates)
                        {
                            if (DateTime.TryParseExact(
                                    date,
                                    "yyyy-MM-dd",
                                    CultureInfo.InvariantCulture,
                                    DateTimeStyles.None,
                                    out DateTime winDate))
                            {
                                datesWon.Add(winDate);
                            }
                        }
                    }
                }
                catch
                {
                    // Ignore Invalid Dates
                }

                if (datesWon.Count == 0)
                {
                    results.Add(new WheelSubmission
                    {
                        MovieName = movieName,
                        ReleaseYear = releaseYear,
                        LetterboxdLink = letterboxdLink,
                        DateWon = null
                    });

                    continue;
                }

                foreach (DateTime winDate in datesWon.OrderBy(x => x))
                {
                    results.Add(new WheelSubmission
                    {
                        MovieName = movieName,
                        ReleaseYear = releaseYear,
                        LetterboxdLink = letterboxdLink,
                        DateWon = winDate
                    });
                }
            }

            return results;
        }

        #endregion


        #region Query

        private void btn_CustomQuery_Click(object sender, EventArgs e)
        {
            ltb_QueryDisplay.Items.Clear();

            try
            {
                string dbPath = GetDatabasePath();

                var builder = new SqliteConnectionStringBuilder
                {
                    DataSource = dbPath,
                    Mode = SqliteOpenMode.ReadOnly
                };

                using var connection = new SqliteConnection(builder.ToString());
                connection.Open();

                string query = txb_QueryInput.Text;

                using var command = connection.CreateCommand();
                command.CommandText = query;

                using var reader = command.ExecuteReader();

                allSubmissions = LoadSubmissions(reader);

                ApplySearchFilter();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.ToString(), "SQL Error");
            }
        }

        #endregion


        #region Saved Queries

        private void LoadSavedQueries()
        {
            savedQueries.Clear();

            savedQueries.Add(
                ("All Movies", "SELECT * FROM wheel_submissions")
            );

            string filePath = Path.Combine(
                AppContext.BaseDirectory,
                "CustomQuerys.json"
            );

            if (!File.Exists(filePath))
            {
                MessageBox.Show(
                    $"Could not find:\n{filePath}",
                    "Missing Query File"
                );

                return;
            }

            try
            {
                string json = File.ReadAllText(filePath);

                List<List<string>>? queries = JsonSerializer.Deserialize<List<List<string>>>(json);

                if (queries == null)
                {
                    return;
                }

                foreach (List<string> query in queries)
                {
                    if (query.Count >= 2)
                    {
                        savedQueries.Add((query[0], query[1]));
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    ex.ToString(),
                    "Query Load Error"
                );
            }
        }

        private void PopulateQueryComboBox()
        {
            cmb_CustomQuerys.Items.Clear();

            foreach (var query in savedQueries)
            {
                cmb_CustomQuerys.Items.Add(query.Name);
            }

            cmb_CustomQuerys.SelectedIndex = 0;
        }

        private void cmb_CustomQuerys_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (cmb_CustomQuerys.SelectedIndex < 0)
            {
                return;
            }

            string selectedName = cmb_CustomQuerys.SelectedItem.ToString() ?? "";
            var selectedQuery = savedQueries.FirstOrDefault(x => x.Name == selectedName);

            txb_QueryInput.Text = selectedQuery.Query
                .Replace("\n", Environment.NewLine)
                .Replace("\t", "    ");
        }

        #endregion


        #region Search

        private void txb_SearchInput_TextChanged(object sender, EventArgs e)
        {
            ApplySearchFilter();
        }

        private void ApplySearchFilter()
        {
            string searchText = txb_SearchInput.Text;

            submissions = string.IsNullOrEmpty(searchText)
                ? allSubmissions.ToList()
                : allSubmissions
                    .Where(x => x.MovieName.Contains(searchText, StringComparison.OrdinalIgnoreCase))
                    .ToList();

            DisplaySubmissions();
        }

        #endregion


        #region Display

        private void DisplaySubmissions()
        {
            ltb_QueryDisplay.Items.Clear();

            string[] header =
            {
                "#:",
                "Movie Name:",
                "Year:",
                "Date Won:"
            };

            int numberWidth = Math.Max(
                header[0].Length,
                submissions.Count.ToString().Length
            );

            int movieNameWidth = header[1].Length;
            int yearWidth = header[2].Length;
            int dateWidth = header[3].Length;

            foreach (WheelSubmission movie in submissions)
            {
                movieNameWidth = Math.Max(movieNameWidth, movie.MovieName.Length);
                yearWidth = Math.Max(yearWidth, movie.ReleaseYear.ToString().Length);
                dateWidth = Math.Max(dateWidth, movie.DateWonDisplay().Length);
            }

            int[] widths =
            {
                numberWidth,
                movieNameWidth,
                yearWidth,
                dateWidth
            };

            ltb_QueryDisplay.Items.Add(FormatColumns(header, widths));

            int rowNumber = 1;

            foreach (WheelSubmission movie in submissions)
            {
                ltb_QueryDisplay.Items.Add(
                    FormatColumns(
                        [
                            rowNumber.ToString(),
                            movie.MovieName,
                            movie.ReleaseYear.ToString(),
                            movie.DateWonDisplay()
                        ],
                        widths
                    )
                );

                rowNumber++;
            }

            AdjustListBoxFontSize(ltb_QueryDisplay);
        }


        private string FormatColumns(string[] values, int[] widths)
        {
            StringBuilder sb = new();

            for (int i = 0; i < values.Length; i++)
            {
                sb.Append(values[i].PadRight(widths[i] + 1));
            }

            return sb.ToString().TrimEnd();
        }

        private void AdjustListBoxFontSize(ListBox listBox)
        {
            int maxSize = 100;
            int minSize = 1;
            int padding = 5;

            string longestText = "";

            foreach (var item in listBox.Items)
            {
                string itemText = item?.ToString() ?? "";

                if (itemText.Length > longestText.Length)
                {
                    longestText = itemText;
                }
            }


            if (string.IsNullOrEmpty(longestText))
            {
                return;
            }


            float fontSize = maxSize;

            using (Graphics g = listBox.CreateGraphics())
            {
                while (fontSize > minSize)
                {
                    using Font testFont = new Font("Consolas", fontSize);

                    if (g.MeasureString(longestText, testFont).Width <= listBox.Width - padding)
                    {
                        break;
                    }

                    fontSize--;
                }
            }


            listBox.Font = new Font("Consolas", fontSize);
        }

        #endregion


        #region Links

        private void ltb_QueryDisplay_DoubleClick(object sender, EventArgs e)
        {
            int selectedIndex = ltb_QueryDisplay.SelectedIndex;

            if (selectedIndex <= 0 || selectedIndex > submissions.Count)
            {
                return;
            }

            WheelSubmission movie = submissions[selectedIndex - 1];

            if (!string.IsNullOrWhiteSpace(movie.LetterboxdLink))
            {
                Process.Start(
                    new ProcessStartInfo
                    {
                        FileName = movie.LetterboxdLink,
                        UseShellExecute = true
                    }
                );
            }
        }

        #endregion


        #region Sorting

        private void RefreshDisplay()
        {
            ApplySearchFilter();
        }


        private void btn_SortName_Click(object sender, EventArgs e)
        {
            if (btn_SortName.Text == "A → Z")
            {
                sortName_AtoZ();
            }
            else
            {
                sortName_ZtoA();
            }

            RefreshDisplay();
        }
        private void sortName_AtoZ()
        {
            btn_SortName.Text = "Z → A";
            allSubmissions = allSubmissions
                .OrderBy(x => x.MovieName)
                .ThenBy(x => x.ReleaseYear)
                .ThenBy(x => x.DateWon)
                .ToList();
        }
        private void sortName_ZtoA()
        {
            btn_SortName.Text = "A → Z";
            allSubmissions = allSubmissions
                .OrderByDescending(x => x.MovieName)
                .ThenBy(x => x.ReleaseYear)
                .ThenBy(x => x.DateWon)
                .ToList();
        }

        private void btn_SortYear_Click(object sender, EventArgs e)
        {
            if (btn_SortYear.Text == "New → Old")
            {
                sortYear_NewToOld();
            }
            else
            {
                sortYear_OldToNew();
            }

            RefreshDisplay();
        }
        private void sortYear_NewToOld()
        {
            btn_SortYear.Text = "Old → New";
            allSubmissions = allSubmissions
                .OrderByDescending(x => x.ReleaseYear)
                .ThenBy(x => x.MovieName)
                .ThenBy(x => x.DateWon)
                .ToList();
        }
        private void sortYear_OldToNew()
        {
            btn_SortYear.Text = "New → Old";
            allSubmissions = allSubmissions
                .OrderBy(x => x.ReleaseYear)
                .ThenBy(x => x.MovieName)
                .ThenBy(x => x.DateWon)
                .ToList();
        }

        private void btn_SortWins_Click(object sender, EventArgs e)
        {
            if (btn_SortWins.Text == "New → Old")
            {
                sortWins_NewToOld();
            }
            else
            {
                sortWins_OldToNew();
            }

            RefreshDisplay();
        }
        private void sortWins_NewToOld() 
        {
            btn_SortWins.Text = "Old → New";
            allSubmissions = allSubmissions
                .OrderByDescending(x => x.DateWon ?? DateTime.MinValue)
                .ThenBy(x => x.MovieName)
                .ToList();
        }
        private void sortWins_OldToNew()
        {
            btn_SortWins.Text = "New → Old";
            allSubmissions = allSubmissions
                .OrderBy(x => x.DateWon ?? DateTime.MaxValue)
                .ThenBy(x => x.MovieName)
                .ToList();
        }

        #endregion


        #region Add Records

        private void btn_AddRecordFormDisplay_Click(object sender, EventArgs e)
        {
            using frm_AddRecord form = new frm_AddRecord();

            form.ShowDialog();

            cmb_CustomQuerys.SelectedIndex = 0;
            btn_CustomQuery_Click(null, EventArgs.Empty);
            sortWins_NewToOld();
            RefreshDisplay();
        }

        #endregion

    }
}
