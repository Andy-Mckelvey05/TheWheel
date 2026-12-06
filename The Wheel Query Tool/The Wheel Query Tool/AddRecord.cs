using Microsoft.Data.Sqlite;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace The_Wheel_Query_Tool
{
    public partial class frm_AddRecord : Form
    {
        public frm_AddRecord()
        {
            InitializeComponent();

            dtp_DateWonInput.Format = DateTimePickerFormat.Custom;
            dtp_DateWonInput.CustomFormat = "yyyy-MM-dd";
        }


        private void btn_AddRecord_Click(object sender, EventArgs e)
        {
            string movieName = SanitiseText(txb_MovieNameInput.Text);
            string letterboxdLink = SanitiseText(txb_LetterboxdLinkInput.Text);

            txb_MovieNameInput.Text = movieName;
            txb_LetterboxdLinkInput.Text = letterboxdLink;

            List<string> notAllowedInName = FindNotAllowedCharacters(movieName);
            List<string> notAllowedInLink = FindNotAllowedCharacters(letterboxdLink);

            if (notAllowedInName.Count > 0 || notAllowedInLink.Count > 0)
            {
                StringBuilder message = new();

                message.AppendLine("Some characters aren't allowed. Please edit them and press Add again.");
                message.AppendLine();

                if (notAllowedInName.Count > 0)
                {
                    message.AppendLine("Movie name:  " + string.Join("  ", notAllowedInName));
                }

                if (notAllowedInLink.Count > 0)
                {
                    message.AppendLine("Letterboxd link:  " + string.Join("  ", notAllowedInLink));
                }

                MessageBox.Show(
                    message.ToString(),
                    "Characters Not Allowed"
                );

                if (notAllowedInName.Count > 0)
                {
                    txb_MovieNameInput.Focus();
                }
                else
                {
                    txb_LetterboxdLinkInput.Focus();
                }

                return;
            }

            if (string.IsNullOrWhiteSpace(movieName))
            {
                MessageBox.Show(
                    "Movie name is required.",
                    "Invalid Input"
                );

                return;
            }

            if (!int.TryParse(txb_MovieReleaseInput.Text, out int releaseYear))
            {
                MessageBox.Show(
                    "Release year must be a number.",
                    "Invalid Input"
                );

                return;
            }

            if (releaseYear < 1800 || releaseYear > DateTime.Now.Year)
            {
                MessageBox.Show(
                    "Invalid release year.",
                    "Invalid Input"
                );

                return;
            }

            DateTime winDate = dtp_DateWonInput.Value.Date;

            SaveSubmission(movieName, releaseYear, letterboxdLink, winDate);
        }

        #region Sanitise

        private const string AllowedCharacters =
            "abcdefghijklmnopqrstuvwxyz" +
            "ABCDEFGHIJKLMNOPQRSTUVWXYZ" +
            "0123456789" +
            " !\"#$£%&'()*+,-./:;<=>?@\\[]^_`|{}~";


        private static readonly Dictionary<char, string> KeyboardReplacements = new()
        {
            // apostrophes
            ['\u2018'] = "'",
            ['\u2019'] = "'",
            ['\u201A'] = "'",
            ['\u201B'] = "'",
            ['\u2032'] = "'",
            ['\u00B4'] = "'",
            ['\u02BC'] = "'",

            // quotes
            ['\u201C'] = "\"",
            ['\u201D'] = "\"",
            ['\u201E'] = "\"",
            ['\u201F'] = "\"",
            ['\u2033'] = "\"",
            ['\u00AB'] = "\"",
            ['\u00BB'] = "\"",

            // Dash symbols
            ['\u2212'] = "-",
            ['\u2043'] = "-",
            ['\u00B7'] = "-",

            // Maths Symbols
            ['\u2044'] = "/",
            ['\u2215'] = "/",
            ['\u00D7'] = "x",
            ['\u2022'] = "*",
        };

        private static string SanitiseText(string text)
        {
            StringBuilder cleaned = new();

            string normalised;

            try
            {
                normalised = text.Normalize(NormalizationForm.FormKD);
            }
            catch (ArgumentException)
            {
                normalised = text;
            }

            foreach (Rune rune in normalised.EnumerateRunes())
            {
                UnicodeCategory category = Rune.GetUnicodeCategory(rune);

                if (rune.Value == ' ' ||
                    (rune.IsBmp && AllowedCharacters.Contains((char)rune.Value)))
                {
                    cleaned.Append(rune.ToString());
                }
                else if (Rune.IsWhiteSpace(rune) || category == UnicodeCategory.SpaceSeparator)
                {
                    cleaned.Append(' ');
                }
                else if (category == UnicodeCategory.DashPunctuation)
                {
                    cleaned.Append('-');
                }
                else if (rune.IsBmp &&
                         KeyboardReplacements.TryGetValue((char)rune.Value, out string? replacement))
                {
                    cleaned.Append(replacement);
                }
                else if (category == UnicodeCategory.NonSpacingMark ||
                         category == UnicodeCategory.Format ||
                         category == UnicodeCategory.Control)
                {
                }
                else
                {
                    cleaned.Append(rune.ToString());
                }
            }

            return string.Join(
                " ",
                cleaned.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries)
            );
        }

        private static List<string> FindNotAllowedCharacters(string text)
        {
            List<string> notAllowed = new();

            foreach (Rune rune in text.EnumerateRunes())
            {
                bool allowed = rune.IsBmp && AllowedCharacters.Contains((char)rune.Value);

                if (!allowed && !notAllowed.Contains(rune.ToString()))
                {
                    notAllowed.Add(rune.ToString());
                }
            }

            return notAllowed;
        }

        #endregion


        private void SaveSubmission(string movieName, int releaseYear, string letterboxdLink, DateTime winDate)
        {
            try
            {
                using var connection = new SqliteConnection($"Data Source={GetDatabasePath()}");

                connection.Open();
                using var checkCommand = connection.CreateCommand();

                checkCommand.CommandText =
                """
                SELECT dates_won
                FROM wheel_submissions
                WHERE movie_name = $movie
                AND release_year = $year
                """;

                checkCommand.Parameters.AddWithValue("$movie", movieName);
                checkCommand.Parameters.AddWithValue("$year", releaseYear);

                object? existing = checkCommand.ExecuteScalar();

                string formattedDate = winDate.ToString("yyyy-MM-dd");

                if (existing != null)
                {
                    List<string> dates = JsonSerializer.Deserialize<List<string>>(existing.ToString() ?? "[]") ?? new List<string>();

                    bool alreadyWonThisYear = dates.Any(date => date.StartsWith(winDate.Year.ToString()));

                    if (alreadyWonThisYear)
                    {
                        MessageBox.Show(
                            "This movie has already won this year.",
                            "Duplicate Win"
                        );

                        return;
                    }

                    dates.Add(formattedDate);
                    using var updateCommand = connection.CreateCommand();

                    updateCommand.CommandText =
                    """
                    UPDATE wheel_submissions
                    SET dates_won = $dates
                    WHERE movie_name = $movie
                    AND release_year = $year
                    """;

                    updateCommand.Parameters.AddWithValue("$dates", JsonSerializer.Serialize(dates));
                    updateCommand.Parameters.AddWithValue("$movie", movieName);
                    updateCommand.Parameters.AddWithValue("$year", releaseYear);
                    updateCommand.ExecuteNonQuery();

                    MessageBox.Show(
                        "Added additional win date.",
                        "Success"
                    );
                }
                else
                {
                    using var insertCommand = connection.CreateCommand();

                    insertCommand.CommandText =
                    """
                    INSERT INTO wheel_submissions
                    (
                        movie_name,
                        release_year,
                        letterboxd_link,
                        dates_won
                    )
                    VALUES
                    (
                        $movie,
                        $year,
                        $link,
                        $dates
                    )
                    """;

                    insertCommand.Parameters.AddWithValue("$movie", movieName);
                    insertCommand.Parameters.AddWithValue("$year", releaseYear);
                    insertCommand.Parameters.AddWithValue("$link", letterboxdLink);
                    insertCommand.Parameters.AddWithValue("$dates",
                        JsonSerializer.Serialize(
                            new List<string>
                            {
                                formattedDate
                            }
                        )
                    );

                    insertCommand.ExecuteNonQuery();

                    MessageBox.Show(
                        "Added new movie.",
                        "Success"
                    );
                }

                UpdateBannedMoviesFile();
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    ex.ToString(),
                    "Database Error"
                );
            }
        }


        private string GetDatabasePath()
        {
            string exeFolder = AppContext.BaseDirectory;

            string root = Path.GetFullPath(
                Path.Combine(
                    exeFolder,
                    "..",
                    "..",
                    "..",
                    "..",
                    ".."
                )
            );

            return Path.Combine(root, "The Wheel.db");
        }

        private void UpdateBannedMoviesFile()
        {
            try
            {
                string dbPath = GetDatabasePath();
                string directory = Path.GetDirectoryName(dbPath) ?? AppContext.BaseDirectory;
                string outputPath = Path.Combine(directory, "Banned Movies.txt");

                int currentYear = DateTime.Now.Year;
                using var connection = new SqliteConnection($"Data Source={dbPath}");

                connection.Open();
                using var command = connection.CreateCommand();

                command.CommandText =
                """
                SELECT movie_name, release_year, dates_won
                FROM wheel_submissions
                """;

                using var reader = command.ExecuteReader();

                List<(string Name, int Year, DateTime WinDate)> movies = new();

                while (reader.Read())
                {
                    string movieName = reader["movie_name"]?.ToString() ?? "";
                    int releaseYear = Convert.ToInt32(reader["release_year"]);
                    string datesJson = reader["dates_won"]?.ToString() ?? "[]";
                    List<string> dates = JsonSerializer.Deserialize<List<string>>(datesJson) ?? new List<string>();
                    DateTime? currentYearWin = null;

                    foreach (string date in dates)
                    {
                        if (DateTime.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime winDate))
                        {
                            if (winDate.Year == currentYear)
                            {
                                currentYearWin = winDate;
                                break;
                            }
                        }
                    }

                    if (currentYearWin.HasValue)
                    {
                        movies.Add((movieName, releaseYear, currentYearWin.Value));
                    }
                }

                StringBuilder output = new();

                output.AppendLine("Banned Movies:");
                output.AppendLine();

                for (int month = 1; month <= 12; month++)
                {
                    List<(string Name, int Year, DateTime WinDate)> monthMovies = movies
                            .Where(movie => movie.WinDate.Month == month)
                            .OrderBy(movie => movie.Name)
                            .ThenBy(movie => movie.Year)
                            .ToList();

                    if (monthMovies.Count == 0)
                    {
                        continue;
                    }

                    string monthName = CultureInfo.CurrentCulture.DateTimeFormat.GetAbbreviatedMonthName(month);

                    output.AppendLine($"{month:00} ({monthName})");

                    foreach (var movie in monthMovies)
                    {
                        output.AppendLine($" - {movie.Name} ({movie.Year})");
                    }

                    output.AppendLine();
                }

                File.WriteAllText(outputPath, output.ToString(), Encoding.UTF8);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    ex.ToString(),
                    "Banned Movies File Error"
                );
            }
        }
    }
}