using System.Globalization;
using System.Text.RegularExpressions;
using StajEvrakSistemi.Models;

namespace StajEvrakSistemi.Services.GoogleForm;

// Belgeden okunan bilgiler ile Google Form verisi arasındaki dönüşümleri yapar:
//  1- FillFromDocument: Belge yüklenirken belgedeki staj ve işletme bilgilerini başvuruya (StudentRecord) yazar
//     Bu bilgiler veritabanına kaydedilir; Ek-17 de aynı alanları kullanır
//  2- ToSubmissionData: Belge Tamamlandı olduğunda kayıtlı başvurudan Google Form'a gidecek veriyi oluşturur
public static class GoogleFormDataConverter
{
    public static void FillFromDocument(StudentRecord record, ExtractedStudentFields fields)
    {
        record.InternshipStartDate = ParseDate(fields.StartDate);
        record.InternshipEndDate = ParseDate(fields.EndDate);
        record.InternshipDays = ParseInt(fields.InternshipDays);
        record.CompanyName = fields.FirmName?.Trim() ?? "";
        record.CompanyAddress = fields.FirmAddress?.Trim() ?? "";
        record.IsAbroad = IsYes(fields.IsAbroad);
        record.Term = NormalizeTerm(fields.AcademicYear);
        record.HealthAssistanceStatusNumber = ParseInt(fields.HealthAssistanceStatus);
    }

    public static GoogleFormSubmissionData ToSubmissionData(StudentRecord record)
    {
        return new GoogleFormSubmissionData
        {
            Department = record.Department,
            Term = record.Term,
            FirstName = record.Name,
            LastName = record.Surname,
            NationalId = record.NationalId,
            Nationality = record.Nationality,
            BirthDate = record.BirthDate,
            HealthAssistanceStatus = record.HealthAssistanceStatusNumber ?? 0,
            InternshipStartDate = record.InternshipStartDate ?? default,
            InternshipEndDate = record.InternshipEndDate ?? default,
            InternshipDays = record.InternshipDays ?? 0,
            AbsentDays = null, // başvuru anında bilinmiyor
            IsAbroad = record.IsAbroad,
            CompanyNameAndAddress = JoinNonEmpty(" - ", record.CompanyName, record.CompanyAddress),
            StudentNumber = record.StudentNumber,
            PhoneNumber = record.PhoneNumber,
            Email = record.Email
        };
    }

    // "2026-2027 GÜZ DÖNEMİ", "2026 - 2027 güz" → "2026-2027 Güz"
    // Formdaki açılır liste seçeneğiyle birebir aynı olması için sadeleştir
    private static string NormalizeTerm(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return "";

        Match match = Regex.Match(text, @"(\d{4})\s*[-–/]\s*(\d{4})\s*(güz|bahar|yaz)?",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        if (!match.Success)
            return text.Trim();

        string years = $"{match.Groups[1].Value}-{match.Groups[2].Value}";
        if (!match.Groups[3].Success)
            return years;

        string term = match.Groups[3].Value.ToLowerInvariant() switch
        {
            "güz" => "Güz",
            "bahar" => "Bahar",
            _ => "Yaz"
        };
        return $"{years} {term}";
    }

    // "06.07. 2027" gibi OCR boşluklarını temizleyip tarihi okur
    private static DateTime? ParseDate(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        string cleaned = Regex.Replace(text, @"\s+", "");
        string[] formats = { "dd.MM.yyyy", "d.M.yyyy", "dd/MM/yyyy", "d/M/yyyy" };

        return DateTime.TryParseExact(cleaned, formats, CultureInfo.InvariantCulture,
                DateTimeStyles.None, out DateTime date)
            ? date
            : null;
    }

    // "20 gün", " 3 " → 20, 3. Sayı yoksa null.
    private static int? ParseInt(string? text)
    {
        Match match = Regex.Match(text ?? "", @"\d+");
        return match.Success ? int.Parse(match.Value) : null;
    }

    // "E", "Evet", "e" → true
    private static bool IsYes(string? text)
    {
        return !string.IsNullOrWhiteSpace(text)
               && text.Trim().StartsWith("E", StringComparison.OrdinalIgnoreCase);
    }

    private static string JoinNonEmpty(string separator, params string?[] values)
    {
        return string.Join(separator, values.Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v!.Trim()));
    }
}