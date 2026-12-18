using System.Globalization;
using System.Text.RegularExpressions;
using StajEvrakSistemi.Models;

namespace StajEvrakSistemi.Services.GoogleForm;

// Belgeden okunan bilgileri (ExtractedStudentFields) ve öğrencinin formda girdiği bilgileri (StudentRecord)
// Google Form'a gönderilecek veriye (GoogleFormSubmissionData) dönüştürür
//
// Öğrencinin formda girdiği alanlar belgeyle karşılaştırılıp doğrulandığı ve OCR hatası içermediği için
// önce onlar kullanılır. Sadece belgede bulunan alanlar (staj, işletme, sağlık statüsü) belgeden alınır
public static class GoogleFormDataConverter
{
    public static GoogleFormSubmissionData Convert(ExtractedStudentFields fields, StudentRecord record)
    {
        return new GoogleFormSubmissionData
        {
            // öğrencinin girdiği, belgeyle karşılaştırılmış bilgiler
            Department = FirstNonEmpty(record.Department, fields.Department),
            FirstName = record.Name,
            LastName = record.Surname,
            NationalId = FirstNonEmpty(record.NationalId, fields.TcKimlikNo),
            BirthDate = record.BirthDate != default ? record.BirthDate : ParseDate(fields.BirthDate) ?? default,
            StudentNumber = FirstNonEmpty(record.StudentNumber, fields.StudentNumber),
            PhoneNumber = FirstNonEmpty(record.PhoneNumber, fields.Phone),
            Email = FirstNonEmpty(record.Email, fields.Email),

            // formda sadece "T.C." / "Yabancı" seçiliyor, belgede ülkenin adı yazabileceği için önce belge
            Nationality = FirstNonEmpty(fields.Nationality, record.Nationality),

            // sadece belgede bulunan bilgiler
            Term = NormalizeTerm(fields.AcademicYear),
            HealthAssistanceStatus = ParseInt(fields.HealthAssistanceStatus) ?? 0,
            InternshipStartDate = ParseDate(fields.StartDate) ?? default,
            InternshipEndDate = ParseDate(fields.EndDate) ?? default,
            InternshipDays = ParseInt(fields.InternshipDays) ?? 0,
            AbsentDays = null, // başvuru anında bilinmiyor
            IsAbroad = IsYes(fields.IsAbroad),
            CompanyNameAndAddress = JoinNonEmpty(" - ", fields.FirmName, fields.FirmAddress)
        };
    }

    // "2026-2027 GÜZ DÖNEMİ", "2026 - 2027 güz" → "2026-2027 Güz"
    // Formdaki açılır liste seçeneğiyle birebir aynı olması için sadeleştirilir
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

    private static string FirstNonEmpty(params string?[] values)
    {
        return values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim() ?? "";
    }

    private static string JoinNonEmpty(string separator, params string?[] values)
    {
        return string.Join(separator, values.Where(v => !string.IsNullOrWhiteSpace(v)).Select(v => v!.Trim()));
    }
}