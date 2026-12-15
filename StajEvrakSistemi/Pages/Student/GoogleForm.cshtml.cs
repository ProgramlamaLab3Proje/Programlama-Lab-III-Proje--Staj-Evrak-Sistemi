using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using StajEvrakSistemi.Services.GoogleForm;
using StajEvrakSistemi.Utility;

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

    // Test Cevabı Gönder düğmesi: örnek verilerle forma cevap gönderir.
    // Gerçek veriler ileride Ek-16'dan gelecek
    public async Task<IActionResult> OnPostSendTestAsync(CancellationToken cancellationToken)
    {
        var testData = new GoogleFormSubmissionData
        {
            Department = "Yazılım Mühendisliği",
            Term = "2026-2027 Güz",
            FirstName = "Test",
            LastName = "Öğrenci",
            NationalId = "12345678901",
            Nationality = "T.C.",
            BirthDate = new DateTime(2004, 5, 10),
            HealthAssistanceStatus = 1,
            InternshipStartDate = new DateTime(2027, 7, 1),
            InternshipEndDate = new DateTime(2027, 7, 28),
            InternshipDays = 20,
            IsAbroad = false,
            CompanyNameAndAddress = "Örnek Yazılım A.Ş. - Başiskele, Kocaeli",
            StudentNumber = "123456789",
            PhoneNumber = "+90 555 555 55 55",
            Email = "test@example.com"
        };

        SubmitResult = await _googleFormService.SubmitAsync(FormUrl, testData, cancellationToken);
        return Page();
    }
}
