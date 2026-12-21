namespace StajEvrakSistemi.Models
{
    //ortak alanlar user sınıfından gelir
    public class Student : User
    {
        public List<StudentRecord> Records { get; set; } = new();
    }
}
