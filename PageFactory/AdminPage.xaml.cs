using Npgsql;
using System.Collections.ObjectModel;
using System.Text;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace PageFactory
{
    // ── Вспомогательные модели ────────────────────────────────────────────────

    public class BookChartItem
    {
        public string Title { get; set; } = "";
        public string ShortTitle => Title.Length > 12 ? Title[..12] + "…" : Title;
        public int TotalSold { get; set; }
        public double BarHeight { get; set; }
    }

    public class NameItem
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
    }

    public class BookItem
    {
        public int Id { get; set; }
        public string Title { get; set; } = "";
    }

    public class UserItem
    {
        public int Id { get; set; }
        public string Login { get; set; } = "";
        public string Name { get; set; } = "";
        public string Lastname { get; set; } = "";
        public string Surname { get; set; } = "";
        public string Role { get; set; } = "";
    }

    public class LogItem
    {
        public int Id { get; set; }
        public string Operation { get; set; } = "";
        public string DateOperation { get; set; } = "";
        public string NameTable { get; set; } = "";
        public string UserLogin { get; set; } = "";
    }

    public class PopularBookItem
    {
        public int Rank { get; set; }
        public string Title { get; set; } = "";
        public string AuthorName { get; set; } = "";
        public string GenreName { get; set; } = "";
        public int TotalSold { get; set; }
        public decimal Revenue { get; set; }
        public int OrdersCount { get; set; }

        public string RankDisplay => Rank switch
        {
            1 => "🥇",
            2 => "🥈",
            3 => "🥉",
            _ => $"#{Rank}"
        };

        public Color RankColor => Rank switch
        {
            1 => Color.FromArgb("#B8860B"),
            2 => Color.FromArgb("#808080"),
            3 => Color.FromArgb("#8B4513"),
            _ => Color.FromArgb("#333333")
        };

    }

    // ── Страница ──────────────────────────────────────────────────────────────

    public partial class AdminPage : ContentPage
    {
        string connectionString = "Host=80.250.189.52;Username=kopaeva_es;Password=Y#5s6oi#xN%;Database=dbcourse";
        private int _adminId;

        public ObservableCollection<BookStat> ReportItems { get; set; } = new();
        public ObservableCollection<BookChartItem> ChartItems { get; set; } = new();
        public ObservableCollection<PopularBookItem> PopularBooks { get; set; } = new();
        public ObservableCollection<LogItem> LogItems { get; set; } = new();

        private List<NameItem> _authors = new();
        private List<NameItem> _genres = new();
        private List<NameItem> _publishers = new();
        private List<BookItem> _books = new();
        private List<UserItem> _allUsers = new();

        private int _selectedBookId = 0;
        private int _editAuthorId = 0;
        private int _editGenreId = 0;
        private int _editPublisherId = 0;
        private int _newAuthorId = 0;
        private int _newGenreId = 0;
        private int _newPublisherId = 0;

        private UserItem? _selectedUser = null;

        // Пагинация логов
        private int _logsPage = 1;
        private const int LogsPageSize = 20;
        private int _logsTotalCount = 0;
        private string _logsTableFilter = "";
        private string _logsUserFilter = "";

        // Данные для экспорта (запоминаем после генерации отчёта)
        private string _reportPeriod = "";
        private int _reportTotalOrders = 0;
        private int _reportTotalBooks = 0;
        private decimal _reportTotalRevenue = 0;

        public AdminPage(int adminId)
        {
            InitializeComponent();
            _adminId = adminId;
            ReportCollection.ItemsSource = ReportItems;
            ChartCollection.ItemsSource = ChartItems;
            PopularBooksCollection.ItemsSource = PopularBooks;
            LogsCollection.ItemsSource = LogItems;

            DateFrom.Date = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            DateTo.Date = DateTime.Today;

            // Подписываемся на события изменения дат
            DateFrom.DateSelected += OnDateFromChanged;
            DateTo.DateSelected += OnDateToChanged;
        }
        private bool ValidateDates()
        {
            if (DateFrom.Date > DateTo.Date)
            {
                DisplayAlert("Ошибка", "Дата начала не может быть позже даты окончания", "OK");
                return false;
            }

            if (DateTo.Date > DateTime.Today)
            {
                DisplayAlert("Ошибка", "Дата окончания не может быть позже сегодняшнего дня", "OK");
                return false;
            }

            if (DateFrom.Date.Year < 2000)
            {
                DisplayAlert("Ошибка", "Дата начала не может быть раньше 2000 года", "OK");
                return false;
            }

            return true;
        }

        private void OnDateFromChanged(object sender, DateChangedEventArgs e)
        {
            if (DateFrom.Date > DateTo.Date)
            {
                DateFrom.Date = DateTo.Date;
                DisplayAlert("Внимание", "Дата начала не может быть позже даты окончания", "OK");
            }
        }

        private void OnDateToChanged(object sender, DateChangedEventArgs e)
        {
            if (DateTo.Date < DateFrom.Date)
            {
                DateTo.Date = DateFrom.Date;
                DisplayAlert("Внимание", "Дата окончания не может быть раньше даты начала", "OK");
            }
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();
            await GenerateReportAsync();
            await LoadDataAsync();
            await LoadLogsAsync();
        }

        // ═══════════════════════════════════════════════════════════════════
        //                         ОТЧЁТ
        // ═══════════════════════════════════════════════════════════════════

        private async Task GenerateReportAsync()
        {
            // Добавьте валидацию в начале метода
            if (!ValidateDates()) return;

            try
            {
                ReportItems.Clear();
                ChartItems.Clear();

                using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync();

                // Остальной код метода GenerateReportAsync без изменений...
                using var summaryCmd = new NpgsqlCommand(@"
            SELECT COUNT(DISTINCT o.id),
                   COALESCE(SUM(oc.amount_books),0),
                   COALESCE(SUM(o.amount),0)
            FROM orders o
            LEFT JOIN order_composition oc ON oc.order_id = o.id
            WHERE o.order_date BETWEEN @dateFrom AND @dateTo", connection);
                summaryCmd.Parameters.AddWithValue("dateFrom", DateFrom.Date);
                summaryCmd.Parameters.AddWithValue("dateTo", DateTo.Date);

                using var summaryReader = await summaryCmd.ExecuteReaderAsync();
                if (await summaryReader.ReadAsync())
                {
                    _reportTotalOrders = (int)summaryReader.GetInt64(0);
                    _reportTotalBooks = (int)summaryReader.GetInt64(1);
                    _reportTotalRevenue = summaryReader.GetDecimal(2);

                    TotalOrdersLabel.Text = _reportTotalOrders.ToString();
                    TotalBooksLabel.Text = _reportTotalBooks.ToString();
                    TotalRevenueLabel.Text = $"{_reportTotalRevenue:F2} ₽";
                }
                await summaryReader.CloseAsync();

                _reportPeriod = $"{DateFrom.Date:dd.MM.yyyy} – {DateTo.Date:dd.MM.yyyy}";

                using var booksCmd = new NpgsqlCommand(@"
            SELECT b.title, a.name || ' ' || a.lastname,
                   SUM(oc.amount_books), SUM(oc.amount_books * b.price)
            FROM order_composition oc
            JOIN books b ON oc.id_book = b.id
            LEFT JOIN authors a ON b.id_author = a.id
            JOIN orders o ON oc.order_id = o.id
            WHERE o.order_date BETWEEN @dateFrom AND @dateTo
            GROUP BY b.title, a.name, a.lastname, b.price
            ORDER BY 3 DESC", connection);
                booksCmd.Parameters.AddWithValue("dateFrom", DateFrom.Date);
                booksCmd.Parameters.AddWithValue("dateTo", DateTo.Date);

                using var booksReader = await booksCmd.ExecuteReaderAsync();
                var stats = new List<BookStat>();
                while (await booksReader.ReadAsync())
                    stats.Add(new BookStat
                    {
                        Title = booksReader.GetString(0),
                        AuthorName = booksReader.IsDBNull(1) ? "—" : booksReader.GetString(1),
                        TotalSold = (int)booksReader.GetInt64(2),
                        Revenue = booksReader.GetDecimal(3)
                    });

                foreach (var s in stats) ReportItems.Add(s);

                if (stats.Count > 0)
                {
                    int maxSold = stats.Max(s => s.TotalSold);
                    foreach (var s in stats)
                        ChartItems.Add(new BookChartItem
                        {
                            Title = s.Title,
                            TotalSold = s.TotalSold,
                            BarHeight = maxSold > 0 ? (s.TotalSold / (double)maxSold) * 180 : 0
                        });
                }

                EmptyReportLabel.IsVisible = ReportItems.Count == 0;
            }
            catch (Exception ex)
            {
                await DisplayAlert("Ошибка", ex.Message, "OK");
            }

            await LoadPopularBooksAsync();
        }

        private async void OnGenerateReportClicked(object sender, EventArgs e)
        {
            if (!ValidateDates()) return;
            await GenerateReportAsync();
        }

        // ═══════════════════════════════════════════════════════════════════
        //                      ЭКСПОРТ CSV
        // ═══════════════════════════════════════════════════════════════════

        private async void OnExportCsvClicked(object sender, EventArgs e)
        {
            if (ReportItems.Count == 0)
            {
                await DisplayAlert("Внимание", "Сначала сформируйте отчёт", "OK");
                return;
            }

            try
            {
                var sb = new StringBuilder();

                // BOM для корректного открытия в Excel
                sb.Append('\uFEFF');

                // Заголовок отчёта
                sb.AppendLine($"Отчёт о продажах за период: {_reportPeriod}");
                sb.AppendLine($"Всего заказов: {_reportTotalOrders}");
                sb.AppendLine($"Всего продано книг: {_reportTotalBooks}");
                sb.AppendLine($"Общая выручка: {_reportTotalRevenue:F2} руб.");
                sb.AppendLine();

                // Заголовки таблицы
                sb.AppendLine("Название книги;Автор;Продано (шт.);Выручка (руб.)");

                foreach (var item in ReportItems)
                    sb.AppendLine($"{EscapeCsv(item.Title)};{EscapeCsv(item.AuthorName)};{item.TotalSold};{item.Revenue:F2}");

                string fileName = $"report_{DateFrom.Date:yyyyMMdd}_{DateTo.Date:yyyyMMdd}.csv";
                string path = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    fileName);

                await File.WriteAllTextAsync(path, sb.ToString(), new UTF8Encoding(true));

                await DisplayAlert("Готово", $"CSV-файл сохранён:\n{path}", "OK");
            }
            catch (Exception ex)
            {
                await DisplayAlert("Ошибка", ex.Message, "OK");
            }
        }

        private static string EscapeCsv(string value)
        {
            if (value.Contains(';') || value.Contains('"') || value.Contains('\n'))
                return $"\"{value.Replace("\"", "\"\"")}\"";
            return value;
        }

        // ═══════════════════════════════════════════════════════════════════
        //                      ЭКСПОРТ WORD (DOCX)
        // ═══════════════════════════════════════════════════════════════════

        private async void OnExportWordClicked(object sender, EventArgs e)
        {
            if (ReportItems.Count == 0)
            {
                await DisplayAlert("Внимание", "Сначала сформируйте отчёт", "OK");
                return;
            }

            try
            {
                string fileName = $"report_{DateFrom.Date:yyyyMMdd}_{DateTo.Date:yyyyMMdd}.docx";
                string path = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    fileName);

                BuildDocx(path);

                await DisplayAlert("Готово", $"Word-файл сохранён:\n{path}", "OK");
            }
            catch (Exception ex)
            {
                await DisplayAlert("Ошибка", ex.Message, "OK");
            }
        }

        /// <summary>
        /// Формирует .docx без сторонних библиотек (Open XML вручную).
        /// Файл содержит: заголовок, сводку и таблицу продаж.
        /// </summary>
        private void BuildDocx(string outputPath)
        {
            // ── Тексты ──────────────────────────────────────────────────────
            string title = $"Отчёт о продажах за период: {_reportPeriod}";
            string summary =
                $"Всего заказов: {_reportTotalOrders}    " +
                $"Продано книг: {_reportTotalBooks}    " +
                $"Выручка: {_reportTotalRevenue:F2} ₽";

            // ── Строки таблицы ──────────────────────────────────────────────
            var rows = new StringBuilder();

            // Заголовочная строка таблицы
            rows.Append(MakeDocxRow(
                new[] { "Название книги", "Автор", "Продано", "Выручка, ₽" },
                header: true));

            // Строки данных
            foreach (var item in ReportItems)
                rows.Append(MakeDocxRow(new[]
                {
                    item.Title,
                    item.AuthorName,
                    item.TotalSold.ToString(),
                    $"{item.Revenue:F2}"
                }));

            // ── Содержимое document.xml ─────────────────────────────────────
            string documentXml = $@"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<w:document xmlns:wpc=""http://schemas.microsoft.com/office/word/2010/wordprocessingCanvas""
            xmlns:w=""http://schemas.openxmlformats.org/wordprocessingml/2006/main"">
  <w:body>
    <!-- Заголовок -->
    <w:p>
      <w:pPr><w:jc w:val=""center""/><w:spacing w:after=""120""/></w:pPr>
      <w:r>
        <w:rPr><w:b/><w:sz w:val=""28""/></w:rPr>
        <w:t>{XmlEscape(title)}</w:t>
      </w:r>
    </w:p>
    <!-- Сводка -->
    <w:p>
      <w:pPr><w:spacing w:after=""200""/></w:pPr>
      <w:r>
        <w:rPr><w:sz w:val=""22""/></w:rPr>
        <w:t>{XmlEscape(summary)}</w:t>
      </w:r>
    </w:p>
    <!-- Таблица -->
    <w:tbl>
      <w:tblPr>
        <w:tblStyle w:val=""TableGrid""/>
        <w:tblW w:w=""0"" w:type=""auto""/>
        <w:tblBorders>
          <w:top w:val=""single"" w:sz=""4"" w:color=""8AA55A""/>
          <w:left w:val=""single"" w:sz=""4"" w:color=""8AA55A""/>
          <w:bottom w:val=""single"" w:sz=""4"" w:color=""8AA55A""/>
          <w:right w:val=""single"" w:sz=""4"" w:color=""8AA55A""/>
          <w:insideH w:val=""single"" w:sz=""4"" w:color=""D0D0D0""/>
          <w:insideV w:val=""single"" w:sz=""4"" w:color=""D0D0D0""/>
        </w:tblBorders>
      </w:tblPr>
      {rows}
    </w:tbl>
    <w:sectPr/>
  </w:body>
</w:document>";

            // ── Минимальный набор частей OOXML ──────────────────────────────
            const string relsXml = @"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<Relationships xmlns=""http://schemas.openxmlformats.org/package/2006/relationships"">
  <Relationship Id=""rId1""
    Type=""http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument""
    Target=""word/document.xml""/>
</Relationships>";

            const string wordRelsXml = @"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<Relationships xmlns=""http://schemas.openxmlformats.org/package/2006/relationships"">
</Relationships>";

            const string contentTypesXml = @"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?>
<Types xmlns=""http://schemas.openxmlformats.org/package/2006/content-types"">
  <Default Extension=""rels""
    ContentType=""application/vnd.openxmlformats-package.relationships+xml""/>
  <Default Extension=""xml""
    ContentType=""application/xml""/>
  <Override PartName=""/word/document.xml""
    ContentType=""application/vnd.openxmlformats-officedocument.wordprocessingml.document.main+xml""/>
</Types>";

            // ── Записываем ZIP (.docx) ──────────────────────────────────────
            if (File.Exists(outputPath)) File.Delete(outputPath);

            using var zip = System.IO.Compression.ZipFile.Open(
                outputPath, System.IO.Compression.ZipArchiveMode.Create);

            WriteZipEntry(zip, "[Content_Types].xml", contentTypesXml);
            WriteZipEntry(zip, "_rels/.rels", relsXml);
            WriteZipEntry(zip, "word/document.xml", documentXml);
            WriteZipEntry(zip, "word/_rels/document.xml.rels", wordRelsXml);
        }

        private static string MakeDocxRow(string[] cells, bool header = false)
        {
            var sb = new StringBuilder("<w:tr>");
            foreach (var cell in cells)
            {
                string shading = header
                    ? @"<w:shd w:val=""clear"" w:color=""auto"" w:fill=""8AA55A""/>"
                    : "";
                string textColor = header
                    ? @"<w:color w:val=""FFFFFF""/>"
                    : "";
                sb.Append($@"
<w:tc>
  <w:tcPr>{shading}<w:tcW w:w=""0"" w:type=""auto""/></w:tcPr>
  <w:p>
    <w:r>
      <w:rPr><w:sz w:val=""20""/>{(header ? "<w:b/>" : "")}{textColor}</w:rPr>
      <w:t xml:space=""preserve"">{XmlEscape(cell)}</w:t>
    </w:r>
  </w:p>
</w:tc>");
            }
            sb.Append("</w:tr>");
            return sb.ToString();
        }

        private static void WriteZipEntry(
            System.IO.Compression.ZipArchive zip, string entryName, string content)
        {
            var entry = zip.CreateEntry(entryName,
                System.IO.Compression.CompressionLevel.Optimal);
            using var writer = new StreamWriter(entry.Open(), Encoding.UTF8);
            writer.Write(content);
        }

        private static string XmlEscape(string s) =>
            s.Replace("&", "&amp;")
             .Replace("<", "&lt;")
             .Replace(">", "&gt;")
             .Replace("\"", "&quot;")
             .Replace("'", "&apos;");

        // ═══════════════════════════════════════════════════════════════════
        //                    ПОПУЛЯРНЫЕ КНИГИ
        // ═══════════════════════════════════════════════════════════════════

        private async Task LoadPopularBooksAsync()
        {
            try
            {
                PopularBooks.Clear();

                using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync();

                using var callCmd = new NpgsqlCommand(
                    "CALL sp_popular_books_report(@dateFrom, @dateTo)", connection);
                callCmd.Parameters.Add(new NpgsqlParameter("dateFrom", NpgsqlTypes.NpgsqlDbType.Date)
                { Value = DateOnly.FromDateTime(DateFrom.Date) });
                callCmd.Parameters.Add(new NpgsqlParameter("dateTo", NpgsqlTypes.NpgsqlDbType.Date)
                { Value = DateOnly.FromDateTime(DateTo.Date) });
                await callCmd.ExecuteNonQueryAsync();

                using var selectCmd = new NpgsqlCommand(@"
                    SELECT popularity_rank, book_title, author_name,
                           genre_name, total_sold, total_revenue, orders_count
                    FROM tmp_popular_books
                    ORDER BY popularity_rank
                    LIMIT 10", connection);

                using var reader = await selectCmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    PopularBooks.Add(new PopularBookItem
                    {
                        Rank = (int)reader.GetInt64(0),
                        Title = reader.GetString(1),
                        AuthorName = reader.IsDBNull(2) ? "—" : reader.GetString(2),
                        GenreName = reader.IsDBNull(3) ? "—" : reader.GetString(3),
                        TotalSold = (int)reader.GetInt64(4),
                        Revenue = reader.GetDecimal(5),
                        OrdersCount = (int)reader.GetInt64(6)
                    });
                }

                PopularBooksEmptyLabel.IsVisible = PopularBooks.Count == 0;
            }
            catch (Exception ex)
            {
                await DisplayAlert("Ошибка", ex.Message, "OK");
            }
        }

        // ═══════════════════════════════════════════════════════════════════
        //                    ЗАГРУЗКА СПРАВОЧНИКОВ
        // ═══════════════════════════════════════════════════════════════════

        private async Task LoadDataAsync()
        {
            try
            {
                using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync();

                _authors.Clear();
                using var authorsCmd = new NpgsqlCommand(
                    "SELECT id, name || ' ' || lastname FROM authors ORDER BY lastname", connection);
                using var authorsReader = await authorsCmd.ExecuteReaderAsync();
                while (await authorsReader.ReadAsync())
                    _authors.Add(new NameItem
                    { Id = authorsReader.GetInt32(0), Name = authorsReader.GetString(1) });
                await authorsReader.CloseAsync();

                _genres.Clear();
                using var genresCmd = new NpgsqlCommand(
                    "SELECT id, name FROM genres ORDER BY name", connection);
                using var genresReader = await genresCmd.ExecuteReaderAsync();
                while (await genresReader.ReadAsync())
                    _genres.Add(new NameItem
                    { Id = genresReader.GetInt32(0), Name = genresReader.GetString(1) });
                await genresReader.CloseAsync();

                _publishers.Clear();
                using var pubCmd = new NpgsqlCommand(
                    "SELECT id, name FROM publishing_houses ORDER BY name", connection);
                using var pubReader = await pubCmd.ExecuteReaderAsync();
                while (await pubReader.ReadAsync())
                    _publishers.Add(new NameItem
                    { Id = pubReader.GetInt32(0), Name = pubReader.GetString(1) });
                await pubReader.CloseAsync();

                _books.Clear();
                using var booksCmd = new NpgsqlCommand(
                    "SELECT id, title FROM books ORDER BY title", connection);
                using var booksReader = await booksCmd.ExecuteReaderAsync();
                while (await booksReader.ReadAsync())
                    _books.Add(new BookItem
                    { Id = booksReader.GetInt32(0), Title = booksReader.GetString(1) });
                await booksReader.CloseAsync();

                // Загружаем всех пользователей для поиска
                _allUsers.Clear();
                using var usersCmd = new NpgsqlCommand(
                    "SELECT id, login, name, lastname, COALESCE(surname,''), role FROM users ORDER BY lastname, name",
                    connection);
                using var usersReader = await usersCmd.ExecuteReaderAsync();
                while (await usersReader.ReadAsync())
                    _allUsers.Add(new UserItem
                    {
                        Id = usersReader.GetInt32(0),
                        Login = usersReader.GetString(1),
                        Name = usersReader.GetString(2),
                        Lastname = usersReader.GetString(3),
                        Surname = usersReader.GetString(4),
                        Role = usersReader.GetString(5)
                    });
                await usersReader.CloseAsync();
            }
            catch (Exception ex)
            {
                await DisplayAlert("Ошибка", ex.Message, "OK");
            }
        }

        // ═══════════════════════════════════════════════════════════════════
        //             ПОИСК КНИГИ ДЛЯ РЕДАКТИРОВАНИЯ
        // ═══════════════════════════════════════════════════════════════════

        private void OnSearchBookChanged(object sender, TextChangedEventArgs e)
        {
            string q = e.NewTextValue?.Trim().ToLower() ?? "";
            if (string.IsNullOrWhiteSpace(q))
            {
                SearchBookResults.IsVisible = false;
                return;
            }
            var filtered = _books.Where(b => b.Title.ToLower().Contains(q)).ToList();
            SearchBookResults.ItemsSource = filtered;
            SearchBookResults.IsVisible = filtered.Count > 0;
        }

        private async void OnSearchBookResultSelected(object sender, SelectionChangedEventArgs e)
        {
            if (e.CurrentSelection.FirstOrDefault() is not BookItem book) return;
            SearchBookResults.IsVisible = false;
            SearchBookEntry.Text = book.Title;
            _selectedBookId = book.Id;
            SearchBookResults.SelectedItem = null;
            await LoadBookForEditAsync(book.Id);
        }

        private async Task LoadBookForEditAsync(int bookId)
        {
            try
            {
                using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync();

                using var cmd = new NpgsqlCommand(@"
                    SELECT b.title, b.id_author, b.id_genre, b.id_publishing_house,
                           b.year_publ, b.price, b.annotation, b.isbn
                    FROM books b WHERE b.id = @id", connection);
                cmd.Parameters.AddWithValue("id", bookId);

                using var reader = await cmd.ExecuteReaderAsync();
                if (await reader.ReadAsync())
                {
                    EditTitleEntry.Text = reader.GetString(0);
                    EditYearEntry.Text = reader.GetInt32(4).ToString();
                    EditPriceEntry.Text = reader.GetDecimal(5).ToString();
                    EditAnnotationEntry.Text = reader.IsDBNull(6) ? "" : reader.GetString(6);
                    EditIsbnEntry.Text = reader.IsDBNull(7) ? "" : reader.GetString(7);

                    _editAuthorId = reader.IsDBNull(1) ? 0 : reader.GetInt32(1);
                    _editGenreId = reader.IsDBNull(2) ? 0 : reader.GetInt32(2);
                    _editPublisherId = reader.IsDBNull(3) ? 0 : reader.GetInt32(3);

                    EditAuthorEntry.Text = _authors.FirstOrDefault(a => a.Id == _editAuthorId)?.Name ?? "";
                    EditGenreEntry.Text = _genres.FirstOrDefault(g => g.Id == _editGenreId)?.Name ?? "";
                    EditPublisherEntry.Text = _publishers.FirstOrDefault(p => p.Id == _editPublisherId)?.Name ?? "";
                }

                EditPanel.IsVisible = true;
                EditIsbnPanel.IsVisible = true;
                EditAnnotationPanel.IsVisible = true;
                SaveEditButton.IsVisible = true;
            }
            catch (Exception ex)
            {
                await DisplayAlert("Ошибка", ex.Message, "OK");
            }
        }

        // ═══════════════════════════════════════════════════════════════════
        //          ПОИСК ДЛЯ РЕДАКТИРОВАНИЯ: АВТОР, ЖАНР, ИЗДАТЕЛЬСТВО
        // ═══════════════════════════════════════════════════════════════════

        private void OnEditAuthorChanged(object sender, TextChangedEventArgs e)
        {
            string q = e.NewTextValue?.Trim().ToLower() ?? "";
            _editAuthorId = 0;
            if (string.IsNullOrWhiteSpace(q)) { EditAuthorResults.IsVisible = false; return; }
            var f = _authors.Where(a => a.Name.ToLower().Contains(q)).ToList();
            EditAuthorResults.ItemsSource = f;
            EditAuthorResults.IsVisible = f.Count > 0;
        }

        private void OnEditAuthorSelected(object sender, SelectionChangedEventArgs e)
        {
            if (e.CurrentSelection.FirstOrDefault() is not NameItem item) return;
            _editAuthorId = item.Id;
            EditAuthorEntry.Text = item.Name;
            EditAuthorResults.IsVisible = false;
            EditAuthorResults.SelectedItem = null;
        }

        private void OnEditGenreChanged(object sender, TextChangedEventArgs e)
        {
            string q = e.NewTextValue?.Trim().ToLower() ?? "";
            _editGenreId = 0;
            if (string.IsNullOrWhiteSpace(q)) { EditGenreResults.IsVisible = false; return; }
            var f = _genres.Where(g => g.Name.ToLower().Contains(q)).ToList();
            EditGenreResults.ItemsSource = f;
            EditGenreResults.IsVisible = f.Count > 0;
        }

        private void OnEditGenreSelected(object sender, SelectionChangedEventArgs e)
        {
            if (e.CurrentSelection.FirstOrDefault() is not NameItem item) return;
            _editGenreId = item.Id;
            EditGenreEntry.Text = item.Name;
            EditGenreResults.IsVisible = false;
            EditGenreResults.SelectedItem = null;
        }

        private void OnEditPublisherChanged(object sender, TextChangedEventArgs e)
        {
            string q = e.NewTextValue?.Trim().ToLower() ?? "";
            _editPublisherId = 0;
            if (string.IsNullOrWhiteSpace(q)) { EditPublisherResults.IsVisible = false; return; }
            var f = _publishers.Where(p => p.Name.ToLower().Contains(q)).ToList();
            EditPublisherResults.ItemsSource = f;
            EditPublisherResults.IsVisible = f.Count > 0;
        }

        private void OnEditPublisherSelected(object sender, SelectionChangedEventArgs e)
        {
            if (e.CurrentSelection.FirstOrDefault() is not NameItem item) return;
            _editPublisherId = item.Id;
            EditPublisherEntry.Text = item.Name;
            EditPublisherResults.IsVisible = false;
            EditPublisherResults.SelectedItem = null;
        }

        // ═══════════════════════════════════════════════════════════════════
        //          ПОИСК ДЛЯ ДОБАВЛЕНИЯ: АВТОР, ЖАНР, ИЗДАТЕЛЬСТВО
        // ═══════════════════════════════════════════════════════════════════

        private void OnNewAuthorChanged(object sender, TextChangedEventArgs e)
        {
            string q = e.NewTextValue?.Trim().ToLower() ?? "";
            _newAuthorId = 0;
            if (string.IsNullOrWhiteSpace(q)) { NewAuthorResults.IsVisible = false; return; }
            var f = _authors.Where(a => a.Name.ToLower().Contains(q)).ToList();
            NewAuthorResults.ItemsSource = f;
            NewAuthorResults.IsVisible = f.Count > 0;
        }

        private void OnNewAuthorSelected(object sender, SelectionChangedEventArgs e)
        {
            if (e.CurrentSelection.FirstOrDefault() is not NameItem item) return;
            _newAuthorId = item.Id;
            NewAuthorEntry.Text = item.Name;
            NewAuthorResults.IsVisible = false;
            NewAuthorResults.SelectedItem = null;
        }

        private void OnNewGenreChanged(object sender, TextChangedEventArgs e)
        {
            string q = e.NewTextValue?.Trim().ToLower() ?? "";
            _newGenreId = 0;
            if (string.IsNullOrWhiteSpace(q)) { NewGenreResults.IsVisible = false; return; }
            var f = _genres.Where(g => g.Name.ToLower().Contains(q)).ToList();
            NewGenreResults.ItemsSource = f;
            NewGenreResults.IsVisible = f.Count > 0;
        }

        private void OnNewGenreSelected(object sender, SelectionChangedEventArgs e)
        {
            if (e.CurrentSelection.FirstOrDefault() is not NameItem item) return;
            _newGenreId = item.Id;
            NewGenreEntry.Text = item.Name;
            NewGenreResults.IsVisible = false;
            NewGenreResults.SelectedItem = null;
        }

        private void OnNewPublisherChanged(object sender, TextChangedEventArgs e)
        {
            string q = e.NewTextValue?.Trim().ToLower() ?? "";
            _newPublisherId = 0;
            if (string.IsNullOrWhiteSpace(q)) { NewPublisherResults.IsVisible = false; return; }
            var f = _publishers.Where(p => p.Name.ToLower().Contains(q)).ToList();
            NewPublisherResults.ItemsSource = f;
            NewPublisherResults.IsVisible = f.Count > 0;
        }

        private void OnNewPublisherSelected(object sender, SelectionChangedEventArgs e)
        {
            if (e.CurrentSelection.FirstOrDefault() is not NameItem item) return;
            _newPublisherId = item.Id;
            NewPublisherEntry.Text = item.Name;
            NewPublisherResults.IsVisible = false;
            NewPublisherResults.SelectedItem = null;
        }

        // ═══════════════════════════════════════════════════════════════════
        //                   СОХРАНЕНИЕ РЕДАКТИРОВАНИЯ
        // ═══════════════════════════════════════════════════════════════════

        private async void OnSaveEditClicked(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(EditTitleEntry.Text))
            { await DisplayAlert("Ошибка", "Введите название книги", "OK"); return; }
            if (_editAuthorId == 0)
            { await DisplayAlert("Ошибка", "Выберите автора из списка", "OK"); return; }
            if (_editGenreId == 0)
            { await DisplayAlert("Ошибка", "Выберите жанр из списка", "OK"); return; }
            if (_editPublisherId == 0)
            { await DisplayAlert("Ошибка", "Выберите издательство из списка", "OK"); return; }
            if (!int.TryParse(EditYearEntry.Text, out int year) || year < 1000 || year > DateTime.Today.Year)
            { await DisplayAlert("Ошибка", "Введите корректный год издания", "OK"); return; }
            if (!decimal.TryParse(EditPriceEntry.Text, out decimal price) || price <= 0)
            { await DisplayAlert("Ошибка", "Введите корректную цену", "OK"); return; }

            try
            {
                using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync();

                using var cmd = new NpgsqlCommand(@"
                    UPDATE books SET
                        title               = @title,
                        id_author           = @authorId,
                        id_genre            = @genreId,
                        id_publishing_house = @publisherId,
                        year_publ           = @year,
                        price               = @price,
                        annotation          = @annotation,
                        isbn                = @isbn
                    WHERE id = @id", connection);

                cmd.Parameters.AddWithValue("title", EditTitleEntry.Text.Trim());
                cmd.Parameters.AddWithValue("authorId", _editAuthorId);
                cmd.Parameters.AddWithValue("genreId", _editGenreId);
                cmd.Parameters.AddWithValue("publisherId", _editPublisherId);
                cmd.Parameters.AddWithValue("year", year);
                cmd.Parameters.AddWithValue("price", price);
                cmd.Parameters.AddWithValue("annotation",
                    string.IsNullOrWhiteSpace(EditAnnotationEntry.Text)
                    ? DBNull.Value : EditAnnotationEntry.Text.Trim());
                cmd.Parameters.AddWithValue("isbn",
                    string.IsNullOrWhiteSpace(EditIsbnEntry.Text)
                    ? DBNull.Value : EditIsbnEntry.Text.Trim());
                cmd.Parameters.AddWithValue("id", _selectedBookId);

                await cmd.ExecuteNonQueryAsync();
                await DisplayAlert("Успех", $"Книга «{EditTitleEntry.Text}» обновлена!", "OK");

                EditPanel.IsVisible = EditIsbnPanel.IsVisible =
                EditAnnotationPanel.IsVisible = SaveEditButton.IsVisible = false;
                SearchBookEntry.Text = "";
                _selectedBookId = _editAuthorId = _editGenreId = _editPublisherId = 0;

                await LoadDataAsync();
                await LoadLogsAsync();
            }
            catch (Exception ex)
            {
                await DisplayAlert("Ошибка", ex.Message, "OK");
            }
        }

        // ═══════════════════════════════════════════════════════════════════
        //                       УДАЛЕНИЕ КНИГИ
        // ═══════════════════════════════════════════════════════════════════

        private async void OnDeleteBookClicked(object sender, EventArgs e)
        {
            if (_selectedBookId == 0)
            { await DisplayAlert("Ошибка", "Найдите и выберите книгу для удаления", "OK"); return; }

            string bookTitle = _books.FirstOrDefault(b => b.Id == _selectedBookId)?.Title ?? "";
            bool confirm = await DisplayAlert("Удаление",
                $"Удалить книгу «{bookTitle}»? Это действие нельзя отменить.", "Да", "Нет");
            if (!confirm) return;

            try
            {
                using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync();

                using var cartCmd = new NpgsqlCommand(
                    "DELETE FROM cart WHERE id_book = @id", connection);
                cartCmd.Parameters.AddWithValue("id", _selectedBookId);
                await cartCmd.ExecuteNonQueryAsync();

                using var favCmd = new NpgsqlCommand(
                    "DELETE FROM favourites WHERE id_book = @id", connection);
                favCmd.Parameters.AddWithValue("id", _selectedBookId);
                await favCmd.ExecuteNonQueryAsync();

                using var cmd = new NpgsqlCommand(
                    "DELETE FROM books WHERE id = @id", connection);
                cmd.Parameters.AddWithValue("id", _selectedBookId);
                await cmd.ExecuteNonQueryAsync();

                await DisplayAlert("Успех", $"Книга «{bookTitle}» удалена!", "OK");

                EditPanel.IsVisible = EditIsbnPanel.IsVisible =
                EditAnnotationPanel.IsVisible = SaveEditButton.IsVisible = false;
                SearchBookEntry.Text = "";
                _selectedBookId = 0;

                await LoadDataAsync();
                await LoadLogsAsync();
            }
            catch (Exception ex)
            {
                await DisplayAlert("Ошибка", ex.Message, "OK");
            }
        }

        // ═══════════════════════════════════════════════════════════════════
        //                       ДОБАВЛЕНИЕ КНИГИ
        // ═══════════════════════════════════════════════════════════════════

        private async void OnAddBookClicked(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(NewTitleEntry.Text))
            { await DisplayAlert("Ошибка", "Введите название книги", "OK"); return; }
            if (_newAuthorId == 0)
            { await DisplayAlert("Ошибка", "Выберите автора из списка", "OK"); return; }
            if (_newGenreId == 0)
            { await DisplayAlert("Ошибка", "Выберите жанр из списка", "OK"); return; }
            if (_newPublisherId == 0)
            { await DisplayAlert("Ошибка", "Выберите издательство из списка", "OK"); return; }
            if (!int.TryParse(NewYearEntry.Text, out int year) || year < 1000 || year > DateTime.Today.Year)
            { await DisplayAlert("Ошибка", "Введите корректный год издания", "OK"); return; }
            if (!decimal.TryParse(NewPriceEntry.Text, out decimal price) || price <= 0)
            { await DisplayAlert("Ошибка", "Введите корректную цену", "OK"); return; }

            try
            {
                using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync();

                using var checkCmd = new NpgsqlCommand(
                    "SELECT COUNT(*) FROM books WHERE LOWER(title) = LOWER(@title) AND id_author = @authorId",
                    connection);
                checkCmd.Parameters.AddWithValue("title", NewTitleEntry.Text.Trim());
                checkCmd.Parameters.AddWithValue("authorId", _newAuthorId);
                var exists = (long?)await checkCmd.ExecuteScalarAsync();

                if (exists > 0)
                {
                    await DisplayAlert("Ошибка",
                        $"Книга «{NewTitleEntry.Text.Trim()}» этого автора уже существует!", "OK");
                    return;
                }

                using var cmd = new NpgsqlCommand(@"
                    INSERT INTO books(title, id_author, id_genre, id_publishing_house,
                                     year_publ, price, annotation, isbn)
                    VALUES(@title, @authorId, @genreId, @publisherId,
                           @year, @price, @annotation, @isbn)", connection);

                cmd.Parameters.AddWithValue("title", NewTitleEntry.Text.Trim());
                cmd.Parameters.AddWithValue("authorId", _newAuthorId);
                cmd.Parameters.AddWithValue("genreId", _newGenreId);
                cmd.Parameters.AddWithValue("publisherId", _newPublisherId);
                cmd.Parameters.AddWithValue("year", year);
                cmd.Parameters.AddWithValue("price", price);
                cmd.Parameters.AddWithValue("annotation",
                    string.IsNullOrWhiteSpace(NewAnnotationEntry.Text)
                    ? DBNull.Value : NewAnnotationEntry.Text.Trim());
                cmd.Parameters.AddWithValue("isbn",
                    string.IsNullOrWhiteSpace(NewIsbnEntry.Text)
                    ? DBNull.Value : NewIsbnEntry.Text.Trim());

                await cmd.ExecuteNonQueryAsync();
                await DisplayAlert("Успех", $"Книга «{NewTitleEntry.Text}» успешно добавлена!", "OK");

                NewTitleEntry.Text = NewYearEntry.Text = NewPriceEntry.Text =
                NewAnnotationEntry.Text = NewIsbnEntry.Text =
                NewAuthorEntry.Text = NewGenreEntry.Text = NewPublisherEntry.Text = string.Empty;
                _newAuthorId = _newGenreId = _newPublisherId = 0;

                await LoadDataAsync();
                await LoadLogsAsync();
            }
            catch (Exception ex)
            {
                await DisplayAlert("Ошибка", ex.Message, "OK");
            }
        }

        // ═══════════════════════════════════════════════════════════════════
        //                      ИМПОРТ CSV
        // ═══════════════════════════════════════════════════════════════════

        private async void OnImportCsvClicked(object sender, EventArgs e)
        {
            try
            {
                var result = await FilePicker.Default.PickAsync(new PickOptions
                {
                    PickerTitle = "Выберите CSV файл",
                    FileTypes = new FilePickerFileType(
                        new Dictionary<DevicePlatform, IEnumerable<string>>
                        {
                            { DevicePlatform.WinUI, new[] { ".csv" } },
                            { DevicePlatform.macOS, new[] { "csv" } }
                        })
                });

                if (result == null) return;

                var lines = await File.ReadAllLinesAsync(result.FullPath);
                if (lines.Length < 2)
                {
                    await DisplayAlert("Ошибка", "Файл пустой или содержит только заголовок", "OK");
                    return;
                }

                using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync();

                int added = 0, skipped = 0;
                var errors = new List<string>();

                for (int i = 1; i < lines.Length; i++)
                {
                    if (string.IsNullOrWhiteSpace(lines[i])) continue;
                    var cols = lines[i].Split(';');
                    if (cols.Length < 7)
                    { errors.Add($"Строка {i + 1}: недостаточно столбцов"); continue; }

                    string title = cols[0].Trim(), authorName = cols[1].Trim(),
                           genreName = cols[2].Trim(), pubName = cols[3].Trim(),
                           yearStr = cols[4].Trim(), priceStr = cols[5].Trim(),
                           annotation = cols[6].Trim(),
                           isbn = cols.Length > 7 ? cols[7].Trim() : "";

                    if (string.IsNullOrWhiteSpace(title))
                    { errors.Add($"Строка {i + 1}: пустое название"); continue; }
                    if (!int.TryParse(yearStr, out int year))
                    { errors.Add($"Строка {i + 1}: некорректный год"); continue; }
                    if (!decimal.TryParse(priceStr,
                        System.Globalization.NumberStyles.Any,
                        System.Globalization.CultureInfo.InvariantCulture, out decimal price))
                    { errors.Add($"Строка {i + 1}: некорректная цена"); continue; }

                    var nameParts = authorName.Split(' ');
                    string firstName = nameParts.Length > 0 ? nameParts[0] : "";
                    string lastName = nameParts.Length > 1 ? nameParts[1] : "";

                    using var authorCmd = new NpgsqlCommand(
                        "SELECT id FROM authors WHERE LOWER(name)=LOWER(@n) AND LOWER(lastname)=LOWER(@l)",
                        connection);
                    authorCmd.Parameters.AddWithValue("n", firstName);
                    authorCmd.Parameters.AddWithValue("l", lastName);
                    var authorId = await authorCmd.ExecuteScalarAsync() as int?;
                    if (authorId == null)
                    {
                        using var ins = new NpgsqlCommand(
                            "INSERT INTO authors(name,lastname) VALUES(@n,@l) RETURNING id", connection);
                        ins.Parameters.AddWithValue("n", firstName);
                        ins.Parameters.AddWithValue("l", lastName);
                        authorId = (int?)await ins.ExecuteScalarAsync();
                    }

                    using var genreCmd = new NpgsqlCommand(
                        "SELECT id FROM genres WHERE LOWER(name)=LOWER(@n)", connection);
                    genreCmd.Parameters.AddWithValue("n", genreName);
                    var genreId = await genreCmd.ExecuteScalarAsync() as int?;
                    if (genreId == null)
                    {
                        using var ins = new NpgsqlCommand(
                            "INSERT INTO genres(name) VALUES(@n) RETURNING id", connection);
                        ins.Parameters.AddWithValue("n", genreName);
                        genreId = (int?)await ins.ExecuteScalarAsync();
                    }

                    using var pubCmd2 = new NpgsqlCommand(
                        "SELECT id FROM publishing_houses WHERE LOWER(name)=LOWER(@n)", connection);
                    pubCmd2.Parameters.AddWithValue("n", pubName);
                    var pubId = await pubCmd2.ExecuteScalarAsync() as int?;
                    if (pubId == null)
                    {
                        using var ins = new NpgsqlCommand(
                            "INSERT INTO publishing_houses(name) VALUES(@n) RETURNING id", connection);
                        ins.Parameters.AddWithValue("n", pubName);
                        pubId = (int?)await ins.ExecuteScalarAsync();
                    }

                    using var checkCmd2 = new NpgsqlCommand(
                        "SELECT COUNT(*) FROM books WHERE LOWER(title)=LOWER(@t) AND id_author=@a",
                        connection);
                    checkCmd2.Parameters.AddWithValue("t", title);
                    checkCmd2.Parameters.AddWithValue("a", authorId);
                    if ((long?)await checkCmd2.ExecuteScalarAsync() > 0) { skipped++; continue; }

                    using var insertCmd = new NpgsqlCommand(@"
                        INSERT INTO books(title,id_author,id_genre,id_publishing_house,
                                         year_publ,price,annotation,isbn)
                        VALUES(@title,@a,@g,@p,@year,@price,@ann,@isbn)", connection);
                    insertCmd.Parameters.AddWithValue("title", title);
                    insertCmd.Parameters.AddWithValue("a", authorId);
                    insertCmd.Parameters.AddWithValue("g", genreId);
                    insertCmd.Parameters.AddWithValue("p", pubId);
                    insertCmd.Parameters.AddWithValue("year", year);
                    insertCmd.Parameters.AddWithValue("price", price);
                    insertCmd.Parameters.AddWithValue("ann",
                        string.IsNullOrWhiteSpace(annotation) ? DBNull.Value : annotation);
                    insertCmd.Parameters.AddWithValue("isbn",
                        string.IsNullOrWhiteSpace(isbn) ? DBNull.Value : isbn);
                    await insertCmd.ExecuteNonQueryAsync();
                    added++;
                }

                ImportResultLabel.Text =
                    $"✅ Добавлено: {added}  |  ⏭ Пропущено: {skipped}" +
                    (errors.Count > 0 ? $"  |  ❌ Ошибок: {errors.Count}" : "");
                ImportResultLabel.IsVisible = true;

                if (errors.Count > 0)
                    await DisplayAlert("Ошибки импорта", string.Join("\n", errors), "OK");

                await LoadDataAsync();
                await LoadLogsAsync();
            }
            catch (Exception ex)
            {
                await DisplayAlert("Ошибка", ex.Message, "OK");
            }
        }

        // ═══════════════════════════════════════════════════════════════════
        //                  УПРАВЛЕНИЕ ПОЛЬЗОВАТЕЛЯМИ
        // ═══════════════════════════════════════════════════════════════════

        private void OnSearchUserChanged(object sender, TextChangedEventArgs e)
        {
            string q = e.NewTextValue?.Trim().ToLower() ?? "";
            SelectedUserPanel.IsVisible = false;
            _selectedUser = null;

            if (string.IsNullOrWhiteSpace(q))
            {
                SearchUserResults.IsVisible = false;
                return;
            }

            var filtered = _allUsers.Where(u =>
                u.Login.ToLower().Contains(q) ||
                u.Name.ToLower().Contains(q) ||
                u.Lastname.ToLower().Contains(q))
                .ToList();

            SearchUserResults.ItemsSource = filtered;
            SearchUserResults.IsVisible = filtered.Count > 0;
        }

        private void OnSearchUserResultSelected(object sender, SelectionChangedEventArgs e)
        {
            if (e.CurrentSelection.FirstOrDefault() is not UserItem user) return;
            _selectedUser = user;
            SearchUserResults.IsVisible = false;
            SearchUserEntry.Text = $"{user.Lastname} {user.Name} ({user.Login})";
            SearchUserResults.SelectedItem = null;

            SelectedUserNameLabel.Text =
                $"{user.Lastname} {user.Name} {user.Surname}".Trim() +
                $"  |  Роль: {user.Role}";
            SelectedUserLoginLabel.Text = $"Логин: {user.Login}";
            SelectedUserPanel.IsVisible = true;
        }

        private async void OnDeleteUserClicked(object sender, EventArgs e)
        {
            if (_selectedUser == null)
            {
                await DisplayAlert("Ошибка", "Выберите пользователя", "OK");
                return;
            }

            // Запрещаем удалять самого себя
            if (_selectedUser.Id == _adminId)
            {
                await DisplayAlert("Ошибка", "Нельзя удалить собственную учётную запись", "OK");
                return;
            }

            // Запрещаем удалять других администраторов
            if (_selectedUser.Role == "admin")
            {
                await DisplayAlert("Ошибка", "Нельзя удалить учётную запись администратора", "OK");
                return;
            }

            bool confirm = await DisplayAlert("Удаление",
                $"Удалить пользователя «{_selectedUser.Login}»?\n" +
                "Все его заказы, корзина и избранное будут также удалены. Действие необратимо.",
                "Да, удалить", "Отмена");
            if (!confirm) return;

            try
            {
                using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync();

                int uid = _selectedUser.Id;

                // Удаляем зависимые данные
                using var cartCmd = new NpgsqlCommand(
                    "DELETE FROM cart WHERE id_user = @id", connection);
                cartCmd.Parameters.AddWithValue("id", uid);
                await cartCmd.ExecuteNonQueryAsync();

                using var favCmd = new NpgsqlCommand(
                    "DELETE FROM favourites WHERE id_user = @id", connection);
                favCmd.Parameters.AddWithValue("id", uid);
                await favCmd.ExecuteNonQueryAsync();

                // Состав заказов → заказы
                using var ocCmd = new NpgsqlCommand(@"
                    DELETE FROM order_composition
                    WHERE order_id IN (SELECT id FROM orders WHERE id_user = @id)", connection);
                ocCmd.Parameters.AddWithValue("id", uid);
                await ocCmd.ExecuteNonQueryAsync();

                using var ordCmd = new NpgsqlCommand(
                    "DELETE FROM orders WHERE id_user = @id", connection);
                ordCmd.Parameters.AddWithValue("id", uid);
                await ordCmd.ExecuteNonQueryAsync();

                // Наконец — сам пользователь
                using var userCmd = new NpgsqlCommand(
                    "DELETE FROM users WHERE id = @id", connection);
                userCmd.Parameters.AddWithValue("id", uid);
                await userCmd.ExecuteNonQueryAsync();

                await DisplayAlert("Готово",
                    $"Пользователь «{_selectedUser.Login}» удалён.", "OK");

                _selectedUser = null;
                SearchUserEntry.Text = "";
                SelectedUserPanel.IsVisible = false;

                await LoadDataAsync();
                await LoadLogsAsync();
            }
            catch (Exception ex)
            {
                await DisplayAlert("Ошибка", ex.Message, "OK");
            }
        }

        // ═══════════════════════════════════════════════════════════════════
        //                           ЛОГИ
        // ═══════════════════════════════════════════════════════════════════

        private async Task LoadLogsAsync()
        {
            try
            {
                LogItems.Clear();

                using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync();

                // Считаем общее количество с фильтрами
                var countSql = new StringBuilder(
                    "SELECT COUNT(*) FROM logs WHERE 1=1");
                if (!string.IsNullOrWhiteSpace(_logsTableFilter))
                    countSql.Append(" AND LOWER(name_table) LIKE LOWER(@tableFilter)");
                if (!string.IsNullOrWhiteSpace(_logsUserFilter))
                    countSql.Append(" AND LOWER(user_login) LIKE LOWER(@userFilter)");

                using var countCmd = new NpgsqlCommand(countSql.ToString(), connection);
                if (!string.IsNullOrWhiteSpace(_logsTableFilter))
                    countCmd.Parameters.AddWithValue("tableFilter", $"%{_logsTableFilter}%");
                if (!string.IsNullOrWhiteSpace(_logsUserFilter))
                    countCmd.Parameters.AddWithValue("userFilter", $"%{_logsUserFilter}%");

                _logsTotalCount = Convert.ToInt32(await countCmd.ExecuteScalarAsync());

                // Получаем страницу
                var dataSql = new StringBuilder(@"
                    SELECT id, operation, date_operation, name_table, user_login
                    FROM logs
                    WHERE 1=1");
                if (!string.IsNullOrWhiteSpace(_logsTableFilter))
                    dataSql.Append(" AND LOWER(name_table) LIKE LOWER(@tableFilter)");
                if (!string.IsNullOrWhiteSpace(_logsUserFilter))
                    dataSql.Append(" AND LOWER(user_login) LIKE LOWER(@userFilter)");
                dataSql.Append(" ORDER BY date_operation DESC");
                dataSql.Append($" LIMIT {LogsPageSize} OFFSET {(_logsPage - 1) * LogsPageSize}");

                using var dataCmd = new NpgsqlCommand(dataSql.ToString(), connection);
                if (!string.IsNullOrWhiteSpace(_logsTableFilter))
                    dataCmd.Parameters.AddWithValue("tableFilter", $"%{_logsTableFilter}%");
                if (!string.IsNullOrWhiteSpace(_logsUserFilter))
                    dataCmd.Parameters.AddWithValue("userFilter", $"%{_logsUserFilter}%");

                using var reader = await dataCmd.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    LogItems.Add(new LogItem
                    {
                        Id = reader.GetInt32(0),
                        Operation = reader.GetString(1),
                        DateOperation = reader.GetDateTime(2).ToString("dd.MM.yyyy HH:mm:ss"),
                        NameTable = reader.GetString(3),
                        UserLogin = reader.GetString(4)
                    });
                }

                int totalPages = Math.Max(1,
                    (int)Math.Ceiling(_logsTotalCount / (double)LogsPageSize));
                LogsPageLabel.Text = $"Страница {_logsPage} из {totalPages}";
                EmptyLogsLabel.IsVisible = LogItems.Count == 0;
            }
            catch (Exception ex)
            {
                await DisplayAlert("Ошибка при загрузке логов", ex.Message, "OK");
            }
        }

        private async void OnApplyLogFilterClicked(object sender, EventArgs e)
        {
            _logsTableFilter = LogTableFilterEntry.Text?.Trim() ?? "";
            _logsUserFilter = LogUserFilterEntry.Text?.Trim() ?? "";
            _logsPage = 1;
            await LoadLogsAsync();
        }

        private async void OnResetLogFilterClicked(object sender, EventArgs e)
        {
            LogTableFilterEntry.Text = "";
            LogUserFilterEntry.Text = "";
            _logsTableFilter = "";
            _logsUserFilter = "";
            _logsPage = 1;
            await LoadLogsAsync();
        }

        private async void OnLogsPrevPageClicked(object sender, EventArgs e)
        {
            if (_logsPage <= 1) return;
            _logsPage--;
            await LoadLogsAsync();
        }

        private async void OnLogsNextPageClicked(object sender, EventArgs e)
        {
            int totalPages = (int)Math.Ceiling(_logsTotalCount / (double)LogsPageSize);
            if (_logsPage >= totalPages) return;
            _logsPage++;
            await LoadLogsAsync();
        }

        // ═══════════════════════════════════════════════════════════════════
        //                        НАВИГАЦИЯ
        // ═══════════════════════════════════════════════════════════════════

        private async void OnStoreTapped(object sender, EventArgs e)
            => await Navigation.PushAsync(new MainPage(_adminId));

        private async void OnProfileTapped(object sender, EventArgs e)
            => await Navigation.PushAsync(new ProfilePage(_adminId));
    }
}