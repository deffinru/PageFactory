using System.ComponentModel;

namespace PageFactory
{
    public class Book : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        public int Id { get; set; }
        public string Title { get; set; } = "";
        public int YearPubl { get; set; }
        public string Annotation { get; set; } = "";
        public decimal Price { get; set; }
        public string AuthorName { get; set; } = "";

        private string _coverUrl = "";
        public string CoverUrl
        {
            get => _coverUrl;
            set
            {
                _coverUrl = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CoverUrl)));
            }
        }
    }
}