namespace StajEvrakSistemi.Models
{
    //belgede bulunan her hata için bir satır tutulur
    public class ValidationReport
    {
        public int Id {  get; set; }
        public int StudentRecordId { get; set; }
        public StudentRecord? StudentRecord { get; set; }
        public string FieldName { get; set; } = "";
        public string Message { get; set; } = "";
    }
}
