namespace StajEvrakSistemi.Models
{
    //her giriş denemesi bu tabloya kaydedilir
    public class LoginAttempt
    {
        public int Id { get; set; }
        public string Email { get; set; } = "";
        public DateTime AttemptedAt { get; set; } = DateTime.Now;
        public bool IsSuccessful { get; set; }
        public string? IpAddress { get; set; }
    }
}
