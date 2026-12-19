using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using StajEvrakSistemi.Services.GoogleForm;
using StajEvrakSistemi.Utility;
using StajEvrakSistemi.Models;
using StajEvrakSistemi.Services;

namespace StajEvrakSistemi.Pages.Student;

[Authorize(Roles = StaticRoles.ROLE_STUDENT)]
public class GoogleFormModel : PageModel
{
    private readonly GoogleFormService _googleFormService;

    public GoogleFormModel(GoogleFormService googleFormService)
    {
        _googleFormService = googleFormService;
    }

    [BindProperty]
    public string? FormUrl { get; set; }

    // Kontrol yapıldıysa sonucu tutar; null ise sayfa ilk kez açılmıştır
    public GoogleFormCheckResult? Result { get; set; }

    // Test Cevabı Gönder sonucu; null ise gönderim yapılmamıştır
    public GoogleFormSubmitResult? SubmitResult { get; set; }

    public void OnGet()
    {
    }

    // Bağlantıyı Kontrol Et düğmesi
    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        Result = await _googleFormService.CheckAsync(FormUrl, cancellationToken);
        return Page();
    }

    // Test Cevabı Gönder düğmesi: belgeden okunmuş gibi örnek verileri
    // dönüştürücüden geçirip forma gönderir
    public async Task<IActionResult> OnPostSendTestAsync(CancellationToken cancellationToken)
    {
        // Belgeden okunmuş gibi örnek veriler (OCR'ın üretebileceği yazım farklılıklarıyla)
        var fields = new ExtractedStudentFields
        {
            Department = "Yazılım Mühendisliği",
            AcademicYear = "2026-2027 GÜZ DÖNEMİ",
            Nationality = "T.C.",
            HealthAssistanceStatus = "1",
            StartDate = "05.07. 2027",
            EndDate = "02.08.2027",
            InternshipDays = "20",
            IsAbroad = "H",
            FirmName = "Örnek Yazılım A.Ş.",
            FirmAddress = "Başiskele, Kocaeli"
        };

        // Öğrencinin formda girdiği örnek bilgiler
        var record = new StudentRecord
        {
            Name = "Test",
            Surname = "Öğrenci",
            NationalId = "12345678901",
            BirthDate = new DateTime(2004, 5, 10),
            StudentNumber = "123456789",
            PhoneNumber = "+90 555 555 55 55",
            Email = "test@example.com",
            Nationality = "T.C.",
            Department = "Yazılım Mühendisliği"
        };

        GoogleFormDataConverter.FillFromDocument(record, fields);        // belge yüklenirken yapılan
        var testData = GoogleFormDataConverter.ToSubmissionData(record); // Tamamlandı anında yapılan

        SubmitResult = await _googleFormService.SubmitAsync(FormUrl, testData, cancellationToken);
        return Page();
    }
}
