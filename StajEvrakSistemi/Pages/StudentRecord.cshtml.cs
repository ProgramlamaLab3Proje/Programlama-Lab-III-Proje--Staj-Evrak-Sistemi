using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using StajEvrakSistemi.Data;
using StajEvrakSistemi.Models;
using StajEvrakSistemi.Services;
using StajEvrakSistemi.Utility;
using StajEvrakSistemi.Validators;
using System.Security.Claims;

namespace StajEvrakSistemi.Pages;

[Authorize(Roles = StaticRoles.ROLE_STUDENT)]
public class StudentRecordModel : PageModel
{
    private readonly InternshipCalendarService _calendarService = new();
    private readonly Context _context;
    private readonly StatusService _statusService;
    private string? _savedFileName;

    public StudentRecordModel(Context context, StatusService statusService)
    {
        _context = context;
        _statusService = statusService; // statü geçişlerini kurallara uygun yapmak için
    }

    [BindProperty]
    public DateTime? StartDate { get; set; }

    [BindProperty]
    public DateTime? EndDate { get; set; }

    [BindProperty]
    public DateTime? SubmissionDate { get; set; }

    [BindProperty]
    public StudentRecord StudentRecord { get; set; } = new();

    [BindProperty]
    public List<string> SelectedDays { get; set; } = new();

    [BindProperty]
    public IFormFile? UploadedFile { get; set; }

    public string UploadMessage { get; set; } = "";
    public bool IsUploadSuccess { get; set; }

    private const long MaxFileSize = 20 * 1024 * 1024; // 20 MB
    private readonly string[] allowedExtensions =
    {
        ".doc", ".docx", ".pdf", ".jpg", ".jpeg", ".png"
    };

    // Hesaplama sonucunu arayüze taşımak için
    public CalendarCalculationResult? CalculationResult { get; set; }
    public List<DocumentFieldComparison> ComparisonResults { get; set; } = new();
    // belgede bulunan hataları tutar (kural ihlalleri + form ile uyuşmazlıklar)
    public List<string> DocumentErrors { get; set; } = new();
    public void OnGet()
    {
    }

    public IActionResult OnPost()
    {
        // temel tarihlerin girilip girilmediğini kontrol etmek için
        if (StartDate.HasValue && EndDate.HasValue && SubmissionDate.HasValue)
        {
            // seçilen günleri DayOfWeek türüne çevir
            var selectedDaysEnum = SelectedDays
                .Select(d => Enum.Parse<DayOfWeek>(d))
                .ToList();

            // takvim hesap motorunu çalıştır
            CalculationResult = _calendarService.Calculate(
                StartDate.Value,
                EndDate.Value,
                selectedDaysEnum,
                SubmissionDate.Value
            );
        }

        return Page();
    }

    // mevcut dosya doğrulama ve kaydetme metodunu çağırıyor
    public async Task<IActionResult> OnPostSaveAsync()
    {
        // formdaki bilgiler eksik veya hatalıysa kaydetmeden geri döner
        if (!ModelState.IsValid)
        {
            UploadMessage = "Lütfen öğrenci bilgilerini eksiksiz ve doğru formatta doldurduğunuzdan emin olunuz.";
            IsUploadSuccess = false;
            return Page();
        }
        // formdan sahte rapor satırı gönderilmesini engeller, raporu sadece sunucu doldurur
        StudentRecord.ValidationReports.Clear();

        await ValidateAndSaveEk16Async();
        if (!IsUploadSuccess)
            return Page();

        // sunucuya kaydetme işlemleri
        StudentRecord.Id = 0;
        StudentRecord.StudentId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        StudentRecord.DocumentPath = _savedFileName;
        StudentRecord.CreatedAt = DateTime.Now;

        // statü akışı: Yüklendi → İnceleniyor → (hata varsa) Hatalı/Eksik
        // geçişleri StatusService üzerinden yapıyoruz, izin verilmeyen geçişte hata fırlatır
        StudentRecord.Status = BelgeDurumu.Yuklendi;
        _statusService.Transition(StudentRecord, BelgeDurumu.Inceleniyor);

        if (DocumentErrors.Count > 0)
            _statusService.Transition(StudentRecord, BelgeDurumu.Hatali_Eksik);

        _context.StudentRecords.Add(StudentRecord);
        await _context.SaveChangesAsync();

        if (DocumentErrors.Count > 0)
            UploadMessage += " Belgede hatalar bulundu. Başvurunuz 'Hatalı/Eksik' olarak kaydedildi, lütfen düzeltip yeniden yükleyiniz.";
        else
            UploadMessage += " Başvurunuz kaydedildi ve incelemeye alındı.";

        return Page();
    }
    private async Task ValidateAndSaveEk16Async()
    {
        if (UploadedFile == null || UploadedFile.Length == 0)
        {
            UploadMessage = "Lütfen bir dosya seçiniz.";
            IsUploadSuccess = false;
            return;
        }

        if (UploadedFile.Length > MaxFileSize)
        {
            UploadMessage = "Dosya boyutu 20 MB sınırını aşamaz.";
            IsUploadSuccess = false;
            return;
        }

        string extension = Path
            .GetExtension(UploadedFile.FileName)
            .ToLowerInvariant();

        if (!allowedExtensions.Contains(extension))
        {
            UploadMessage = "Geçersiz dosya formatı. Lütfen DOC, DOCX, PDF, JPG, JPEG veya PNG yükleyiniz.";
            IsUploadSuccess = false;
            return;
        }

        if (!DocumentFormatValidator.IsValid(UploadedFile))
        {
            UploadMessage = "Dosyanın gerçek formatı, dosya uzantısıyla eşleşmiyor veya dosya geçersiz.";
            IsUploadSuccess = false;
            return;
        }

        string uploadFolder = Path.Combine(
            Directory.GetCurrentDirectory(),
            "UploadedDocuments"
        );

        Directory.CreateDirectory(uploadFolder);

        string safeFileName = $"{Guid.NewGuid()}{extension}";
        string filePath = Path.Combine(uploadFolder, safeFileName);

        try
        {
            using (var fileStream = new FileStream(filePath, FileMode.CreateNew))
            {
                await UploadedFile.CopyToAsync(fileStream);
            }

            _savedFileName = safeFileName;

            // PDF veya DOCX dosyasındaki metni okur ve öğrenci alanlarını çıkarır.
            if (extension == ".pdf" || extension == ".docx")
            {
                string extractedText = DocumentTextExtractor.ExtractText(filePath);

                if (string.IsNullOrWhiteSpace(extractedText))
                {
                    UploadMessage = "Dosya yüklendi ancak metin okunamadı.";
                    AddError("Belge", "Metin okunamadı.");
                }
                else
                {
                    var extractedFields =
                        DocumentFieldExtractor.ExtractStudentFields(extractedText);

                    ComparisonResults = DocumentComparisonService.Compare(
                        extractedFields,
                        StudentRecord
                    );

                    ValidateDocumentFields(extractedFields); 

                    UploadMessage = "Dosya yüklendi. Metin okundu ve öğrenci alanları çıkarma işlemi tamamlandı.";
                }
            }
            else
            {
                UploadMessage = "Dosya yüklendi. Bu format için metin okuma henüz yapılmıyor.";
            }

            IsUploadSuccess = true;
        }
        catch (IOException)
        {
            UploadMessage = "Dosya kaydedilirken bir hata oluştu.";
            IsUploadSuccess = false;
        }
        catch (UnauthorizedAccessException)
        {
            UploadMessage = "Dosya kaydedilemedi. Klasöre erişim izni bulunmuyor.";
            IsUploadSuccess = false;
        }
    }


    // belgeden okunan alanları validator'lardan geçirir, bulunan hataları DocumentErrors listesine ekler
    private void ValidateDocumentFields(ExtractedStudentFields fields)
    {
        // her satır: alanın adı, belgedeki değeri, kullanılacak validator
        // TODO: uyruk henüz belgeden okunmuyor, şimdilik T.C. vatandaşı kabul ediliyor
        var checks = new List<(string FieldName, string? Value, BaseValidator Validator)>
        {
            ("T.C. Kimlik No", fields.TcKimlikNo, new TcValidator()),
            ("E-posta", fields.Email, new EmailValidator()),
            ("Telefon", fields.Phone, new PhoneValidator()),
            ("Adres", fields.Address, new AddressValidator())
        };

        foreach (var check in checks)
        {
            var result = check.Validator.Validate(check.Value ?? "");

            if (!result.IsValid)
                AddError(check.FieldName, result.ErrorMessage);
        }

        // belgedeki bilgi ile öğrencinin girdiği bilgi uyuşmuyorsa onu da hata say
        foreach (var comparison in ComparisonResults.Where(c => !c.IsMatch))
        {
            AddError(
                comparison.FieldName,
                $"belgedeki bilgi ({comparison.DocumentValue}) girilen bilgiyle ({comparison.EnteredValue}) uyuşmuyor.");
        }
    }
    private void AddError(string fieldName, string message)
    {
        DocumentErrors.Add($"{fieldName}: {message}");

        StudentRecord.ValidationReports.Add(new ValidationReport
        {
            FieldName = fieldName,
            Message = message

        });
    }
}