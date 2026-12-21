namespace StajEvrakSistemi.Models
{
    //öğrencinin staj başvurusu
    public class StudentRecord : StudentInformations
    {
        public int StudentId { get; set; }
        public Student? Student { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public string? DocumentPath { get; set; }
        public BelgeDurumu Status { get; set; } = BelgeDurumu.Yuklendi;
        public List<ValidationReport> ValidationReports { get; set; } = new();
        public string? GoogleFormUrl { get; set; }
        //belgeden okunan staj ve işletme bilgileri, ek-17 ve google form bunları kullanır
        public DateTime? InternshipStartDate { get; set; }
        public DateTime? InternshipEndDate { get; set; }
        public int? InternshipDays { get; set; }
        public string CompanyName { get; set; } = "";
        public string CompanyAddress { get; set; } = "";
        public bool IsAbroad { get; set; }
        public string Term { get; set; } = "";
        public int? HealthAssistanceStatusNumber { get; set; }
        public string? EngineerDepartment { get; set; }
    }
}
