using System.Security.Claims;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using StajEvrakSistemi.Data;
using StajEvrakSistemi.Models;
using StajEvrakSistemi.Services;
using StajEvrakSistemi.Utility;
using StajEvrakSistemi.Validators;
using StajEvrakSistemi.Services.GoogleForm;

namespace StajEvrakSistemi.Pages;

[Authorize(Roles = StaticRoles.ROLE_STUDENT)]
public class StudentRecordModel : PageModel
{
    private readonly InternshipCalendarService _calendarService = new();
    private readonly Context _context;
    private readonly StatusService _statusService;
    private readonly GoogleFormService _googleFormService;
    private readonly IOcrService _ocrService;
    private string? _savedFileName;

    public StudentRecordModel(Context context, StatusService statusService, GoogleFormService googleFormService, IOcrService ocrService)
    {
        _context = context;
        _statusService = statusService; // statü geçişlerini kurallara uygun yapmak için
        _googleFormService = googleFormService; // google form bağlantı kontrolü için
        _ocrService = ocrService; // resim ve taranmış belgeleri okumak için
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
    public string? GoogleFormError { get; set; }  // google form bağlantısı geçersizse pop-up'ta gösterilecek mesaj
    public bool AskEngineerDepartment { get; set; }  // belgede mühendis sayısı 1-4 ise mühendisin bölümü sorulur
    public int EngineerCountInDocument { get; set; }
    public int? SavedRecordId { get; set; }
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

        // formdan bu alanlara değer gönderilmesini engeller, bu alanları sadece belgeden okunan bilgiler doldurur
        GoogleFormDataConverter.FillFromDocument(StudentRecord, new ExtractedStudentFields());

        // bu alanı sadece pop-up'tan gelen cevap doldurur
        StudentRecord.EngineerDepartment = null;

        // Google Form bağlantısı kontrolü 
        // belge kaydedilmeden önce yapılır; geçersizse pop-up gösterilir ve başvuru kaydedilmez
        GoogleFormCheckResult formCheck = await _googleFormService.CheckAsync(StudentRecord.GoogleFormUrl);
        if (!formCheck.IsValid)
        {
            GoogleFormError = formCheck.ErrorMessage;
            UploadMessage = "Google Form bağlantısı geçersiz olduğu için başvuru kaydedilmedi.";
            IsUploadSuccess = false;
            return Page();
        }

        // formdaki sorular sistemin gönderebileceği bilgilerle uyuşuyor mu?
        // (tanınmayan zorunlu bir soru varsa ileride form doldurulamaz)
        GoogleFormMapping mapping = GoogleFormFieldMapper.Map(formCheck.Fields);
        if (!mapping.CanSubmit)
        {
            string questions = string.Join(", ",
                mapping.UnknownQuestions.Where(q => q.IsRequired).Select(q => q.Title));
            GoogleFormError = $"Formda sistemin dolduramayacağı zorunlu soru(lar) var: {questions}";
            UploadMessage = "Google Form bağlantısı uygun olmadığı için başvuru kaydedilmedi.";
            IsUploadSuccess = false;
            return Page();
        }

        // forms.gle kısa bağlantısı yerine formun tam adresini kaydet
        StudentRecord.GoogleFormUrl = formCheck.ViewUrl;

        await ValidateAndSaveEk16Async();
        if (!IsUploadSuccess)
            return Page();
        // öğrenci bilgileri test veri setiyle (CSV) karşılaştırılır, uyuşmazlıklar rapora eklenir (madde 4.3)
        await CompareWithCsvAsync();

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

        // pop-up'tan gelen cevabın hangi başvuruya yazılacağını bilmek için
        SavedRecordId = StudentRecord.Id;

        if (DocumentErrors.Count > 0)
            UploadMessage += " Belgede hatalar bulundu. Başvurunuz 'Hatalı/Eksik' olarak kaydedildi, lütfen düzeltip yeniden yükleyiniz.";
        else
            UploadMessage += " Başvurunuz kaydedildi ve incelemeye alındı.";

        return Page();
    }

        // pop-up'tan gelen "mühendisin mezun olduğu bölüm" cevabını ilgili başvuruya kaydeder
    public async Task<IActionResult> OnPostEngineerDepartmentAsync(int recordId, string? engineerDepartment)
    {
        int studentId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

        // öğrenci sadece kendi başvurusunu güncelleyebilir
        var record = await _context.StudentRecords
            .FirstOrDefaultAsync(r => r.Id == recordId && r.StudentId == studentId);

        if (record == null)
            return NotFound();

        if (string.IsNullOrWhiteSpace(engineerDepartment))
        {
            // boş bırakıldıysa pop-up'ı tekrar göster
            AskEngineerDepartment = true;
            SavedRecordId = recordId;
            UploadMessage = "Lütfen mühendisin mezun olduğu bölümü yazınız.";
            IsUploadSuccess = false;
            return Page();
        }

        record.EngineerDepartment = engineerDepartment.Trim();
        await _context.SaveChangesAsync();

        UploadMessage = "Mühendisin mezun olduğu bölüm başvurunuza eklendi.";
        IsUploadSuccess = true;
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

                if (string.IsNullOrWhiteSpace(extractedText) && extension == ".pdf")
                {
                    // İçinde metin olmayan PDF büyük ihtimalle taranmış bir belge.
                    // İlk sayfayı resme çevirip fotoğraf gibi Azure OCR ile okuyoruz.
                    string imagePath = Path.ChangeExtension(filePath, ".jpg");
                    try
                    {
                        DocumentImageInspector.SavePdfPageAsJpeg(filePath, imagePath);
                        await ProcessWithOcrAsync(imagePath, "Taranmış PDF'ten");
                    }
                    catch (Exception)
                    {
                        UploadMessage = "Dosya yüklendi ancak PDF okunamadı.";
                        AddError("Belge", "Taranmış PDF okunamadı, belge elle incelenmelidir.");
                    }
                    finally
                    {
                        // geçici resmi siliyoruz, asıl belge PDF olarak kayıtlı duruyor
                        if (System.IO.File.Exists(imagePath))
                            System.IO.File.Delete(imagePath);
                    }
                }
                else if (string.IsNullOrWhiteSpace(extractedText))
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


                    // imza, kaşe ve onay alanlarını görüntü üzerinden kontrol et (PDF ve Word)
                    CheckDocumentImages(filePath, extension);

                    UploadMessage = "Dosya yüklendi. Metin okundu ve öğrenci alanları çıkarma işlemi tamamlandı.";
                }
            }
            
            else if (extension == ".jpg" || extension == ".jpeg" || extension == ".png")
            {
                // fotoğraf: metni ve imza/kaşe alanlarını Azure OCR ile okuyoruz
                await ProcessWithOcrAsync(filePath, "Fotoğraftan");
            }

            else
            {
                // .doc eski ve kapalı bir Word formatı, okuyabilen bir kütüphanemiz yok.
                // Belgeyi kabul edip kaydediyoruz ve otomatik kontrol yapılamadığını rapora not düşüyoruz,
                // böylece yönetici belgeyi elle inceler. Öğrencinin hatası olmadığı için "Hatalı/Eksik" saymıyoruz.
                UploadMessage = "Dosya yüklendi. Eski Word (.doc) belgeleri otomatik okunamıyor, belgeniz yönetici tarafından elle incelenecek.";

                StudentRecord.ValidationReports.Add(new ValidationReport
                {
                    FieldName = "Belge",
                    Message = ".doc formatı otomatik okunamadı, belge elle incelenmelidir."
                });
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

    // Fotoğrafı veya taranmış belgeyi önce OCR'a hazırlar (döndürme, küçültme), sonra okuyup kontrol eder.
    // Hazırlanan geçici kopya hem OCR'da hem imza/kaşe kontrolünde kullanılır, böylece konumlar birebir tutar.
    private async Task ProcessWithOcrAsync(string imagePath, string sourceLabel)
    {
        string preparedPath = Path.ChangeExtension(imagePath, null) + "_ocr.jpg";

        try
        {
            DocumentImageInspector.PrepareImageForOcr(imagePath, preparedPath);
        }
        catch (Exception)
        {
            UploadMessage = "Dosya yüklendi ancak resim açılamadı.";
            AddError("Belge", "Resim açılamadı, belge elle incelenmelidir.");
            return;
        }

        try
        {
            await ReadAndCheckImageAsync(preparedPath, sourceLabel);
        }
        finally
        {
            // geçici kopyayı siliyoruz, asıl dosya olduğu gibi kayıtlı duruyor
            if (System.IO.File.Exists(preparedPath))
                System.IO.File.Delete(preparedPath);
        }
    }

    // Fotoğrafı veya taranmış belgeyi Azure OCR ile okuyup PDF/Word ile aynı kontrollerden geçirir.
    // sourceLabel: mesajda görünecek kaynak ("Fotoğraftan", "Taranmış PDF'ten")
    private async Task ReadAndCheckImageAsync(string imagePath, string sourceLabel)
    {
        if (!_ocrService.IsConfigured)
        {
            // Azure anahtarı girilmemişse (ör. user-secrets ayarlanmamış bilgisayar) çökmesin
            UploadMessage = "Dosya yüklendi ancak belge okuma servisi ayarlı değil.";
            AddError("Belge", "Belge otomatik okunamadı, elle incelenmelidir.");
            return;
        }

        OcrResult ocr;
        try
        {
            ocr = await _ocrService.ReadAsync(imagePath);
        }
        catch (Exception)
        {
            // internet yoksa veya Azure hata verirse başvuru yine kaydedilsin, raporda görünsün
            UploadMessage = "Dosya yüklendi ancak belge okunamadı.";
            AddError("Belge", "Belge okuma servisine ulaşılamadı, belge elle incelenmelidir.");
            return;
        }

        if (string.IsNullOrWhiteSpace(ocr.Content))
        {
            UploadMessage = "Dosya yüklendi ancak metin okunamadı.";
            AddError("Belge", "Metin okunamadı.");
            return;
        }

        // PDF/DOCX ile aynı adımlar: alanları çıkar, formla karşılaştır, kurallardan geçir
        var extractedFields = DocumentFieldExtractor.ExtractStudentFields(ocr.Content);


        // çok satırlı adres hücresini metin sırası yerine kelimelerin konumundan okumak daha güvenilir
        string? positionalAddress = DocumentFieldExtractor.ExtractAddressByPosition(ocr);
        if (positionalAddress != null)
            extractedFields.Address = positionalAddress;

        ComparisonResults = DocumentComparisonService.Compare(extractedFields, StudentRecord);

        // imza, kaşe ve onay kutuları: Azure'un verdiği kelime konumlarına göre
        ImageCheckResult images;
        try
        {
            images = DocumentImageInspector.InspectImage(imagePath, ocr);
        }
        catch (Exception)
        {
            images = new ImageCheckResult(); // Checked = false → aşağıda "elle incelenmeli" denir
        }

        // OCR yan yana duran iki onay kutusunun yazılarını karıştırabiliyor.
        // Konuma göre bulduğumuz yazılar daha güvenilir, metinden çıkarılanların yerine onları kullanıyoruz.
        if (images.Checked)
        {
            extractedFields.StudentApprovalText = images.StudentApprovalText;
            extractedFields.AdvisorApprovalText = images.AdvisorApprovalText;
        }

        ValidateDocumentFields(extractedFields);

        if (images.Checked)
            ReportImageCheck(images);
        else
            AddError("Görüntü kontrolü", "İmza ve kaşe kontrolü yapılamadı, belge elle incelenmelidir.");

        UploadMessage = $"Dosya yüklendi. {sourceLabel} {ocr.Words.Count} kelime okundu ve alanlar kontrol edildi.";
    }


    // belgeden okunan alanları kurallardan geçirir, bulunan hataları AddError ile hem ekrana hem rapora ekler
    private void ValidateDocumentFields(ExtractedStudentFields fields)
    {
        // belgedeki staj ve işletme bilgilerini başvuruya yaz (Google Form ve Ek-17 bu alanları kullanır)
        GoogleFormDataConverter.FillFromDocument(StudentRecord, fields);

        // ----- 1) FORMAT KONTROLLERİ (validator'lar) -----
        // her satır: alanın adı, belgedeki değeri, kullanılacak validator
        var checks = new List<(string FieldName, string? Value, BaseValidator Validator)>
        {
            ("T.C. Kimlik No", fields.TcKimlikNo, new TcValidator(IsForeignStudent(fields))),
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

        // ----- 2) ONAY ALANLARI BOŞ OLMALI -----
        if (fields.StudentApprovalText != null)
            AddError("Öğrenci onayı", $"Bu kısım boş bırakılmalıdır (belgede \"{fields.StudentApprovalText}\" yazıyor).");

        if (fields.AdvisorApprovalText != null)
            AddError("Staj danışmanı onayı", $"Bu kısım boş bırakılmalıdır (belgede \"{fields.AdvisorApprovalText}\" yazıyor).");

        // ----- 3) İŞVEREN KISMI TAM OLMALI -----
        // (kaşe ve imza görüntü işleme adımında ayrıca kontrol edilecek)
        var employerFields = new List<(string FieldName, string? Value)>
        {
            ("İşveren adı soyadı", fields.EmployerName),
            ("İşveren görev / unvanı", fields.EmployerTitle),
            ("İşveren e-posta adresi", fields.EmployerEmail),
            ("İşveren telefon numarası", fields.EmployerPhone)
        };

        foreach (var employerField in employerFields)
        {
            if (string.IsNullOrWhiteSpace(employerField.Value))
                AddError(employerField.FieldName, "İşveren kısmı eksiksiz doldurulmalıdır.");
        }

        // ----- 4) BELGE ↔ FORM KARŞILAŞTIRMASI -----
        // belgedeki bilgi ile öğrencinin girdiği bilgi uyuşmuyorsa onu da hata say
        foreach (var comparison in ComparisonResults.Where(c => !c.IsMatch))
        {
            AddError(
                comparison.FieldName,
                $"Belgedeki bilgi ({comparison.DocumentValue}) girilen bilgiyle ({comparison.EnteredValue}) uyuşmuyor.");
        }


        // ----- 5) MÜHENDİS SAYISI -----
        // kural: en az 1 olmalı (5'in altındaysa pop-up ile sorulur)
        var engineerMatch = Regex.Match(fields.EngineerCount ?? "", @"\d+");

        if (!engineerMatch.Success)
            AddError("Mühendis sayısı", "Belgede mühendis sayısı bulunamadı.");
        else if (int.Parse(engineerMatch.Value) < 1)
            AddError("Mühendis sayısı", "Mühendis sayısı en az 1 olmalıdır.");

        // 1-4 mühendis varsa mühendisin bölümü öğrenciye sorulur
        if (engineerMatch.Success && int.Parse(engineerMatch.Value) is >= 1 and < 5)
        {
            AskEngineerDepartment = true;
            EngineerCountInDocument = int.Parse(engineerMatch.Value);
        }

        // ----- 6) ÖĞRETİM YILI -----
        // kural: "2025-2026 Bahar" gibi ardışık iki yıl + yarıyıl; staj tarihi de bu yıllardan birinde olmalı
        var yearMatch = Regex.Match(
            fields.AcademicYear ?? "",
            @"(\d{4})\s*-\s*(\d{4})\s*(Güz|Bahar|Yaz)?",
            RegexOptions.IgnoreCase);

        if (!yearMatch.Success)
        {
            AddError("Öğretim yılı", "Öğretim yılı \"2025-2026 Bahar\" biçiminde yazılmalıdır.");
        }
        else
        {
            int firstYear = int.Parse(yearMatch.Groups[1].Value);
            int secondYear = int.Parse(yearMatch.Groups[2].Value);

            if (secondYear != firstYear + 1)
                AddError("Öğretim yılı", $"Yıllar ardışık olmalıdır (belgede \"{firstYear}-{secondYear}\" yazıyor).");

            if (!yearMatch.Groups[3].Success)
                AddError("Öğretim yılı", "Yarıyıl bilgisi (Güz / Bahar / Yaz) yazılmalıdır.");

            DateTime? startDate = ParseDocumentDate(fields.StartDate);

            // yıllar ardışık değilse zaten hata verdik; tarih uyumunu sadece doğru yazılmış öğretim yılı için kontrol ediyoruz
            if (secondYear == firstYear + 1 && startDate != null
                && startDate.Value.Year != firstYear && startDate.Value.Year != secondYear)
                AddError("Öğretim yılı", $"Staj başlangıç tarihi ({startDate:dd.MM.yyyy}) bu öğretim yılı ile uyumlu değil.");
        }

        // ----- 7) SAĞLIK YARDIM STATÜSÜ: belgede işaretlenen ile formda seçilen aynı mı? -----
        if (fields.HealthAssistanceStatus == null)
            AddError("Sağlık yardım statüsü", "Belgede sağlık yardım statüsü işaretlenmemiş.");
        else if (fields.HealthAssistanceStatus != StudentRecord.HealthAssistanceStatus)
            AddError("Sağlık yardım statüsü",
                $"Belgede {fields.HealthAssistanceStatus} numaralı seçenek işaretli, formda {StudentRecord.HealthAssistanceStatus} seçildi.");

        // ----- 8) STAJ TARİHLERİ VE GÜN SAYISI (isterler 6.3) -----
        CheckInternshipDays(fields);
    }

    // Öğrencinin seçtiği tarih ve günlerle hesaplanan staj gününü,
    // belgedeki staj tarihleri ve gün sayısıyla karşılaştırır
    private void CheckInternshipDays(ExtractedStudentFields fields)
    {
        // belgedeki tarihler öğrencinin girdiği tarihlerle aynı mı?
        DateTime? documentStart = ParseDocumentDate(fields.StartDate);
        DateTime? documentEnd = ParseDocumentDate(fields.EndDate);

        if (documentStart != null && StartDate != null && documentStart.Value.Date != StartDate.Value.Date)
            AddError("Staj başlangıç tarihi",
                $"Belgedeki tarih ({documentStart:dd.MM.yyyy}) girilen tarihle ({StartDate:dd.MM.yyyy}) uyuşmuyor.");

        if (documentEnd != null && EndDate != null && documentEnd.Value.Date != EndDate.Value.Date)
            AddError("Staj bitiş tarihi",
                $"Belgedeki tarih ({documentEnd:dd.MM.yyyy}) girilen tarihle ({EndDate:dd.MM.yyyy}) uyuşmuyor.");

        // gün hesabı için tarihler ve günler seçilmiş olmalı
        if (StartDate == null || EndDate == null || SubmissionDate == null || SelectedDays.Count == 0)
            return;

        var selectedDays = SelectedDays.Select(d => Enum.Parse<DayOfWeek>(d)).ToList();
        CalendarCalculationResult result = _calendarService.Calculate(
            StartDate.Value, EndDate.Value, selectedDays, SubmissionDate.Value);

        // takvim motorunun bulduğu hatalar (30 gün kuralı vb.) da rapora eklenir
        foreach (string message in result.ErrorMessages)
            AddError("Staj takvimi", message);

        // belgedeki gün sayısı hesaplananla aynı mı?
        var documentDays = Regex.Match(fields.InternshipDays ?? "", @"\d+");

        if (!documentDays.Success)
            AddError("Staj gün sayısı", "Belgede staj gün sayısı bulunamadı.");
        else if (int.Parse(documentDays.Value) != result.CalculatedWorkDays)
            AddError("Staj gün sayısı",
                $"Belgede {documentDays.Value} gün yazıyor, seçilen tarih ve günlere göre hesaplanan staj günü {result.CalculatedWorkDays}.");
    }

    // belgedeki tarihi okur. OCR bazen araya boşluk koyuyor ("06.07. 2026"), önce boşlukları siliyoruz.
    private static DateTime? ParseDocumentDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        string cleaned = Regex.Replace(value, @"\s+", "");

        return DateTime.TryParseExact(cleaned, "dd.MM.yyyy", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out DateTime date)
            ? date
            : null;
    }

    // Öğrenci yabancı uyruklu mu? Önce belgedeki uyruğa bakar ("38472910510 / T.C."),
    // belgede okunamadıysa formda seçilen uyruğu kullanır.
    private bool IsForeignStudent(ExtractedStudentFields fields)
    {
        if (!string.IsNullOrWhiteSpace(fields.Nationality))
        {
            // "T.C.", "TC", "T.C" gibi yazımların hepsi Türk vatandaşı sayılır
            string normalized = fields.Nationality.Replace(".", "").Replace(" ", "").ToUpperInvariant();
            return normalized != "TC";
        }

        return StudentRecord.Nationality == "Yabancı";
    }

    // PDF veya Word belgesini inceler: işveren imzası ve kaşesi var mı, onay alanları boş mu
    private void CheckDocumentImages(string filePath, string extension)
    {
        ImageCheckResult images;

        try
        {
            images = extension == ".pdf"
                ? DocumentImageInspector.InspectPdf(filePath)
                : DocumentImageInspector.InspectDocx(filePath);
        }
        catch (Exception)
        {
            // görüntü işleme hata verirse sessizce geçmiyoruz, raporda görünsün
            AddError("Görüntü kontrolü", "İmza ve kaşe kontrolü yapılamadı, belge elle incelenmelidir.");
            return;
        }

        if (!images.Checked)
            return; // etiketler bulunamadı (ör. taranmış PDF): OCR eklenince kontrol edilecek

        ReportImageCheck(images);
    }

    // görüntü kontrolünün sonucunu hata listesine ekler (PDF, Word ve fotoğraf için ortak)
    private void ReportImageCheck(ImageCheckResult images)
    {
        if (!images.EmployerSignatureFound)
            AddError("İşveren imzası", "İmza / Kaşe alanında imza bulunamadı.");

        if (!images.EmployerStampFound)
            AddError("İşveren kaşesi", "İmza / Kaşe alanında kaşe bulunamadı.");

        if (images.StudentApprovalSigned)
            AddError("Öğrenci onayı", "Bu kısım boş bırakılmalıdır (imza tespit edildi).");

        if (images.AdvisorApprovalSigned)
            AddError("Staj danışmanı onayı", "Bu kısım boş bırakılmalıdır (imza tespit edildi).");
    }
    // başvurudaki öğrenci bilgilerini csv ile karşılaştırır.
    // belge yüklemede formla zaten karşılaştırıldığı için form - CSV karşılaştırması aynı zamanda belge - CSV karşılaştırmasıdır
    private async Task CompareWithCsvAsync()
    {
        var csv = await _context.CSVRecords
            .FirstOrDefaultAsync(c => c.StudentNumber == StudentRecord.StudentNumber);

        // öğrenci veri setinde yoksa karşılaştırma yapılmaz
        if (csv == null)
            return;

        var checks = new List<(string FieldName, string Form, string Csv)>
        {
            ("Ad", StudentRecord.Name, csv.Name),
            ("Soyad", StudentRecord.Surname, csv.Surname),
            ("T.C. Kimlik No", StudentRecord.NationalId, csv.NationalId),
            ("Doğum tarihi", StudentRecord.BirthDate.ToString("dd.MM.yyyy"), csv.BirthDate.ToString("dd.MM.yyyy")),
            ("Bölüm", StudentRecord.Department, csv.Department),
            ("E-posta", StudentRecord.Email, csv.Email),
            ("Telefon", StudentRecord.PhoneNumber, csv.PhoneNumber)
        };

        foreach (var check in checks)
        {
            string form = (check.Form ?? "").Trim().ToLower();
            string data = (check.Csv ?? "").Trim().ToLower();

            if (form != data)
                AddError(check.FieldName, $"Öğrenci veri setindeki bilgiyle ({check.Csv}) uyuşmuyor.");
        }
    }
    // hatayı hem ekranda gösterilen listeye hem de veritabanına kaydedilecek rapora ekler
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