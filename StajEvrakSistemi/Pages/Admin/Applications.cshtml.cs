using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using StajEvrakSistemi.Data;
using StajEvrakSistemi.Models;
using StajEvrakSistemi.Utility;
using StajEvrakSistemi.Services;
using System.Security.Claims;

namespace StajEvrakSistemi.Pages.Admin;

[Authorize(Roles = StaticRoles.ROLE_ADMIN)]
public class ApplicationsModel : PageModel
{
    private readonly Context _context;
    private readonly Ek17Service _ek17Service;
    public ApplicationsModel(Context context, Ek17Service ek17Service)
    {
        _context = context;
        _ek17Service = ek17Service;
    }
    [BindProperty(SupportsGet = true)] // adres çubuğundaki değerlerin de propertye girmesini sağlar
    public BelgeDurumu? Status { get; set; }

    [BindProperty(SupportsGet = true)]
    public string? Search { get; set; }
    public List<StudentRecord> Applications { get; set; } = new();
    public async Task OnGetAsync() 
    {
        // ilk adım sorguyu başlatır ama henüz çalıştırmaz
        var query = _context.StudentRecords
            .Include(record => record.Student)
            .AsQueryable();

        // ikinci adım sekme ve durum filtresi yapar
        if (Status.HasValue)
        {
            // admin bir durum seçtiyse sadece o durumdakileri gösterir
            query = query.Where(record => record.Status == Status.Value);
        }
        else
        {
            // hiçbir şey seçilmediyse tamamlananlar hariç hepsini gösterir
            query = query.Where(record => record.Status != BelgeDurumu.Tamamlandi);
        }

        // üçüncü adım search değişkeni null değilse ad, soyad veya öğrenci noyu içinde arar
        if (!string.IsNullOrWhiteSpace(Search))
        {
            query = query.Where(record =>
                record.Name.Contains(Search) ||
                record.Surname.Contains(Search) ||
                record.StudentNumber.Contains(Search));
        }

        // dördüncü adım sıralar ve çalıştırır
        Applications = await query
            .OrderByDescending(record => record.CreatedAt)
            .ToListAsync();
    }
    // ek-17 indir butonuna basıldığında çalışır, tamamlanan başvurulardan ek17 oluşturup indirir
    public async Task<IActionResult> OnGetEk17Async()
    {
        // sadece tamamlanan başvurular ek17ye girer, liste soyada göre sıralanır
        List<StudentRecord> completed = await _context.StudentRecords
            .Where(record => record.Status == BelgeDurumu.Tamamlandi)
            .OrderBy(record => record.Surname)
            .ThenBy(record => record.Name)
            .ToListAsync();

        // tamamlanan başvuru yoksa uyarı
        if (completed.Count == 0)
        {
            TempData["Error"] = "Ek-17 oluşturulamıyor, tamamlanmış başvuru bulunduğundan emin olunuz.";
            return RedirectToPage(new { Status = BelgeDurumu.Tamamlandi });
        }

        // düzenleyen adı soyadı kısmına giriş yapan adminin adı yazılır
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out int adminId);
        var admin = await _context.Admins.FirstOrDefaultAsync(a => a.Id == adminId);
        string preparedBy = admin != null ? $"{admin.Name} {admin.Surname}" : "";

        byte[] file = _ek17Service.Generate(completed, preparedBy);

        // dosyayı tarayıcıya indirilecek excel dosyası olarak gönderir
        return File(file,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"Ek-17_{DateTime.Today:yyyy-MM-dd}.xlsx");
    }
}
