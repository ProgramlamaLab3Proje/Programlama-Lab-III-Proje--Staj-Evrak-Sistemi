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
    public class DetailsModel : PageModel
    {
        private readonly Context _context;
        public DetailsModel(Context context)
        {
            _context = context;
        }
        public StudentRecord? Application { get; set; }
        public async Task<IActionResult> OnGetAsync(int id)
        {
            // başvuruyu, öğrencisini ve hata raporlarını getir
            Application = await _context.StudentRecords
                .Include(record => record.Student)
                .Include(record => record.ValidationReports)
                .FirstOrDefaultAsync(record => record.Id == id);

            // bulunamadıysa 404 döndürür
            if (Application == null)
            {
                return NotFound();
            }

            // bulunduysa sayfayı gösterir
            return Page();
        }
    }
}
