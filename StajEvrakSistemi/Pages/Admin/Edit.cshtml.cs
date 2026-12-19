using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using StajEvrakSistemi.Data;
using StajEvrakSistemi.Models;
using StajEvrakSistemi.Utility;

namespace StajEvrakSistemi.Pages.Admin
{
    [Authorize(Roles = StaticRoles.ROLE_ADMIN)]
    public class EditModel : PageModel
    {
        private readonly Context _context;
        public EditModel(Context context)
        {
            _context = context;
        }
        [BindProperty]
        public StudentRecord Input { get; set; } = new();

        // sayfa açılınca başvurunun mevcut bilgilerini forma doldurur
        public async Task<IActionResult> OnGetAsync(int id)
        {
            var record = await _context.StudentRecords.FirstOrDefaultAsync(r => r.Id == id);
            if (record == null)
                return NotFound();
            Input = record;
            return Page();
        }
        // kaydet butonuna basılınca çalışır
        public async Task<IActionResult> OnPostAsync(int id)
        {
            // başvuruyu veritabanından yeniden bulur
            var record = await _context.StudentRecords.FirstOrDefaultAsync(r => r.Id == id);

            if (record == null)
                return NotFound();

            // sadece bu alanlar güncellenir
            record.Name = Input.Name ?? "";
            record.Surname = Input.Surname ?? "";
            record.StudentNumber = Input.StudentNumber ?? "";
            record.NationalId = Input.NationalId ?? "";
            record.Nationality = Input.Nationality ?? "";
            record.BirthDate = Input.BirthDate;
            record.Department = Input.Department ?? "";
            record.Email = Input.Email ?? "";
            record.PhoneNumber = Input.PhoneNumber ?? "";
            record.Address = Input.Address ?? "";
            record.Term = Input.Term ?? "";
            record.HealthAssistanceStatusNumber = Input.HealthAssistanceStatusNumber;
            record.InternshipStartDate = Input.InternshipStartDate;
            record.InternshipEndDate = Input.InternshipEndDate;
            record.InternshipDays = Input.InternshipDays;
            record.CompanyName = Input.CompanyName ?? "";
            record.CompanyAddress = Input.CompanyAddress ?? "";
            record.IsAbroad = Input.IsAbroad;

            await _context.SaveChangesAsync();

            TempData["Success"] = "Başvuru bilgileri güncellendi.";
            return RedirectToPage("/Admin/Details", new { id });
        }
    }
}
