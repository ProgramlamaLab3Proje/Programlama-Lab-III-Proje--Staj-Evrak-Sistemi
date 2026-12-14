using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using StajEvrakSistemi.Data;
using StajEvrakSistemi.Models;
using StajEvrakSistemi.Utility;
using System.Security.Claims;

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
        public async Task<IActionResult> OnGetDocumentAsync(int id)
        {
            // admin olduğu için herhangi bir öğrencinin başvurusunu id ile bulur
            var application = await _context.StudentRecords
                .FirstOrDefaultAsync(record =>
                    record.Id == id);

            // başvuru bulunamazsa dosyaya erişim verilmez.
            if (application == null || string.IsNullOrEmpty(application.DocumentPath))
            {
                return NotFound();
            }

            // dosya adından klasör bilgilerini temizleyerek güvenli bir yol oluşturur.
            string fileName = Path.GetFileName(application.DocumentPath);

            string filePath = Path.Combine(
                Directory.GetCurrentDirectory(),
                "UploadedDocuments",
                fileName
            );

            // Dosya fiziksel olarak bulunmuyorsa hata döndürür.
            if (!System.IO.File.Exists(filePath))
            {
                return NotFound();
            }

            // Dosyanın uzantısına göre tarayıcıya uygun içerik türünü belirler.
            string contentType = Path.GetExtension(fileName).ToLowerInvariant() switch
            {
                ".pdf" => "application/pdf",
                ".doc" => "application/msword",
                ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png" => "image/png",
                _ => "application/octet-stream"
            };

            // Dosyayı tarayıcıya gönderir.
            return new PhysicalFileResult(filePath, contentType);
        }
    }
}
