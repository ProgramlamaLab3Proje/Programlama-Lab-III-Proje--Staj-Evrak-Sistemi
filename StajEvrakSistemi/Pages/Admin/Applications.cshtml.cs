using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using StajEvrakSistemi.Data;
using StajEvrakSistemi.Models;
using StajEvrakSistemi.Utility;

namespace StajEvrakSistemi.Pages.Admin;

[Authorize(Roles = StaticRoles.ROLE_ADMIN)]
public class ApplicationsModel : PageModel
{
    private readonly Context _context;
    public ApplicationsModel(Context context)
    {
        _context = context;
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
}
