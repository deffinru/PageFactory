using Npgsql;
using System.Collections.ObjectModel;
using System.Security.Cryptography;
using System.Text;

namespace PageFactory
{
    public partial class ProfilePage : ContentPage
    {
        string connectionString = "Host=80.250.189.52;Username=kopaeva_es;Password=Y#5s6oi#xN%;Database=dbcourse";
        private int _userId;
        private string _originalLastname = "";
        private string _originalName = "";
        private string _originalSurname = "";
        private string _originalEmail = "";

        // Флаг для блокировки рекурсивного вызова TextChanged
        private bool _isUpdatingText = false;

        public ObservableCollection<Order> Orders { get; set; } = new();

        public ProfilePage(int userId)
        {
            InitializeComponent();
            _userId = userId;
            OrdersCollection.ItemsSource = Orders;
        }

        protected override async void OnAppearing()
        {
            base.OnAppearing();
            await LoadProfileAsync();
            await LoadOrdersAsync();
            await LoadOrdersCountAsync();
        }

        // ─── Ограничение ввода: только одно слово, максимум 50 символов ───────────
        private void OnSingleWordEntryTextChanged(object sender, TextChangedEventArgs e)
        {
            if (_isUpdatingText) return;
            if (sender is not Entry entry) return;

            var newValue = e.NewTextValue ?? "";

            // Убираем пробелы внутри строки
            if (newValue.Contains(' '))
            {
                _isUpdatingText = true;
                // Оставляем только первое слово
                entry.Text = newValue.Replace(" ", "");
                _isUpdatingText = false;
            }
        }

        // ─── Хеширование пароля SHA-256 ──────────────────────────────────────────
        private static string HashPassword(string password)
        {
            using var sha256 = SHA256.Create();
            var bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(password));
            var sb = new StringBuilder();
            foreach (var b in bytes)
                sb.Append(b.ToString("x2"));
            return sb.ToString();
        }

        // ─── Загрузка профиля ────────────────────────────────────────────────────
        private async Task LoadProfileAsync()
        {
            try
            {
                using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync();

                using var cmd = new NpgsqlCommand(
                    "SELECT name, lastname, surname, email FROM users WHERE id = @id",
                    connection);
                cmd.Parameters.AddWithValue("id", _userId);

                using var reader = await cmd.ExecuteReaderAsync();
                if (await reader.ReadAsync())
                {
                    _originalName = reader.IsDBNull(0) ? "" : reader.GetString(0);
                    _originalLastname = reader.IsDBNull(1) ? "" : reader.GetString(1);
                    _originalSurname = reader.IsDBNull(2) ? "" : reader.GetString(2);
                    _originalEmail = reader.IsDBNull(3) ? "" : reader.GetString(3);

                    NameEntry.Text = _originalName;
                    LastnameEntry.Text = _originalLastname;
                    SurnameEntry.Text = _originalSurname;
                    EmailEntry.Text = _originalEmail;

                    FullNameLabel.Text = $"{_originalLastname} {_originalName} {_originalSurname}".Trim();
                }
            }
            catch (Exception ex)
            {
                await DisplayAlert("Ошибка", ex.Message, "OK");
            }
        }

        // ─── Загрузка заказов ────────────────────────────────────────────────────
        private async Task LoadOrdersAsync()
        {
            try
            {
                Orders.Clear();

                using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync();

                using var cmd = new NpgsqlCommand(@"
                    SELECT id, amount, order_date
                    FROM orders
                    WHERE id_user = @userId
                    ORDER BY order_date DESC", connection);

                cmd.Parameters.AddWithValue("userId", _userId);

                using var reader = await cmd.ExecuteReaderAsync();
                var orders = new List<Order>();

                while (await reader.ReadAsync())
                {
                    orders.Add(new Order
                    {
                        Id = reader.GetInt32(0),
                        Amount = reader.GetInt32(1),
                        OrderDate = reader.GetDateTime(2).ToString("dd.MM.yyyy")
                    });
                }
                await reader.CloseAsync();

                // Нумеруем заказы по порядку для конкретного пользователя
                // Т.к. заказы отсортированы по убыванию даты, первый в списке — самый новый
                // Нумеруем от наибольшего к наименьшему, чтобы самый первый заказ был №1
                int totalCount = orders.Count;

                for (int i = 0; i < orders.Count; i++)
                {
                    var order = orders[i];
                    // DisplayNumber: самый старый заказ = 1, самый новый = totalCount
                    order.DisplayNumber = totalCount - i;

                    using var booksCmd = new NpgsqlCommand(@"
                        SELECT b.id, b.title,
                               a.name || ' ' || a.lastname AS author_name
                        FROM order_composition oc
                        JOIN books b ON oc.id_book = b.id
                        LEFT JOIN authors a ON b.id_author = a.id
                        WHERE oc.order_id = @orderId", connection);

                    booksCmd.Parameters.AddWithValue("orderId", order.Id);

                    using var booksReader = await booksCmd.ExecuteReaderAsync();
                    while (await booksReader.ReadAsync())
                    {
                        order.Books.Add(new Book
                        {
                            Id = booksReader.GetInt32(0),
                            Title = booksReader.GetString(1),
                            AuthorName = booksReader.IsDBNull(2) ? "" : booksReader.GetString(2)
                        });
                    }

                    order.BooksCount = order.Books.Count;
                    Orders.Add(order);
                }

                NoOrdersLabel.IsVisible = Orders.Count == 0;
            }
            catch (Exception ex)
            {
                await DisplayAlert("Ошибка", ex.Message, "OK");
            }
        }

        // ─── Редактирование профиля ──────────────────────────────────────────────
        private void OnEditClicked(object sender, EventArgs e)
        {
            NameEntry.IsReadOnly = false;
            LastnameEntry.IsReadOnly = false;
            SurnameEntry.IsReadOnly = false;
            EmailEntry.IsReadOnly = false;

            EditButton.IsVisible = false;
            SaveButton.IsVisible = true;
            CancelButton.IsVisible = true;
        }

        private void OnCancelClicked(object sender, EventArgs e)
        {
            NameEntry.Text = _originalName;
            LastnameEntry.Text = _originalLastname;
            SurnameEntry.Text = _originalSurname;
            EmailEntry.Text = _originalEmail;

            SetReadOnly(true);
            EditButton.IsVisible = true;
            SaveButton.IsVisible = false;
            CancelButton.IsVisible = false;
        }

        private async void OnSaveClicked(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(NameEntry.Text))
            {
                await DisplayAlert("Ошибка", "Поле «Имя» не может быть пустым", "OK");
                return;
            }

            if (string.IsNullOrWhiteSpace(LastnameEntry.Text))
            {
                await DisplayAlert("Ошибка", "Поле «Фамилия» не может быть пустым", "OK");
                return;
            }

            if (string.IsNullOrWhiteSpace(EmailEntry.Text))
            {
                await DisplayAlert("Ошибка", "Поле «Эл. почта» не может быть пустым", "OK");
                return;
            }

            if (!IsValidEmail(EmailEntry.Text))
            {
                await DisplayAlert("Ошибка", "Введите корректный email адрес", "OK");
                return;
            }

            // Отчество: если только пробелы или пусто — сохраняем NULL
            string? surnameValue = string.IsNullOrWhiteSpace(SurnameEntry.Text)
                ? null
                : SurnameEntry.Text.Trim();

            try
            {
                using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync();

                using var cmd = new NpgsqlCommand(@"
                    UPDATE users SET
                        name     = @name,
                        lastname = @lastname,
                        surname  = @surname,
                        email    = @email
                    WHERE id = @id", connection);

                cmd.Parameters.AddWithValue("name", NameEntry.Text.Trim());
                cmd.Parameters.AddWithValue("lastname", LastnameEntry.Text.Trim());
                cmd.Parameters.AddWithValue("surname",
                    surnameValue is null ? DBNull.Value : surnameValue);
                cmd.Parameters.AddWithValue("email", EmailEntry.Text.Trim());
                cmd.Parameters.AddWithValue("id", _userId);

                await cmd.ExecuteNonQueryAsync();

                _originalName = NameEntry.Text.Trim();
                _originalLastname = LastnameEntry.Text.Trim();
                _originalSurname = surnameValue ?? "";
                _originalEmail = EmailEntry.Text.Trim();

                FullNameLabel.Text = $"{_originalLastname} {_originalName} {_originalSurname}".Trim();

                SetReadOnly(true);
                EditButton.IsVisible = true;
                SaveButton.IsVisible = false;
                CancelButton.IsVisible = false;

                await DisplayAlert("Успех", "Данные успешно сохранены!", "OK");
            }
            catch (Exception ex)
            {
                await DisplayAlert("Ошибка", ex.Message, "OK");
            }
        }

        // ─── Смена пароля ────────────────────────────────────────────────────────
        private async void OnChangePasswordClicked(object sender, EventArgs e)
        {
            var currentPassword = CurrentPasswordEntry.Text ?? "";
            var newPassword = NewPasswordEntry.Text ?? "";
            var confirmPassword = ConfirmPasswordEntry.Text ?? "";

            if (string.IsNullOrWhiteSpace(currentPassword))
            {
                await DisplayAlert("Ошибка", "Введите текущий пароль", "OK");
                return;
            }

            if (string.IsNullOrWhiteSpace(newPassword))
            {
                await DisplayAlert("Ошибка", "Введите новый пароль", "OK");
                return;
            }

            if (newPassword.Length < 6)
            {
                await DisplayAlert("Ошибка", "Новый пароль должен содержать не менее 6 символов", "OK");
                return;
            }

            if (newPassword != confirmPassword)
            {
                await DisplayAlert("Ошибка", "Пароли не совпадают", "OK");
                return;
            }

            try
            {
                using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync();

                // Проверяем текущий пароль
                string currentHash = HashPassword(currentPassword);

                using var checkCmd = new NpgsqlCommand(
                    "SELECT COUNT(*) FROM users WHERE id = @id AND password = @password",
                    connection);
                checkCmd.Parameters.AddWithValue("id", _userId);
                checkCmd.Parameters.AddWithValue("password", currentHash);

                var count = Convert.ToInt32(await checkCmd.ExecuteScalarAsync());
                if (count == 0)
                {
                    await DisplayAlert("Ошибка", "Текущий пароль введён неверно", "OK");
                    return;
                }

                // Обновляем пароль
                string newHash = HashPassword(newPassword);

                using var updateCmd = new NpgsqlCommand(
                    "UPDATE users SET password = @password WHERE id = @id",
                    connection);
                updateCmd.Parameters.AddWithValue("password", newHash);
                updateCmd.Parameters.AddWithValue("id", _userId);

                await updateCmd.ExecuteNonQueryAsync();

                CurrentPasswordEntry.Text = "";
                NewPasswordEntry.Text = "";
                ConfirmPasswordEntry.Text = "";

                await DisplayAlert("Успех", "Пароль успешно изменён!", "OK");
            }
            catch (Exception ex)
            {
                await DisplayAlert("Ошибка", ex.Message, "OK");
            }
        }

        // ─── Вспомогательные методы ──────────────────────────────────────────────
        private bool IsValidEmail(string email)
        {
            try
            {
                var addr = new System.Net.Mail.MailAddress(email);
                return addr.Address == email && !string.IsNullOrWhiteSpace(email);
            }
            catch { return false; }
        }

        private void SetReadOnly(bool value)
        {
            NameEntry.IsReadOnly = value;
            LastnameEntry.IsReadOnly = value;
            SurnameEntry.IsReadOnly = value;
            EmailEntry.IsReadOnly = value;
        }

        // ─── Навигация ───────────────────────────────────────────────────────────
        private async void OnCatalogTapped(object sender, EventArgs e)
        {
            await Navigation.PushAsync(new MainPage(_userId));
        }

        private async void OnCartTapped(object sender, EventArgs e)
        {
            await Navigation.PushAsync(new CartPage(_userId));
        }

        private async void OnFavoriteTapped(object sender, EventArgs e)
        {
            await Navigation.PushAsync(new FavoritesPage(_userId));
        }

        private async void OnProfileTapped(object sender, EventArgs e)
        {
            // уже на странице профиля
        }

        private async void OnAdminTapped(object sender, EventArgs e)
        {
            await Navigation.PushAsync(new AdminPage(_userId));
        }

        // ─── Количество заказов ──────────────────────────────────────────────────
        private async Task LoadOrdersCountAsync()
        {
            try
            {
                using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync();

                using var cmd = new NpgsqlCommand(
                    "SELECT fn_count_user_orders(@userId)", connection);
                cmd.Parameters.AddWithValue("userId", _userId);

                var result = await cmd.ExecuteScalarAsync();
                int count = result != null ? Convert.ToInt32(result) : 0;

                TotalOrdersLabel.Text = count.ToString();
            }
            catch (Exception ex)
            {
                TotalOrdersLabel.Text = "—";
                await DisplayAlert("Ошибка", ex.Message, "OK");
            }
        }
    }
}