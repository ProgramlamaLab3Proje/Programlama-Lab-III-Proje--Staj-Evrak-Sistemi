using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using StajEvrakSistemi.Data;
using StajEvrakSistemi.Models;
using StajEvrakSistemi.Services;
using StajEvrakSistemi.Utility;
using System.Security.Claims;
using StajEvrakSistemi.Services.GoogleForm;

namespace StajEvrakSistemi.Pages.Admin
{
    [Authorize(Roles = StaticRoles.ROLE_ADMIN)]
    public class DetailsModel : PageModel
    {
        private readonly Context _context;
        private readonly StatusService _statusService;
        private readonly GoogleFormService _googleFormService;
        public DetailsModel(Context context, StatusService statusService, GoogleFormService googleFormService)
        {
            _context = context;
            _statusService = statusService;
            _googleFormService = googleFormService; // Tamamlandı olunca Google Form'a göndermek için
        }
        public StudentRecord? Application { get; set; }
        public CSVRecord? CsvRecord { get; set; }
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

            // test veri setinde aynı öğrenci numarasına sahip kaydı bulur
            CsvRecord = await _context.CSVRecords
                .FirstOrDefaultAsync(c => c.StudentNumber == Application.StudentNumber);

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
        public async Task<IActionResult> OnPostChangeStatusAsync(int id, BelgeDurumu newStatus)
        {
            var record = await _context.StudentRecords.FirstOrDefaultAsync(r => r.Id == id);

            if (record == null)
                return NotFound();

            if (!_statusService.CanTransition(record.Status, newStatus))
            {
                TempData["Error"] = "Bu durum geçişi yapılamaz.";
                return RedirectToPage(new { id = id }); // Post Redirect Get (PRG) 
                //return page olursa POST isteğinde OnGetAsync çalışamaz ve sayfa patlar
            }

            _statusService.Transition(record, newStatus);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Durum güncellendi.";
            // belge Tamamlandı olunca bilgiler Google Form'a otomatik kaydedilir
            if (newStatus == BelgeDurumu.Tamamlandi)
                await SendToGoogleFormAsync(record);
            return RedirectToPage(new { id });
        }

        // Tamamlanan başvurunun kayıtlı bilgilerini öğrencinin verdiği Google Form'a gönderir.
        // Gönderim başarısız olsa da statü Tamamlandı kalır; admin'e hata mesajı gösterilir.
        private async Task SendToGoogleFormAsync(StudentRecord record)
        {
            if (string.IsNullOrWhiteSpace(record.GoogleFormUrl))
            {
                TempData.Remove("Success");
                TempData["Error"] = "Durum güncellendi, ancak başvuruda Google Form bağlantısı olmadığı için bilgiler forma gönderilemedi.";
                return;
            }

            GoogleFormSubmissionData data = GoogleFormDataConverter.ToSubmissionData(record);
            GoogleFormSubmitResult result = await _googleFormService.SubmitAsync(record.GoogleFormUrl, data);

            if (result.IsSuccess)
            {
                TempData["Success"] = "Durum güncellendi. Bilgiler Google Form'a gönderildi.";
            }
            else
            {
                TempData.Remove("Success");
                TempData["Error"] = "Durum güncellendi, ancak bilgiler Google Form'a gönderilemedi: " + result.ErrorMessage;
            }
        }

        // sayfadaki butonların gösterilip gösterilmeyeceğini StatusService'e sorar
        public bool CanMoveTo(BelgeDurumu newStatus)
        {
            return _statusService.CanTransition(Application!.Status, newStatus);
        }
        // iki değeri büyük/küçük harf ve baştaki/sondaki boşluk farkını önemsemeden karşılaştırır
        public bool IsSame(string? first, string? second)
        {
            string a = (first ?? "").Trim().ToLower();
            string b = (second ?? "").Trim().ToLower();
            return a == b;
        }
        // admin başvuruyu silerse hata raporu satırları da veritabanında otomatik silinir
        public async Task<IActionResult> OnPostDeleteAsync(int id)
        {
            var record = await _context.StudentRecords.FirstOrDefaultAsync(r => r.Id == id);

            if (record == null)
                return NotFound();

            // yüklenen belge dosyasını da diskten sil
            if (!string.IsNullOrEmpty(record.DocumentPath))
            {
                string filePath = Path.Combine(
                    Directory.GetCurrentDirectory(),
                    "UploadedDocuments",
                    Path.GetFileName(record.DocumentPath));

                if (System.IO.File.Exists(filePath))
                    System.IO.File.Delete(filePath);
            }

            _context.StudentRecords.Remove(record);
            await _context.SaveChangesAsync();

            TempData["Success"] = $"{record.Name} {record.Surname} adlı öğrencinin başvuru kaydı silindi.";

            // silinen başvurunun detay sayfasından listeye döner
            return RedirectToPage("/Admin/Applications");
        }
    }
}
