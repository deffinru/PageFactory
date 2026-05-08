using Npgsql;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace PageFactory
{
    public partial class Registration : ContentPage
    {
        string connectionString = "Host=80.250.189.52;Username=kopaeva_es;Password=Y#5s6oi#xN%;Database=dbcourse";
        SHA256 sha256Hash = SHA256.Create();

        public Registration()
        {
            InitializeComponent();

            // Подписываемся на события TextChanged для всех полей
            login.TextChanged += OnTextChangedLimited;
            email.TextChanged += OnTextChangedLimited;
            name.TextChanged += OnTextChangedLimited;
            lastname.TextChanged += OnTextChangedLimited;
            surname.TextChanged += OnTextChangedLimited;
            password.TextChanged += OnTextChangedLimited;
            password_two.TextChanged += OnTextChangedLimited;
        }

        // Общий обработчик для ограничения в 50 символов
        private void OnTextChangedLimited(object sender, TextChangedEventArgs e)
        {
            var entry = sender as Entry;
            if (entry == null) return;

            if (e.NewTextValue?.Length > 50)
            {
                entry.Text = e.NewTextValue.Substring(0, 50);
            }
        }

        private async void OnRegisterClicked(object? sender, EventArgs e)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(login.Text) ||
                    string.IsNullOrWhiteSpace(email.Text) ||
                    string.IsNullOrWhiteSpace(name.Text) ||
                    string.IsNullOrWhiteSpace(lastname.Text) ||
                    string.IsNullOrWhiteSpace(password.Text) ||
                    string.IsNullOrWhiteSpace(password_two.Text))
                {
                    await DisplayAlert("Ошибка", "Все поля обязательны для заполнения", "OK");
                    return;
                }

                // Проверка длины каждого поля (максимум 50 символов)
                if (login.Text.Length > 50)
                {
                    await DisplayAlert("Ошибка", "Логин не может превышать 50 символов", "OK");
                    return;
                }

                if (email.Text.Length > 50)
                {
                    await DisplayAlert("Ошибка", "Email не может превышать 50 символов", "OK");
                    return;
                }

                if (name.Text.Length > 50)
                {
                    await DisplayAlert("Ошибка", "Имя не может превышать 50 символов", "OK");
                    return;
                }

                if (lastname.Text.Length > 50)
                {
                    await DisplayAlert("Ошибка", "Фамилия не может превышать 50 символов", "OK");
                    return;
                }

                if (surname.Text?.Length > 50)
                {
                    await DisplayAlert("Ошибка", "Отчество не может превышать 50 символов", "OK");
                    return;
                }

                if (password.Text.Length > 50)
                {
                    await DisplayAlert("Ошибка", "Пароль не может превышать 50 символов", "OK");
                    return;
                }

                if (password.Text != password_two.Text)
                {
                    await DisplayAlert("Ошибка", "Пароли не совпадают", "OK");
                    return;
                }

                if (password.Text.Length < 6)
                {
                    await DisplayAlert("Ошибка", "Пароль должен содержать минимум 6 символов", "OK");
                    return;
                }

                if (!IsValidEmail(email.Text))
                {
                    await DisplayAlert("Ошибка", "Введите корректный email адрес", "OK");
                    return;
                }

                byte[] passwordBytes = Encoding.UTF8.GetBytes(password.Text);
                byte[] hashBytes = sha256Hash.ComputeHash(passwordBytes);
                string hashedPassword = BitConverter.ToString(hashBytes).Replace("-", "").ToLower();

                using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync();

                using var checkCmd = new NpgsqlCommand(
                    "SELECT COUNT(*) FROM users WHERE login = @login OR email = @email",
                    connection);
                checkCmd.Parameters.AddWithValue("login", login.Text);
                checkCmd.Parameters.AddWithValue("email", email.Text);

                var existingCount = (long?)await checkCmd.ExecuteScalarAsync();
                if (existingCount > 0)
                {
                    await DisplayAlert("Ошибка", "Пользователь с таким логином или email уже существует", "OK");
                    return;
                }

                using var insertCmd = new NpgsqlCommand(
                    "INSERT INTO users(login, password, email, name, lastname, surname) " +
                    "VALUES(@login, @password, @email, @name, @lastname, @surname)",
                    connection);

                insertCmd.Parameters.AddWithValue("login", login.Text);
                insertCmd.Parameters.AddWithValue("email", email.Text);
                insertCmd.Parameters.AddWithValue("password", hashedPassword);
                insertCmd.Parameters.AddWithValue("name", name.Text);
                insertCmd.Parameters.AddWithValue("lastname", lastname.Text);
                insertCmd.Parameters.AddWithValue("surname",
                    string.IsNullOrWhiteSpace(surname.Text) ? DBNull.Value : surname.Text);

                int rowsAffected = await insertCmd.ExecuteNonQueryAsync();

                if (rowsAffected > 0)
                {
                    using var idCmd = new NpgsqlCommand(
                        "SELECT id FROM users WHERE login = @login", connection);
                    idCmd.Parameters.AddWithValue("login", login.Text);
                    var newUserId = (int?)await idCmd.ExecuteScalarAsync();

                    ClearAllFields();
                    await Navigation.PushAsync(new MainPage(newUserId ?? 0));
                }
                else
                {
                    await DisplayAlert("Ошибка", "Не удалось зарегистрировать пользователя", "OK");
                }
            }
            catch (NpgsqlException ex)
            {
                await DisplayAlert("Ошибка базы данных", $"Ошибка: {ex.Message}", "OK");
            }
            catch (Exception ex)
            {
                await DisplayAlert("Ошибка", $"Произошла ошибка: {ex.Message}", "OK");
            }
        }

        private bool IsValidEmail(string email)
        {
            try
            {
                var addr = new System.Net.Mail.MailAddress(email);
                return addr.Address == email && !string.IsNullOrWhiteSpace(email);
            }
            catch { return false; }
        }

        private void ClearAllFields()
        {
            login.Text = string.Empty;
            email.Text = string.Empty;
            name.Text = string.Empty;
            lastname.Text = string.Empty;
            surname.Text = string.Empty;
            password.Text = string.Empty;
            password_two.Text = string.Empty;
        }

        private async void OnLoginClicked(object? sender, EventArgs e)
        {
            await Navigation.PushAsync(new Entrance());
        }
    }
}