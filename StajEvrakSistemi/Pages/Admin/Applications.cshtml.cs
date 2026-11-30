using Microsoft.AspNetCore.Authorization;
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
    public List<StudentRecord> Applications { get; set; } = new();
    public async Task OnGetAsync() 
    {
        Applications = await _context.StudentRecords
            .Include(record => record.Student)
            .OrderByDescending(record => record.CreatedAt)
            .ToListAsync();
    }
}
