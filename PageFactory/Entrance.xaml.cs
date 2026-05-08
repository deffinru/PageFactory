using Npgsql;
using System.Text;
using System.Security.Cryptography;

namespace PageFactory
{
    public partial class Entrance : ContentPage
    {
        string connectionString = "Host=80.250.189.52;Username=kopaeva_es;Password=Y#5s6oi#xN%;Database=dbcourse";
        SHA256 sha256Hash = SHA256.Create();

        public Entrance()
        {
            InitializeComponent();

            // Подписываемся на события TextChanged для ограничения ввода
            login.TextChanged += OnTextChangedLimited;
            password.TextChanged += OnTextChangedLimited;
        }

        // Обработчик для ограничения в 50 символов
        private void OnTextChangedLimited(object sender, TextChangedEventArgs e)
        {
            var entry = sender as Entry;
            if (entry == null) return;

            if (e.NewTextValue?.Length > 50)
            {
                entry.Text = e.NewTextValue.Substring(0, 50);
            }
        }

        private async void OnCounterClicked(object? sender, EventArgs e)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(login.Text))
                {
                    await DisplayAlert("Ошибка", "Введите логин", "OK");
                    return;
                }

                if (string.IsNullOrWhiteSpace(password.Text))
                {
                    await DisplayAlert("Ошибка", "Введите пароль", "OK");
                    return;
                }

                // Проверка длины полей
                if (login.Text.Length > 50)
                {
                    await DisplayAlert("Ошибка", "Логин не может превышать 50 символов", "OK");
                    return;
                }

                if (password.Text.Length > 50)
                {
                    await DisplayAlert("Ошибка", "Пароль не может превышать 50 символов", "OK");
                    return;
                }

                CounterBtn.Text = "Проверка...";
                CounterBtn.IsEnabled = false;

                string hashedPassword = HashPassword(password.Text);

                using (var connection = new NpgsqlConnection(connectionString))
                {
                    await connection.OpenAsync();

                    string sql = @"
                        SELECT u.id, u.role
                        FROM users u 
                        WHERE u.login = @login AND u.password = @password";

                    using (var cmd = new NpgsqlCommand(sql, connection))
                    {
                        cmd.Parameters.AddWithValue("login", login.Text.Trim());
                        cmd.Parameters.AddWithValue("password", hashedPassword);

                        using (var reader = await cmd.ExecuteReaderAsync())
                        {
                            if (await reader.ReadAsync())
                            {
                                AppSession.UserId = reader.GetInt32(0);
                                AppSession.Role = reader.GetString(1);

                                login.Text = string.Empty;
                                password.Text = string.Empty;

                                if (AppSession.IsAdmin)
                                    await Navigation.PushAsync(new AdminPage(AppSession.UserId));
                                else
                                    await Navigation.PushAsync(new MainPage(AppSession.UserId));
                            }
                            else
                            {
                                await DisplayAlert("Ошибка входа",
                                    "Неверный логин или пароль.",
                                    "OK");
                            }
                        }
                    }
                }
            }
            catch (NpgsqlException ex)
            {
                await DisplayAlert("Ошибка базы данных",
                    $"Не удалось подключиться к базе данных:\n{ex.Message}",
                    "OK");
            }
            catch (Exception ex)
            {
                await DisplayAlert("Ошибка",
                    $"Произошла непредвиденная ошибка:\n{ex.Message}",
                    "OK");
            }
            finally
            {
                CounterBtn.Text = "Войти";
                CounterBtn.IsEnabled = true;
                CounterBtn.BackgroundColor = Color.FromArgb("#8AA55A");
            }
        }

        private string HashPassword(string password)
        {
            byte[] passwordBytes = Encoding.UTF8.GetBytes(password);
            byte[] hashBytes = sha256Hash.ComputeHash(passwordBytes);
            return BitConverter.ToString(hashBytes).Replace("-", "").ToLower();
        }

        private async void OnRegisterTapped(object sender, TappedEventArgs e)
        {
            await DisplayAlert("Регистрация",
                "Функция регистрации временно недоступна. Обратитесь к администратору.",
                "OK");
        }

        private void OnPasswordCompleted(object sender, EventArgs e)
        {
            OnCounterClicked(sender, e);
        }

        private async void OnRegisterClicked(object? sender, EventArgs e)
        {
            await Navigation.PushAsync(new Registration());
        }
    }
}