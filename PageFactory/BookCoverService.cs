using System.Net.Http;
using Newtonsoft.Json.Linq;

namespace PageFactory
{
    public class BookCoverService
    {
        private static readonly HttpClient _client = new HttpClient();

        static BookCoverService()
        {
            _client.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0");
        }

        public static async Task<string> GetCoverUrlAsync(string title, string author)
        {
            try
            {
                string query = Uri.EscapeDataString($"intitle:{title}");
                string url = $"https://www.googleapis.com/books/v1/volumes?q={query}&maxResults=3&langRestrict=ru&key=AIzaSyBoo5ZmtDAcBd9VAr9NHX1_ILUsSmJlh98";

                var response = await _client.GetAsync(url);
                string json = await response.Content.ReadAsStringAsync();

                var data = JObject.Parse(json);

                // Ищем первую книгу с обложкой среди результатов
                string? thumbnail = null;
                var items = data["items"] as JArray;
                if (items != null)
                {
                    foreach (var item in items)
                    {
                        thumbnail = item["volumeInfo"]?["imageLinks"]?["thumbnail"]?.ToString();
                        if (!string.IsNullOrEmpty(thumbnail))
                            break;
                    }
                }

                if (!string.IsNullOrEmpty(thumbnail))
                {
                    thumbnail = thumbnail.Replace("http://", "https://");
                    return thumbnail;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Исключение: {ex.Message}");
            }

            return "";
        }
    }
}