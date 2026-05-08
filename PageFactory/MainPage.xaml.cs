using Npgsql;
using System.Collections.ObjectModel;

namespace PageFactory
{
    public partial class MainPage : ContentPage
    {
        string connectionString = "Host=80.250.189.52;Username=kopaeva_es;Password=Y#5s6oi#xN%;Database=dbcourse";

        private List<Book> _allBooks = new();
        private int _currentUserId;

        public MainPage(int userId = 0)
        {
            InitializeComponent();
            _currentUserId = userId;
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();
            await LoadBooksAsync();
        }

        private async Task LoadBooksAsync()
        {
            try
            {
                _allBooks.Clear();

                using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync();

                using var cmd = new NpgsqlCommand(@"
                        SELECT 
                            b.id, b.title, b.price, b.year_publ,
                            b.annotation,
                            a.name || ' ' || a.lastname AS author_name
                        FROM books b
                        LEFT JOIN authors a ON b.id_author = a.id
                        ORDER BY b.id", connection);

                using var reader = await cmd.ExecuteReaderAsync();
                var books = new List<Book>();

                while (await reader.ReadAsync())
                {
                    books.Add(new Book
                    {
                        Id = reader.GetInt32(0),
                        Title = reader.GetString(1),
                        Price = reader.GetDecimal(2),
                        YearPubl = reader.GetInt32(3),
                        Annotation = reader.IsDBNull(4) ? "" : reader.GetString(4),
                        AuthorName = reader.IsDBNull(5) ? "Автор неизвестен" : reader.GetString(5)
                    });
                }

                var coverTasks = books.Select(async book =>
                {
                    book.CoverUrl = await BookCoverService.GetCoverUrlAsync(book.Title, book.AuthorName);
                    return book;
                });

                _allBooks = (await Task.WhenAll(coverTasks)).ToList();
                BooksCollection.ItemsSource = _allBooks;
            }
            catch (Exception ex)
            {
                await DisplayAlert("Ошибка", ex.Message, "OK");
            }
        }

        private void OnSearchTextChanged(object sender, TextChangedEventArgs e)
        {
            var entry = sender as Entry;
            if (entry == null) return;

            // Ограничение в 50 символов
            if (e.NewTextValue?.Length > 50)
            {
                // Обрезаем текст до 50 символов
                entry.Text = e.NewTextValue.Substring(0, 50);
                return;
            }

            var query = e.NewTextValue?.ToLower() ?? "";

            if (string.IsNullOrWhiteSpace(query))
            {
                BooksCollection.ItemsSource = _allBooks;
            }
            else
            {
                var filtered = _allBooks
                    .Where(b => b.Title.ToLower().Contains(query) ||
                                b.AuthorName.ToLower().Contains(query))
                    .ToList();
                BooksCollection.ItemsSource = filtered;
            }
        }

        private async void OnAddToCartClicked(object sender, EventArgs e)
        {
            var button = sender as Button;
            var book = button?.CommandParameter as Book;
            if (book == null) return;

            try
            {
                using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync();

                using var cmd = new NpgsqlCommand(
                    "INSERT INTO cart(id_user, id_book) VALUES(@userId, @bookId) ON CONFLICT DO NOTHING",
                    connection);
                cmd.Parameters.AddWithValue("userId", _currentUserId);
                cmd.Parameters.AddWithValue("bookId", book.Id);
                await cmd.ExecuteNonQueryAsync();

                await DisplayAlert("Корзина", $"«{book.Title}» добавлена в корзину!", "OK");
            }
            catch (Exception ex)
            {
                await DisplayAlert("Ошибка", ex.Message, "OK");
            }
        }

        private void OnCatalogTapped(object sender, EventArgs e) { }

        private async void OnCartTapped(object sender, EventArgs e)
        {
            await Navigation.PushAsync(new CartPage(_currentUserId));
        }

        private async void OnFavoriteTapped(object sender, EventArgs e)
        {
            await Navigation.PushAsync(new FavoritesPage(_currentUserId));
        }

        private async void OnProfileTapped(object sender, EventArgs e)
        {
            await Navigation.PushAsync(new ProfilePage(_currentUserId));
        }

        private async void OnBookTapped(object sender, TappedEventArgs e)
        {
            var book = e.Parameter as Book;
            if (book == null) return;
            await Navigation.PushAsync(new BookPage(book, _currentUserId));
        }

        private async void OnAddToFavoriteTapped(object sender, TappedEventArgs e)
        {
            var book = e.Parameter as Book;
            if (book == null) return;

            try
            {
                using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync();

                // Проверяем — уже в избранном?
                using var checkCmd = new NpgsqlCommand(
                    "SELECT COUNT(*) FROM favourites WHERE id_user = @userId AND id_book = @bookId",
                    connection);
                checkCmd.Parameters.AddWithValue("userId", _currentUserId);
                checkCmd.Parameters.AddWithValue("bookId", book.Id);
                var count = (long?)await checkCmd.ExecuteScalarAsync();

                if (count > 0)
                {
                    await DisplayAlert("Избранное", $"«{book.Title}» уже в избранном!", "OK");
                    return;
                }

                using var cmd = new NpgsqlCommand(
                    "INSERT INTO favourites(id_user, id_book) VALUES(@userId, @bookId)",
                    connection);
                cmd.Parameters.AddWithValue("userId", _currentUserId);
                cmd.Parameters.AddWithValue("bookId", book.Id);
                await cmd.ExecuteNonQueryAsync();

                await DisplayAlert("Избранное", $"«{book.Title}» добавлена в избранное!", "OK");
            }
            catch (Exception ex)
            {
                await DisplayAlert("Ошибка", ex.Message, "OK");
            }
        }

        private async void OnAdminTapped(object sender, EventArgs e)
        {
            await Navigation.PushAsync(new AdminPage(_currentUserId));
        }
    }
}