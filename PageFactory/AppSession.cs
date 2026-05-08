namespace PageFactory
{
    public static class AppSession
    {
        public static int UserId { get; set; } = 0;
        public static string Role { get; set; } = "user";
        public static bool IsAdmin => Role == "admin";
    }
}