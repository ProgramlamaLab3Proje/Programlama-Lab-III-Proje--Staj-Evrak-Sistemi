using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using StajEvrakSistemi.Data;
using StajEvrakSistemi.Utility;

namespace StajEvrakSistemi.Pages.Admin
{
    // sadece admin hesap kilidi açabilir
    [Authorize(Roles = StaticRoles.ROLE_ADMIN)]
    public class UnlockModel : PageModel
    {
        private readonly Context _context;

        public UnlockModel(Context context)
        {
            _context = context;
        }

        // birisi adres çubuğundan bu sayfaya girerse başvurular sayfasına gönderir
        public IActionResult OnGet()
        {
            return RedirectToPage("/Admin/Applications");
        }

        // kilit aç butonundan id alarak onpost alır
        public async Task<IActionResult> OnPostAsync(int id)
        {
            var student = await _context.Students.FindAsync(id);

            if (student == null)
            {
                TempData["Error"] = "Öğrenci bulunamadı.";
                return RedirectToPage("/Admin/Applications");
            }

            student.IsLocked = false;   // kilidi kaldırır
            student.FailedLogins = 0;   // sayaç sıfırlanır

            await _context.SaveChangesAsync();

            TempData["Success"] = student.Name + " " + student.Surname + " adlı öğrencinin hesap kilidi başarıyla kaldırıldı.";
            return RedirectToPage("/Admin/Applications");
        }
    }
}