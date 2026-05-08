using Npgsql;
using System.Collections.ObjectModel;

namespace PageFactory
{
    public partial class CartPage : ContentPage
    {
        string connectionString = "Host=80.250.189.52;Username=kopaeva_es;Password=Y#5s6oi#xN%;Database=dbcourse";
        private int _currentUserId;
        public ObservableCollection<Book> CartItems { get; set; } = new();

        public CartPage(int userId)
        {
            InitializeComponent();
            _currentUserId = userId;
            CartCollection.ItemsSource = CartItems;
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();
            await LoadCartAsync();
        }

        private async Task LoadCartAsync()
        {
            try
            {
                CartItems.Clear();

                using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync();

                using var cmd = new NpgsqlCommand(@"
                    SELECT 
                        b.id, b.title, b.price, b.year_publ,
                        b.annotation,
                        a.name || ' ' || a.lastname AS author_name
                    FROM cart c
                    JOIN books b ON c.id_book = b.id
                    LEFT JOIN authors a ON b.id_author = a.id
                    WHERE c.id_user = @userId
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

                // Загружаем обложки
                var coverTasks = books.Select(async book =>
                {
                    book.CoverUrl = await BookCoverService.GetCoverUrlAsync(book.Title, book.AuthorName);
                    return book;
                });

                var booksWithCovers = await Task.WhenAll(coverTasks);
                foreach (var book in booksWithCovers)
                    CartItems.Add(book);

                UpdateTotal();
            }
            catch (Exception ex)
            {
                await DisplayAlert("Ошибка", ex.Message, "OK");
            }
        }

        private void UpdateTotal()
        {
            bool hasItems = CartItems.Count > 0;
            EmptyLabel.IsVisible = !hasItems;
            CheckoutPanel.IsVisible = hasItems;

            decimal total = CartItems.Sum(b => b.Price);
            TotalLabel.Text = $"{total:F2} ₽";
        }

        private async void OnRemoveFromCartTapped(object sender, TappedEventArgs e)
        {
            var book = e.Parameter as Book;
            if (book == null) return;

            bool confirm = await DisplayAlert("Корзина",
                $"Убрать «{book.Title}» из корзины?", "Да", "Нет");
            if (!confirm) return;

            try
            {
                using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync();

                using var cmd = new NpgsqlCommand(
                    "DELETE FROM cart WHERE id_user = @userId AND id_book = @bookId",
                    connection);
                cmd.Parameters.AddWithValue("userId", _currentUserId);
                cmd.Parameters.AddWithValue("bookId", book.Id);
                await cmd.ExecuteNonQueryAsync();

                CartItems.Remove(book);
                UpdateTotal();
            }
            catch (Exception ex)
            {
                await DisplayAlert("Ошибка", ex.Message, "OK");
            }
        }

        private async void OnAddToFavoriteTapped(object sender, TappedEventArgs e)
        {
            var book = e.Parameter as Book;
            if (book == null) return;

            try
            {
                using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync();

                using var cmd = new NpgsqlCommand(
                    "INSERT INTO favourites(id_user, id_book) VALUES(@userId, @bookId) ON CONFLICT DO NOTHING",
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

        private async void OnCheckoutClicked(object sender, EventArgs e)
        {
            bool confirm = await DisplayAlert("Оформление заказа",
                $"Подтвердить заказ на сумму {TotalLabel.Text}?", "Да", "Нет");
            if (!confirm) return;

            try
            {
                using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync();

                using var transaction = await connection.BeginTransactionAsync();

                try
                {
                    // 1. Создаём запись в orders
                    using var orderCmd = new NpgsqlCommand(@"
                INSERT INTO orders(id_user, amount, order_date)
                VALUES(@userId, @amount, @date)
                RETURNING id", connection, transaction);

                    orderCmd.Parameters.AddWithValue("userId", _currentUserId);
                    orderCmd.Parameters.AddWithValue("amount", (int)CartItems.Sum(b => b.Price));
                    orderCmd.Parameters.AddWithValue("date", DateTime.Today);

                    var orderId = (int)(await orderCmd.ExecuteScalarAsync())!;

                    // 2. Записываем каждую книгу в order_composition
                    foreach (var book in CartItems)
                    {
                        using var compCmd = new NpgsqlCommand(@"
                    INSERT INTO order_composition(id_book, amount_books, order_id)
                    VALUES(@bookId, @amount, @orderId)", connection, transaction);

                        compCmd.Parameters.AddWithValue("bookId", book.Id);
                        compCmd.Parameters.AddWithValue("amount", 1);
                        compCmd.Parameters.AddWithValue("orderId", orderId);

                        await compCmd.ExecuteNonQueryAsync();
                    }

                    // 3. Очищаем корзину
                    using var clearCmd = new NpgsqlCommand(
                        "DELETE FROM cart WHERE id_user = @userId",
                        connection, transaction);
                    clearCmd.Parameters.AddWithValue("userId", _currentUserId);
                    await clearCmd.ExecuteNonQueryAsync();

                    await transaction.CommitAsync();

                    CartItems.Clear();
                    UpdateTotal();

                    await DisplayAlert("Успех", "Заказ успешно оформлен!", "OK");
                }
                catch
                {
                    await transaction.RollbackAsync();
                    throw;
                }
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

        private async void OnFavoriteTapped(object sender, EventArgs e)
        {
            await Navigation.PushAsync(new FavoritesPage(_currentUserId));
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