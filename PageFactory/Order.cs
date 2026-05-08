namespace PageFactory
{
    public class Order
    {
        public int Id { get; set; }
        public string OrderDate { get; set; } = "";
        public int Amount { get; set; }
        public int BooksCount { get; set; }
        public List<Book> Books { get; set; } = new();
        public int DisplayNumber { get; set; }

    }
}