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

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        Result = await _googleFormService.CheckAsync(FormUrl, cancellationToken);

        // TODO: Geçerli URL'nin öğrencinin başvurusuna kaydedilmesi.
        // StudentRecord'a GoogleFormUrl alanı eklenmesi migration gerektirdiği için ekiple konuşulacak.

        return Page();
    }
}
