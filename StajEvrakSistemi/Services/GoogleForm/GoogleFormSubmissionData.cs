namespace StajEvrakSistemi.Services.GoogleForm;

// Google Form'a gönderilecek bilgileri taşır (Ek-17 sütunları + öğrenci no, telefon, e-posta)
// Gönderim servisi yalnızca bu sınıfı tanır, bilgilerin belgeden nasıl okunduğunu bilmez
public class GoogleFormSubmissionData
{
    // Ek-17 başlığı
    public string Department { get; set; } = "";          // Bölümü
    public string Term { get; set; } = "";                // Eğitim öğretim dönemi, ör. "2026-2027 Güz"

    // Ek-17 öğrenci bilgileri
    public string FirstName { get; set; } = "";           // Adı
    public string LastName { get; set; } = "";            // Soyadı
    public string NationalId { get; set; } = "";          // T.C. kimlik no
    public string Nationality { get; set; } = "";         // Uyruğu
    public DateTime BirthDate { get; set; }               // Doğum tarihi
    public int HealthAssistanceStatus { get; set; }       // Sağlık yardım statüsü (1-6)

    // Ek-17 staj bilgileri
    public DateTime InternshipStartDate { get; set; }     // Staj başlangıç tarihi
    public DateTime InternshipEndDate { get; set; }       // Staj bitiş tarihi
    public int InternshipDays { get; set; }               // Staj yaptığı gün sayısı
    public int? AbsentDays { get; set; }                  // Devam etmediği günler (başvuruda bilinmez, boş olabilir)
    public bool IsAbroad { get; set; }                    // Yurtdışı stajı mı?

    // Ek-17 işletme bilgileri
    public string CompanyNameAndAddress { get; set; } = ""; // İşletme adı-adresi

    // Ek-17'ye ek öğrenci no, telefon, email
    public string StudentNumber { get; set; } = "";
    public string PhoneNumber { get; set; } = "";
    public string Email { get; set; } = "";
}