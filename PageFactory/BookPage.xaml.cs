using Npgsql;

namespace PageFactory
{
    public partial class BookPage : ContentPage
    {
        string connectionString = "Host=80.250.189.52;Username=kopaeva_es;Password=Y#5s6oi#xN%;Database=dbcourse";
        private Book _book;
        private int _currentUserId;

        public BookPage(Book book, int userId = 0)
        {
            InitializeComponent();
            _book = book;
            _currentUserId = userId;
            LoadBookDetails();
        }

        private async void LoadBookDetails()
        {
            TitleLabel.Text = _book.Title;
            AuthorLabel.Text = _book.AuthorName;
            AnnotationLabel.Text = _book.Annotation;
            PriceLabel.Text = $"{_book.Price:F2} ₽";
            YearSpan.Text = _book.YearPubl.ToString();
            CoverImage.Source = _book.CoverUrl;

            try
            {
                using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync();

                using var cmd = new NpgsqlCommand(@"
                    SELECT 
                        g.name AS genre,
                        p.name AS publisher
                    FROM books b
                    LEFT JOIN genres g ON b.id_genre = g.id
                    LEFT JOIN publishing_houses p ON b.id_publishing_house = p.id
                    WHERE b.id = @id", connection);

                cmd.Parameters.AddWithValue("id", _book.Id);

                using var reader = await cmd.ExecuteReaderAsync();
                if (await reader.ReadAsync())
                {
                    GenreSpan.Text = reader.IsDBNull(0) ? "—" : reader.GetString(0);
                    PublisherSpan.Text = reader.IsDBNull(1) ? "—" : reader.GetString(1);
                }

                IsbnSpan.Text = _book.Id.ToString();
            }
            catch (Exception ex)
            {
                await DisplayAlert("Ошибка", ex.Message, "OK");
            }
        }

        private async void OnAddToCartClicked(object sender, EventArgs e)
        {
            try
            {
                using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync();

                using var cmd = new NpgsqlCommand(
                    "INSERT INTO cart(id_user, id_book) VALUES(@userId, @bookId) ON CONFLICT DO NOTHING",
                    connection);
                cmd.Parameters.AddWithValue("userId", _currentUserId);
                cmd.Parameters.AddWithValue("bookId", _book.Id);
                await cmd.ExecuteNonQueryAsync();

                await DisplayAlert("Корзина", $"«{_book.Title}» добавлена в корзину!", "OK");
            }
            catch (Exception ex)
            {
                await DisplayAlert("Ошибка", ex.Message, "OK");
            }
        }

        private async void OnFavoriteTapped(object sender, EventArgs e)
        {
            try
            {
                using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync();

                using var checkCmd = new NpgsqlCommand(
                    "SELECT COUNT(*) FROM favourites WHERE id_user = @userId AND id_book = @bookId",
                    connection);
                checkCmd.Parameters.AddWithValue("userId", _currentUserId);
                checkCmd.Parameters.AddWithValue("bookId", _book.Id);
                var count = (long?)await checkCmd.ExecuteScalarAsync();

                if (count > 0)
                {
                    await DisplayAlert("Избранное", $"«{_book.Title}» уже в избранном!", "OK");
                    return;
                }

                using var cmd = new NpgsqlCommand(
                    "INSERT INTO favourites(id_user, id_book) VALUES(@userId, @bookId)",
                    connection);
                cmd.Parameters.AddWithValue("userId", _currentUserId);
                cmd.Parameters.AddWithValue("bookId", _book.Id);
                await cmd.ExecuteNonQueryAsync();

                await DisplayAlert("Избранное", $"«{_book.Title}» добавлена в избранное!", "OK");
            }
            catch (Exception ex)
            {
                await DisplayAlert("Ошибка", ex.Message, "OK");
            }
        }

        private async void OnFavoritesPageTapped(object sender, EventArgs e)
        {
            await Navigation.PushAsync(new FavoritesPage(_currentUserId));
        }

        private async void OnCartTapped(object sender, EventArgs e)
        {
            await Navigation.PushAsync(new CartPage(_currentUserId));
        }

        private async void OnCatalogTapped(object sender, EventArgs e)
        {
            await Navigation.PushAsync(new MainPage(_currentUserId));
        }

        private async void OnProfileTapped(object sender, EventArgs e)
        {
            await Navigation.PushAsync(new ProfilePage(_currentUserId));
        }
        private async void OnAdminTapped(object sender, EventArgs e)
        {
            await Navigation.PushAsync(new AdminPage(_currentUserId));
        }

    }
}