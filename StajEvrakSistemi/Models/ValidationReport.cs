namespace StajEvrakSistemi.Models
{
    public class ValidationReport
    {
        public int Id {  get; set; }
        public int StudentRecordId { get; set; }
        public StudentRecord? StudentRecord { get; set; }
        public string FieldName { get; set; } = "";
        public string Message { get; set; } = "";
    }
}
