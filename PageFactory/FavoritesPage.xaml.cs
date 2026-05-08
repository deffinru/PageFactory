using Npgsql;
using System.Collections.ObjectModel;

namespace PageFactory
{
    public partial class FavoritesPage : ContentPage
    {
        string connectionString = "Host=80.250.189.52;Username=kopaeva_es;Password=Y#5s6oi#xN%;Database=dbcourse";
        private int _currentUserId;
        public ObservableCollection<Book> Favorites { get; set; } = new();

        public FavoritesPage(int userId)
        {
            InitializeComponent();
            _currentUserId = userId;
            FavoritesCollection.ItemsSource = Favorites;
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();
            await LoadFavoritesAsync();
        }

        private async Task LoadFavoritesAsync()
        {
            try
            {
                Favorites.Clear();

                using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync();

                using var cmd = new NpgsqlCommand(@"
                    SELECT 
                        b.id, b.title, b.price, b.year_publ,
                        b.annotation,
                        a.name || ' ' || a.lastname AS author_name
                    FROM favourites f
                    JOIN books b ON f.id_book = b.id
                    LEFT JOIN authors a ON b.id_author = a.id
                    WHERE f.id_user = @userId
                    ORDER BY b.title", connection);

                cmd.Parameters.AddWithValue("userId", _currentUserId);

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

                var booksWithCovers = await Task.WhenAll(coverTasks);
                foreach (var book in booksWithCovers)
                    Favorites.Add(book);

                EmptyLabel.IsVisible = Favorites.Count == 0;
            }
            catch (Exception ex)
            {
                await DisplayAlert("Ошибка", ex.Message, "OK");
            }
        }

        private async void OnRemoveFavoriteTapped(object sender, TappedEventArgs e)
        {
            var book = e.Parameter as Book;
            if (book == null) return;

            bool confirm = await DisplayAlert("Избранное",
                $"Убрать «{book.Title}» из избранного?", "Да", "Нет");
            if (!confirm) return;

            try
            {
                using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync();

                using var cmd = new NpgsqlCommand(
                    "DELETE FROM favourites WHERE id_user = @userId AND id_book = @bookId",
                    connection);
                cmd.Parameters.AddWithValue("userId", _currentUserId);
                cmd.Parameters.AddWithValue("bookId", book.Id);
                await cmd.ExecuteNonQueryAsync();

                Favorites.Remove(book);
                EmptyLabel.IsVisible = Favorites.Count == 0;
            }
            catch (Exception ex)
            {
                await DisplayAlert("Ошибка", ex.Message, "OK");
            }
        }

        private async void OnBookTapped(object sender, TappedEventArgs e)
        {
            var book = e.Parameter as Book;
            if (book == null) return;
            await Navigation.PushAsync(new BookPage(book, _currentUserId));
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

        private async void OnCatalogTapped(object sender, EventArgs e)
        {
            await Navigation.PushAsync(new MainPage(_currentUserId));
        }

        private async void OnProfileTapped(object sender, EventArgs e)
        {
            await Navigation.PushAsync(new ProfilePage(_currentUserId));
        }

        private async void OnCartTapped(object sender, EventArgs e)
        {
            await Navigation.PushAsync(new CartPage(_currentUserId));
        }

        private async void OnAdminTapped(object sender, EventArgs e)
        {
            await Navigation.PushAsync(new AdminPage(_currentUserId));
        }
    }
}